using UnityEngine;

// 店の出来事：急行レーン・停電・レーン故障。
public partial class SushiGame
{
    const float ExpressWarn = 1.2f, ExpressLength = 3f;   // 急行の予告と長さ（秒）
    const float DarkWarn = 2.0f, DarkLength = 3f;         // 停電の予告と長さ（秒）。予告中に出た列が停電中に届くので長めにする
    const float BreakWarn = 1.6f, BreakLength = 6f;       // 故障の予告と長さ（秒）

    const float DarkGap = 3f;      // 停電が明けてから、急行や故障が起きるまで空ける秒数
    const float DarkRest = 1f;     // 停電が明けてから、手や箸が出るまで空ける秒数

    float expressFrom, expressTo, nextExpress;
    float darkFrom, darkTo, nextDark;
    float brokenFrom, brokenTo, nextBreak;
    int brokenLane;           // 故障する（している）レーン。0 はなし
    Transform brokenCover;
    Material brokenMat;

    public bool ExpressComing => Elapsed >= expressFrom - ExpressWarn && Elapsed < expressFrom;
    public bool ExpressNow => Elapsed >= expressFrom && Elapsed < expressTo;
    public bool DarkComing => Elapsed >= darkFrom - DarkWarn && Elapsed < darkFrom;
    public float DarkWarnAge => Elapsed - (darkFrom - DarkWarn);   // 予告が始まってからの秒数
    public float Darkness => Now != State.Playing ? 0f
        : Mathf.Clamp01(Mathf.Min((Elapsed - darkFrom) / 0.15f, (darkTo - Elapsed) / 0.3f));
    // 停電の少し前から明けた直後までは、手や箸を出さない（暗くて見えないのに、重なると反応できない）
    bool DarkQuiet => Elapsed > darkFrom - 1.3f && Elapsed < darkTo + DarkRest;
    // テスト用：停電の前後に、ほかの仕掛けが重なっているか
    public bool DarkCrowded => Now == State.Playing && Elapsed >= darkFrom && Elapsed < darkTo + DarkRest
        && (Hand == HandState.Warn || Hand == HandState.Strike || Hand == HandState.Hold || ExpressComing || ExpressNow || brokenLane != 0);
    public int BrokenLane => brokenLane;
    public bool BreakComing => brokenLane != 0 && Elapsed < brokenFrom;
    int ClosedLane => brokenLane != 0 && Elapsed >= brokenFrom && Elapsed < brokenTo ? brokenLane : 0;

    void BuildEvents()
    {
        brokenMat = Art.Fade(new Color(0.1f, 0f, 0f, 0.8f), Art.Strip());
        brokenCover = Art.Part(transform, "Broken", MeshFactory.Quad(), brokenMat, Vector3.zero, null, null, false).transform;
    }

    void ResetEvents()
    {
        expressFrom = expressTo = darkFrom = darkTo = brokenFrom = brokenTo = -99f;
        nextExpress = Tune.expressAt;
        nextDark = Tune.darkAt;
        nextBreak = Tune.breakAt;
        brokenLane = 0;
        brokenCover.gameObject.SetActive(false);
        stage.SetDark(0f);
    }

    public void DebugExpress() { expressFrom = Elapsed + ExpressWarn; expressTo = expressFrom + ExpressLength; }
    public void DebugDark() { darkFrom = Elapsed + DarkWarn; darkTo = darkFrom + DarkLength; }
    public void DebugDarkNext() => nextDark = Elapsed;   // 予告のことばも出る
    public void DebugBreak(int lane) { brokenLane = lane; brokenFrom = Elapsed + BreakWarn; brokenTo = brokenFrom + BreakLength; }

    // テスト用：決まった時間に起きる出来事を止める（指定したものだけ撮るため）
    public void DebugCalm() => nextExpress = nextDark = nextBreak = 999f;

    void TickEvents()
    {
        // 急行レーン（停電とは重ねない）
        if (Elapsed >= nextExpress && Elapsed > darkTo)
        {
            float from = Elapsed + ExpressWarn;
            float length = Rush ? 5f : ExpressLength;
            var w = Snapshot();
            w.expressFrom = from;
            w.expressTo = from + length;
            if (Safe(w))
            {
                expressFrom = from;
                expressTo = from + length;
                nextExpress = expressTo + Range(8f, 13f);
                Say("ピンポーン♪ 急行レーン！", 1.2f);
            }
            else nextExpress = Elapsed + 0.4f;
        }

        // 停電（急行・故障・段階の帯とは重ねない。最後の10秒には始めない）
        if (Elapsed >= nextDark && Elapsed > expressTo && brokenLane == 0 && BannerAge > 2f && Elapsed < RoundTime - 10f)
        {
            darkFrom = Elapsed + DarkWarn;
            darkTo = darkFrom + (Rush ? 2.2f : DarkLength);
            nextDark = darkTo + Range(9f, 14f);
            if (Rush) nextDark = 99f;
            nextExpress = Mathf.Max(nextExpress, darkTo + DarkGap);
            nextBreak = Mathf.Max(nextBreak, darkTo + DarkGap);
            Say("停電！？", 1.4f);
        }

        // レーン故障（はしのレーンが1本止まる）
        if (brokenLane != 0 && Elapsed >= brokenTo)
        {
            brokenLane = 0;
            Say("レーン復旧！", 0.9f);
        }
        if (brokenLane == 0 && Elapsed >= nextBreak)
        {
            int lane = random.Next(2) == 0 ? -1 : 1;
            var w = Snapshot();
            w.closed = lane;
            w.closeFrom = Elapsed + BreakWarn;
            w.closeTo = w.closeFrom + BreakLength;
            if (Safe(w))
            {
                brokenLane = lane;
                brokenFrom = w.closeFrom;
                brokenTo = w.closeTo;
                nextBreak = brokenTo + Range(3f, 6f);
                Say(lane < 0 ? "左のレーンが故障する！" : "右のレーンが故障する！", 1.3f);
            }
            else nextBreak = Elapsed + 0.4f;
        }

        stage.SetDark(Darkness);
        ShowBroken();
        // 故障したレーンに残っていたら落ちる
        if (ClosedLane != 0 && Mathf.Abs(heroPos.x - ClosedLane * Stage.LaneGap) < 0.65f)
            Knock("レーンが壊れたーー！", "故障したレーンから落ちて、廃棄された");
    }

    void ShowBroken()
    {
        brokenCover.gameObject.SetActive(brokenLane != 0);
        if (brokenLane == 0) return;
        float blink = 0.5f + 0.5f * Mathf.Sin(Elapsed * 16f);
        brokenCover.position = new Vector3(brokenLane * Stage.LaneGap, 0.02f, 11f);
        brokenCover.localScale = new Vector3(0.66f, 1f, 14f);
        brokenMat.SetColor("_BaseColor", BreakComing ? new Color(0.9f, 0.05f, 0.02f, 0.2f + blink * 0.6f) : new Color(0.08f, 0.01f, 0.01f, 0.92f));
    }
}
