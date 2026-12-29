using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 確認用：Unity を画面に出さずに遊ばせて、動きを確かめ、見た目を画像に保存する。
public static class SushiCheck
{
    const float Step = 1f / 60f;

    public static void Run()
    {
        var game = Setup();
        Rules(game);
        Pictures(game);
        for (int mode = 2; mode >= 0; mode--)
        {
            game.SetMode(mode);
            Debug.Log($"[Check] ==== {SushiGame.Tune.name} ====");
            // 避けられない組み合わせがなければ、証明役は毎回クリアできる
            Proof(game, mode == 2 ? 20 : 8);
            // はじめての人と、上手な人
            Human(game, 0.38f, 0.12f, 100);
            Human(game, 0.27f, 0.07f, 100);
        }
    }

    // 難しさごとの手ごたえだけを測る
    public static void Bots()
    {
        var game = Setup();
        for (int mode = 2; mode >= 0; mode--)
        {
            game.SetMode(mode);
            Debug.Log($"[Check] ==== {SushiGame.Tune.name} ====");
            Human(game, 0.38f, 0.12f, 100);
            Human(game, 0.27f, 0.07f, 100);
        }
    }

    // 初級の「慣れるための時間」の前と後をくらべる（はじめての人のつもりで、反応のおそい役も入れる）
    public static void Beginner()
    {
        var game = Setup();
        game.SetMode(0);
        float gentle = SushiGame.Tune.gentle;
        foreach (float g in new[] { 0f, gentle })
        {
            SushiGame.Tune.gentle = g;
            Debug.Log($"[Check] ==== 初級 はじめの {g:0} 秒がやさしい ====");
            Human(game, 0.60f, 0.20f, 100);
            Human(game, 0.38f, 0.12f, 100);
            Human(game, 0.27f, 0.07f, 100);
            // 何もしない人が、何秒で負けるか
            float sum = 0f;
            for (int n = 0; n < 40; n++)
            {
                game.Seed(n);
                game.ResetRound(SushiGame.State.Playing);
                while (game.Now == SushiGame.State.Playing) game.Tick(Step, 0, false, false);
                sum += game.Score;
            }
            Debug.Log($"[Check] 何もしない人: 平均 {sum / 40f:0.0} 秒");
        }
        Proof(game, 40);
    }

    // 奥の板前さん：握る → 皿を置く、を続けて撮る（zoom は近くから、wide は遊ぶときの見え方）
    public static void Chef()
    {
        var game = Setup();
        void Zoom(string name)
        {
            game.Cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.8f, 28f) - game.Cam.transform.position);
            game.Cam.fieldOfView = 11f;
            Shot(game, name);
        }
        game.ResetRound(SushiGame.State.Title);
        for (int i = 0; i < 40; i++) game.Tick(Step, 0, false, false);
        Shot(game, "chef_title");
        Zoom("chef_z0");
        game.SetMode(2);
        game.Seed(3);
        game.ResetRound(SushiGame.State.Playing);
        // 開店のとき：板前さんのアップから、いつもの位置まで引く
        float passed = 0f;
        foreach (float at in new[] { 0.1f, 0.4f, 0.8f, 1.1f, 1.4f })
        {
            for (; passed < at; passed += Step) game.Tick(Step, 0, false, false);
            Shot(game, "chef_open" + at.ToString("0.0"));
        }
        game.DebugCalm();
        int shots = 0, count = 0;
        for (int i = 0; i < 600 && shots < 5; i++)
        {
            int before = game.Obstacles.Count;
            foreach (var o in game.Obstacles.ToArray())
                if (o.t.position.z < 4f) { Object.DestroyImmediate(o.t.gameObject); game.Obstacles.Remove(o); before--; }
            game.Tick(Step, 0, false, false);
            if (game.Obstacles.Count <= before || ++count < 2) continue;
            for (int k = 0; k < 4; k++) game.Tick(Step, 0, false, false);
            shots++;
            if (shots == 1) Shot(game, "chef_wide");
            Zoom("chef_z" + shots);
        }
        // クリアの演出：しゃがんでよける
        game.PreviewClear();
        for (float t = 0f; t < SushiGame.JumpAt + 0.75f; t += Step) game.Tick(Step, 0, false, false);
        Shot(game, "chef_duck");
    }

    // つかまる直前に動いたとき：何秒前なら逃げられるか、つかまったときに箸や手とお寿司がずれていないか
    public static void LateMove()
    {
        var game = Setup();
        foreach (var kind in new[] { SushiGame.Attack.Chop, SushiGame.Attack.Hand, SushiGame.Attack.Sweep })
            foreach (float before in new[] { 0.14f, 0.10f, 0.08f, 0.06f, 0.04f, 0.02f, 0f, -0.04f })
            {
                game.Seed(5);
                game.ResetRound(SushiGame.State.Playing);
                game.DebugCalm();
                game.DebugSkip(50f);
                game.DebugAttack(kind);
                bool moved = false;
                int away = 0;
                for (float t = 0f; t < 3f && game.Now == SushiGame.State.Playing; t += Step)
                {
                    game.DebugClear();
                    int m = 0;
                    if (!moved && game.Hand != SushiGame.HandState.Wait && game.GrabIn <= before + Step * 0.5f)
                    {
                        m = away = kind == SushiGame.Attack.Chop ? 1 : -game.HandSide;
                        moved = true;
                    }
                    game.Tick(Step, m, false, false);
                    if (moved && game.GrabIn < -0.6f) break;
                }
                bool caught = game.Now == SushiGame.State.Caught;
                float x = game.HeroX;
                if (caught) for (float t = 0f; t < 0.5f; t += Step) game.Tick(Step, 0, false, false);
                Debug.Log($"[Check] late {kind}: {before:0.00}秒前に動く → {(caught ? "つかまった" : "逃げた")} つかまった位置={x:0.00} 持ち上げ中のずれ={(caught ? game.GripGap : 0f):0.00}");
                if (caught && (before == 0f || before == -0.04f)) Shot(game, "late_" + kind + "_" + (before * 100f).ToString("0"));
            }
    }

    // 高級だけを、最初から通して多めに証明する（番号をずらして、ふだんと違う流れで）
    public static void HardProof()
    {
        var game = Setup();
        Proof(game, 90, 100);
    }

    // 練習：途中から始めても避けられない場面がなく、記録が残らないことを確かめる
    public static void Practice()
    {
        var game = Setup();
        for (int mode = 0; mode < 3; mode++)
        {
            game.SetMode(mode);
            for (int step = 1; step <= 3; step++)
            {
                game.NextPractice();
                game.ResetRound(SushiGame.State.Playing);
                Debug.Log($"[Check] practice {SushiGame.Tune.name}: 始まり={game.Elapsed:0}秒 (期待 {SushiGame.RoundTime - 60f + 15f * step:0}) 練習={game.Practice}");
                float best = game.Best;
                Proof(game, 12);
                Debug.Log($"[Check] practice 記録: 自己ベスト {best:0.0}→{game.Best:0.0} 順位={game.NewRank} 金の皿={game.NewGold} (期待 同じ / -1 / False)");
                // 最後まで行っても、海へ帰る演出は出ない
                bool sea = false;
                for (float t = 0f; t < 13f; t += Step) { game.Tick(Step, 0, false, false); sea |= game.SeaShown; }
                Debug.Log($"[Check] practice 終わり: 状態={game.Now} 海の演出={sea} 結果のカード={game.CardShown} (期待 Clear / False / True)");
                if (step == 1) Shot(game, "practice_end" + mode);
            }
            game.NextPractice();
            game.ResetRound(SushiGame.State.Playing);
            Debug.Log($"[Check] practice なしに戻る: 練習={game.Practice} 始まり={game.Elapsed:0}秒 (期待 False / 0)");
        }
        // 0秒から最後まで生き残ったときは、これまでどおり海へ帰る
        game.SetMode(0);
        Proof(game, 2);
        bool real = false;
        for (float t = 0f; t < 13f; t += Step) { game.Tick(Step, 0, false, false); real |= game.SeaShown; }
        Debug.Log($"[Check] 本番のクリア: 状態={game.Now} 海の演出={real} 結果のカード={game.CardShown} (期待 Clear / True / True)");
    }

    // ルールと見た目だけを確かめる
    public static void Quick()
    {
        var game = Setup();
        Rules(game);
        Pictures(game);
        Proof(game, 3);
    }

    // 音：全部の曲と効果音を作り、大きさを確かめて、聞けるように Shots/sounds に書き出す
    public static void Sounds()
    {
        Directory.CreateDirectory("Shots/sounds");
        var all = new List<(string name, System.Func<float[]> make)>
        {
            ("song_title", Sound.RenderTitle),
            ("song_sea", Sound.RenderSea),
        };
        for (int level = 0; level < 3; level++)
        {
            int l = level;
            all.Add(("song_play" + l, () =>
            {
                Sound.RenderPlay(l, out var main, out var extra);
                for (int i = 0; i < main.Length; i++) main[i] += extra[i];   // 太鼓を重ねた状態
                return main;
            }));
        }
        foreach (Sound.Sfx s in System.Enum.GetValues(typeof(Sound.Sfx)))
        {
            var one = s;
            all.Add(("se_" + one, () => Sound.Render(one)));
        }
        foreach (var (name, make) in all)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var data = make();
            long ms = watch.ElapsedMilliseconds;
            float peak = 0f;
            double sum = 0;
            bool broken = false;
            foreach (var v in data)
            {
                if (float.IsNaN(v) || float.IsInfinity(v)) broken = true;
                peak = Mathf.Max(peak, Mathf.Abs(v));
                sum += v * v;
            }
            WriteWave("Shots/sounds/" + name + ".wav", data);
            Debug.Log($"[Check] {name}: {data.Length / (float)Sound.Rate:0.00}秒 最大={peak:0.00} 平均={Mathf.Sqrt((float)(sum / data.Length)):0.000} 壊れ={broken} 作成={ms}ms");
        }
    }

    static void WriteWave(string path, float[] data)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write("RIFF".ToCharArray()); w.Write(36 + data.Length * 2); w.Write("WAVEfmt ".ToCharArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Sound.Rate); w.Write(Sound.Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(data.Length * 2);
        foreach (var v in data) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
    }

    static SushiGame Setup()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SushiGame.NoSave = true;
        var game = new GameObject("SushiGame").AddComponent<SushiGame>();
        game.Build();
        game.SetMode(2);
        Directory.CreateDirectory("Shots");
        return game;
    }

    // ---- 仕掛けごとの決まりを確かめる ----
    // ランキング：60秒を超えた記録だけが入り、100位まで残る
    static void RankRules(SushiGame game)
    {
        game.SetMode(2);
        foreach (float from in new[] { 20f, 61f })
        {
            Ranking.Demo(0);
            game.Seed(3);
            game.ResetRound(SushiGame.State.Playing);
            game.DebugSkip(from);
            while (game.Now == SushiGame.State.Playing) game.Tick(Step, 0, false, false);
            Debug.Log($"[Check] rank from {from}: 秒={game.Score:0.0} 順位={game.NewRank} 件数={Ranking.All.Count} (期待 {(from < 60f ? "圏外" : "1位")})");
        }
        for (float t = 0f; t < 4f; t += Step) game.Tick(Step, 0, false, false);
        game.ConfirmName();
        Debug.Log($"[Check] rank empty: 入力中={game.NamePending} 注意={game.NameMissing} (期待 True / True)");
        foreach (char c in "ABCDEFGHIJ") game.TypeName(c);
        game.EraseName();
        game.ConfirmName();
        Debug.Log($"[Check] rank name: {Ranking.All[0].name} 入力中={game.NamePending} (期待 ABCDEFG / False)");

        Ranking.Demo(100);
        int low = Ranking.Add(60.5f, "LOW"), high = Ranking.Add(99f, "HIGH");
        Debug.Log($"[Check] rank full: 低い記録={low} 高い記録={high} 件数={Ranking.All.Count} 最後={Ranking.All[99].name} (期待 -1 / 0 / 100 / PLAYER99)");
        Ranking.Demo(0);
    }

    // ブラウザ版：高級は始められない。投稿の文
    static void WebRules(SushiGame game)
    {
        SushiGame.ForceWeb = true;
        foreach (int mode in new[] { 2, 0 })
        {
            game.SetMode(mode);
            game.ResetRound(SushiGame.State.Title);
            game.Tick(Step, 0, false, true);
            Debug.Log($"[Check] web mode={mode}: 状態={game.Now} ランキング={game.Ranked} (期待 {(mode == 2 ? "Title" : "Playing")} / False)");
        }
        while (game.Now == SushiGame.State.Playing) game.Tick(Step, 0, false, false);
        Debug.Log("[Check] share: " + game.ShareText().Replace("\n", " / "));
        game.Share();
        Debug.Log("[Check] share url: " + SushiGame.LastShare.Substring(0, 60));
        SushiGame.ForceWeb = false;
        game.SetMode(2);
    }

    static void Rules(SushiGame game)
    {
        WebRules(game);
        RankRules(game);
        // 手をジャンプで避けるタイミング（つかむ瞬間から何秒ずれて跳んだか）
        foreach (float d in new[] { -0.35f, -0.18f, -0.05f, 0.05f, 0.15f })
            Debug.Log($"[Check] jump {d:+0.00;-0.00}: {Attack(game, SushiGame.Attack.Hand, 0, 0, d, 50f)}");
        Debug.Log("[Check] chop stay (期待 つかまれた): " + Attack(game, SushiGame.Attack.Chop, 0, 0, 9f, 50f));
        Debug.Log("[Check] chop jump (期待 つかまれた): " + Attack(game, SushiGame.Attack.Chop, 0, 0, -0.2f, 50f));
        Debug.Log("[Check] chop move (期待 避けた): " + Attack(game, SushiGame.Attack.Chop, 0, 1, 9f, 50f));
        Debug.Log("[Check] pincer middle (期待 避けた): " + Attack(game, SushiGame.Attack.Pincer, 0, 0, 9f, 65f));
        Debug.Log("[Check] pincer side (期待 つかまれた): " + Attack(game, SushiGame.Attack.Pincer, -1, 0, 9f, 65f));
        Debug.Log("[Check] pincer side+jump (期待 避けた): " + Attack(game, SushiGame.Attack.Pincer, -1, 0, -0.1f, 65f));
        Debug.Log("[Check] sweep stay (期待 つかまれた): " + Attack(game, SushiGame.Attack.Sweep, 1, 0, 9f, 50f));
        Debug.Log("[Check] sweep jump (期待 避けた): " + Attack(game, SushiGame.Attack.Sweep, 1, 0, -0.1f, 50f));

        // わさびは手を1回撃退する
        Start(game, 7, 50f);
        game.DebugItem(false, 0, 0.2f);
        game.Tick(Step, 0, false, false);
        bool had = game.HasWasabi;
        game.DebugHand();
        for (float t = 0f; t < 1.3f; t += Step) { game.DebugClear(); game.Tick(Step, 0, false, false); }
        Debug.Log($"[Check] wasabi: 取った={had} 後={game.HasWasabi} 状態={game.Now}");

        // 醤油を踏んだら、1回の移動で端から端まで滑る
        Start(game, 1, 0f);
        game.Tick(Step, -1, false, false);
        Play(game, 0.3f);
        game.DebugItem(true, -1, 0.3f);
        game.Tick(Step, 0, false, false);
        game.Tick(Step, 1, false, false);
        Debug.Log($"[Check] soy: slip={game.SlipTime:0.0} lane -1 -> {game.Lane} (期待 1)");

        // 故障：残っていると落ちる。逃げれば平気で、故障中は入れない
        foreach (bool escape in new[] { false, true })
        {
            Start(game, 2, 0f);
            game.Tick(Step, -1, false, false);
            Play(game, 0.2f);
            game.DebugBreak(-1);
            if (escape) game.Tick(Step, 1, false, false);
            for (float t = 0f; t < 2.2f && game.Now == SushiGame.State.Playing; t += Step) { game.DebugClear(); game.Tick(Step, 0, false, false); }
            if (escape) game.Tick(Step, -1, false, false);
            Debug.Log($"[Check] break escape={escape}: 状態={game.Now} lane={game.Lane}");
        }

        // 急行は速くなる
        Start(game, 2, 50f);
        float normal = game.Speed;
        game.DebugExpress();
        for (float t = 0f; t < 1.5f; t += Step) { game.DebugClear(); game.Tick(Step, 0, false, false); }
        Debug.Log($"[Check] express: {normal:0.0} -> {game.Speed:0.0}");

        // 避けられない組み合わせは出さない：3レーンとも重ね皿が目の前に来ていたら、攻撃を出さない
        Start(game, 2, 65f);
        game.DebugRow(0, game.Speed * 0.9f, true);
        game.DebugRow(-1, game.Speed * 0.9f, true);
        game.DebugRow(1, game.Speed * 0.9f, true);
        game.DebugAttack(SushiGame.Attack.Chop);
        game.Tick(Step, 0, false, false);
        Debug.Log($"[Check] gate: 重ね皿3つのときの状態={game.Hand} (期待 Wait)");
    }

    static void Start(SushiGame game, int seed, float at)
    {
        game.Seed(seed);
        game.ResetRound(SushiGame.State.Playing);
        game.DebugSkip(at);
        game.Tick(Step, 0, false, false);
        game.DebugClear();
    }

    // 指定の攻撃を出して、lane にいて、move 動き、つかむ瞬間から offset 秒ずれてジャンプする
    static string Attack(SushiGame game, SushiGame.Attack kind, int lane, int move, float offset, float at)
    {
        Start(game, 7, at);
        if (lane != 0)
        {
            game.Tick(Step, lane, false, false);
            for (int i = 0; i < 20; i++) { game.DebugClear(); game.Tick(Step, 0, false, false); }
        }
        game.DebugClear();
        game.DebugAttack(kind);
        game.Tick(Step, 0, false, false);
        if (game.Hand == SushiGame.HandState.Wait) return "攻撃が出なかった";
        float grab = game.GrabIn, t = 0f;
        bool jumped = false, moved = false;
        while (game.Now == SushiGame.State.Playing && t < grab + 0.4f)
        {
            bool jump = !jumped && t >= grab + offset;
            if (jump) jumped = true;
            int m = !moved && t >= 0.2f ? move : 0;
            if (m != 0) moved = true;
            game.DebugClear();
            game.Tick(Step, m, jump, false);
            t += Step;
        }
        return game.Now == SushiGame.State.Playing ? "避けた" : "つかまれた";
    }

    // ---- 見た目の確認 ----
    static void Pictures(SushiGame game)
    {
        game.ResetRound(SushiGame.State.Title);
        Play(game, 0.5f);
        Shot(game, "1_title");
        game.DebugGold();
        Play(game, 0.3f);
        Shot(game, "2_gold");
        game.ResetRound(SushiGame.State.Title);

        // 難しさごとの見た目（皿が流れる場面と、海の生き物）
        for (int mode = 0; mode < 3; mode++)
        {
            game.SetMode(mode);
            game.ResetRound(SushiGame.State.Playing);
            game.DebugCalm();
            game.DebugClear();
            game.DebugRow(-1, 3.5f, false);
            game.DebugRow(1, 6f, true);
            game.DebugRow(0, 9f, false);
            Shot(game, "k" + mode + "_play");
            game.PreviewClear();
            for (float s = 0f; s < 7.7f; s += Step) game.Tick(Step, 0, false, false);
            Shot(game, "k" + mode + "_sea");
        }
        game.SetMode(2);
        game.ResetRound(SushiGame.State.Title);

        // レーンから落ちる場面
        for (int seed = 0; seed < 40; seed++)
        {
            game.Seed(seed);
            game.ResetRound(SushiGame.State.Playing);
            while (game.Now == SushiGame.State.Playing) game.Tick(Step, 0, false, false);
            if (game.Now != SushiGame.State.Knocked) continue;
            while (game.Now != SushiGame.State.Trashed) game.Tick(Step, 0, false, false);
            Play(game, 0.45f); Shot(game, "3_drop");
            Play(game, 1.2f); Shot(game, "4_trash");
            break;
        }

        Start(game, 1, 0f);
        game.DebugItem(false, -1, 2.6f);
        game.DebugItem(true, 1, 3.2f);
        Shot(game, "5_items");

        foreach (var kind in new[] { SushiGame.Attack.Sweep, SushiGame.Attack.Chop, SushiGame.Attack.Pincer })
        {
            Start(game, 7, 65f);
            game.DebugAttack(kind);
            for (int i = 0; i < 20; i++) { game.DebugClear(); game.Tick(Step, 0, false, false); }
            Shot(game, "7_" + kind);
        }

        Start(game, 2, 65f);
        game.DebugBreak(-1);
        for (float t = 0f; t < 2f; t += Step) { game.DebugClear(); game.Tick(Step, 0, false, false); }
        Shot(game, "8_break");

        // クリアの演出
        game.PreviewClear();
        float at = 0f;
        foreach (float time in new[] { 1.3f, 2.8f, 3.9f, 5.3f, 7.7f, 8.4f, 10.2f })
        {
            for (; at < time; at += Step) game.Tick(Step, 0, false, false);
            Shot(game, "c_" + time.ToString("00.0"));
        }
        game.ResetRound(SushiGame.State.Title);
    }

    // ---- 避けられない組み合わせがないかの証明 ----
    // 証明役：全部を知っていて、すぐ反応する。first 番目から games 回遊ぶ
    static void Proof(SushiGame game, int games, int first = 0)
    {
        var times = new List<float>();
        int clear = 0, darks = 0, crowded = 0;
        for (int n = first; n < first + games; n++)
        {
            game.Seed(1000 + n);
            game.ResetRound(SushiGame.State.Playing);
            int frame = 0;
            string stuck = null, last = "";
            while (game.Now == SushiGame.State.Playing)
            {
                int move = 0;
                bool jump = false;
                if (frame++ % 2 == 0)
                {
                    var w = game.DebugWorld();
                    // 余裕のある道を先に探し、無ければぎりぎりの道を探す
                    var answer = Solver.Search(w, game.DebugBody, 0f, 1, true);
                    if (!answer.safe) answer = Solver.Search(w, game.DebugBody, 0f, 1, false);
                    move = answer.move;
                    jump = answer.jump;
                    last = $"時刻{game.Elapsed:0.000} 手={game.Hand}/{game.Kind} あと{game.GrabIn:0.00} 急行={w.expressFrom:0.00}-{w.expressTo:0.00} 故障={w.closed}@{w.closeFrom:0.000} x={game.HeroX:0.00} y={game.HeroY:0.00} lane={game.Lane} slip={game.SlipTime:0.00} 次の手={move}/{jump} 安全={answer.safe} ネタ="
                        + string.Join(" ", w.obstacles.FindAll(o => o.z < 14f).ConvertAll(o => $"({Mathf.RoundToInt(o.x / Stage.LaneGap)},{o.z:0.0}{(o.tall ? "T" : "")})"))
                        + " 醤油=" + string.Join(" ", w.soys.FindAll(o => o.z < 14f).ConvertAll(o => $"({Mathf.RoundToInt(o.x / Stage.LaneGap)},{o.z:0.0})"));
                    if (answer.safe) stuck = null;
                    else if (stuck == null) stuck = last;
                }
                bool wasDark = game.Darkness > 0f;
                game.Tick(Step, move, jump, false);
                if (!wasDark && game.Darkness > 0f) darks++;
                if (game.DarkCrowded) crowded++;
            }
            times.Add(game.Score);
            if (game.Now == SushiGame.State.Clear) clear++;
            else Debug.Log($"[Check] proof failed: game={n} time={game.Score:0.000} {game.LossReason} / 行き詰まり[{stuck}] 最後[{last}]");
        }
        times.Sort();
        Debug.Log($"[Check] proof: clear={clear}/{games} min={times[0]:0.0}s");
        if (darks > 0) Debug.Log($"[Check] 停電 {darks} 回、ほかの仕掛けと重なったこま {crowded} (期待 0)");
        Debug.Log($"[Check] ゲーム内の確認 {game.GateCount} 回、平均 {game.GateTotalMs / Mathf.Max(1, game.GateCount):0.00} ミリ秒、最大 {game.GateWorstMs:0.0} ミリ秒");
    }

    // ---- 難易度の測定 ----
    // 上手な人役：見えてから reaction 秒後に反応し、ジャンプのタイミングは jitter 秒ほどずれる。
    // 画面を見て、早めに安全なレーンへ移る
    static void Human(SushiGame game, float reaction, float jitter, int games)
    {
        var times = new List<float>();
        var ages = new int[RankTable.All.Length];
        int caught = 0, knocked = 0, clear = 0;
        for (int n = 0; n < games; n++)
        {
            game.Seed(1000 + n);
            var rnd = new System.Random(n);
            float Noise() => jitter * ((float)rnd.NextDouble() * 2f - 1f);
            game.ResetRound(SushiGame.State.Playing);
            float clock = 0f, attackSeen = 0f, rowSeen = 0f, jumpAt = 0.28f, handJumpAt = 0.07f, lastRow = 999f;
            int changes = 0, target = 0;
            var trail = new Queue<string>();
            while (game.Now == SushiGame.State.Playing)
            {
                clock += Step;
                float speed = game.Speed;
                float see = game.Darkness > 0.5f ? 12f : 30f;   // 停電中は奥が見えない

                float near = 999f;
                foreach (var o in game.Obstacles)
                {
                    float z = o.t.position.z;
                    if (z > -0.8f && z < see) near = Mathf.Min(near, z);
                }
                if (near > lastRow + 0.5f) { rowSeen = clock; jumpAt = 0.28f + Noise(); }
                lastRow = near;

                var kind = new int[3];   // 0:あいている 1:跳べる 2:跳べない
                var after = new int[3];  // その次の列
                float second = 999f;
                foreach (var o in game.Obstacles)
                {
                    float z = o.t.position.z;
                    if (z > near + 0.5f && z < see) second = Mathf.Min(second, z);
                }
                foreach (var o in game.Obstacles)
                {
                    if (Mathf.Abs(o.t.position.z - near) < 0.5f) kind[o.lane + 1] = o.tall ? 2 : 1;
                    if (Mathf.Abs(o.t.position.z - second) < 0.5f) after[o.lane + 1] = o.tall ? 2 : 1;
                }

                if (game.HandChanges != changes) { changes = game.HandChanges; attackSeen = clock; handJumpAt = 0.07f + Noise() * 2f; }
                bool attack = (game.Hand == SushiGame.HandState.Warn || game.Hand == SushiGame.HandState.Strike || game.Hand == SushiGame.HandState.Hold)
                    && clock - attackSeen >= reaction;
                bool chop = game.Kind == SushiGame.Attack.Chop;

                if (clock - rowSeen >= reaction * 0.8f || (attack && clock - attackSeen < reaction + Step * 1.5f))
                {
                    float best = 999f;
                    for (int lane = -1; lane <= 1; lane++)
                    {
                        float cost = kind[lane + 1] * 10f + after[lane + 1] * 2f + Mathf.Abs(lane - game.Lane);
                        if (kind[lane + 1] == 2) cost += 100f;
                        if (attack && game.Covered(lane * Stage.LaneGap)) cost += chop ? 60f : 5f;
                        // すぐ横にお皿がある車線へは移らない
                        if (lane != game.Lane && kind[lane + 1] > 0 && near < speed * 0.15f + 0.85f) cost += 100f;
                        if (lane == game.BrokenLane && lane != 0) cost += 1000f;
                        // 端から端へは、真ん中にお皿があるうちは通れない
                        if (Mathf.Abs(lane - game.Lane) == 2 && kind[1] > 0 && near < speed * 0.2f + 0.85f) cost += 100f;
                        // 滑っている間は、端から真ん中へは止まれない
                        if (game.SlipTime > 0f && lane == 0 && game.Lane != 0) cost += 1000f;
                        if (cost < best) { best = cost; target = lane; }
                    }
                }
                int move = System.Math.Sign(target - game.Lane);

                bool jump = false;
                float eta = near / speed;
                if (near < 900f && kind[game.Lane + 1] == 1 && eta <= jumpAt && eta > 0f) jump = true;
                if (attack && !chop && game.Covered(game.HeroX) && game.GrabIn <= handJumpAt) jump = true;
                if (jump && game.HeroY > 0f) jump = false;
                if (n < 0)
                {
                    trail.Enqueue($"{clock:0.00} lane={game.Lane} target={target} x={game.HeroX:0.0} y={game.HeroY:0.0} near={near:0.0} kind={kind[0]}{kind[1]}{kind[2]} move={move} jump={jump} hand={game.Hand}");
                    if (trail.Count > 60) trail.Dequeue();
                }
                game.Tick(Step, move, jump, false);
            }
            if (n < 0)
            {
                var lines = trail.ToArray();
                for (int i = 0; i < lines.Length; i += 5) Debug.Log($"[Check] trail{n}: {lines[i]}");
                Debug.Log($"[Check] trail{n} end: {game.Score:0.00} {game.LossReason} rows=" + string.Join(" ", game.Obstacles.ConvertAll(o => $"({o.lane},{o.t.position.z:0.0})")));
            }
            times.Add(game.Score);
            ages[RankTable.IndexOf(game.Score)]++;
            if (game.Now == SushiGame.State.Clear) clear++;
            else if (game.Now == SushiGame.State.Caught) caught++;
            else knocked++;
        }
        times.Sort();
        Debug.Log($"[Check] human({reaction:0.00}s): clear={clear}/{games} caught={caught} knocked={knocked} median={times[games / 2]:0.0}s max={times[games - 1]:0.0}s 段階ごと={string.Join(",", ages)}");
    }

    static void Play(SushiGame game, float seconds)
    {
        for (float t = 0f; t < seconds; t += Step) game.Tick(Step, 0, false, false);
    }

    static void Shot(SushiGame game, string name)
    {
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var request = new RenderPipeline.StandardRequest { destination = rt };
        RenderPipeline.SubmitRenderRequest(game.Cam, request);
        RenderPipeline.SubmitRenderRequest(game.Cam, request);
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes("Shots/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
    }
}
