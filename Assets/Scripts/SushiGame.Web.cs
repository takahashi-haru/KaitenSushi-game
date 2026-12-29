using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// ブラウザ版の決まりと、指（タップ・横にすべらせる）・クリックの操作、X への投稿。
public partial class SushiGame
{
    public static bool ForceWeb;                    // 確認用：Mac でもブラウザ版と同じ動きにする
    public static bool Web => ForceWeb || Application.platform == RuntimePlatform.WebGLPlayer;

    // 公開したら、ここに住所を入れる（空なら出さない）
    public const string ShareUrl = "https://taberaretetamaruka.pages.dev/";   // ブラウザ版のページ（専用サイト）
    public const string SteamUrl = "";              // Steam のページ

    public bool TouchUsed { get; private set; }               // 指で触って遊んでいる
    public static string LastShare { get; private set; }      // 確認用：最後に開こうとした住所

    // もう一回を受けつけられる
    public bool CanRestart => (Now == State.Eaten && StateTime > 2.4f) || (Now == State.Trashed && StateTime > 2.2f)
        || (Now == State.Clear && StateTime > ResultAt + 0.6f);

    // 画面に触れている指（マウス）1本ぶんの覚え書き
    class Finger
    {
        public Vector2 from;      // ここから横にどれだけ動いたかを見る
        public float since;       // 触れた時刻
        public int swiped;        // 最後にすべらせた向き（0 はまだ）
        public bool jumped;       // もうジャンプした
    }

    const float HoldJump = 0.06f;   // 動かさずに押しつづけると、この秒数でジャンプ（短いほど反応が速い）
    static float SwipeLength => Screen.height * 0.045f;   // これだけ横に動いたら「すべらせた」
    readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
    const int MouseFinger = -1;

    // タップ・クリック。画面のボタンか、遊んでいる間は「タップでジャンプ、横にすべらせてレーン移動」
    void PointerInput(ref int move, ref bool jump, ref bool go)
    {
        if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        foreach (var t in Touch.activeTouches)
        {
            if (t.phase == TouchPhase.Began)
            {
                TouchUsed = true;
                Press(t.touchId, t.screenPosition, ref go);
            }
            else if (t.phase == TouchPhase.Ended) Release(t.touchId, t.screenPosition, ref move, ref jump);
            else if (t.phase == TouchPhase.Canceled) fingers.Remove(t.touchId);
            else Drag(t.touchId, t.screenPosition, ref move, ref jump);
        }

        // 指で触る端末では、まねで起きるクリックは数えない
        var mouse = Mouse.current;
        if (TouchUsed || mouse == null) return;
        Vector2 at = mouse.position.ReadValue();
        if (mouse.leftButton.wasPressedThisFrame) Press(MouseFinger, at, ref go);
        if (mouse.leftButton.wasReleasedThisFrame) Release(MouseFinger, at, ref move, ref jump);
        else if (mouse.leftButton.isPressed) Drag(MouseFinger, at, ref move, ref jump);
    }

    // 触れた瞬間。ボタンならすぐ働く。遊んでいる間は、指の動きを見はじめる
    void Press(int finger, Vector2 p, ref bool go)
    {
        fingers.Remove(finger);
        if (BoardOpen) { BoardOpen = false; return; }
        float s = Screen.height / 720f;
        string id = hud.ButtonAt(new Vector2(p.x / s, (Screen.height - p.y) / s));
        if (VolumeOpen) { PressVolume(id, p.x); return; }
        // カードを押した音は、難しさが変わったときに鳴らす（SushiGame.Sound.cs）
        if (id != null && !id.StartsWith("card")) sound?.Play(Sound.Sfx.Tap);
        switch (id)
        {
            case "sound": ToggleSound(); break;
            case "volume": ToggleVolume(); break;
            case "card0": case "card1": case "card2":
                int mode = id[4] - '0';
                if (mode == Mode) go = true;   // 選んでいるカードをもう一度押すと開店
                else SetMode(mode);
                break;
            case "start": case "again": go = true; break;
            case "title": ResetRound(State.Title); break;
            case "share": Share(); break;
            case "practice": NextPractice(); break;
            case "steam": Open(SteamUrl); break;
            case "ranking": ToggleBoard(); break;
            default:
                if (Now == State.Playing) fingers[finger] = new Finger { from = p, since = Time.unscaledTime };
                else if (Now == State.Clear && StateTime < ResultAt) SkipEnding();
                break;
        }
    }

    // 触れている間。横にすべらせたら移る。動かさず押しつづけたらジャンプ
    void Drag(int finger, Vector2 p, ref int move, ref bool jump)
    {
        if (VolumeOpen) { SlideVolume(p.x); return; }
        if (!fingers.TryGetValue(finger, out var f)) return;
        Swipe(f, p, ref move);
        if (f.swiped == 0 && !f.jumped && Time.unscaledTime - f.since >= HoldJump
            && Mathf.Abs(p.x - f.from.x) < SwipeLength * 0.5f)
        {
            jump = true;
            f.jumped = true;
        }
    }

    // 離した瞬間。すべらせていなければ、タップとしてジャンプ
    void Release(int finger, Vector2 p, ref int move, ref bool jump)
    {
        slideRow = -1;
        if (!fingers.TryGetValue(finger, out var f)) return;
        Swipe(f, p, ref move);
        if (f.swiped == 0 && !f.jumped) jump = true;
        fingers.Remove(finger);
    }

    // 1回すべらせると1レーン。指を離さず逆向きに戻すと、もう1回移る
    void Swipe(Finger f, Vector2 p, ref int move)
    {
        float dx = p.x - f.from.x;
        if (f.swiped != 0 && dx * f.swiped > 0f) { f.from = p; return; }   // 同じ向きに動きつづけても増えない
        if (Mathf.Abs(dx) < SwipeLength || Mathf.Abs(dx) < Mathf.Abs(p.y - f.from.y) * 0.7f) return;
        f.swiped = dx > 0f ? 1 : -1;
        move = f.swiped;
        f.from = p;
    }

    public string ShareText()
    {
        string text = Now == State.Clear
            ? "【" + Tune.name + "】寿司になって" + RoundTime.ToString("0") + "秒逃げ切った！食べられずに済みました🍣"
            : "【" + Tune.name + "】寿司になって" + Score.ToString("0.0") + "秒生き残った！閉店まであと" + (RoundTime - Score).ToString("0.0") + "秒だったのに…🍣";
        // 高級の難しさを宣伝する一言
        text += Now == State.Clear && Tune == Difficulty.All[2]
            ? "\nクリアできたらすごい高級を制覇！"
            : "\n高級はクリアできる人がいたらすごい難しさ！";
        return text + "\n#食べられてたまるか #gamedev #ゲーム制作";
    }

    // 投稿に付けるゲームの住所。専用サイトで遊んでいるときは、そのページの住所をそのまま使う
    static string PageUrl
    {
        get
        {
            string page = Application.absoluteURL ?? "";
            if (ShareUrl.Length > 0 || !page.StartsWith("https://") || page.Contains("unityroom.com")) return ShareUrl;
            return page.Split('?', '#')[0];
        }
    }

    // 専用サイトと unityroom だけ：遊びはじめた・終わったを数える（名前などは送らない。練習は数えない）
    void Count(string kind, string result)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!Preview && !Practice) SushiCount(kind, Mode, result, Elapsed);
#endif
    }

    public void Share()
    {
        string url = "https://twitter.com/intent/tweet?text=" + System.Uri.EscapeDataString(ShareText());
        if (PageUrl.Length > 0) url += "&url=" + System.Uri.EscapeDataString(PageUrl);
        Open(url);
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiOpenTab(string url);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiCount(string kind, int mode, string result, float seconds);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiPageSetup();
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiAudioSession(int on);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int SushiAudioAwake();
#endif

    // ブラウザのページを、指で遊びやすいように整える（Plugins/WebGL/PageSetup.jslib）
    public static void PreparePage()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SushiPageSetup();
#endif
        PrepareOnline();
    }

    // 音を鳴らせる状態か（ブラウザは、はじめて画面をさわるまで音を出させてくれない）
    static bool AudioAwake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return SushiAudioAwake() != 0;
#else
        return true;
#endif
    }

    // スマホがマナーモードでも、ゲームの音が「あり」なら鳴るようにする
    static void PhoneSound(bool on)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SushiAudioSession(on ? 1 : 0);
#endif
    }

    static void Open(string url)
    {
        LastShare = url;
        if (NoSave) return;   // テスト中はブラウザを開かない
#if UNITY_WEBGL && !UNITY_EDITOR
        SushiOpenTab(url);
#else
        Application.OpenURL(url);
#endif
    }
}
