using UnityEngine;

// お客さんの攻撃：横からの手・3レーン全部の手・両手はさみうち・上からの箸。
public partial class SushiGame
{
    public enum HandState { Wait, Warn, Strike, Hold, Back, Spicy }
    public enum Attack { Hand, Sweep, Pincer, Chop }

    const float StrikeTime = 0.12f, HoldTime = 0.2f;

    public HandState Hand { get; private set; } = HandState.Wait;
    public Attack Kind { get; private set; }
    public int HandSide { get; private set; } = -1;
    public float HandReach { get; private set; }
    public int ChopLane { get; private set; }
    public int HandChanges { get; private set; }   // 手の向きが決まった回数（テスト用）
    public float GrabIn => grabAt - Elapsed;       // つかむまでの残り時間

    Transform hand, otherHand, strip, otherStrip, chopsticks, shadow;
    Material stripMat, shadowMat;
    float handTime, warnLength, grabAt, handTip;
    bool feint, dodged;
    Attack? forced;   // テスト用：次に出す攻撃

    const float HandSize = 0.85f;
    static readonly Vector3 GrabLocal = new Vector3(-0.28f, 0.37f, -0.44f) * HandSize; // 手の指先の場所

    void BuildAttacks()
    {
        hand = Models.Hand(transform);
        hand.localScale = Vector3.one * HandSize;
        otherHand = Models.Hand(transform);
        otherHand.localScale = Vector3.one * HandSize;

        stripMat = Art.Fade(new Color(1f, 0.1f, 0.05f, 0.6f), Art.Strip());
        strip = Art.Part(transform, "Warning", MeshFactory.Quad(), stripMat, Vector3.zero, null, null, false).transform;
        otherStrip = Art.Part(transform, "Warning2", MeshFactory.Quad(), stripMat, Vector3.zero, null, null, false).transform;

        chopsticks = Items.Chopsticks(transform);
        shadowMat = Art.Fade(new Color(0.55f, 0f, 0.05f, 0.9f), Art.Target());
        shadow = Art.Part(transform, "Shadow", MeshFactory.Quad(), shadowMat, Vector3.zero, null, null, false).transform;
    }

    void ResetAttacks()
    {
        Hand = HandState.Wait;
        Kind = Attack.Hand;
        handTime = Tune.gentle > 0f ? 7f : 3.2f;   // 初級は、皿に慣れてから最初の手が来る
        HandChanges = 0;
        grabAt = -9f;
        feint = dodged = false;
        forced = null;
        HideAttack();
    }

    void HideAttack()
    {
        hand.gameObject.SetActive(false);
        otherHand.gameObject.SetActive(false);
        strip.gameObject.SetActive(false);
        otherStrip.gameObject.SetActive(false);
        chopsticks.gameObject.SetActive(false);
        shadow.gameObject.SetActive(false);
    }

    // テスト用：次のこまで、この攻撃を出す
    public void DebugHand() => DebugAttack(Attack.Hand);
    public void DebugAttack(Attack kind)
    {
        HideAttack();
        Hand = HandState.Wait;
        handTime = 0f;
        forced = kind;
    }

    // テスト用：つかんでいる箸（手）の先と、お寿司の横のずれ
    public float GripGap => Mathf.Abs(hero.position.x - (Kind == Attack.Chop ? chopsticks.position.x : (hand.rotation * GrabLocal + hand.position).x));

    const float ChopReach = 0.55f;      // 箸の真ん中から、これより近いとつままれる
    const float GripTime = 0.12f;       // つかまってから、箸や手とお寿司がぴったり合うまでの秒数

    // その位置は、今の攻撃がとどく範囲か
    public bool Covered(float x) =>
        // 箸は細いので、横へ逃げかけて箸から外れていれば、つままれない（先読み役は 0.84 と広めに見ている）
        Kind == Attack.Chop ? Mathf.Abs(x - ChopLane * Stage.LaneGap) < ChopReach
        : Kind == Attack.Pincer ? Mathf.Abs(x) > 0.75f
        : HandSide < 0 ? x < HandReach + 0.65f : x > HandReach - 0.65f;

    // 先読み役に、攻撃の時間と範囲を教える
    static void AddAttack(Solver.World w, Attack kind, int side, float reach, int chopLane, float at)
    {
        if (kind == Attack.Chop)
        {
            w.stabs.Add(new Solver.Stab { from = at - 0.03f, to = at + HoldTime + 0.03f, x = chopLane * Stage.LaneGap });
            return;
        }
        var g = new Solver.Grab { at = at, end = at + HoldTime };
        if (kind == Attack.Pincer)
        {
            g.left = g.right = true;
            g.leftEdge = -0.75f;
            g.rightEdge = 0.75f;
        }
        else
        {
            g.left = side < 0;
            g.right = side > 0;
            g.leftEdge = reach + 0.65f;
            g.rightEdge = reach - 0.65f;
        }
        w.grabs.Add(g);
    }

    void SnapshotAttack(Solver.World w)
    {
        if (Hand == HandState.Warn || Hand == HandState.Strike || Hand == HandState.Hold)
            AddAttack(w, Kind, HandSide, HandReach, ChopLane, grabAt);
    }

    // 次の攻撃を選んで、避けられるなら始める
    bool TryAttack(Attack kind)
    {
        float rush = Elapsed / RoundTime;
        float warn = Mathf.Lerp(Tune.warnStart, Tune.warnEnd, rush);
        warn *= Mathf.Lerp(1.3f, 1f, Tune.Warmed(Elapsed));
        if (kind == Attack.Chop) warn += 0.08f;
        if (kind == Attack.Pincer) warn += 0.12f;

        // 手はお寿司に近い側から出る（3レーン全部の手は、反対のはしまで伸びる）
        int side = me.lane != 0 ? me.lane : random.Next(2) == 0 ? -1 : 1;
        float reach = kind == Attack.Sweep ? -side * Stage.LaneGap : me.lane * Stage.LaneGap;
        int chopLane = me.lane;
        float at = Elapsed + warn + StrikeTime;

        var w = Snapshot();
        AddAttack(w, kind, side, reach, chopLane, at);
        if (!Safe(w)) return false;

        Kind = kind;
        HandSide = side;
        HandReach = reach;
        ChopLane = chopLane;
        grabAt = at;
        warnLength = warn;
        Hand = HandState.Warn;
        feint = kind == Attack.Hand && Elapsed >= Tune.feintAt && Chance(0.4f);
        dodged = me.dodged = false;
        HandChanges++;
        handTip = HandSide * 7f;

        if (kind == Attack.Chop)
        {
            chopsticks.gameObject.SetActive(true);
            shadow.gameObject.SetActive(true);
            Say("箸だ！ 跳ぶな、よけろ！", 0.9f);
        }
        else
        {
            hand.gameObject.SetActive(true);
            strip.gameObject.SetActive(true);
            otherHand.gameObject.SetActive(kind == Attack.Pincer);
            otherStrip.gameObject.SetActive(kind == Attack.Pincer);
            Say(kind == Attack.Sweep ? "全部のレーン！ 跳べ！" : kind == Attack.Pincer ? "両側から！ 真ん中へ！" : side < 0 ? "左から手が！" : "右から手が！", 0.9f);
        }
        return true;
    }

    Attack PickAttack()
    {
        float r = (float)random.NextDouble();
        if (Elapsed >= Tune.chopAt && r < 0.30f) return Attack.Chop;
        if (Elapsed >= Tune.sweepAt && r >= 0.30f && r < 0.52f) return Attack.Sweep;
        // 醤油で滑っている間は真ん中に止まれないので、はさみうちは出さない
        if (Elapsed >= Tune.pincerAt && r >= 0.52f && r < 0.74f && me.slip <= 0f) return Attack.Pincer;
        return Attack.Hand;
    }

    float Rest() => Rush ? Tune.rushRest : Mathf.Lerp(Tune.restStart, Tune.restEnd, Elapsed / RoundTime);

    void PoseHand(Transform which, int side, float tip, float y)
    {
        var rot = Quaternion.Euler(0f, side < 0 ? -90f : 90f, 0f) * Quaternion.Euler(20f, 0f, 0f);
        which.SetPositionAndRotation(new Vector3(tip, y, 0f) - rot * GrabLocal, rot);
    }

    // 今の手（はさみうちなら両手）を置く。tip は指先の横の位置
    void PoseHands(float tip, float y)
    {
        if (Kind == Attack.Pincer)
        {
            PoseHand(hand, -1, -Mathf.Abs(tip), y);
            PoseHand(otherHand, 1, Mathf.Abs(tip), y);
        }
        else PoseHand(hand, HandSide, tip, y);
    }

    void PoseChopsticks(float height)
    {
        chopsticks.position = new Vector3(ChopLane * Stage.LaneGap, height, 0f);
    }

    void TickAttack(float dt)
    {
        handTime -= dt;
        switch (Hand)
        {
            case HandState.Wait:
                if (handTime > 0f) break;
                if (forced != null)
                {
                    var f = forced.Value;
                    if (TryAttack(f)) forced = null;
                    break;
                }
                if (DarkQuiet) { handTime = 0.1f; break; }
                var kind = PickAttack();
                if (!TryAttack(kind) && !(kind != Attack.Hand && TryAttack(Attack.Hand))) handTime = 0.2f;
                break;

            case HandState.Warn:
                if (feint && GrabIn - StrikeTime < warnLength * 0.55f && GrabIn - StrikeTime > 0.15f && Lane * -HandSide >= 0) Feint();
                float near = Kind == Attack.Pincer ? Stage.HalfWidth + 0.9f : HandSide * (Stage.HalfWidth + 0.9f);
                handTip = Mathf.Lerp(handTip, near, 1f - Mathf.Exp(-14f * dt));
                if (Kind == Attack.Chop) PoseChopsticks(2.9f + Mathf.Sin(Elapsed * 26f) * 0.12f);
                else PoseHands(handTip, 0.7f + Mathf.Sin(Elapsed * 30f) * 0.05f);
                if (GrabIn <= StrikeTime) Hand = HandState.Strike;
                break;

            case HandState.Strike:
                float p = 1f - Mathf.Clamp01(GrabIn / StrikeTime);
                if (Kind == Attack.Chop) PoseChopsticks(Mathf.Lerp(2.9f, 0f, p * p));
                else
                {
                    handTip = Mathf.MoveTowards(handTip, Kind == Attack.Pincer ? Stage.LaneGap : HandReach, 52f * dt);
                    PoseHands(handTip, 0.45f);
                }
                if (GrabIn <= 0f)
                {
                    Hand = HandState.Hold;
                    handTip = Kind == Attack.Pincer ? Stage.LaneGap : HandReach;
                    shake = Mathf.Max(shake, 0.3f);
                }
                break;

            case HandState.Hold:
                if (Kind == Attack.Chop) PoseChopsticks(0f);
                else PoseHands(handTip, 0.45f);
                CheckGrab();
                if (Now == State.Playing && Hand == HandState.Hold && Elapsed >= grabAt + HoldTime)
                {
                    Hand = HandState.Back;
                    handTime = 0.25f;
                    strip.gameObject.SetActive(false);
                    otherStrip.gameObject.SetActive(false);
                    shadow.gameObject.SetActive(false);
                }
                break;

            case HandState.Spicy:
                // ぶるぶる震えてから、あわてて引っこむ
                float shiver = handTime > 0.3f ? Mathf.Sin(Elapsed * 75f) * 0.22f : 0f;
                if (handTime <= 0.3f) handTip = Mathf.MoveTowards(handTip, Kind == Attack.Pincer ? 8f : HandSide * 8f, 34f * dt);
                PoseHands(handTip + shiver, 0.55f + Mathf.Abs(shiver) * 1.5f);
                if (handTime <= 0f) EndAttack();
                break;

            case HandState.Back:
                if (Kind == Attack.Chop) PoseChopsticks(Mathf.Lerp(3.6f, 0f, Mathf.Clamp01(handTime / 0.25f)));
                else
                {
                    handTip = Mathf.MoveTowards(handTip, Kind == Attack.Pincer ? 8f : HandSide * 8f, 30f * dt);
                    PoseHands(handTip, 0.6f);
                }
                if (handTime <= 0f) EndAttack();
                break;
        }
        ShowWarning();
    }

    void EndAttack()
    {
        Hand = HandState.Wait;
        handTime = Rest();
        HideAttack();
    }

    // フェイント：反対がわから出てくる（避けられるときだけ）
    void Feint()
    {
        feint = false;
        var w = Snapshot();
        w.grabs.Clear();
        AddAttack(w, Kind, -HandSide, me.lane * Stage.LaneGap, ChopLane, grabAt);
        if (!Safe(w)) return;
        HandSide = -HandSide;
        HandReach = me.lane * Stage.LaneGap;
        HandChanges++;
        handTip = HandSide * 5f;
        Say("フェイント！", 0.8f);
    }

    void CheckGrab()
    {
        if (Invincible || !Covered(heroPos.x)) return;
        if (Kind == Attack.Chop)
        {
            LossReason = "お客さんの箸につままれて、食べられた";
            shadow.gameObject.SetActive(false);
            Finish(State.Caught);
            Say("つままれたーー！", 1.4f);
            return;
        }
        if (dodged) return;
        // ドンピシャのジャンプなら、範囲の中でも避けられる
        if (heroPos.y > 0f && me.jumpedAt >= grabAt - JustEarly)
        {
            dodged = me.dodged = true;
            Say("ドンピシャ回避！", 0.9f);
            return;
        }
        if (Elapsed - grabAt < JustLate) return;
        if (!HasWasabi)
        {
            LossReason = "手につかまって、食べられた";
            Finish(State.Caught);
            strip.gameObject.SetActive(false);
            otherStrip.gameObject.SetActive(false);
            Say("つかまれたーー！", 1.4f);
            return;
        }
        // わさびで撃退
        HasWasabi = false;
        nextWasabi = Mathf.Max(nextWasabi, Elapsed + Tune.wasabiEvery);
        Hand = HandState.Spicy;
        handTime = 0.75f;
        shake = 0.6f;
        strip.gameObject.SetActive(false);
        otherStrip.gameObject.SetActive(false);
        Say("お客さん「辛っ！！」", 1.3f);
    }

    // とどく場所を帯や影で知らせる
    void ShowWarning()
    {
        float blink = 0.5f + 0.5f * Mathf.Sin(Elapsed * 30f);
        if (shadow.gameObject.activeSelf)
        {
            float shrink = Hand == HandState.Warn ? Mathf.Clamp01((GrabIn - StrikeTime) / warnLength) : 0f;
            shadow.position = new Vector3(ChopLane * Stage.LaneGap, 0.035f, 0f);
            shadow.localScale = Vector3.one * (0.62f + shrink * 0.45f);
            shadowMat.SetColor("_BaseColor", new Color(0.7f, 0f, 0.08f, 0.75f + blink * 0.25f));
        }
        if (!strip.gameObject.activeSelf) return;

        // 全部ふさぐ手は、黄色っぽく点滅して区別する
        stripMat.SetColor("_BaseColor", Kind == Attack.Sweep ? new Color(1f, 0.45f + blink * 0.45f, 0f, 0.65f + blink * 0.3f)
            : new Color(1f, 0.08f + blink * 0.2f, 0.04f, 0.45f + blink * 0.35f));
        if (Kind == Attack.Pincer)
        {
            Strip(strip, -Stage.HalfWidth, -0.75f);
            Strip(otherStrip, 0.75f, Stage.HalfWidth);
        }
        else Strip(strip, HandSide * Stage.HalfWidth, HandReach - HandSide * 0.65f);
    }

    static void Strip(Transform t, float from, float to)
    {
        t.position = new Vector3((from + to) * 0.5f, 0.03f, 0f);
        t.localScale = new Vector3(Mathf.Abs(to - from) * 0.5f, 1f, 0.72f);
    }

    void TickCaught(float dt)
    {
        // 横へ逃げかけてつかまると、箸や手とお寿司がずれる。離れたまま持ち上がらないように、まず合わせる
        float pull = Stage.LaneGap / GripTime * dt;
        if (Kind == Attack.Chop) heroPos.x = Mathf.MoveTowards(heroPos.x, ChopLane * Stage.LaneGap, pull);
        else handTip = Mathf.MoveTowards(handTip, Kind == Attack.Pincer ? Mathf.Abs(heroPos.x) : heroPos.x, pull * 2f);
        float x = heroPos.x;
        if (StateTime < 0.3f)
        {
            float s = Mathf.Sin(StateTime / 0.3f * Mathf.PI);
            body.localScale = new Vector3(1f + s * 0.12f, 1f - s * 0.18f, 1f + s * 0.1f);
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(StateTime * 70f) * 8f);
            heroPos.y = Mathf.Max(0f, heroPos.y - 4f * dt);
            hero.position = heroPos;
            if (Kind == Attack.Chop) PoseChopsticks(0f);
            else PoseHands(handTip, 0.45f);
            return;
        }
        float lift = (StateTime - 0.3f) * 1.6f;
        if (Kind == Attack.Chop)
        {
            PoseChopsticks(lift * 1.6f);
            hero.position = new Vector3(x, lift * 1.6f, 0f);
        }
        else
        {
            // つかんだ側の手が、お寿司を持ち上げて連れていく
            int side = Kind == Attack.Pincer ? (x < 0f ? -1 : 1) : HandSide;
            float carried = (StateTime - 0.3f) * 4.5f * side;
            PoseHand(Kind == Attack.Pincer && side > 0 ? otherHand : hand, side, x + carried, 0.45f + lift);
            hero.position = new Vector3(x + carried, lift, 0f);
        }
        if (StateTime > 1.0f) Finish(State.Eaten);
    }

    // しょうゆにつけて食べられる場面
    void TickEaten()
    {
        float t = StateTime;
        var at = Stage.SoySet + new Vector3(0f, 2.1f, -3.1f + Mathf.Min(t, 1.4f) * 0.25f);
        stage.Cam.transform.position = at;
        stage.Cam.transform.rotation = Quaternion.LookRotation(Stage.SoySet + new Vector3(0f, 0.55f, 0f) - at);
        stage.Cam.fieldOfView = 44f;

        float height = t < 0.35f ? 1f : t < 0.8f ? Mathf.SmoothStep(1f, 0f, (t - 0.35f) / 0.45f) : Mathf.SmoothStep(0f, 1.3f, (t - 0.95f) / 0.55f);
        var sushiAt = Stage.SoySet + new Vector3(0f, 0.08f + height * 0.9f, 0f);
        hero.position = sushiAt;
        hero.rotation = Quaternion.identity;
        body.localScale = Vector3.one * 1.15f;
        body.localRotation = Quaternion.Euler(0f, -40f, Mathf.Lerp(16f, 0f, height));

        HideAttack();
        if (Kind == Attack.Chop)
        {
            chopsticks.gameObject.SetActive(true);
            chopsticks.position = sushiAt + Vector3.up * 0.1f;
            return;
        }
        // 指は上からつまむ
        var rot = Quaternion.Euler(8f, 215f, 0f);
        hand.gameObject.SetActive(true);
        hand.SetPositionAndRotation(sushiAt + new Vector3(0f, 0.62f, 0f) - rot * GrabLocal, rot);
    }
}
