using UnityEngine;

// クリアの演出「脱走して海へ帰る」と、高級（90秒）クリアのごほうびの金の皿。
public partial class SushiGame
{
    // 演出の時間割（クリアしてからの秒数）
    public const float RunAt = 1.6f;     // 助走を始める
    public const float JumpAt = 3.0f;    // 大ジャンプ
    public const float SeaAt = 4.3f;     // 夕日の海に切りかわる
    public const float DiveAt = 6.0f;    // ドボン
    public const float FishAt = 7.0f;    // 生き物になって跳ねる（大とろはマグロ、サーモンは鮭、たまごはひよこ）
    public const float WordsAt = 9.4f;   // 「海へ帰った」の文字
    public const float CardAt = 11.8f;   // 結果のカード

    public const string GoldKey = "GoldPlate";
    public bool GoldUnlocked { get; private set; }  // 高級をクリアした
    public bool NewGold { get; private set; }       // 今回はじめて金の皿を手に入れた
    public bool Preview { get; private set; }       // 確認用に演出だけを見ている（記録しない）
    public static bool NoSave;                      // テスト中は記録を書きかえない

    Sea sea;
    Transform heroFood;
    Renderer[] plateParts;
    Material[] plateMats;
    Renderer[][] heroParts;
    Material[][] heroMats;
    Material goldMat;
    readonly Transform[] glints = new Transform[3];
    float endingTime;   // 演出で前のこまの時刻（しぶきを1回だけ出すため）

    void BuildEnding()
    {
        sea = new Sea();
        sea.Build(transform);

        // 皿のもとの材質を、難しさごとに覚えておく
        heroParts = new Renderer[heroSets.Length][];
        heroMats = new Material[heroSets.Length][];
        for (int m = 0; m < heroSets.Length; m++)
        {
            heroParts[m] = heroSets[m].GetChild(0).GetComponentsInChildren<Renderer>(true);
            heroMats[m] = new Material[heroParts[m].Length];
            for (int i = 0; i < heroParts[m].Length; i++) heroMats[m][i] = heroParts[m][i].sharedMaterial;
        }
        // 金らしく見えるように、暗い金と白い光のすじを交互にぬる。ふちには白い筋を2本
        var gold = Art.Paint(1024, 128, (u, v) =>
        {
            float shine = Mathf.Pow(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f + v * 3f)), 5f);
            var c = Color.Lerp(new Color(0.66f, 0.40f, 0.03f), new Color(1f, 0.80f, 0.22f), 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 14f));
            c = Color.Lerp(c, new Color(1f, 0.98f, 0.82f), shine);
            if (Mathf.Abs(v - 0.35f) < 0.016f || Mathf.Abs(v - 0.22f) < 0.008f) c = new Color(1f, 0.99f, 0.90f);
            c.a = 1f;
            return c;
        });
        goldMat = Art.Lit(Color.white, 0.92f, gold, 0.75f);

        var shine = Art.Fade(new Color(1f, 0.97f, 0.75f, 0.95f), Art.Blob(0.05f));
        for (int i = 0; i < glints.Length; i++)
            glints[i] = Art.Part(transform, "Glint", MeshFactory.Quad(), shine, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), null, false).transform;
    }

    // 難しさを変えたとき：演出で使うお寿司と皿を入れかえる
    void LookChanged()
    {
        heroFood = heroPlate.parent.Find("Food");
        plateParts = heroParts[Mode];
        plateMats = heroMats[Mode];
        sea.Choose(Tune.creature);
        ApplyPlate(GoldUnlocked);
    }

    // クリアの言葉（たまごは海の生まれではないので、言い方を変える）
    public string SeaWords => Tune.creature == SeaCreature.Chick ? "食べられずに、海へ旅立った" : "食べられずに、海へ帰った";

    void ResetEnding()
    {
        sea.Show(false);
        stage.Sunset(false);
        stage.Flutter(0f);
        heroFood.gameObject.SetActive(true);
        Preview = NewGold = false;
        endingTime = 0f;
        GoldUnlocked = PlayerPrefs.GetInt(GoldKey, 0) == 1;
        ApplyPlate(GoldUnlocked);
    }

    void ApplyPlate(bool gold)
    {
        for (int i = 0; i < plateParts.Length; i++) plateParts[i].sharedMaterial = gold ? goldMat : plateMats[i];
    }

    // 金の皿のきらきら
    void TickGlints()
    {
        bool on = plateParts[0].sharedMaterial == goldMat && heroPlate.gameObject.activeSelf && (Now == State.Playing || Now == State.Title || Now == State.Clear);
        for (int i = 0; i < glints.Length; i++)
        {
            glints[i].gameObject.SetActive(on);
            if (!on) continue;
            float a = StateTime * 1.3f + i * 2.1f;
            float twinkle = Mathf.Max(0f, Mathf.Sin(StateTime * 5f + i * 2.4f));
            glints[i].position = hero.position + new Vector3(Mathf.Cos(a) * 0.66f, 0.17f, Mathf.Sin(a) * 0.42f - 0.1f);
            glints[i].localScale = Vector3.one * 0.2f * twinkle;
        }
    }

    // 確認用：金の皿の見た目にする
    public void DebugGold() => ApplyPlate(true);

    // タイトル画面で 9 キー：記録せずに、クリアの演出だけを見る
    public void PreviewClear()
    {
        ResetRound(State.Playing);
        Preview = true;
        Elapsed = RoundTime;
        Finish(State.Clear);
    }

    void StartEnding()
    {
        DebugClear();
        foreach (var i in Goods) Kill(i.t.gameObject);
        Goods.Clear();
        HideAttack();
        ResetEvents();
        endingTime = 0f;
        if (!Preview && !Practice && !NoSave && Tune == Difficulty.All[2] && PlayerPrefs.GetInt(GoldKey, 0) == 0)
        {
            PlayerPrefs.SetInt(GoldKey, 1);
            PlayerPrefs.Save();
            NewGold = true;
        }
        Say(PracticeEnd ? "閉店！ 練習はここまで" : "閉店のお時間です…", 1.5f);
    }

    // 演出を飛ばして結果を出す。もう一度押すと次の回
    public void SkipEnding()
    {
        if (StateTime < ResultAt) StateTime = ResultAt;
    }

    public bool SeaShown => Now == State.Clear && sea.Shown;   // テスト用：海の場面が出ているか

    bool Crossed(float time) => endingTime < time && StateTime >= time;

    void TickEnding(float dt)
    {
        if (PracticeEnd) { TickPracticeEnd(dt); return; }
        float t = StateTime;
        var cam = stage.Cam.transform;
        var lane = Vector3.zero;
        stage.Cam.fieldOfView = 52f;

        if (t < SeaAt)
        {
            // ---- 店の中 ----
            stage.Tick(dt, Mathf.Lerp(Speed, 0f, t / 1.2f));   // レーンがゆっくり止まる
            float z = 0f, y = 0f;
            if (t < RunAt)
            {
                y = t > 0.9f ? Mathf.Abs(Mathf.Sin((t - 0.9f) * 13f)) * 0.12f : 0f;   // ぷるぷる震える
                body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 34f) * (t > 0.9f ? 6f : 0f));
            }
            else if (t < JumpAt)
            {
                // 少し下がってから、一気に走る
                float k = (t - RunAt) / (JumpAt - RunAt);
                z = k < 0.3f ? -Mathf.Sin(k / 0.3f * Mathf.PI) * 0.7f : Mathf.Pow((k - 0.3f) / 0.7f, 2f) * 13f;
                body.localRotation = Quaternion.Euler(k < 0.3f ? -14f : 12f, 0f, 0f);
            }
            else
            {
                // 大ジャンプで、のれんを突き破る。板前さんはびっくりしてしゃがむ
                float k = (t - JumpAt) / (SeaAt - JumpAt);
                if (k > 0.35f) stage.Chef.Duck();
                z = 13f + k * 17f;
                y = Mathf.Sin(k * Mathf.PI * 0.72f) * 2.9f;
                body.localRotation = Quaternion.Euler(Mathf.Sin(k * Mathf.PI * 3f) * 25f, k * 720f, Mathf.Sin(k * Mathf.PI * 2f) * 20f);
                stage.Flutter(Mathf.Clamp01((z - 23f) / 2.5f) * 78f);
            }
            heroPos = new Vector3(0f, y, z);
            hero.position = heroPos;
            lane = new Vector3(0f, 2.15f, -3.05f + Mathf.Clamp(z, -1f, 24f) * 0.9f);
            cam.position = lane + (Vector3)Random.insideUnitCircle * shake * 0.2f;
            cam.rotation = Quaternion.LookRotation(new Vector3(0f, 0.4f + y * 0.6f, Mathf.Min(z, 27f) + 3f) - cam.position);
            stage.Cam.fieldOfView = t < RunAt ? Mathf.Lerp(52f, 44f, t / RunAt) : 58f;
        }
        else
        {
            // ---- 夕日の海 ----
            if (Crossed(SeaAt))
            {
                stage.Flutter(0f);
                Say("食べられてたまるかーー！！", 1.6f);
            }
            sea.Show(true);
            stage.Sunset(true);
            sea.Tick(dt, t);

            var look = new Vector3(0f, 1.4f, 9f);
            if (t < DiveAt)
            {
                // 空を飛んで、海へ落ちていく
                float k = (t - SeaAt) / (DiveAt - SeaAt);
                var p = new Vector3(Mathf.Lerp(-4.5f, 0f, k), Mathf.Lerp(3.4f, 0f, k * k) + Mathf.Sin(k * Mathf.PI) * 1.2f, Mathf.Lerp(2f, 6.5f, k));
                hero.position = Sea.Origin + p;
                body.localRotation = Quaternion.Euler(-28f + Mathf.Sin(k * Mathf.PI * 3f) * 22f, k * 720f, Mathf.Sin(k * Mathf.PI * 2f) * 25f);
                look = Vector3.Lerp(p, look, 0.45f);
            }
            else
            {
                // お皿だけが水に浮かぶ
                if (Crossed(DiveAt))
                {
                    sea.Splash(new Vector3(0f, 0f, 6.5f), 1f);
                    shake = 0.5f;
                    Say("ドボーーン！", 0.9f);
                }
                heroFood.gameObject.SetActive(false);
                // はじめて高級をクリアしたら、浮かんできたお皿が金になっている（確認用の再生でも見せる）
                if ((NewGold || Preview) && t >= FishAt) ApplyPlate(true);
                float bob = Mathf.Sin(t * 2.4f) * 0.06f;
                hero.position = Sea.Origin + new Vector3(Mathf.Lerp(0f, -1.6f, (t - DiveAt) / 6f), 0.06f + bob, 6f);
                body.localRotation = Quaternion.Euler(Mathf.Sin(t * 2f) * 7f, t * 20f, Mathf.Cos(t * 1.7f) * 7f);
            }

            if (t >= FishAt) TickFish(t, ref look);

            var at = Sea.Origin + new Vector3(0f, 2.3f + Mathf.Min(t - SeaAt, 6f) * 0.06f, -4.2f);
            cam.position = at + (Vector3)Random.insideUnitCircle * shake * 0.2f;
            var aim = Quaternion.LookRotation(Sea.Origin + look - at);
            cam.rotation = Crossed(SeaAt) ? aim : Quaternion.Slerp(cam.rotation, aim, 1f - Mathf.Exp(-4f * dt));
        }
        endingTime = t;
    }

    // 生き物が2回大きく跳ねて、夕日へ向かって泳いでいく
    void TickFish(float t, ref Vector3 look)
    {
        var fish = sea.Fish;
        float s = t - FishAt;
        Vector3 Path(float time)
        {
            if (time < 1.5f) { float k = time / 1.5f; return new Vector3(Mathf.Lerp(-0.6f, 1.6f, k), Mathf.Sin(k * Mathf.PI) * 2.5f - 0.2f, Mathf.Lerp(6.5f, 10f, k)); }
            if (time < 2.1f) { float k = (time - 1.5f) / 0.6f; return new Vector3(Mathf.Lerp(1.6f, 0.9f, k), -0.2f - Mathf.Sin(k * Mathf.PI) * 0.6f, Mathf.Lerp(10f, 12.5f, k)); }
            if (time < 3.6f) { float k = (time - 2.1f) / 1.5f; return new Vector3(Mathf.Lerp(0.9f, -1.4f, k), Mathf.Sin(k * Mathf.PI) * 2.3f - 0.2f, Mathf.Lerp(12.5f, 17f, k)); }
            float far = time - 3.6f;
            return new Vector3(-1.4f + Mathf.Sin(far * 1.4f) * 0.8f, -0.08f, 17f + far * 3.2f);
        }
        fish.gameObject.SetActive(true);
        var p = Path(s);
        var move = Path(s + 0.03f) - p;
        // ひよこは水にうかぶので、少し高くする
        fish.localPosition = Tune.creature == SeaCreature.Chick ? p + Vector3.up * 0.28f : p;
        // 頭（+X）を進む向きへ
        if (move.sqrMagnitude > 0.00001f) fish.localRotation = Quaternion.LookRotation(move.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
        sea.Swim(t);

        if (Crossed(FishAt)) { sea.Splash(new Vector3(-0.6f, 0f, 6.5f), 0.8f); Say(Tune.creature == SeaCreature.Chick ? "ひよこになって、海へ！" : "シャリを脱いで、海へ！", 1.8f); }
        if (Crossed(FishAt + 1.5f)) sea.Splash(new Vector3(1.6f, 0f, 10f), 1.1f);
        if (Crossed(FishAt + 2.1f)) sea.Splash(new Vector3(0.9f, 0f, 12.5f), 0.8f);
        if (Crossed(FishAt + 3.6f)) sea.Splash(new Vector3(-1.4f, 0f, 17f), 1.1f);
        look = Vector3.Lerp(look, p, 0.35f);
    }
}
