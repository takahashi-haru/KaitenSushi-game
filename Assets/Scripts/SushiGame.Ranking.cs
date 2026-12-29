using UnityEngine;
using UnityEngine.InputSystem;

// ランキング入りの判定、名前の入力、ランキング表の開け閉め。
public partial class SushiGame
{
    public const int NameLength = 8;
    public const int PageSize = 20;               // ランキング表の1ページの人数
    const string NoName = "ななし";                  // 名前を入れる前にアプリを閉じたときの名前

    public int NewRank { get; private set; } = -1;     // 今回の順位（0 が1位。-1 は圏外）
    public bool NamePending { get; private set; }      // ランクインして、名前がまだ決まっていない
    public string NameDraft { get; private set; } = "";
    public bool BoardOpen { get; private set; }        // ランキング表を開いている
    public int BoardPage { get; private set; }
    public bool Ranked => Tune.rankLine > 0f && !Web;  // このパソコンの中のランキングがある難しさか（ブラウザ版は SushiGame.Online.cs）
    public bool NameMissing { get; private set; }     // 名前を打たずに Enter を押した

    // 結果のカードが出ている
    public bool CardShown => ((Now == State.Eaten || Now == State.Trashed) && StateTime > 1.5f) || (Now == State.Clear && StateTime >= ResultAt);
    public bool NamingNow => NamePending && CardShown;

    void ResetRanking()
    {
        NewRank = -1;
        NamePending = BoardOpen = false;
        NameDraft = "";
        NameMissing = false;
        BoardPage = 0;
    }

    // 終わったときに、規定の秒数を超えていればランキングに入れる
    void EnterRanking()
    {
        if (!Ranked || Preview || Practice || Score < Tune.rankLine) return;
        NewRank = Ranking.Add(Score, NoName);     // 名前を入れる前に閉じても、記録は残る
        NamePending = NewRank >= 0;
        if (NamePending) BoardPage = NewRank / PageSize;
    }

    public void TypeName(char c)
    {
        if (!NamingNow || NameDraft.Length >= NameLength) return;
        NameDraft += c;
        NameMissing = false;
    }

    public void EraseName()
    {
        if (NamingNow && NameDraft.Length > 0) NameDraft = NameDraft.Substring(0, NameDraft.Length - 1);
    }

    // 名前を1文字も打っていないと、決定できない
    public void ConfirmName()
    {
        if (!NamingNow) return;
        if (NameDraft.Length == 0)
        {
            NameMissing = true;
            return;
        }
        Ranking.Rename(NewRank, NameDraft);
        NamePending = false;
    }

    public void ToggleBoard()
    {
        if (Web)
        {
            if (Now == State.Title || CardShown && OnlineRanked) ShowOnline(false);
            return;
        }
        BoardOpen = !BoardOpen && Ranked && (Now == State.Title || CardShown);
        if (BoardOpen) BoardPage = Mathf.Max(0, NewRank) / PageSize;
    }

    // 名前を入れている間のキー。ほかの操作は受けつけない
    void NamingKeys(Keyboard k)
    {
        bool enter = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
        if (!NamingNow)
        {
            // クリア演出の途中は、スペースで飛ばせる
            if (Now == State.Clear && (enter || k.spaceKey.wasPressedThisFrame)) SkipEnding();
            return;
        }
        // キーの位置で読むので、日本語入力のままでも英数字が入る
        for (var key = Key.A; key <= Key.Z; key++)
            if (k[key].wasPressedThisFrame) TypeName((char)('A' + (key - Key.A)));
        for (var key = Key.Digit1; key <= Key.Digit0; key++)
            if (k[key].wasPressedThisFrame) TypeName("1234567890"[key - Key.Digit1]);
        if (k.backspaceKey.wasPressedThisFrame) EraseName();
        if (enter) ConfirmName();
    }

    // ランキング表を開いている間のキー
    void BoardKeys(Keyboard k)
    {
        int pages = Ranking.Size / PageSize;
        if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) BoardPage = (BoardPage + pages - 1) % pages;
        if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) BoardPage = (BoardPage + 1) % pages;
        if (k.downArrowKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame) BoardOpen = false;
    }
}
