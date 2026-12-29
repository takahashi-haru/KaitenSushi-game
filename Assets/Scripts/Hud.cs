using UnityEngine;

// 画面の文字（実況テロップ・時間・段階の演出・結果）。
public class Hud
{
    readonly SushiGame game;
    GUIStyle style;
    Texture2D shade;
    readonly System.Collections.Generic.List<(string id, Rect area)> buttons = new System.Collections.Generic.List<(string, Rect)>();

    static readonly Color Ink = new Color(0.08f, 0.05f, 0.04f);
    static readonly Color Red = new Color(0.72f, 0.06f, 0.05f);
    static readonly Color Paper = new Color(1f, 1f, 1f, 0.96f);

    public Hud(SushiGame game) { this.game = game; }

    public void Draw()
    {
        // ゲームに入れた日本語の文字を使う（ブラウザ版はパソコンの日本語の文字を使えないため）
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow,
                font = Resources.Load<Font>("Font/SushiFont") };
        if (Event.current.type == EventType.Repaint) buttons.Clear();

        // 画面の高さ 720 を基準に大きさをそろえる
        float s = Screen.height / 720f;
        float w = Screen.width / s;
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

        var now = game.Now;
        bool playing = now == SushiGame.State.Playing;
        if (playing) Blackout(w);
        if (playing || now == SushiGame.State.Knocked || now == SushiGame.State.Caught) Timer(w);

        if (now == SushiGame.State.Title) Title(w);
        if (playing && game.Ranked && !game.Practice) RankLine(w);

        if (playing) Status(w);
        if (playing) Banner(w);

        if (game.Caption.Length > 0 && now != SushiGame.State.Title && !ResultShown())
        {
            float pop = 1f + Mathf.Max(0f, 0.16f - game.CaptionAge) * 1.6f;
            // 段階の帯が出ている間は、帯の下にずらして重ならないようにする
            Caption(w, playing && game.BannerAge < 2f ? 272 : 90, game.Caption, Mathf.RoundToInt(34 * pop));
        }

        if (playing && game.Elapsed < (SushiGame.Tune.gentle > 0f ? 7f : 3.5f))
        {
            float y = 658;
            if (game.TouchUsed || SushiGame.Tune.gentle > 0f)
            {
                Card(new Rect(w / 2 - 290, 606, 580, 42), new Color(0f, 0f, 0f, 0.55f), 12);
                Text(new Rect(0, 606, w, 42), game.TouchUsed ? "タップ：ジャンプ　　横にすべらせる：レーン移動" : "← →：レーン移動　　スペース：ジャンプ", 22, new Color(1f, 0.9f, 0.45f));
            }
            Card(new Rect(w / 2 - 350, y, 700, 42), new Color(0f, 0f, 0f, 0.55f), 12);
            Text(new Rect(0, y, w, 42), "赤い帯は手（ドンピシャのジャンプで回避）　緑のわさびは取ろう", 20, Color.white);
        }

        if (playing) Events(w, s);
        if (playing && (game.Hand == SushiGame.HandState.Warn || game.Hand == SushiGame.HandState.Strike)) Warnings(w, s);

        if (now == SushiGame.State.Eaten && game.StateTime > 1.5f)
        {
            // 暗くなって「さよなら」
            Fill(new Rect(0, 0, w, 720), new Color(0f, 0f, 0f, Mathf.Clamp01((game.StateTime - 1.5f) * 3f) * 0.88f));
            Result(w, "さよならーー！", game.LossReason, game.StateTime - 1.5f);
        }

        if (now == SushiGame.State.Trashed) TrashScene(w, s);

        if (now == SushiGame.State.Clear) Ending(w);

        SoundButton(w);
        if (game.NamingNow || game.BoardOpen) Board(w);
        if (game.VolumeOpen) Volume(w);
        GUI.matrix = old;
    }

    bool ResultShown() => (game.Now == SushiGame.State.Clear && game.StateTime >= (game.PracticeEnd ? game.ResultAt : SushiGame.WordsAt)) || (game.Now == SushiGame.State.Eaten && game.StateTime > 1.5f) || (game.Now == SushiGame.State.Trashed && game.StateTime > 1.0f);

    // 残り時間と、次の称号まで
    void Timer(float w)
    {
        float left = Mathf.Max(0f, SushiGame.RoundTime - game.Elapsed);
        Card(new Rect(20, 18, 190, 70), new Color(0f, 0f, 0f, 0.55f), 14);
        Text(new Rect(20, 20, 190, 24), "閉店まで（" + SushiGame.Tune.name + (game.Practice ? "・練習" : "") + "）", 17, Color.white);
        Text(new Rect(20, 44, 190, 40), Mathf.CeilToInt(left) + " 秒", 34, left < 30f ? new Color(1f, 0.45f, 0.35f) : Color.white);

        // 上の横棒。区切りが段階
        float bar = 440f, x = w / 2 - bar / 2;
        Card(new Rect(x - 4, 22, bar + 8, 18), new Color(0f, 0f, 0f, 0.55f), 9);
        float fill = bar * game.Score / SushiGame.RoundTime;
        if (fill > 8f) Card(new Rect(x, 26, fill, 10), RankTable.All[Mathf.Min(game.Level + 1, RankTable.All.Length - 1)].color, 5);
        for (int i = 1; i < RankTable.All.Length - 1 && RankTable.All[i].time < SushiGame.RoundTime; i++)
            Fill(new Rect(x + bar * RankTable.All[i].time / SushiGame.RoundTime - 1, 22, 2, 18), new Color(1f, 1f, 1f, 0.7f));
        int next = game.Level + 1;
        if (next < RankTable.All.Length)
        {
            // 次の段階が閉店より後なら、クリアまでの秒数を出す
            bool last = RankTable.All[next].time >= SushiGame.RoundTime;
            string goal = last ? "クリア！" : "「" + RankTable.All[next].name + "」";
            float at = last ? SushiGame.RoundTime : RankTable.All[next].time;
            Outline(new Rect(x, 44, bar, 24), "あと " + Mathf.CeilToInt(Mathf.Max(0f, at - game.Elapsed)) + " 秒で" + goal, 17, Color.white, Ink, 1.5f);
        }
    }

    // わさび・醤油の状態と、わさびが効いた瞬間の大きな文字
    void Status(float w)
    {
        if (game.HasWasabi)
        {
            Card(new Rect(20, 96, 190, 40), new Color(0.16f, 0.55f, 0.14f, 0.92f), 12);
            Text(new Rect(20, 96, 190, 40), "わさび 持ってる", 20, Color.white);
        }
        if (game.SlipTime > 0f)
        {
            Card(new Rect(w - 210, 18, 190, 40), new Color(0.30f, 0.12f, 0.03f, 0.92f), 12);
            Text(new Rect(w - 210, 18, 190, 40), "ツルツル！ " + Mathf.CeilToInt(game.SlipTime) + " 秒", 20, Color.white);
        }
        if (game.Hand != SushiGame.HandState.Spicy) return;
        float x = game.Kind == SushiGame.Attack.Pincer ? w * 0.5f : game.HandSide < 0 ? w * 0.24f : w * 0.76f;
        float jx = Mathf.Sin(Time.unscaledTime * 60f) * 7f, jy = Mathf.Cos(Time.unscaledTime * 47f) * 5f;
        Outline(new Rect(x - 200 + jx, 260 + jy, 400, 130), "辛っ！！", 96, new Color(0.45f, 1f, 0.3f), Ink, 6f);
    }

    // 3Dの場所が、画面（高さ720）のどこにあたるか
    Vector2 OnScreen(Vector3 at, float s)
    {
        var p = game.Cam.WorldToScreenPoint(at);
        return new Vector2(p.x / s, (Screen.height - p.y) / s);
    }

    // 停電：奥のほうを暗くして、近くしか見えなくする
    void Blackout(float w)
    {
        float k = game.Darkness;
        if (k <= 0f) return;
        if (shade == null)
        {
            shade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            // 下の行が 0。下ほど透明、上ほど黒
            for (int i = 0; i < 64; i++) shade.SetPixel(0, i, new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, i / 63f)));
            shade.Apply();
        }
        // 奥は見えないが、手前は1秒くらい先の皿まで見える
        Fill(new Rect(0, 0, w, 200), new Color(0f, 0f, 0f, k));
        GUI.DrawTexture(new Rect(0, 200, w, 68), shade, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, k), 0f, 0f);
        Fill(new Rect(0, 268, w, 452), new Color(0f, 0f, 0.03f, 0.3f * k));
    }

    // 急行レーン・停電・レーン故障の表示
    void Events(float w, float s)
    {
        float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f);
        if (game.ExpressComing || game.ExpressNow)
        {
            var c = new Color(1f, 0.75f + blink * 0.2f, 0.1f);
            Card(new Rect(20, 144, 190, 40), new Color(0.75f, 0.35f, 0f, 0.95f), 12);
            Text(new Rect(20, 144, 190, 40), game.ExpressNow ? "急行レーン！！" : "まもなく急行", 20, c);
        }
        if (game.ExpressNow)
        {
            // 横に流れる速さの線
            for (int i = 0; i < 26; i++)
            {
                float y = 120f + Hash(i, 11) * 560f;
                float run = Mathf.Repeat(Time.unscaledTime * (2.2f + Hash(i, 12)) + Hash(i, 13), 1f);
                float len = 60f + run * 220f;
                float x = i % 2 == 0 ? w * 0.28f * (1f - run) - len * 0.5f : w - w * 0.28f * (1f - run) - len * 0.5f;
                Fill(new Rect(x, y, len, 3f), new Color(1f, 1f, 1f, 0.45f * run));
            }
        }
        if (game.DarkComing)
        {
            // 予告：はじめに3回だけ、明かりがちらつく（ずっとちらつくと、画面が見えない）
            float t = game.DarkWarnAge;
            if (t < 0.75f && Mathf.Repeat(t, 0.25f) < 0.09f) Fill(new Rect(0, 0, w, 720), new Color(0f, 0f, 0f, 0.4f));
            Card(new Rect(20, 144, 190, 40), new Color(0.08f, 0.08f, 0.2f, 0.95f), 12);
            Text(new Rect(20, 144, 190, 40), "まもなく停電", 20, new Color(0.75f, 0.85f, 1f));
        }
        if (game.BrokenLane != 0)
        {
            var at = OnScreen(new Vector3(game.BrokenLane * Stage.LaneGap, 0.3f, 2.2f), s);
            string text = game.BreakComing ? "故障！" : "× 故障中";
            if (!game.BreakComing || blink > 0.35f) Outline(new Rect(at.x - 120, at.y - 25, 240, 50), text, 30, Color.white, Red, 3f);
        }
    }

    // 手や箸が来るときの目じるし
    void Warnings(float w, float s)
    {
        float blink = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 26f);
        var big = new Color(1f, 0.85f, 0.1f);
        int size = 68 + Mathf.RoundToInt(blink * 10f);
        float y = game.BannerAge < 2f ? 336f : 160f;
        if (game.Kind == SushiGame.Attack.Chop)
        {
            var at = OnScreen(new Vector3(game.ChopLane * Stage.LaneGap, 1.15f, 0f), s);
            Card(new Rect(at.x - 50, at.y - 50, 100, 100), new Color(0.35f, 0.02f, 0.3f, blink), 50);
            Text(new Rect(at.x - 50, at.y - 50, 100, 100), "箸！", 32, Color.white);
            Outline(new Rect(0, y, w, 90), "跳ぶな！ よけろ！", size - 18, new Color(1f, 0.6f, 1f), Ink, 5f);
            return;
        }
        bool both = game.Kind == SushiGame.Attack.Pincer;
        for (int side = -1; side <= 1; side += 2)
        {
            if (!both && side != game.HandSide) continue;
            float x = side < 0 ? 26 : w - 126;
            Card(new Rect(x, 320, 100, 100), new Color(0.85f, 0.08f, 0.05f, blink), 50);
            Text(new Rect(x, 320, 100, 100), "手！", 34, Color.white);
        }
        if (game.Kind == SushiGame.Attack.Sweep) Outline(new Rect(0, y, w, 100), "跳べ！！", size + 8, big, Red, 6f);
        if (both) Outline(new Rect(0, y, w, 90), "真ん中へ！", size - 8, big, Red, 6f);
    }

    // 押せる場所を覚える（クリック・タップの判定に使う）
    void Register(string id, Rect area)
    {
        if (Event.current.type == EventType.Repaint) buttons.Add((id, area));
    }

    public string ButtonAt(Vector2 at)
    {
        for (int i = buttons.Count - 1; i >= 0; i--)
            if (buttons[i].area.Contains(at)) return buttons[i].id;
        return null;
    }

    void Button(string id, Rect r, string label, Color color)
    {
        Card(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Color.white, 16);
        Card(r, color, 13);
        Text(r, label, 21, Color.white);
        Register(id, r);
    }

    // 音のボタン（指でうっかり押さないように、右上に置く）。
    // タイトルと結果では音量の窓を開く。遊んでいる間は、音のオン・オフだけ
    void SoundButton(float w)
    {
        bool open = game.VolumeReady;
        var r = new Rect(w - 116, 110, 96, 36);
        Card(r, new Color(0f, 0f, 0f, 0.55f), 12);
        Text(r, !game.SoundOn ? "音：なし" : open ? "音量" : "音：あり", 18, game.SoundOn ? Color.white : new Color(1f, 1f, 1f, 0.55f));
        // 遊んでいないときは、指で押しやすいように、見た目より広く受けつける
        if (open) Register("volume", new Rect(r.x - 14, r.y - 14, r.width + 34, r.height + 28));
        else Register("sound", r);
    }

    // 音量の棒の場所（row は 0 が曲、1 が効果音）
    public static Rect VolumeBar(float w, int row) => new Rect(w / 2 - 110, 236 + row * 104, 320, 76);

    // 音量の窓。曲と効果音を別々に決める
    void Volume(float w)
    {
        var gold = new Color(1f, 0.84f, 0.25f);
        var brown = new Color(0.30f, 0.20f, 0.18f);
        if (Event.current.type == EventType.Repaint) buttons.Clear();   // 後ろのボタンは押せないようにする
        Fill(new Rect(0, 0, w, 720), new Color(0f, 0f, 0f, 0.6f));
        var panel = new Rect(w / 2 - 390, 140, 780, game.TouchUsed ? 420 : 450);
        Card(panel, new Color(0.10f, 0.04f, 0.06f, 0.98f), 22);
        Register("panel", panel);
        Outline(new Rect(0, 156, w, 56), "音量", 38, gold, Ink, 3f);

        for (int row = 0; row < 2; row++)
        {
            var bar = VolumeBar(w, row);
            int level = game.VolumeOf(row);
            // キーで選んでいるほうを明るくする
            if (!game.TouchUsed && row == game.VolumeRow) Card(new Rect(panel.x + 14, bar.y - 10, panel.width - 28, bar.height + 20), new Color(1f, 1f, 1f, 0.10f), 14);
            Text(new Rect(panel.x + 20, bar.y, 140, bar.height), row == 0 ? "曲" : "効果音", 28, Color.white);
            Button("less" + row, new Rect(bar.x - 96, bar.y, 76, bar.height), "－", brown);
            Button("more" + row, new Rect(bar.xMax + 20, bar.y, 76, bar.height), "＋", brown);
            float step = bar.width / SushiGame.VolumeMax;
            for (int i = 0; i < SushiGame.VolumeMax; i++)
            {
                // 右の目盛りほど背を高くする
                float tall = 24f + i * 4.4f;
                var c = i >= level ? new Color(1f, 1f, 1f, 0.16f) : game.SoundOn ? gold : new Color(1f, 1f, 1f, 0.4f);
                Card(new Rect(bar.x + i * step + 3, bar.yMax - 6 - tall, step - 6, tall), c, 4);
            }
            Register("bar" + row, bar);
            Text(new Rect(bar.xMax + 100, bar.y, 72, bar.height), level.ToString(), 30, game.SoundOn ? Color.white : new Color(1f, 1f, 1f, 0.45f));
        }

        Button("sound", new Rect(w / 2 - 250, 456, 235, 76), (game.SoundOn ? "音：あり" : "音：なし") + (game.TouchUsed ? "" : "　M"), game.SoundOn ? new Color(0.16f, 0.45f, 0.18f) : brown);
        Button("close", new Rect(w / 2 + 15, 456, 235, 76), "閉じる" + (game.TouchUsed ? "" : "　V"), Red);
        if (!game.TouchUsed) Text(new Rect(0, 548, w, 28), "↑ ↓ ：えらぶ　　← → ：音量を変える", 18, Color.white);
    }

    // 高級で遊んでいる間の、ランキング入りまでの表示
    void RankLine(float w)
    {
        float left = SushiGame.Tune.rankLine - game.Elapsed;
        var r = new Rect(w - 250, 66, 230, 36);
        Card(r, left > 0f ? new Color(0f, 0f, 0f, 0.55f) : new Color(0.85f, 0.60f, 0.05f, 0.95f), 12);
        Text(r, left > 0f ? "ランクインまで " + Mathf.CeilToInt(left) + " 秒" : "ランクイン圏内！", 19, Color.white);
    }

    // ランキング表（20人ずつ）。ランクインしたときは、ここで名前を入れる
    void Board(float w)
    {
        var gold = new Color(1f, 0.84f, 0.25f);
        bool naming = game.NamingNow;
        Fill(new Rect(0, 0, w, 720), new Color(0f, 0f, 0f, 0.72f));
        float x = w / 2 - 440;
        Card(new Rect(x, 50, 880, 620), new Color(0.10f, 0.04f, 0.06f, 0.98f), 22);
        Outline(new Rect(0, 62, w, 56), naming ? "ランクイン！ 第 " + (game.NewRank + 1) + " 位" : SushiGame.Tune.name + " ランキング", 40, gold, Ink, 3f);
        Text(new Rect(0, 118, w, 30), naming ? "名前を入れてください（" + game.Score.ToString("0.0") + " 秒）"
            : Mathf.RoundToInt(SushiGame.Tune.rankLine) + "秒で常連　" + Mathf.RoundToInt(SushiGame.Tune.greatLine) + "秒で達人　" + Mathf.RoundToInt(SushiGame.Tune.legendLine) + "秒で伝説", 20, Color.white);

        var all = Ranking.All;
        int page = naming ? game.NewRank / SushiGame.PageSize : game.BoardPage;
        for (int i = 0; i < SushiGame.PageSize; i++)
        {
            int n = page * SushiGame.PageSize + i;
            float cx = x + 24 + (i / 10) * 424, cy = 162 + (i % 10) * 44;
            bool mine = n == game.NewRank;
            Card(new Rect(cx, cy, 408, 40), mine ? new Color(0.85f, 0.60f, 0.05f, 0.95f) : new Color(1f, 1f, 1f, i % 2 == 0 ? 0.10f : 0.06f), 8);
            Text(new Rect(cx, cy, 62, 40), (n + 1) + "位", 19, n < 3 ? gold : Color.white);
            if (n >= all.Count) { Text(new Rect(cx + 64, cy, 180, 40), "---", 19, new Color(1f, 1f, 1f, 0.35f)); continue; }
            var e = all[n];
            string name = e.name;
            var color = Color.white;
            if (mine && naming)
            {
                bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
                name = game.NameDraft + (blink && game.NameDraft.Length < SushiGame.NameLength ? "_" : "");
                color = Ink;
            }
            Text(new Rect(cx + 64, cy, 180, 40), name, 21, color);
            Text(new Rect(cx + 244, cy, 82, 40), e.time.ToString("0.0") + "秒", 19, Color.white);
            Text(new Rect(cx + 326, cy, 80, 40), SushiGame.Tune.GradeOf(e.time), 16, e.time >= SushiGame.Tune.greatLine ? gold : Color.white);
        }

        if (naming && game.NameMissing) Outline(new Rect(0, 618, w, 36), "名前を入力してください！", 26, new Color(1f, 0.45f, 0.35f), Ink, 2f);
        else Text(new Rect(0, 620, w, 32), naming ? "キーボードで名前を打つ（英字と数字で8文字まで）　Backspace：消す　Enter：決定"
            : "← → ：ページ（" + (page + 1) + " / " + Ranking.Size / SushiGame.PageSize + "）　　↓ かスペース：閉じる", 20, Color.white);
    }

    // タイトルと、難しさの選択
    void Title(float w)
    {
        Outline(new Rect(0, 80, w, 96), "食べられてたまるか！", 74, Color.white, Red, 6f);
        if (game.GoldUnlocked) Outline(new Rect(0, 190, w, 34), "★ 金の皿 獲得！ ★", 26, new Color(1f, 0.85f, 0.2f), Ink, 2.5f);

        for (int i = 0; i < Difficulty.All.Length; i++)
        {
            var d = Difficulty.All[i];
            bool on = i == game.Mode;
            var r = new Rect(w / 2 - 325 + i * 225, on ? 270 : 278, 200, on ? 124 : 108);
            if (on) Card(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), Color.white, 18);
            var c = d.color;
            c.a = on ? 1f : 0.72f;
            Card(r, c, 14);
            Text(new Rect(r.x, r.y + 4, r.width, 40), d.name + "　" + d.time.ToString("0") + "秒", on ? 28 : 23, Color.white);
            Text(new Rect(r.x, r.y + r.height - 68, r.width, 22), "主役：" + d.heroName, on ? 19 : 17, Color.white);
            Text(new Rect(r.x, r.y + r.height - 46, r.width, 22), d.note, 14, Color.white);
            float best = game.BestOf(i);
            Text(new Rect(r.x, r.y + r.height - 25, r.width, 22), best > 0f ? "ベスト " + best.ToString("0.0") + " 秒" : "まだ記録なし", 16, Color.white);
            Register("card" + i, r);
        }
        // 高級の宣伝の札（高級のカードの上）
        var brag = new Rect(w / 2 + 110, 230, 230, 30);
        Card(new Rect(brag.x - 2, brag.y - 2, brag.width + 4, brag.height + 4), Color.white, 12);
        Card(brag, new Color(0.86f, 0.62f, 0.06f), 10);
        Outline(brag, "クリアできたら すごい！", 18, Color.white, Ink, 1.5f);
        string start = game.TouchUsed ? "カードをもう一度タップで開店"
            : "← → で難しさを選ぶ　　スペースで開店" + (game.Ranked ? "　　↓ でランキング" : "");
        Caption(w, 406, start, 24);
        Register("start", new Rect(w / 2 - 260, 404, 520, 42));
        Card(new Rect(w / 2 - 320, 456, 640, 34), new Color(0f, 0f, 0f, 0.55f), 12);
        Text(new Rect(0, 456, w, 34), game.TouchUsed ? "遊び方　タップ：ジャンプ　　指を横にすべらせる：レーンを移る"
            : "遊び方　← → ：レーンを移る　　スペース / ↑ ：ジャンプ　　V：音量", 18, Color.white);
        // 練習：後半の速いところから始める
        var drill = new Rect(w / 2 - 190, 502, 380, 48);
        string from = game.Practice ? "練習：" + game.PracticeFrom.ToString("0") + "秒から始める" : "練習：なし（最初から）";
        Button("practice", drill, from + (game.TouchUsed ? "" : "　　P"), game.Practice ? new Color(0.86f, 0.45f, 0.05f) : new Color(0.30f, 0.20f, 0.18f));
        if (SushiGame.Web) Button("ranking", new Rect(w / 2 - 190, 566, 380, 48), "みんなのランキング（高級）" + (game.TouchUsed ? "" : "　　↓"), new Color(0.72f, 0.48f, 0.05f));
        SteamPlan(w);
    }

    // Steam版でこれから足すものの予告（タイトルの下）
    void SteamPlan(float w)
    {
        var r = new Rect(w / 2 - 320, 640, 640, 66);
        Card(r, new Color(0.10f, 0.25f, 0.45f, 0.92f), 12);
        Text(new Rect(r.x, r.y + 6, r.width, 26), "Steam版で追加予定", 18, new Color(1f, 0.85f, 0.3f));
        Text(new Rect(r.x, r.y + 33, r.width, 26), "新しいステージ ／ 対人バトル（相手より長く生き残ったら勝ち）など", 18, Color.white);
    }

    // クリアの演出の文字
    void Ending(float w)
    {
        float t = game.StateTime;
        // 練習は演出なしで、結果だけ
        if (game.PracticeEnd)
        {
            if (t < game.ResultAt) return;
            Fill(new Rect(0, 0, w, 720), new Color(0f, 0f, 0f, Mathf.Clamp01((t - game.ResultAt) * 4f) * 0.6f));
            Result(w, "練習おわり！", "クリアの演出は、0秒から最後まで生き残ると見られる", t - game.ResultAt);
            return;
        }
        // 店から海へ切りかわる瞬間を白く光らせる
        float flash = 1f - Mathf.Abs(t - SushiGame.SeaAt) / 0.3f;
        if (flash > 0f) Fill(new Rect(0, 0, w, 720), new Color(1f, 0.97f, 0.9f, Mathf.Clamp01(flash)));
        if (t > 2f && t < SushiGame.WordsAt) Text(new Rect(w - 250, 686, 230, 26), "スペースで結果へ", 16, new Color(1f, 1f, 1f, 0.75f));

        if (t >= SushiGame.WordsAt && t < SushiGame.CardAt)
        {
            float pop = Mathf.Clamp01((t - SushiGame.WordsAt) / 0.35f);
            var white = new Color(1f, 1f, 1f, pop);
            var edge = new Color(0.45f, 0.08f, 0.10f, pop);
            Outline(new Rect(0, 90, w, 100), game.SeaWords, Mathf.RoundToInt(62 + (1f - pop) * 30f), white, edge, 5f);
            Outline(new Rect(0, 186, w, 50), SushiGame.RoundTime.ToString("0") + "秒 生き残った！", 34, new Color(1f, 0.88f, 0.3f, pop), edge, 3f);
        }
        if (t < SushiGame.CardAt) return;
        Result(w, "完全制覇！", game.SeaWords, t - SushiGame.CardAt);
        if (game.NewGold) Outline(new Rect(0, 84, w, 40), "金の皿を手に入れた！ 次から自分の皿が金になる", 28, new Color(1f, 0.85f, 0.2f), Ink, 3f);
        if (game.Preview) Outline(new Rect(0, 684, w, 30), "（確認用の再生です。記録は残りません）", 18, Color.white, Ink, 1.5f);
    }

    // 段階に到達した瞬間の演出
    void Banner(float w)
    {
        float t = game.BannerAge;
        if (t > 2.0f) return;
        if (t < 0.25f) Fill(new Rect(0, 0, w, 720), new Color(1f, 1f, 1f, (0.25f - t) * 2.4f));
        float slide = t < 0.2f ? (1f - t / 0.2f) * -w : t > 1.7f ? (t - 1.7f) / 0.3f * w : 0f;
        var band = game.BannerColor;
        band.a = 0.88f;
        Fill(new Rect(slide, 150, w, 104), band);
        Fill(new Rect(slide, 144, w, 4), Color.white);
        Fill(new Rect(slide, 256, w, 4), Color.white);
        Outline(new Rect(slide, 152, w, 62), game.BannerTitle, 50, Color.white, Ink, 4f);
        Outline(new Rect(slide, 214, w, 34), game.BannerSub, 24, new Color(1f, 0.95f, 0.6f), Ink, 2f);
        Confetti(w, t, 26 + game.Level * 14);
    }

    // ゴミ箱に入って「廃棄」
    void TrashScene(float w, float s)
    {
        float t = game.StateTime;
        // ゴミ箱の前の札の文字
        var p = game.Cam.WorldToScreenPoint(Stage.TrashSet + new Vector3(0f, 0.85f, -1.18f));
        float lx = p.x / s, ly = (Screen.height - p.y) / s;
        Text(new Rect(lx - 100, ly - 22, 200, 44), "生ごみ", 30, Color.white);

        if (t > 0.9f && t < 1.2f) Caption(w, 190, "バタン！", 52);
        if (t <= 1.0f) return;

        float a = Mathf.Clamp01((t - 1.0f) / 0.15f);
        Fill(new Rect(0, 0, w, 720), new Color(0.02f, 0.02f, 0.06f, 0.45f * a));
        // はんこを押すように「廃棄」
        var keep = GUI.matrix;
        float scale = Mathf.Lerp(3.2f, 1f, a * a);
        var pivot = new Vector2(w / 2f, 190f);
        GUI.matrix = keep * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, -11f), Vector3.one * scale) * Matrix4x4.Translate(-pivot);
        var stamp = new Color(0.86f, 0.07f, 0.04f, a);
        GUI.DrawTexture(new Rect(w / 2 - 170, 110, 340, 160), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, stamp, 12f, 18f);
        Outline(new Rect(w / 2 - 170, 110, 340, 160), "廃棄", 112, stamp, new Color(1f, 1f, 1f, a), 5f);
        GUI.matrix = keep;

        if (t > 1.5f) Result(w, null, game.LossReason, t - 1.5f);
    }

    // 結果と、称号ごとの演出
    void Result(float w, string title, string reason, float age)
    {
        // クリアしたら、短い難しさでも一番上の称号
        int index = game.Now == SushiGame.State.Clear ? RankTable.All.Length - 1 : RankTable.IndexOf(game.Score);
        var rank = RankTable.All[index];
        // 練習は途中から始めているので、称号は付けず、お祝いもしない
        if (game.Practice) rank = new RankTable.Rank { name = "練習", color = new Color(0.86f, 0.45f, 0.05f) };

        // 後光（中とろ級から）
        if (index >= 4 && !game.Practice) Rays(new Vector2(w / 2, 450), age, rank.color);
        for (int i = 0; i < rank.fireworks; i++) Firework(w, age - i * 0.28f, i);

        if (title != null) Outline(new Rect(0, 130, w, 90), title, 58, Color.white, index == 0 ? rank.color : Red, 5f);

        float pop = 1f + Mathf.Max(0f, 0.25f - age) * 1.4f;
        Card(new Rect(w / 2 - 270, 322, 540, 282), Paper, 20);
        Fill(new Rect(w / 2 - 270, 346, 540, 74), rank.color);
        Outline(new Rect(0, 346, w, 74), rank.name, Mathf.RoundToInt(44 * pop), Color.white, Ink, 3f);
        Text(new Rect(0, 426, w, 60), game.Score.ToString("0.0") + " 秒", 50, Ink);
        Text(new Rect(0, 486, w, 28), reason, 20, Red);
        string next = "お店の伝説になった！";
        if (index + 1 < RankTable.All.Length)
        {
            var up = RankTable.All[index + 1];
            bool last = up.time >= SushiGame.RoundTime;
            next = "あと " + ((last ? SushiGame.RoundTime : up.time) - game.Score).ToString("0.0") + " 秒で" + (last ? "クリア！" : "「" + up.name + "」");
        }
        if (game.Practice) next = "練習：" + game.PracticeFrom.ToString("0") + "秒から " + (game.Score - game.PracticeFrom).ToString("0.0") + " 秒 生き残った";
        else if (game.Ranked && !game.Preview)
        {
            next = game.NewRank >= 0 ? "ランキング 第 " + (game.NewRank + 1) + " 位（" + SushiGame.Tune.GradeOf(game.Score) + "）"
                : game.Score < SushiGame.Tune.rankLine ? "ランクインまで あと " + (SushiGame.Tune.rankLine - game.Score).ToString("0.0") + " 秒"
                : "ランキング（100位まで）には届かなかった";
        }
        Text(new Rect(0, 516, w, 28), next, 20, Ink);
        Text(new Rect(0, 546, w, 24), game.Practice ? "練習なので、記録には残りません" : "自己ベスト　" + game.Best.ToString("0.0") + " 秒", 17, Ink);
        if (!game.TouchUsed) Text(new Rect(0, 572, w, 26), "スペース：もう一回　T：難しさ" + (game.Practice ? "と練習を選ぶ" : "　X：投稿") + (game.Ranked ? "　↓：順位" : ""), 17, Ink);
        if (game.CanRestart && !game.NamePending && !game.RankHold)
        {
            float tall = game.TouchUsed ? 62f : 48f;   // 指で遊ぶときは、押しやすいように大きく
            Button("again", new Rect(w / 2 - 270, 612, 170, tall), "もう一回", Red);
            Button("title", new Rect(w / 2 - 85, 612, 170, tall), "難しさを選ぶ", new Color(0.30f, 0.20f, 0.18f));
            if (!game.Practice) Button("share", new Rect(w / 2 + 100, 612, 170, tall), "X で投稿", Ink);
        }
        if (SushiGame.Web)
        {
            var steam = new Rect(w / 2 - 270, game.TouchUsed ? 680 : 668, 540, game.TouchUsed ? 36 : 40);
            // 高級の難しさを宣伝する一言。Steam のページができたら、ボタンにする
            string brag = SushiGame.Tune == Difficulty.All[2] ? "高級はクリアできる人がいたら、すごい！"
                : "高級はクリアできる人がいたら、すごい！　挑戦してみる？";
            if (SushiGame.SteamUrl.Length > 0) Button("steam", steam, "Steam版はこちら", new Color(0.10f, 0.25f, 0.45f));
            else if (game.OnlineRanked && !game.Practice) Button("ranking", steam, game.RankWords(), new Color(0.10f, 0.25f, 0.45f));
            else Outline(steam, brag, 22, new Color(1f, 0.85f, 0.3f), Ink, 2f);
        }
        Card(new Rect(w / 2 - 60, 304, 120, 34), SushiGame.Tune.color, 12);
        Text(new Rect(0, 304, w, 34), SushiGame.Tune.name, 22, Color.white);

        // 称号が低いと、しょんぼり
        if (index == 0 && !SushiGame.Web) Outline(new Rect(0, 668, w, 34), "しょんぼり…", 26, new Color(0.7f, 0.8f, 1f), Ink, 2f);
        Confetti(w, age, rank.confetti);
    }

    static float Hash(int i, int salt) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.5453f, 1f);

    static readonly Color[] Party =
    {
        new Color(1f, 0.25f, 0.2f), new Color(1f, 0.82f, 0.1f), new Color(0.25f, 0.75f, 0.35f),
        new Color(0.2f, 0.6f, 1f), new Color(1f, 0.45f, 0.75f), Color.white,
    };

    // ひらひら落ちる紙ふぶき
    void Confetti(float w, float age, int count)
    {
        if (age < 0f) return;
        for (int i = 0; i < count; i++)
        {
            float start = -40f - Hash(i, 1) * 420f;
            float y = start + age * (230f + Hash(i, 2) * 260f);
            if (y < -20f) continue;
            if (y > 730f) y = Mathf.Repeat(y + 20f, 750f) - 20f;
            float x = Hash(i, 3) * w + Mathf.Sin(age * 4f + i) * 26f;
            float flip = Mathf.Abs(Mathf.Cos(age * (5f + Hash(i, 4) * 6f) + i));
            Fill(new Rect(x, y, 11f, 3f + 11f * flip), Party[i % Party.Length]);
        }
    }

    // 打ち上がって広がる花火
    void Firework(float w, float age, int i)
    {
        if (age < 0f) return;
        float t = Mathf.Repeat(age, 2.3f);
        if (t > 1.2f) return;
        var center = new Vector2(w * (0.1f + Hash(i, 5) * 0.8f), 90f + Hash(i, 6) * 250f);
        var c = Party[(i * 2 + 1) % Party.Length];
        c.a = 1f - t / 1.2f;
        for (int k = 0; k < 28; k++)
        {
            float a = k * Mathf.PI * 2f / 28f;
            float r = (k % 2 == 0 ? 170f : 110f) * (1f - Mathf.Exp(-3.5f * t));
            var p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r + new Vector2(0f, t * t * 50f);
            Card(new Rect(p.x - 4, p.y - 4, 8, 8), c, 4);
        }
    }

    // 回る後光
    void Rays(Vector2 center, float age, Color color)
    {
        var keep = GUI.matrix;
        color.a = 0.28f * Mathf.Clamp01(age * 3f);
        for (int i = 0; i < 16; i++)
        {
            GUI.matrix = keep * Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, i * 22.5f + age * 25f), Vector3.one);
            Fill(new Rect(60f, -26f, 700f, 52f), color);
        }
        GUI.matrix = keep;
    }

    // 動画風の、白い枠に黒い太字のテロップ
    void Caption(float w, float y, string text, int size)
    {
        style.fontSize = size;
        float width = style.CalcSize(new GUIContent(text)).x + 44f;
        var r = new Rect(w / 2 - width / 2, y, width, size * 1.55f);
        Card(r, Paper, 14);
        Text(r, text, size, Ink);
    }

    void Outline(Rect r, string text, int size, Color color, Color edge, float thick)
    {
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f;
            var o = r;
            o.x += Mathf.Cos(a) * thick;
            o.y += Mathf.Sin(a) * thick;
            Text(o, text, size, edge);
        }
        Text(r, text, size, color);
    }

    static void Card(Rect r, Color c, float round) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, round);

    static void Fill(Rect r, Color c) => Card(r, c, 0f);

    void Text(Rect r, string text, int size, Color color)
    {
        style.fontSize = size;
        style.normal.textColor = color;
        style.hover.textColor = color;
        GUI.Label(r, text, style);
    }
}
