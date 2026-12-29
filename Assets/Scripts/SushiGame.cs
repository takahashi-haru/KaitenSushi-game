using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// ゲームの中心。始まりと終わり、お寿司の操作、カメラ。
// ネタ・わさび・醤油は SushiGame.Rows.cs、手と箸は SushiGame.Attacks.cs、急行・停電・故障は SushiGame.Events.cs
public partial class SushiGame : MonoBehaviour
{
    public enum State { Title, Playing, Knocked, Caught, Eaten, Trashed, Clear }

    // 難しさの数字（速さ・手の予告・仕掛けが出る秒数）は Difficulty.cs にある。ここは3段階に共通の数字
    public static float RoundTime => Tune.time;            // 閉店までの秒数（難しさごと）
    public const float JumpPower = 7.6f;                   // ジャンプの強さ
    public const float Gravity = 22f;                      // 落ちる力
    public const float SideSpeed = 18f;                    // レーンを移る速さ
    const float SpawnZ = 27f;                              // ネタが出てくる遠さ
    public const float SlipSeconds = 4f;                   // 醤油で滑る秒数
    const float WasabiFirst = 8f;                          // わさびが最初に流れる秒数
    const string ModeKey = "Difficulty";

    public static Difficulty Tune { get; private set; } = Difficulty.All[2];
    public static float JustEarly => Tune.justEarly;       // 手がつかむ瞬間の何秒前〜何秒後のジャンプなら避けられるか
    public static float JustLate => Tune.justLate;
    public int Mode { get; private set; }                  // 0=初級 1=中級 2=高級

    public State Now { get; private set; } = State.Title;
    public float Elapsed { get; private set; }
    public float StateTime { get; private set; }
    public float Best { get; private set; }
    public int Level { get; private set; }         // いま何段階目か（RankTable の番号）
    public float Score => Mathf.Min(Elapsed, RoundTime);
    public float HeroX => heroPos.x;
    public float HeroY => heroPos.y;
    public int Lane => me.lane;
    public float SlipTime => me.slip;              // 醤油で滑る残り時間
    public bool HasWasabi { get; private set; }    // わさびを持っている（手を1回撃退できる）
    public bool Rush => Elapsed >= Tune.rushAt;

    // 画面の文字
    public string Caption { get; private set; } = "";
    public float CaptionAge { get; private set; }
    public float BannerAge { get; private set; }
    public string BannerTitle { get; private set; }
    public string BannerSub { get; private set; }
    public Color BannerColor { get; private set; }
    public string LossReason { get; private set; } = "";
    public Camera Cam => stage.Cam;

    public static bool Invincible;   // 重さを測るときだけ：当たっても落ちない

    public static float SpeedAt(float t, float expressFrom, float expressTo)
    {
        float speed = Mathf.Lerp(Tune.speedStart, Tune.speedEnd, t / RoundTime) + Mathf.Clamp01((t - (RoundTime - 15f)) / 15f) * Tune.finalBoost;
        speed *= Mathf.Lerp(0.75f, 1f, Tune.Warmed(t));
        return t >= expressFrom && t < expressTo ? speed * Tune.expressRate : speed;
    }

    public float Speed => SpeedAt(Elapsed, expressFrom, expressTo);

    Stage stage;
    Transform hero, body, heroPlate, ring, glow;
    Transform[] heroSets;
    Material ringMat;
    Solver.Body me;              // お寿司の位置や勢い
    Vector3 heroPos, fallVel;
    float shake, jumpBuffer, captionLeft, camX, knockDir;
    int captionStep;
    bool rushShown;
    System.Random random = new System.Random();
    Hud hud;


    public void Build()
    {
        stage = new Stage();
        stage.Build(transform);
        BuildTemplates();

        hero = new GameObject("Player").transform;
        hero.SetParent(transform, false);
        body = new GameObject("Body").transform; // 真ん中を中心に回す入れもの
        body.SetParent(hero, false);
        body.localPosition = Vector3.up * 0.35f;
        heroSets = new Transform[Difficulty.All.Length];
        for (int m = 0; m < heroSets.Length; m++)
        {
            var d = Difficulty.All[m];
            heroSets[m] = MakePlate(body, d.hero, d.plateRim, d.plateAccent, 1, 0.92f, 50f);
            heroSets[m].localPosition = Vector3.down * 0.35f;
        }
        heroPlate = heroSets[0].GetChild(0);

        ringMat = Art.Fade(new Color(1f, 0.85f, 0.25f, 0.6f), Art.Target());
        ring = Art.Part(transform, "Ring", MeshFactory.Quad(), ringMat, Vector3.zero, null, null, false).transform;
        // わさびを持っている間の緑の光（お寿司の後ろに、カメラに向けて置く）
        glow = Art.Part(transform, "WasabiGlow", MeshFactory.Quad(), Art.Fade(new Color(0.3f, 1f, 0.25f, 0.85f), Art.Blob(0.15f)),
            Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), null, false).transform;
        glow.gameObject.SetActive(false);

        BuildAttacks();
        BuildEvents();
        BuildEnding();
        hud = new Hud(this);
        // ブラウザ版は、はじめての人向けに初級から
        SetMode(PlayerPrefs.GetInt(ModeKey, Web ? 0 : 1));
        TouchUsed = Application.isMobilePlatform;
        ResetRound(State.Title);
        Count("ready", "");
        // 効果音はここで作っておく（遊んでいる最中に固まらないように）
        if (Application.isPlaying) StartSound();
    }

    // 難しさを選ぶ（自己ベストは難しさごと）
    public void SetMode(int mode)
    {
        Mode = Mathf.Clamp(mode, 0, Difficulty.All.Length - 1);
        Tune = Difficulty.All[Mode];
        BoardOpen = VolumeOpen = false;
        Best = BestOf(Mode);
        if (!NoSave) PlayerPrefs.SetInt(ModeKey, Mode);

        // 自分のお寿司と皿を、その難しさのものに変える
        for (int m = 0; m < heroSets.Length; m++) heroSets[m].gameObject.SetActive(m == Mode);
        heroPlate = heroSets[Mode].GetChild(0);
        LookChanged();
        if (Now == State.Title) ShowTitleSushi();
    }

    // タイトルの後ろにお寿司を並べて見せる
    void ShowTitleSushi()
    {
        DebugClear();
        Spawn(1, 0, 3.8f);
        Spawn(-1, 1, 6.5f);
        Spawn(0, 2, 10f);
        Spawn(1, 3, 14f);
    }

    // 時間を短くする前の記録は、今の閉店の秒数で頭打ちにして見せる
    public float BestOf(int mode) => HideBest ? 0f : Mathf.Min(PlayerPrefs.GetFloat(Difficulty.All[mode].bestKey, 0f), Difficulty.All[mode].time);

    public void ResetRound(State next)
    {
        // タイトルから始めたときだけ、奥の板前さんのアップから始める（やり直しでは待たせない）
        openingShot = next == State.Playing && Now == State.Title && !Practice;
        openingAge = 0f;
        Now = next;
        Elapsed = StateTime = shake = jumpBuffer = camX = 0f;
        Level = 0;
        BannerAge = 99f;
        rushShown = false;
        HasWasabi = false;
        me = new Solver.Body { jumpedAt = -9f };
        heroPos = Vector3.zero;
        hero.position = heroPos;
        hero.rotation = body.localRotation = Quaternion.identity;
        body.localScale = Vector3.one;
        heroPlate.gameObject.SetActive(true);
        captionStep = 0;
        captionLeft = 0f;
        Caption = LossReason = "";
        ResetRows();
        stage.Chef.Reset();
        ResetAttacks();
        ResetEvents();
        stage.SetMood(0);
        ResetEnding();
        ResetRanking();

        if (next == State.Title) ShowTitleSushi();
        if (next == State.Playing)
        {
            Say("さぁ、開店です！", 1.8f);
            SkipToPractice();
            Count("start", "");
            if (!Practice) StartOnline();
        }
        PlaceCamera(1f);
    }

    // 確認用：時間を先に進める
    public void DebugSkip(float seconds) => Elapsed = seconds;

    // テストで毎回同じ流れにするため
    public void Seed(int seed) => random = new System.Random(seed);

    bool Chance(float p) => random.NextDouble() < p;
    float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);

    static void Kill(GameObject go)
    {
        if (Application.isPlaying) Destroy(go);
        else DestroyImmediate(go);
    }

    void Say(string text, float seconds)
    {
        Caption = text;
        captionLeft = seconds;
        CaptionAge = 0f;
    }

    void ShowBanner(string title, string sub, Color color)
    {
        BannerTitle = title;
        BannerSub = sub;
        BannerColor = color;
        BannerAge = 0f;
        shake = Mathf.Max(shake, 0.35f);
        Caption = "";
    }

    // 紹介動画を撮るとき用：代わりに遊ぶ役と、画面の文字を消す印
    public delegate void PilotInput(ref int move, ref bool jump);
    public PilotInput Pilot;
    public static bool HideHud;
    public static bool HideBest;     // この Mac の自己ベストを、動画に写さない

    void Update()
    {
        var k = Keyboard.current;
        TakeKeys(out int pressedMove, out bool pressedJump, out bool pressedSpace);
        int move = 0;
        bool jump = false, go = false;
        // みんなのランキングを開いている間と、名前を聞く直前は、操作を受けつけない
        bool busy = TickOnline() || CardShown && RankHold;
        if (k != null && !busy)
        {
            // ブラウザでは、全画面をやめるときに Esc を押すので、終わらせない
            if (k.escapeKey.wasPressedThisFrame && !Web && !VolumeOpen) Application.Quit();
            if (NamePending) NamingKeys(k);
            else if (BoardOpen) BoardKeys(k);
            else if (VolumeOpen) VolumeKeys(k);
            else
            {
                if (k.mKey.wasPressedThisFrame) ToggleSound();
                if (k.vKey.wasPressedThisFrame) ToggleVolume();
                if (k.downArrowKey.wasPressedThisFrame) ToggleBoard();
                if (k.xKey.wasPressedThisFrame && CardShown && !Practice) Share();
                if (k.pKey.wasPressedThisFrame && Now == State.Title) NextPractice();
                if (Now == State.Playing) { move = pressedMove; jump = pressedJump; }
                else move = System.Math.Sign(pressedMove);   // タイトルでは、難しさを1つずつ選ぶ
                go = pressedSpace || k.enterKey.wasPressedThisFrame || k.rKey.wasPressedThisFrame;
                if (Now == State.Title && !Web && (k.digit9Key.wasPressedThisFrame || k.numpad9Key.wasPressedThisFrame)) PreviewClear();
                // 終わった後は T キーで難しさを選びなおす
                if (Now != State.Title && Now != State.Playing && !RankHold && (k.tKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) ResetRound(State.Title);
            }
        }
        // 名前を入れている間は、クリックやタップは受けつけない
        if (!NamePending && !busy) PointerInput(ref move, ref jump, ref go);
        // スマホを縦にしている間は「横向きにしてください」が出るので、ゲームを止めて待つ
        if (Web && TouchUsed && Now == State.Playing && Screen.height > Screen.width) { AudioListener.pause = true; return; }
        Pilot?.Invoke(ref move, ref jump);
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Tick(dt, move, jump, go);
        Listen(dt);
    }

    void OnGUI()
    {
        if (!HideHud) hud?.Draw();
    }

    // dt 秒だけゲームを進める（テストからも呼ぶ）
    public void Tick(float dt, int move, bool jump, bool go)
    {
        StateTime += dt;
        CaptionAge += dt;
        BannerAge += dt;
        if (captionLeft > 0f && (captionLeft -= dt) <= 0f) Caption = "";

        switch (Now)
        {
            case State.Title:
                stage.Tick(dt, 1.2f);
                if (move != 0) SetMode(Mode + move);
                if (go) ResetRound(State.Playing);
                break;
            case State.Playing:
                Elapsed += dt;
                me.slip = Mathf.Max(0f, me.slip - dt);
                stage.Tick(dt, Speed);
                TickHero(dt, move, jump);
                TickObstacles(dt, Speed, true);
                if (Now == State.Playing) TickEvents();
                if (Now == State.Playing) TickAttack(dt);
                if (Now == State.Playing) TickStory();
                if (Now == State.Playing && Elapsed >= RoundTime) Finish(State.Clear);
                break;
            case State.Knocked:
                stage.Tick(dt, Speed);
                TickObstacles(dt, Speed, false);
                TickKnocked(dt);
                break;
            case State.Caught:
                stage.Tick(dt, Speed);
                TickObstacles(dt, Speed, false);
                TickCaught(dt);
                break;
            case State.Eaten:
                TickEaten();
                if (go && StateTime > 2.4f) ResetRound(State.Playing);
                break;
            case State.Trashed:
                stage.Tick(dt, 0f);
                TickTrashed();
                if (go && StateTime > 2.2f) ResetRound(State.Playing);
                break;
            case State.Clear:
                if (go && StateTime > 2f)
                {
                    if (StateTime < ResultAt) SkipEnding();
                    else if (StateTime > ResultAt + 0.6f) { ResetRound(State.Playing); break; }
                }
                TickEnding(dt);
                break;
        }

        shake = Mathf.MoveTowards(shake, 0f, dt * 1.6f);
        if (Now == State.Knocked) FollowFallen(dt);
        else if (Now != State.Eaten && Now != State.Trashed && Now != State.Clear) PlaceCamera(dt);
        ring.gameObject.SetActive(Now == State.Playing || Now == State.Title);
        ring.position = new Vector3(heroPos.x, 0.015f, 0f);
        ring.localScale = Vector3.one * 0.78f;
        // 足もとの輪の色で状態が分かる（緑=わさび、茶=滑る、黄=ふつう）
        ringMat.SetColor("_BaseColor", HasWasabi ? new Color(0.3f, 1f, 0.3f, 0.9f) : me.slip > 0f ? new Color(0.35f, 0.12f, 0.03f, 0.95f) : new Color(1f, 0.85f, 0.25f, 0.6f));
        glow.gameObject.SetActive(HasWasabi && Now == State.Playing);
        glow.position = heroPos + new Vector3(0f, 0.4f, 0.45f);
        glow.localScale = Vector3.one * (0.92f + Mathf.Sin(Elapsed * 8f) * 0.08f);
        TickGlints();
    }

    // お寿司のすぐ後ろの、低い目線
    void PlaceCamera(float dt)
    {
        camX = Mathf.Lerp(camX, heroPos.x * 0.72f, 1f - Mathf.Exp(-9f * dt));
        var at = new Vector3(camX, 2.15f + heroPos.y * 0.18f, -3.05f);
        stage.Cam.transform.position = at + (Vector3)Random.insideUnitCircle * shake * 0.25f;
        stage.Cam.transform.rotation = Quaternion.LookRotation(new Vector3(camX * 0.8f, 0.45f, 3.0f) - at);
        // 速くなるほど、少し広く映して勢いを出す
        float wide = Elapsed >= expressFrom && Elapsed < expressTo ? 7f : 0f;
        stage.Cam.fieldOfView = Now == State.Playing ? Mathf.Lerp(52f, 60f, Elapsed / RoundTime) + wide : 52f;
        if (openingShot && Now == State.Playing) OpeningShot();
    }

    bool openingShot;
    float openingAge;

    // 開店の1秒ちょっとだけ：板前さんを近くで見せてから、いつもの位置まで引く
    // （最初の皿がとどくのは3秒くらい先なので、遊ぶのには間に合う）
    void OpeningShot()
    {
        float near = 1f - Mathf.SmoothStep(0f, 1f, (openingAge - 0.45f) / 0.85f);
        if (near <= 0f) { openingShot = false; return; }
        var cam = stage.Cam.transform;
        var at = new Vector3(0f, 2.5f, 20.5f);
        cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(new Vector3(0f, 1.75f, 28.5f) - at), near);
        cam.position = Vector3.Lerp(cam.position, at, near);
        stage.Cam.fieldOfView = Mathf.Lerp(stage.Cam.fieldOfView, 34f, near);
    }

    // 落ちたお寿司を目で追う
    void FollowFallen(float dt)
    {
        var cam = stage.Cam.transform;
        var target = hero.position + Vector3.up * 0.4f;
        float ease = 1f - Mathf.Exp(-7f * dt);
        cam.position = Vector3.Lerp(cam.position, new Vector3(target.x * 0.55f, 2.5f, -3.7f), ease) + (Vector3)Random.insideUnitCircle * shake * 0.15f;
        cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(target - cam.position), ease);
    }

    void TickHero(float dt, int move, bool jump)
    {
        // 着地の少し前に押しても、ジャンプできる
        jumpBuffer = jump ? 0.12f : jumpBuffer - dt;
        // 開店のアップの間にキーを押したら、すぐ自分のお寿司へもどす（動いたのが見えるように）
        openingAge = move != 0 || jump ? Mathf.Max(openingAge + dt, 1.1f) : openingAge + dt;
        bool go = jumpBuffer > 0f && me.y <= 0f;
        if (go) jumpBuffer = 0f;

        float beforeX = me.x, beforeVy = me.vy;
        Solver.Move(ref me, move, go, dt, Elapsed, ClosedLane);
        if (me.y <= 0f && beforeVy < -4f) shake = Mathf.Max(shake, 0.12f);
        heroPos = new Vector3(me.x, me.y, 0f);

        hero.position = heroPos;
        float lean = Mathf.Clamp((me.x - beforeX) / Mathf.Max(dt, 0.001f) * -1.1f, -14f, 14f);
        float wobble = me.y > 0f ? 0f : Mathf.Sin(Elapsed * 24f) * 0.012f;
        float slide = me.slip > 0f ? Mathf.Sin(Elapsed * 9f) * 22f : 0f;
        body.localRotation = Quaternion.Euler(me.y > 0f ? -me.vy * 1.6f : 0f, slide, lean);
        body.localScale = new Vector3(1f - wobble, 1f + wobble, 1f - wobble);
    }

    // レーンの外へはじき飛ばされる
    void Knock(string caption, string reason)
    {
        if (Invincible) return;
        knockDir = heroPos.x > 0.4f ? 1f : heroPos.x < -0.4f ? -1f : (random.Next(2) == 0 ? -1f : 1f);
        fallVel = new Vector3(knockDir * (heroPos.x * knockDir > 0.4f ? 3.4f : 5.6f), 5.2f, -0.4f);
        shake = 0.8f;
        LossReason = reason;
        Finish(State.Knocked);
        HideAttack();
        Say(caption, 1.0f);
    }

    void TickKnocked(float dt)
    {
        fallVel.y -= 15f * dt;
        hero.position += fallVel * dt;
        body.Rotate(new Vector3(300f, 160f, -520f * knockDir) * dt, Space.World);
        if (StateTime > 0.75f) Finish(State.Trashed);
    }

    // ゴミ箱に廃棄される場面
    void TickTrashed()
    {
        float t = StateTime;
        var at = Stage.TrashSet + new Vector3(0f, 4.3f, -4.3f + Mathf.Min(t, 2f) * 0.2f);
        stage.Cam.transform.position = at + (Vector3)Random.insideUnitCircle * shake * 0.2f;
        stage.Cam.transform.rotation = Quaternion.LookRotation(Stage.TrashSet + new Vector3(0f, 1.0f, 0f) - at);
        stage.Cam.fieldOfView = 46f;

        // 上から回りながら落ちて、ゴミ箱に入る
        float drop = Mathf.Clamp01(t / 0.55f);
        hero.position = Stage.TrashSet + new Vector3(Mathf.Lerp(-1.1f, 0f, drop), Mathf.Lerp(3.6f, 0.75f, drop * drop), 0f);
        body.localScale = Vector3.one;
        body.localRotation = Quaternion.Euler(drop * 200f, drop * 300f, drop * 25f);

        bool closing = t > 0.72f;
        float lid = closing ? Mathf.Clamp01((t - 0.72f) / 0.18f) : 0f;
        stage.SetLid(Mathf.Lerp(105f, 0f, lid * lid));
        if (t > 0.55f && t - Time.deltaTime <= 0.55f) shake = 0.35f;
        if (t > 0.9f && t < 0.95f) shake = 0.6f;
    }

    void Finish(State result)
    {
        bool wasPlaying = Now == State.Playing;
        Now = result;
        StateTime = 0f;
        if (result == State.Eaten || result == State.Trashed)
        {
            heroPlate.gameObject.SetActive(false);
            stage.SetMood(0);
            Say(result == State.Eaten ? "本当に食べられた…" : "このお寿司は…", 1.0f);
        }
        if (result == State.Trashed)
        {
            HideAttack();
            stage.SetLid(105f);
        }
        if (result == State.Clear)
        {
            if (!PracticeEnd) Level = RankTable.All.Length - 1;
            StartEnding();
        }
        if (!wasPlaying) return;
        Count("end", result == State.Clear ? "clear" : result == State.Caught ? "caught" : "knocked");
        BannerAge = 99f;
        stage.SetDark(0f);
        EnterRanking();
        SendScore();
        if (Score > Best && !Preview && !Practice)
        {
            Best = Score;
            if (!NoSave) PlayerPrefs.SetFloat(Tune.bestKey, Best);
        }
    }

    static readonly (float at, string text)[] Lines =
    {
        (5f, "今日も元気に回ります"), (23f, "お店が混んできた！"), (38f, "お客さんが増えてきた"),
        (52f, "ここまで来るのはすごい！"), (68f, "もう止まらない！"),
    };

    // 時間ごとの演出と、実況のテロップ
    void TickStory()
    {
        int level = RankTable.IndexOf(Elapsed);
        if (level > Level && level < RankTable.All.Length - 1 && RankTable.All[level].time < RoundTime)
        {
            Level = level;
            var rank = RankTable.All[level];
            ShowBanner(rank.banner, Tune.banners[level - 1], rank.color);
            stage.SetMood(level);
        }
        if (!rushShown && Rush)
        {
            rushShown = true;
            ShowBanner("閉店ラッシュ！！", "残り10秒！ 全部いっぺんに来る！", new Color(0.86f, 0.06f, 0.04f));
        }

        var lines = Lines;
        // 閉店の4秒前は「あと少し」。それより後のことばは出さない
        if (captionStep < lines.Length && lines[captionStep].at >= RoundTime - 4f) captionStep = lines.Length;
        if (captionStep == lines.Length && Elapsed >= RoundTime - 4f)
        {
            if (Hand != HandState.Warn) Say("あと少し！！", 1.6f);
            captionStep++;
        }
        if (captionStep < lines.Length && Elapsed >= lines[captionStep].at)
        {
            if (Hand != HandState.Warn) Say(lines[captionStep].text, 1.6f);
            captionStep++;
        }
    }
}
