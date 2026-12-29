using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 遅い機種や、ほかのアプリで混んでいるときでもカクつかないように、画質を自動で決める。
// ・はじめから、画面の細かさに上限をつける（大きな画面で、必要以上に細かく描かない。文字は細かいまま）
// ・コマ数が少なければ、一段ずつ下げる。タイトルのうちから調べるので、遊び始めるころには軽くなっている
public class AutoQuality : MonoBehaviour
{
    const float Window = 1.2f;   // この秒数ごとに、コマ数を調べる
    const float Enough = 52f;    // 1秒あたりこれより少なければ下げる
    const int Last = 4;          // いちばん下の段

    // 段ごとの、立体の絵を描く高さの上限（ドット）
    static readonly int[] Heights = { 1200, 900, 760, 620, 480 };

    SushiGame game;
    Light sun;
    float time, worst, before;   // before は、1段下げる前のコマ数
    int frames, shownHeight;
    bool capped;                 // 省電力モードなどで、ブラウザが30コマに決めている
    public int Step { get; private set; }   // 何段下げたか

    public static void Attach(SushiGame game)
    {
        // エディタでは設定のファイルが書きかわってしまうので、使わない
        if (Application.isEditor) return;
        var q = game.gameObject.AddComponent<AutoQuality>();
        q.game = game;
        // 重さを測るとき用：-quality 2 のように、段を決めて始める
        var args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, "-quality");
        if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int step)) q.Step = Mathf.Clamp(step, 0, Last);
        q.Apply();
    }

    void Update()
    {
        if (Screen.height != shownHeight) Apply();   // 全画面にしたときなど

        float dt = Time.unscaledDeltaTime;
        // 起動の直後、画面が止まっていた直後、ほかのアプリを見ているときは数えない
        bool watch = game.Now == SushiGame.State.Title || game.Now == SushiGame.State.Playing;
        if (!watch || game.StateTime < 1f || dt > 0.4f || !Application.isFocused || capped) { time = worst = 0f; frames = 0; return; }
        time += dt;
        worst = Mathf.Max(worst, dt);
        frames++;
        if (time < Window) return;
        float fps = frames / time;
        bool steady30 = fps > 28f && fps < 32f && worst < 0.045f;
        time = worst = 0f;
        frames = 0;
        // 1段下げても、ぴったり30コマのまま変わらないなら、重いのではなくブラウザの上限。画質を戻して終わる
        if (Step == 1 && steady30 && before > 28f)
        {
            capped = true;
            Step = 0;
            Apply();
            Debug.Log("[Quality] ブラウザの上限が30コマなので、画質を元に戻した");
            return;
        }
        if (fps >= Enough || Step >= Last) return;
        before = steady30 ? fps : 0f;
        // 遅いほど、一度に多く下げる
        Step = Mathf.Min(Last, Step + (fps < 18f ? 3 : fps < 27f ? 2 : 1));
        Apply();
        Debug.Log($"[Quality] {fps:0} コマ/秒だったので、画質を下げた（{Step} 段め）");
    }

    // いまの段の画質にする
    void Apply()
    {
        shownHeight = Screen.height;
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null) return;
        pipeline.renderScale = Mathf.Min(1f, Heights[Step] / (float)Mathf.Max(1, Screen.height));
        pipeline.msaaSampleCount = Step >= 3 ? 1 : 2;
        // すみの暗がり（SSAO）は、見た目の差のわりに重いので使わない
        foreach (var data in pipeline.rendererDataList)
            if (data != null)
                foreach (var f in data.rendererFeatures)
                    if (f != null && f.name.Contains("AmbientOcclusion")) f.SetActive(false);

        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.shadows != LightShadows.None) sun = l;
        if (sun != null && Step >= 2) sun.shadows = LightShadows.None;           // 影をやめる
        // いちばん下の段では、光のにじみなどの仕上げもやめる
        if (Step >= Last && Camera.main != null) Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = false;
    }
}
