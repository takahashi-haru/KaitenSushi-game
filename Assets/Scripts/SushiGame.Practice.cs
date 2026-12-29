using UnityEngine;

// 練習：後半の速いところから始める。本番と同じ速さと仕掛けで、記録・ランキング・ごほうび・クリアの演出は付かない。
public partial class SushiGame
{
    const int PracticeSteps = 3;                 // 始める場所の数（閉店の45秒前・30秒前・15秒前）
    int practiceStep;                            // 0 は練習なし

    public bool Practice => practiceStep > 0;
    // 何秒から始めるか（高級なら 45・60・75 秒）
    public float PracticeFrom => Practice ? RoundTime - 15f * (PracticeSteps + 1 - practiceStep) : 0f;

    // 練習で閉店まで行った：海へ帰る演出は出さず、すぐに結果を出す（演出は、0秒から最後まで生き残った人だけ）
    public bool PracticeEnd => Now == State.Clear && Practice && !Preview;
    // 閉店してから、結果のカードが出るまでの秒数
    public float ResultAt => PracticeEnd ? 1.3f : CardAt;

    // 練習の終わり：レーンがゆっくり止まり、お寿司はその場に残る
    void TickPracticeEnd(float dt)
    {
        stage.Tick(dt, Mathf.Lerp(Speed, 0f, StateTime / 1.2f));
        heroPos.y = Mathf.MoveTowards(heroPos.y, 0f, 6f * dt);
        hero.position = heroPos;
        body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
        body.localScale = Vector3.one;
        PlaceCamera(dt);
    }

    // タイトルの「練習」を押すたびに、なし → 45秒前 → 30秒前 → 15秒前 → なし と変わる
    public void NextPractice() => practiceStep = (practiceStep + 1) % (PracticeSteps + 1);

    // 開店した直後に呼ぶ。時間を先に進め、通りすぎた段階の帯やことばは出さない
    void SkipToPractice()
    {
        if (!Practice) return;
        Elapsed = PracticeFrom;
        Level = RankTable.IndexOf(Elapsed);
        stage.SetMood(Level);
        while (captionStep < Lines.Length && Lines[captionStep].at <= Elapsed) captionStep++;
        Say("練習！ " + PracticeFrom.ToString("0") + "秒から", 1.8f);
    }
}
