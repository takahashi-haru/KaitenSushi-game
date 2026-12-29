using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// 確認用：「-shots フォルダ」を付けて起動したときだけ、画面を保存して終わる。
public class Autoshot : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-shots");
        if (i < 0 || i + 1 >= args.Length) return;
        new GameObject("Autoshot").AddComponent<Autoshot>().StartCoroutine(Take(args[i + 1]));
    }

    static IEnumerator Take(string dir)
    {
        Directory.CreateDirectory(dir);
        SushiGame.NoSave = true;
        yield return new WaitForSeconds(2f);
        var game = FindAnyObjectByType<SushiGame>();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-web") >= 0)
        {
            yield return TakeWeb(game, dir);
            yield break;
        }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-volume") >= 0)
        {
            yield return TryVolume(game, dir);
            Application.Quit();
            yield break;
        }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-keys") >= 0)
        {
            yield return TryKeys(game, dir);
            Application.Quit();
            yield break;
        }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dark") >= 0)
        {
            // 停電：予告から明けるまでを、0.1秒ごとに撮る
            game.SetMode(2);
            Begin(game, 62.9f);
            SushiGame.Invincible = true;
            game.DebugDarkNext();
            int shot = 0;
            for (float next = 63f; game.Elapsed < 68.8f;)
            {
                if (game.Elapsed >= next)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "d" + (shot++).ToString("00") + "_" + game.Elapsed.ToString("0.00") + ".png"));
                    next += 0.1f;
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
            yield break;
        }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-practice") >= 0)
        {
            // 練習：タイトル、始まった直後、負けた結果
            game.SetMode(2);
            game.NextPractice();
            game.NextPractice();
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "p_title.png"));
            yield return new WaitForSeconds(0.3f);
            game.ResetRound(SushiGame.State.Playing);
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "p_start.png"));
            while (!game.CardShown) yield return null;
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "p_result.png"));
            yield return new WaitForSeconds(0.5f);
            // 練習で閉店まで行ったとき（演出なしで結果だけ）
            game.ResetRound(SushiGame.State.Playing);
            game.DebugSkip(SushiGame.RoundTime - 0.02f);
            yield return new WaitForSeconds(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "p_end1.png"));
            yield return new WaitForSeconds(1.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "p_end2.png"));
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
            yield break;
        }
        // タイトルは難しさごとに撮る
        for (int mode = 0; mode < 3; mode++)
        {
            game.SetMode(mode);
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "title" + mode + ".png"));
            yield return new WaitForSeconds(0.3f);
        }
        game.SetMode(1);

        // 初級の残り10秒の表示
        game.SetMode(0);
        Begin(game, 50f);
        yield return Wait(game, 0.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "easy.png"));
        yield return Wait(game, 0.2f);
        game.SetMode(1);

        // クリアの演出
        game.PreviewClear();
        float at = 0f;
        foreach (float time in new[] { 2.8f, 3.9f, 5.3f, 7.8f, 10.4f, 13f })
        {
            yield return new WaitForSeconds(time - at);
            at = time;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c_" + time.ToString("00.0") + ".png"));
        }
        yield return new WaitForSeconds(0.5f);
        game.SetMode(2);

        // 仕掛けを1つずつ出して撮る（段階の帯が消えてから）
        foreach (var kind in new[] { SushiGame.Attack.Sweep, SushiGame.Attack.Chop, SushiGame.Attack.Pincer })
        {
            Begin(game, 65f);
            yield return Wait(game, 2.1f);
            game.DebugAttack(kind);
            yield return Wait(game, 0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, kind + ".png"));
            yield return Wait(game, 0.1f);
        }

        Begin(game, 50f);
        game.DebugItem(false, 0, 0.3f);
        yield return Wait(game, 0.1f);
        game.DebugHand();
        while (game.Hand != SushiGame.HandState.Spicy && game.Now == SushiGame.State.Playing) { game.DebugClear(); yield return null; }
        yield return Wait(game, 0.15f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "spicy.png"));
        yield return Wait(game, 0.1f);

        Begin(game, 50f);
        yield return Wait(game, 2.1f);
        game.DebugExpress();
        yield return Wait(game, 1.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "express.png"));
        yield return Wait(game, 0.1f);

        Begin(game, 65f);
        yield return Wait(game, 2.1f);
        game.DebugDark();
        yield return Wait(game, 2.6f);
        game.DebugRow(1, 8f, true);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "dark.png"));
        yield return Wait(game, 0.1f);

        Begin(game, 76f);
        game.DebugBreak(1);
        yield return Wait(game, 2.0f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "break.png"));
        yield return Wait(game, 0.1f);

        Begin(game, 59.6f);
        yield return Wait(game, 0.9f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "banner.png"));
        yield return Wait(game, 0.1f);

        // 何もしないで負けるまで待つ。レーンから落ちる負け方が出るまでやり直す
        for (int n = 0; n < 8; n++)
        {
            while (game.Now == SushiGame.State.Playing) yield return null;
            yield return new WaitForSeconds(1.0f);
            if (game.Now == SushiGame.State.Trashed || n == 7) break;
            game.ResetRound(SushiGame.State.Playing);
            game.DebugSkip(62f);
        }
        yield return new WaitForSeconds(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "stamp.png"));
        yield return new WaitForSeconds(2.2f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "result.png"));
        yield return new WaitForSeconds(0.5f);

        // ランキング：見本の記録を入れて、ランクイン → キーで名前を入れる → 表を見る
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Ranking.Demo(37);
        game.SetMode(2);
        game.ResetRound(SushiGame.State.Playing);
        game.DebugSkip(66f);
        yield return new WaitForSeconds(0.4f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "rankline.png"));
        while (game.Now == SushiGame.State.Playing) yield return null;
        while (!game.NamingNow) yield return null;
        yield return new WaitForSeconds(0.5f);
        // 何も打たずに Enter → 決定されず、注意が出る
        yield return Press(Key.Enter);
        yield return new WaitForSeconds(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "noname.png"));
        yield return new WaitForSeconds(0.3f);
        Debug.Log("[Autoshot] empty enter: pending=" + game.NamePending);
        foreach (var key in new[] { Key.T, Key.E, Key.S, Key.T, Key.Digit1 }) yield return Press(key);
        yield return new WaitForSeconds(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "naming.png"));
        yield return new WaitForSeconds(0.3f);
        yield return Press(Key.Enter);
        yield return new WaitForSeconds(0.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "ranked.png"));
        yield return new WaitForSeconds(0.3f);
        yield return Press(Key.DownArrow);
        yield return Press(Key.RightArrow);
        yield return new WaitForSeconds(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "board.png"));
        yield return new WaitForSeconds(0.3f);
        Debug.Log("[Autoshot] rank=" + (game.NewRank + 1) + " name=" + Ranking.All[game.NewRank].name + " page=" + game.BoardPage);
        Debug.Log("[Autoshot] fps=" + (1f / Time.smoothDeltaTime).ToString("0"));
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    // ブラウザ版の画面を、指で触る操作で確かめる（-web を付けたとき）
    static IEnumerator TakeWeb(SushiGame game, string dir)
    {
        SushiGame.ForceWeb = true;
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var touch = InputSystem.AddDevice<Touchscreen>();
        game.SetMode(0);
        game.ResetRound(SushiGame.State.Title);
        float w = Screen.width / (Screen.height / 720f);

        yield return Tap(touch, w / 2 + 225, 330);   // 高級のカード
        yield return new WaitForSeconds(0.4f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "web_title_hard.png"));
        yield return new WaitForSeconds(0.3f);
        yield return Tap(touch, w / 2 + 225, 330);   // もう一度で高級を開店
        yield return new WaitForSeconds(1f);
        Debug.Log("[Autoshot] web hard: mode=" + game.Mode + " state=" + game.Now + " song=" + game.SongNow);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "web_play_hard.png"));
        yield return new WaitForSeconds(0.3f);
        game.ResetRound(SushiGame.State.Title);
        yield return new WaitForSeconds(0.3f);

        yield return Tap(touch, w / 2 - 225, 330);   // 初級のカード
        yield return new WaitForSeconds(0.4f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "web_title.png"));
        yield return new WaitForSeconds(0.3f);
        yield return Tap(touch, w / 2 - 225, 330);   // もう一度で開店
        Debug.Log("[Autoshot] web start: state=" + game.Now + " song=" + game.SongNow);
        yield return new WaitForSeconds(1f);
        Debug.Log("[Autoshot] web before: lane=" + game.Lane + " y=" + game.HeroY.ToString("0.00"));
        yield return Slide(touch, w / 2, 560, -140);   // 左へすべらせる
        yield return new WaitForSeconds(0.3f);
        Debug.Log("[Autoshot] web swipe left: lane=" + game.Lane + " y=" + game.HeroY.ToString("0.00"));
        yield return Slide(touch, w / 2, 560, 140);    // 右へすべらせる
        yield return new WaitForSeconds(0.3f);
        Debug.Log("[Autoshot] web swipe right: lane=" + game.Lane + " y=" + game.HeroY.ToString("0.00"));
        yield return Tap(touch, 100, 400);             // どこをタップしてもジャンプ
        yield return new WaitForSeconds(0.2f);
        Debug.Log("[Autoshot] web tap jump: lane=" + game.Lane + " y=" + game.HeroY.ToString("0.00"));
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "web_play.png"));

        while (!game.CanRestart) yield return null;
        yield return new WaitForSeconds(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "web_result.png"));
        yield return new WaitForSeconds(0.3f);
        yield return Tap(touch, w / 2 + 185, 636);   // X で投稿
        Debug.Log("[Autoshot] web share: " + (SushiGame.LastShare == null ? "なし" : "開いた"));
        yield return Tap(touch, w / 2 - 185, 636);   // もう一回
        Debug.Log("[Autoshot] web again: state=" + game.Now + " song=" + game.SongNow);
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    // 音量の窓を、キーと指で確かめる（-volume を付けたとき）
    static IEnumerator TryVolume(SushiGame game, string dir)
    {
        SushiGame.ForceWeb = true;
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        float w = Screen.width / (Screen.height / 720f);
        var log = new System.Text.StringBuilder();
        void Say(string what, bool good) => log.AppendLine((good ? "OK " : "NG ") + what + $"（曲 {game.VolumeOf(0)} 効果音 {game.VolumeOf(1)} 音 {game.SoundOn} 開 {game.VolumeOpen} {game.Now} 実際 {game.LoudNow.music:0.000} / {game.LoudNow.effects:0.00}）");
        bool At(int music, int effects) => game.VolumeOf(0) == music && game.VolumeOf(1) == effects;
        IEnumerator Shot(string name)
        {
            yield return new WaitForSeconds(0.2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return new WaitForSeconds(0.2f);
        }
        if (!game.SoundOn) game.ToggleSound();
        for (int row = 0; row < 2; row++) game.DebugVolume(row, 10);
        game.SetMode(2);
        yield return Shot("v_title");
        yield return Press(Key.V);
        Say("V で開く", game.VolumeOpen);
        for (int i = 0; i < 3; i++) yield return Press(Key.LeftArrow);
        yield return Press(Key.DownArrow);
        for (int i = 0; i < 5; i++) yield return Press(Key.LeftArrow);
        Say("キーで 7 と 5、後ろの難しさは変わらない", At(7, 5) && game.Mode == 2);
        Say("本当に小さくなった", Mathf.Abs(game.LoudNow.music - 0.42f * 0.49f) < 0.001f && Mathf.Abs(game.LoudNow.effects - 0.25f) < 0.001f);
        yield return Shot("v_keys");
        yield return Press(Key.M);
        Say("M で消す", !game.SoundOn && At(7, 5));
        yield return Shot("v_off");
        yield return Press(Key.RightArrow);
        Say("動かすと音が戻る", game.SoundOn && At(7, 6));
        yield return Press(Key.Space);
        Say("スペースは閉じるだけで、開店しない", !game.VolumeOpen && game.Now == SushiGame.State.Title);

        var touch = InputSystem.AddDevice<Touchscreen>();
        yield return Tap(touch, w - 60, 128);
        Say("指で開く", game.VolumeOpen);
        yield return Shot("v_touch");
        var bar = Hud.VolumeBar(w, 0);
        yield return Tap(touch, bar.x + bar.width * 0.25f, bar.center.y);
        Say("棒を押す", At(3, 6));
        yield return Slide(touch, bar.x + bar.width * 0.25f, bar.center.y, bar.width * 0.5f);
        Say("棒をなぞる", At(8, 6));
        yield return Slide(touch, bar.x + 40, bar.center.y, -120);
        Say("左へはみ出すと 0・無音", At(0, 6) && game.LoudNow.music == 0f);
        var low = Hud.VolumeBar(w, 1);
        yield return Tap(touch, low.xMax + 58, low.center.y);
        yield return Tap(touch, low.xMax + 58, low.center.y);
        yield return Tap(touch, low.x - 58, low.center.y);
        Say("＋＋－", At(0, 7));
        yield return Tap(touch, w / 2 - 130, 494);
        Say("音なしのボタン", !game.SoundOn);
        yield return Tap(touch, w / 2 - 130, 494);
        yield return Tap(touch, w / 2 + 130, 494);
        Say("閉じるボタン", game.SoundOn && !game.VolumeOpen && game.Now == SushiGame.State.Title);
        yield return Tap(touch, w - 60, 128);
        yield return Tap(touch, 40, 650);
        Say("外を押して閉じる", !game.VolumeOpen);

        // 遊んでいる間は、右上のボタンも V も、窓を開かない。曲の大きさは効いている
        game.DebugVolume(0, 5);
        game.ResetRound(SushiGame.State.Playing);
        yield return new WaitForSeconds(0.5f);
        Say("遊んでいる間の曲も小さい", Mathf.Abs(game.LoudNow.music - 0.42f * 0.25f) < 0.001f);
        yield return Press(Key.V);
        Say("遊んでいる間は V で開かない", !game.VolumeOpen);
        yield return Tap(touch, w - 60, 128);
        Say("遊んでいる間のボタンは、消すだけ", !game.VolumeOpen && !game.SoundOn && game.Now == SushiGame.State.Playing);
        game.ToggleSound();
        yield return Shot("v_play");
        while (!game.CanRestart) yield return null;
        yield return new WaitForSeconds(0.3f);
        yield return Tap(touch, w - 60, 128);
        Say("結果の画面で開く", game.VolumeOpen);
        yield return Shot("v_result");
        yield return Tap(touch, w / 2 - 185, 636);
        Say("窓が開いている間、後ろの「もう一回」は押せない", !game.VolumeOpen && game.CanRestart);
        yield return Tap(touch, w / 2 - 185, 636);
        Say("閉じたあとは押せる", game.Now == SushiGame.State.Playing);
        File.WriteAllText(Path.Combine(dir, "volume.txt"), log.ToString());
        yield return new WaitForSeconds(0.3f);
    }

    // 画面の高さ 720 を基準にした場所を、指で1回押す
    static IEnumerator Tap(Touchscreen touch, float x, float y)
    {
        float s = Screen.height / 720f;
        var at = new Vector2(x * s, Screen.height - y * s);
        InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = at });
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = at });
        yield return null;
        yield return null;
    }

    // 指を触れて、横にすべらせて離す
    static IEnumerator Slide(Touchscreen touch, float x, float y, float dx)
    {
        float s = Screen.height / 720f;
        var at = new Vector2(x * s, Screen.height - y * s);
        InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Began, position = at });
        yield return null;
        for (int i = 1; i <= 3; i++)
        {
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = at + new Vector2(dx * s * i / 3f, 0f) });
            yield return null;
        }
        InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = at + new Vector2(dx * s, 0f) });
        yield return null;
        yield return null;
    }

    // キーを1回押して離す
    static IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return null;
    }

    static void Begin(SushiGame game, float at)
    {
        game.ResetRound(SushiGame.State.Playing);
        game.DebugSkip(at);
        game.DebugCalm();
        game.DebugClear();
    }

    // キーの確認：1こまの間に「押して離す」をしても、ちゃんと動くか。まねのキーボードを使う
    static IEnumerator TryKeys(SushiGame game, string dir)
    {
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        SushiGame.Invincible = true;
        var k = InputSystem.AddDevice<Keyboard>("Fake");
        var log = new System.Text.StringBuilder();
        void Send(params Key[] keys) => InputSystem.QueueStateEvent(k, new KeyboardState(keys));
        IEnumerator Try(string what, int want, System.Action send)
        {
            yield return null;
            int before = game.Lane;
            bool old = false;
            send();
            for (int i = 0; i < 3; i++) { yield return null; old |= k.rightArrowKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame; }
            log.AppendLine($"{what}: レーン {before}→{game.Lane} (期待 {want}) 高さ={game.HeroY:0.00} 前のやり方で気づく={old}");
            Send();
            yield return new WaitForSeconds(0.8f);
        }
        game.SetMode(0);
        Send(Key.Space); Send();
        yield return null; yield return null; yield return null;
        log.AppendLine($"タイトルでスペースを一瞬: {game.Now} (期待 Playing)");
        yield return Try("→を押したまま", 1, () => Send(Key.RightArrow));
        yield return Try("←を一瞬", 0, () => { Send(Key.LeftArrow); Send(); });
        yield return Try("←を一瞬", -1, () => { Send(Key.LeftArrow); Send(); });
        yield return Try("→を1こまで2回", 1, () => { Send(Key.RightArrow); Send(); Send(Key.RightArrow); Send(); });
        yield return Try("Aとスペースを一瞬", 0, () => { Send(Key.A); Send(Key.A, Key.Space); Send(); });
        yield return Try("↑を一瞬", 0, () => { Send(Key.UpArrow); Send(); });
        File.WriteAllText(Path.Combine(dir, "keys.txt"), log.ToString());
        // 初級の始まりの画面（操作の説明が出る）
        game.ResetRound(SushiGame.State.Title);
        yield return new WaitForSeconds(0.3f);
        game.ResetRound(SushiGame.State.Playing);
        yield return new WaitForSeconds(3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "easy_start.png"));
        yield return new WaitForSeconds(0.5f);
    }

    // ネタをどかしながら待つ（撮る前に負けないように）
    static IEnumerator Wait(SushiGame game, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            game.DebugClear();
            yield return null;
        }
    }
}
