using System.Collections.Generic;
using UnityEngine;

// 重さを測る道具。
// Mac は起動のときに -perf、ブラウザはアドレスの後ろに ?perf を付けると、自動で遊んで1コマの時間を測る。
// ?fps を付けると、ふつうに遊びながら、左下に1秒ごとのコマ数が出る。
public class Perf : MonoBehaviour
{
    const float Warmup = 4f, Measure = 12f;

    SushiGame game;
    bool auto;
    float time, shownFps, shownWorst, secondTime, secondWorst;
    int secondFrames;
    readonly List<float> frames = new List<float>();

    public static void Attach(SushiGame game)
    {
        string url = Application.absoluteURL ?? "";
        var args = System.Environment.GetCommandLineArgs();
        // 当たっても落ちない自動プレイなので、公開したページでは使えないようにする（このMacと家の中だけ）
        bool home = url.StartsWith("http://127.0.0.1") || url.StartsWith("http://localhost") || url.StartsWith("http://192.168.");
        bool auto = (home && url.Contains("?perf")) || System.Array.IndexOf(args, "-perf") >= 0;
        if (!auto && !url.Contains("?fps")) return;
        var p = game.gameObject.AddComponent<Perf>();
        p.game = game;
        p.auto = auto;
        if (!auto) return;
        // 測るときは、記録も音も残さず、当たっても落ちない。高級の後半（いちばん混むところ）を遊ばせる
        SushiGame.NoSave = true;
        var quality = game.GetComponent<AutoQuality>();
        if (quality != null) quality.enabled = false;   // 画質を下げない状態の重さを測る
        SushiGame.Invincible = true;
        Application.runInBackground = true;
        game.Seed(1);
        game.SetMode(2);
        game.ResetRound(SushiGame.State.Playing);
        game.DebugSkip(40f);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        secondFrames++;
        secondTime += dt;
        secondWorst = Mathf.Max(secondWorst, dt);
        if (secondTime >= 1f)
        {
            shownFps = secondFrames / secondTime;
            shownWorst = secondWorst * 1000f;
            secondFrames = 0;
            secondTime = secondWorst = 0f;
        }
        if (!auto) return;
        // 上限を外すと、本当の重さが分かる（ブラウザは画面の書き換えに合わせたまま）
        if (Application.platform != RuntimePlatform.WebGLPlayer)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }
        time += Mathf.Min(dt, 0.1f);   // 起動直後の長い1こまは数えない
        if (time < Warmup) return;
        frames.Add(dt * 1000f);
        if (time < Warmup + Measure) return;
        Report();
        auto = false;
        if (Application.platform != RuntimePlatform.WebGLPlayer) Application.Quit();
    }

    void Report()
    {
        var sorted = new List<float>(frames);
        sorted.Sort();
        float sum = 0f;
        int slow = 0;
        foreach (var f in sorted)
        {
            sum += f;
            if (f > 33f) slow++;
        }
        float At(float k) => sorted[Mathf.Min(sorted.Count - 1, Mathf.FloorToInt(sorted.Count * k))];
        Debug.Log($"[Perf] 段={(GetComponent<AutoQuality>() is AutoQuality q ? q.Step : -1)} 画面={Screen.width}x{Screen.height} コマ数={sorted.Count} 平均={sum / sorted.Count:0.0}ms 半分={At(0.5f):0.0}ms 95%={At(0.95f):0.0}ms 99%={At(0.99f):0.0}ms 最悪={sorted[sorted.Count - 1]:0.0}ms 33msより遅い={slow}");
    }

    void OnGUI()
    {
        float s = Screen.height / 720f;
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * s) };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(8 * s, 690 * s, 600 * s, 30 * s), $"{shownFps:0} fps  worst {shownWorst:0} ms", style);
    }
}
