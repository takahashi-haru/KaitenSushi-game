#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;

// 紹介動画の材料を撮る（Mac だけ）。「-promo フォルダ」を付けて起動したときだけ動く。
// 先読み役（Solver）が代わりに遊び、1秒60こまの絵と、効果音だけの音を保存する。同じ -seed なら毎回同じ流れになる。
//   -mode 0〜2：難しさ　-seed 番号　-skip 秒：途中の秒数から始める　-end 秒：撮り終わり（始めてからの秒数）
//   -stop 秒：この秒数から操作をやめて、わざと負ける
//   -ranges 3-6,10-12：保存する所（始めてからの秒数）。書かなければ 1/3 秒ごとの小さな絵だけ保存する
//   -size 1920x1080：絵の大きさ
//   -still：文字を消したタイトル画面を1枚だけ撮る（アイコン用）
public class Promo : MonoBehaviour
{
    const int Fps = 60;
    SushiGame game;
    int frame;
    float stop = 9999f;

    static string Arg(string name, string normal)
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : normal;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run()
    {
        string dir = Arg("-promo", null);
        if (dir == null) return;
        SushiGame.NoSave = true;                 // 自分の記録を書きかえない
        SushiGame.HideBest = true;
        SushiGame.ForceWeb = true;               // ブラウザ版と同じ画面にする
        Sound.MusicScale = 0f;                   // 曲は、あとで動画に1本通して入れる
        var p = new GameObject("Promo").AddComponent<Promo>();
        p.StartCoroutine(p.Take(dir));
    }

    // 声の大きさは毎こま決め直されるので、そのあとで戻す
    void LateUpdate() => AudioListener.volume = 1f;

    void Pilot(ref int move, ref bool jump)
    {
        if (game.Now != SushiGame.State.Playing || frame / (float)Fps >= stop || frame % 2 != 0) return;
        var world = game.DebugWorld();
        var answer = Solver.Search(world, game.DebugBody, 0f, 1, true);
        if (!answer.safe) answer = Solver.Search(world, game.DebugBody, 0f, 1, false);
        move = answer.move;
        jump = answer.jump;
    }

    IEnumerator Take(string dir)
    {
        Directory.CreateDirectory(dir);
        Application.runInBackground = true;
        yield return new WaitForSeconds(0.8f);
        var size = Arg("-size", "1920x1080").Split('x');
        Screen.SetResolution(int.Parse(size[0]), int.Parse(size[1]), FullScreenMode.Windowed);
        yield return new WaitForSeconds(0.8f);
        game = FindAnyObjectByType<SushiGame>();
        var quality = game.GetComponent<AutoQuality>();
        if (quality != null) quality.enabled = false;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        game.SetMode(int.Parse(Arg("-mode", "2")));

        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-still") >= 0)
        {
            SushiGame.HideHud = true;
            game.DebugClear();
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForEndOfFrame();
            Save(Path.Combine(dir, "still.png"), 1);
            Application.Quit();
            yield break;
        }

        stop = float.Parse(Arg("-stop", "9999"));
        float end = float.Parse(Arg("-end", "95"));
        var ranges = new List<(float a, float b)>();
        foreach (var r in Arg("-ranges", "").Split(','))
            if (r.Contains("-")) ranges.Add((float.Parse(r.Split('-')[0]), float.Parse(r.Split('-')[1])));

        Time.captureFramerate = Fps;             // 絵を保存する間も、ゲームの中では 1/60 秒ずつ進む
        Random.InitState(1);
        game.Seed(int.Parse(Arg("-seed", "1")));
        game.Pilot = Pilot;
        game.ResetRound(SushiGame.State.Playing);
        game.DebugSkip(float.Parse(Arg("-skip", "0")));

        AudioRenderer.Start();
        int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        var log = new List<string>();
        using (var sound = new BinaryWriter(File.Create(Path.Combine(dir, "sound.f32"))))
            for (frame = 0; frame < end * Fps; frame++)
            {
                yield return new WaitForEndOfFrame();
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                using (var buffer = new NativeArray<float>(n * channels, Allocator.Temp))
                {
                    AudioRenderer.Render(buffer);
                    foreach (var v in buffer) sound.Write(v);
                }
                float t = frame / (float)Fps;
                bool keep = false;
                foreach (var (a, b) in ranges) keep |= t >= a && t < b;
                if (keep) Save(Path.Combine(dir, $"f_{frame:00000}.jpg"), 1);
                else if (ranges.Count == 0 && frame % 20 == 0) Save(Path.Combine(dir, $"s_{frame:00000}.jpg"), 4);
                log.Add($"{t:0.000}\t{game.Elapsed:0.00}\t{game.Now}\t{game.Hand}\t{game.Kind}\t{game.GrabIn:0.00}\t{game.Lane}\t{game.HeroY:0.00}\t{game.Caption}\t{(game.BannerAge < 0.02f ? game.BannerTitle : "")}");
            }
        AudioRenderer.Stop();
        File.WriteAllLines(Path.Combine(dir, "log.tsv"), log);
        File.WriteAllText(Path.Combine(dir, "info.txt"), $"rate={AudioSettings.outputSampleRate} channels={channels} size={Screen.width}x{Screen.height}");
        Application.Quit();
    }

    static void Save(string path, int shrink)
    {
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        if (shrink > 1)
        {
            var small = RenderTexture.GetTemporary(shot.width / shrink, shot.height / shrink);
            Graphics.Blit(shot, small);
            Destroy(shot);
            var old = RenderTexture.active;
            RenderTexture.active = small;
            shot = new Texture2D(small.width, small.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(small);
        }
        File.WriteAllBytes(path, path.EndsWith(".png") ? shot.EncodeToPNG() : shot.EncodeToJPG(94));
        Destroy(shot);
    }
}
#endif
