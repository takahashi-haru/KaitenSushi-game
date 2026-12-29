using System;
using System.Collections.Generic;
using UnityEngine;

// 先読み役。「今の位置から、生き残れる動きがあるか」を全部ためして調べる。
// 新しい仕掛けを出す前にこれで確かめるので、絶対に避けられない組み合わせは出ない。
public static class Solver
{
    public const float Step = 1f / 30f;   // 先読みで時間を進める細かさ

    // お寿司の状態
    public struct Body
    {
        public int lane;
        public float x, y, vy, slip, jumpedAt;
        public bool dodged;   // いまの手はもう避けた
    }

    public struct Thing { public float x, z; public bool tall; }           // 流れてくるネタ・醤油
    public struct Grab                                                     // 手
    {
        public float at, end;                  // つかむ瞬間と、引っこむ時刻
        public bool left, right;               // 左から・右から
        public float leftEdge, rightEdge;      // 左の手は x がこれより小さい所、右の手は大きい所にとどく
        public bool Covers(float x) => (left && x < leftEdge) || (right && x > rightEdge);
    }
    public struct Stab { public float from, to, x; }                       // 箸

    // 今わかっている危険を全部まとめたもの
    public class World
    {
        public float now;
        public readonly List<Thing> obstacles = new List<Thing>();
        public readonly List<Thing> soys = new List<Thing>();
        public readonly List<Grab> grabs = new List<Grab>();
        public readonly List<Stab> stabs = new List<Stab>();
        public int closed;                     // 故障するレーン（-1 か 1。0 はなし）
        public float closeFrom, closeTo;
        public float expressFrom, expressTo;

        public void Clear()
        {
            obstacles.Clear();
            soys.Clear();
            grabs.Clear();
            stabs.Clear();
        }
    }

    public struct Answer
    {
        public bool safe;      // 生き残る動きがある
        public int move;       // そのときの最初の動き
        public bool jump;
    }

    // お寿司を dt 秒動かす。ゲーム本体と先読みで同じ計算を使う
    public static void Move(ref Body b, int move, bool jump, float dt, float time, int closed)
    {
        if (move != 0)
        {
            // 醤油で滑っている間は、動くと端まで行ってしまう
            int target = b.slip > 0f ? Math.Sign(move) : Mathf.Clamp(b.lane + move, -1, 1);
            if (closed != 0 && target == closed) target = b.slip > 0f ? 0 : b.lane; // 故障中のレーンには入れない
            b.lane = target;
        }
        b.x = Mathf.MoveTowards(b.x, b.lane * Stage.LaneGap, SushiGame.SideSpeed * dt);
        if (jump && b.y <= 0f)
        {
            b.vy = SushiGame.JumpPower;
            b.jumpedAt = time;
        }
        // 刻みの細かさが違っても同じ高さになる式で動かす
        if (b.y > 0f || b.vy > 0f)
        {
            b.y += b.vy * dt - 0.5f * SushiGame.Gravity * dt * dt;
            b.vy -= SushiGame.Gravity * dt;
            if (b.y <= 0f) b.y = b.vy = 0f;
        }
    }

    struct Node { public Body body; public int first, move; public bool jump; }

    static readonly Stack<Node> open = new Stack<Node>();
    static readonly HashSet<long> seen = new HashSet<long>();
    static readonly float[] travel = new float[160];
    static readonly (int move, bool jump)[] Actions = { (0, false), (-1, false), (1, false), (0, true), (-1, true), (1, true) };
    static bool strict;

    // react 秒は反応できないものとして、hold こま（1こま = 1/30秒）ごとに操作を選ぶ。
    // 生き残れる道が1本見つかったら、そこで打ち切る。
    // careful を true にすると、当たりを大きめに調べて、人が操作できる余裕があるかを確かめる
    public static Answer Search(World w, Body start, float react = 0.2f, int hold = 4, bool careful = true, float limit = 3.6f)
    {
        strict = careful;
        // どこまで先を見るか（今ある危険が全部通りすぎるまで）
        float need = 0.3f, far = 0f;
        foreach (var o in w.obstacles) far = Mathf.Max(far, o.z + 1f);
        foreach (var g in w.grabs) need = Mathf.Max(need, g.end - w.now + 0.1f);
        foreach (var s in w.stabs) need = Mathf.Max(need, s.to - w.now + 0.1f);
        if (w.closed != 0 && w.closeFrom > w.now) need = Mathf.Max(need, w.closeFrom - w.now + 0.2f);
        int steps = Mathf.CeilToInt(Mathf.Min(need, limit) / Step);
        int most = Mathf.Min(travel.Length, Mathf.CeilToInt(limit / Step));

        // いちばん遠い皿が通りすぎるまで見る。今の速さで割って決めると、
        // 急行レーンが終わって遅くなったときに足りず、その先の皿を見落とす
        float run = 0f;
        for (int i = 0; i < most && (i < steps || run < far); i++)
        {
            steps = Mathf.Max(steps, i + 1);
            // ゲームは 1/60 秒ごとに進むので、半分ずつ足す。
            // （まとめて足すと、急行レーンが始まる・終わる瞬間に、皿の位置が最大 0.15 ほどずれる）
            run += SushiGame.SpeedAt(w.now + (i + 0.5f) * Step, w.expressFrom, w.expressTo) * Step * 0.5f;
            run += SushiGame.SpeedAt(w.now + (i + 1) * Step, w.expressFrom, w.expressTo) * Step * 0.5f;
            travel[i] = run;
        }

        open.Clear();
        seen.Clear();
        open.Push(new Node { body = start });
        var deepest = new Node { body = start };   // 道がないときに、いちばん長く生きられた所
        while (open.Count > 0)
        {
            var node = open.Pop();
            if (node.first >= steps) return new Answer { safe = true, move = node.move, jump = node.jump };
            if (node.first > deepest.first) deepest = node;
            bool canAct = node.first * Step >= react;
            // 何もしない動きを先に試したいので、逆の順に積む
            for (int a = (canAct ? Actions.Length : 1) - 1; a >= 0; a--)
            {
                var (move, jump) = Actions[a];
                if (jump && node.body.y > 0f) continue;
                var b = node.body;
                bool dead = false;
                for (int k = 0; k < hold && node.first + k < steps && !dead; k++)
                    dead = !Live(w, ref b, k == 0 ? move : 0, k == 0 && jump, node.first + k);
                if (dead) continue;

                long key = b.lane + 1;
                key = key * 64 + (int)((b.x + 2f) * 10f);
                key = key * 64 + (int)(b.y * 16f);
                key = key * 128 + (int)((b.vy + 24f) * 2f);
                key = key * 4 + (b.slip > 0f ? 2 : 0) + (b.dodged ? 1 : 0);
                key = key * 256 + node.first / hold;
                if (!seen.Add(key)) continue;

                var next = new Node { body = b, first = node.first + hold, move = node.move, jump = node.jump };
                if (node.first == 0) { next.move = move; next.jump = jump; }
                open.Push(next);
            }
        }
        return new Answer { safe = false, move = deepest.move, jump = deepest.jump };
    }

    // 1こま進めて、生きていれば true。ゲーム本体より少し厳しめに当たりを調べて、余裕を持たせる
    static bool Live(World w, ref Body b, int move, bool jump, int i)
    {
        float t = w.now + (i + 1) * Step;
        // レーンが閉まっているかは、ゲームと同じ「次の 1/60 秒」の時刻で決める
        float press = t - Step * 0.5f;
        int closed = w.closed != 0 && press >= w.closeFrom && press < w.closeTo ? w.closed : 0;
        // ゲームと同じように、滑る時間は 1/60 秒減らしてから動かす
        b.slip = Mathf.Max(0f, b.slip - Step * 0.5f);
        float fromX = b.x, fromY = b.y;
        Move(ref b, move, jump, Step, t - Step, closed);
        b.slip = Mathf.Max(0f, b.slip - Step * 0.5f);
        // ゲームは 1/60 秒ごとに動くので、こまの真ん中でも当たりを調べる（すり抜けの見落としを防ぐ）
        float midX = (fromX + b.x) * 0.5f, midY = (fromY + b.y) * 0.5f;

        float zm = strict ? 1.05f : 0.93f, xm = strict ? 0.91f : 0.87f;
        float low = strict ? 0.70f : 0.60f, high = strict ? 1.70f : 1.64f;
        float d = travel[i], midD = ((i > 0 ? travel[i - 1] : 0f) + d) * 0.5f;
        foreach (var o in w.obstacles)
        {
            float z = o.z - d, midZ = o.z - midD, top = o.tall ? high : low;
            if (z > -zm && z < zm && Mathf.Abs(o.x - b.x) < xm && b.y < top) return false;
            if (midZ > -zm && midZ < zm && Mathf.Abs(o.x - midX) < xm && midY < top) return false;
        }
        foreach (var o in w.soys)
        {
            float z = o.z - d;
            if (z > -0.85f && z < 0.85f && Mathf.Abs(o.x - b.x) < 0.82f && b.y < 0.16f) b.slip = SushiGame.SlipSeconds;
        }
        float early = SushiGame.JustEarly - (strict ? 0.07f : 0.03f), late = SushiGame.JustLate - (strict ? 0.05f : 0.03f);
        foreach (var g in w.grabs)
        {
            if (b.dodged || t < g.at || t > g.end + Step || (!g.Covers(b.x) && !g.Covers(midX))) continue;
            if (b.y > 0f && b.jumpedAt >= g.at - early && b.jumpedAt <= g.at + late) b.dodged = true;
            else if (t >= g.at + late) return false;
        }
        float pad = strict ? 0.06f : 0f;
        foreach (var s in w.stabs)
            if (t >= s.from - pad && t <= s.to + pad
                && Mathf.Min(Mathf.Abs(b.x - s.x), Mathf.Abs(midX - s.x)) < (strict ? 0.90f : 0.84f)) return false;
        // 閉まる瞬間の見落としがないように、1こま前から「いてはいけない」と考える
        if (w.closed != 0 && t >= w.closeFrom - Step && t < w.closeTo && Mathf.Abs(b.x - w.closed * Stage.LaneGap) < 0.7f) return false;
        return true;
    }
}
