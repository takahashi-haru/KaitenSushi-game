using System.Globalization;
using UnityEngine;

// ブラウザ版の、みんなで競うランキング（高級だけ）。専用サイトと unityroom のどちらで遊んでも、同じ表に入る。
// 60秒をこえた記録を送り、ランクインしたら名前を聞く。順位表と名前の入力は Plugins/WebGL/Rank.jslib が出す。
// unityroom で遊んだときは、unityroom のランキング（ゲームの下に出る表）にも、これまでどおり送る。
public partial class SushiGame
{
    const int ScoreBoard = 1;                       // unityroom の管理画面で作った表の番号
    const float AskAfter = 1.2f;                    // 結果が出てから、名前を聞くまでの秒数（先に結果を見せる）
    const float GiveUp = 6f;                        // 返事がこないとき、結果が出てから待つ秒数

    bool rankSent, rankAsked;                       // この回の記録を送った・名前を聞いた

    public static bool OnUnityroom => Web && (Application.absoluteURL ?? "").Contains("unityroom.com");

    // みんなのランキングがある難しさか（高級だけ。初級と中級は、クリアすると全員同じ秒数になるため）
    public bool OnlineRanked => Web && Tune.rankLine > 0f;

    // 結果のカードが出てからの秒数
    float CardAge => StateTime - (Now == State.Clear ? ResultAt : 1.5f);

    // 名前を聞き終わるまで、もう一回や難しさ選びを待たせる
    public bool RankHold => rankSent && !rankAsked && (RankState == 1 && CardAge < GiveUp || RankState == 2 && RankBetter);

    // 開店したとき（練習では呼ばない）
    void StartOnline()
    {
        rankSent = rankAsked = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (OnlineRanked) SushiRankStart();
#endif
    }

    // 終わったとき。練習の記録は送らない
    void SendScore()
    {
        if (!OnlineRanked || Practice || Preview || NoSave || Score <= 0f) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (Score >= Tune.rankLine)
        {
            rankSent = true;
            SushiRankAdd(Mathf.FloorToInt(Score * 1000f));
        }
        var key = OnUnityroom ? Resources.Load<TextAsset>("RankingKey") : null;   // unityroom 用に書き出したときだけ入っている
        if (key != null) SushiSendScore(ScoreBoard, Score.ToString("0.00", CultureInfo.InvariantCulture), key.text);
#endif
    }

    // 毎こま呼ぶ。順位表が開いている間は true（ゲームは操作を受けつけない）
    bool TickOnline()
    {
        if (!Web) return false;
        if (RankHold && RankState == 2 && CardShown && CardAge > AskAfter)
        {
            rankAsked = true;
            ShowOnline(true);
        }
        bool open = RankOpen;
#if UNITY_WEBGL && !UNITY_EDITOR
        // 名前を打てるように、開いている間はキーボードをゲームが取らないようにする
        if (WebGLInput.captureAllKeyboardInput == open) WebGLInput.captureAllKeyboardInput = !open;
#endif
        return open;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    // 0 なし / 1 送っている / 2 送れた / 3 送れなかった
    public int RankState => SushiRankState();
    public int RankPlace => SushiRankPlace();                 // 自分の順位（1 が1位）
    public bool RankBetter => SushiRankBetter() != 0;         // 自分のいちばん良い記録になったか
    static bool RankOpen => SushiRankShown() != 0;
    static void ShowOnline(bool naming) => SushiRankShow(naming ? 1 : 0);
    static void PrepareOnline() => SushiRankPrepare();

    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiSendScore(int board, string score, string key);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiRankPrepare();
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiRankStart();
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiRankAdd(int ms);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void SushiRankShow(int naming);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int SushiRankShown();
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int SushiRankState();
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int SushiRankPlace();
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int SushiRankBetter();
#else
    // ブラウザの外では、みんなのランキングは使えない（画面の確認だけできる）
    public int RankState => 0;
    public int RankPlace => 0;
    public bool RankBetter => false;
    static bool RankOpen => false;
    static void ShowOnline(bool naming) { }
    static void PrepareOnline() { }
#endif

    // 結果の画面の下に出すボタンの文字
    public string RankWords()
    {
        if (Score < Tune.rankLine) return "ランクインまで あと " + (Tune.rankLine - Score).ToString("0.0") + " 秒　　ランキングを見る";
        switch (RankState)
        {
            case 1: return "ランキングに送っています…";
            case 2:
                return RankPlace > Ranking.Size ? "100位まで もう少し！　　ランキングを見る"
                    : (RankBetter ? "ランキング 第 " : "自分の最高は 第 ") + RankPlace + " 位　　ランキングを見る";
            case 3: return "送れませんでした　　押すと送り直します";
            default: return "みんなのランキングを見る";
        }
    }
}
