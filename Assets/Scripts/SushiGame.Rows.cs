using System.Collections.Generic;
using UnityEngine;

// 流れてくるネタ・重ね皿・わさび・醤油と、「出しても避けられるか」の確認。
public partial class SushiGame
{
    public class Obstacle
    {
        public Transform t;
        public int lane;
        public bool tall;   // 重ね皿（跳びこせない）
    }

    public class Item
    {
        public Transform t;
        public int lane;
        public bool soy;    // true なら醤油、false ならわさび
        public bool used;   // もう踏んだ
    }

    public readonly List<Obstacle> Obstacles = new List<Obstacle>();
    public readonly List<Item> Goods = new List<Item>();

    // 見本は、難しさごとに作っておく
    Transform[][] templates;
    Transform[] towerTemplates;
    Transform wasabiTemplate, soyTemplate;
    float nextRow, nextWasabi, nextSoy;
    bool lastRowFull;
    readonly List<(int lane, bool tall)> row = new List<(int, bool)>();
    readonly Solver.World world = new Solver.World();

    void BuildTemplates()
    {
        // 流れてくるネタの見本を作っておき、あとはコピーして使う
        var holder = new GameObject("Templates").transform;
        holder.SetParent(transform, false);
        templates = new Transform[Difficulty.All.Length][];
        towerTemplates = new Transform[Difficulty.All.Length];
        for (int m = 0; m < Difficulty.All.Length; m++)
        {
            var d = Difficulty.All[m];
            templates[m] = new Transform[d.lineup.Length];
            for (int i = 0; i < d.lineup.Length; i++)
            {
                int c = i % (d.plates.Length / 2) * 2;
                templates[m][i] = MakePlate(holder, d.lineup[i], d.plates[c], d.plates[c + 1], 2, 0.74f, 38f);
                templates[m][i].gameObject.SetActive(false);
            }

            // 重ね皿のタワー
            var tower = new GameObject("Tower").transform;
            tower.SetParent(holder, false);
            for (int i = 0; i < 10; i++)
            {
                int c = i % (d.plates.Length / 2) * 2;
                var plate = Models.Plate(tower, d.plates[c], d.plates[c + 1]);
                plate.localScale = Vector3.one * 0.82f;
                plate.localPosition = new Vector3(Mathf.Sin(i * 2.3f) * 0.05f, i * 0.145f, Mathf.Cos(i * 1.7f) * 0.05f);
            }
            Merge.Children(tower);
            tower.gameObject.SetActive(false);
            towerTemplates[m] = tower;
        }

        wasabiTemplate = Items.Wasabi(holder);
        wasabiTemplate.gameObject.SetActive(false);
        soyTemplate = Items.Soy(holder);
        soyTemplate.gameObject.SetActive(false);
    }

    // 皿とお寿司を1組にする（count が 2 なら、2貫ならべる）
    static Transform MakePlate(Transform parent, string kind, Color color, Color accent, int count, float size, float yaw)
    {
        var root = new GameObject(kind).transform;
        root.SetParent(parent, false);
        var plate = Models.Plate(root, color, accent);
        plate.localScale = Vector3.one * 0.88f;
        var set = new GameObject("Food").transform;
        set.SetParent(root, false);
        set.localPosition = Vector3.up * 0.075f;
        set.localRotation = Quaternion.Euler(0f, yaw, 0f);
        for (int i = 0; i < count; i++)
        {
            var sushi = Models.Sushi(set, kind);
            sushi.localScale = Vector3.one * size;
            sushi.localPosition = new Vector3(0f, 0f, count == 1 ? 0f : (i * 2 - 1) * (kind == "ikura" || kind == "kappa" ? 0.25f : 0.23f));
        }
        Merge.Children(set);
        return root;
    }

    void ResetRows()
    {
        foreach (var i in Goods) Kill(i.t.gameObject);
        Goods.Clear();
        DebugClear();
        nextRow = 0f;
        nextWasabi = WasabiFirst;
        nextSoy = 0f;
        lastRowFull = false;
    }

    public void DebugItem(bool soy, int lane, float z) => AddItem(soy, lane, z);
    public void DebugRow(int lane, float z, bool tall)
    {
        if (tall) Add(towerTemplates[Mode], lane, z, true);
        else Add(templates[Mode][0], lane, z, false);
    }
    public void DebugClear()
    {
        foreach (var o in Obstacles) Kill(o.t.gameObject);
        Obstacles.Clear();
    }

    // ---- 「出しても避けられるか」の確認 ----
    // 今ある危険を全部集める
    Solver.World Snapshot()
    {
        world.Clear();
        world.now = Elapsed;
        foreach (var o in Obstacles)
        {
            var p = o.t.position;
            if (p.z > -1f) world.obstacles.Add(new Solver.Thing { x = p.x, z = p.z, tall = o.tall });
        }
        foreach (var i in Goods)
            if (i.soy && !i.used) world.soys.Add(new Solver.Thing { x = i.t.position.x, z = i.t.position.z });
        world.expressFrom = expressFrom;
        world.expressTo = expressTo;
        world.closed = brokenLane;
        world.closeFrom = brokenFrom;
        world.closeTo = brokenTo;
        SnapshotAttack(world);
        return world;
    }

    // 確認にかかった時間（テストで、ゲームが固まらないかを見る）
    public int GateCount { get; private set; }
    public double GateTotalMs { get; private set; }
    public double GateWorstMs { get; private set; }
    readonly System.Diagnostics.Stopwatch gateWatch = new System.Diagnostics.Stopwatch();

    bool Safe(Solver.World w)
    {
        gateWatch.Restart();
        bool safe = Solver.Search(w, CheckBody).safe;
        double ms = gateWatch.Elapsed.TotalMilliseconds;
        GateCount++;
        GateTotalMs += ms;
        GateWorstMs = System.Math.Max(GateWorstMs, ms);
        return safe;
    }

    // テスト用：今の位置から見える危険と、次の一手
    public Solver.World DebugWorld() => Snapshot();
    public Solver.Body DebugBody => CheckBody;

    // 確認に使うお寿司の状態。「避けた」の印は、いま出ている手にだけ有効（前の手の分は消す）
    Solver.Body CheckBody
    {
        get
        {
            var b = me;
            if (Hand != HandState.Warn && Hand != HandState.Strike && Hand != HandState.Hold) b.dodged = false;
            return b;
        }
    }

    // ---- 流れてくるネタ ----
    void Spawn(int lane, int index, float z) => Add(templates[Mode][index], lane, z, false);

    void Add(Transform template, int lane, float z, bool tall)
    {
        var t = Instantiate(template, transform);
        t.gameObject.SetActive(true);
        t.position = new Vector3(lane * Stage.LaneGap, 0f, z);
        Obstacles.Add(new Obstacle { t = t, lane = lane, tall = tall });
        if (z >= SpawnZ) { Settle(t); stage.Chef.Place(t, lane); }
    }

    // 板前さんの手から、レーンに降りてくる（高さは見た目だけ。遠くで降り終わるので、当たりには関係ない）
    static void Settle(Transform t)
    {
        var p = t.position;
        float up = Mathf.Clamp01((p.z - (SpawnZ - 2.2f)) / 2.2f);
        t.position = new Vector3(p.x, up * up * 0.75f, p.z);
    }

    // 流れてくるネタは、難しさごとの一覧（Difficulty.cs の lineup）から選ぶ
    int RandomKind() => random.Next(templates[Mode].Length);

    void SpawnRow()
    {
        float rush = Elapsed / RoundTime;
        float warmed = Tune.Warmed(Elapsed);
        float gap = Mathf.Lerp(Tune.rowStart, Tune.rowEnd, rush) * Mathf.Lerp(1.35f, 1f, warmed);

        // まず出したい列を考える
        row.Clear();
        // 停電中に届く列は、重ね皿も3皿ならびも出さない（奥が見えないので避けられなくなる）
        float arrive = Elapsed + SpawnZ / Speed;
        bool plain = arrive > darkFrom - 0.3f && arrive < darkTo + 0.3f;
        bool full = !plain && Elapsed >= Tune.fullRowAt && !lastRowFull && Chance(0.22f);
        if (full)
        {
            for (int lane = -1; lane <= 1; lane++) row.Add((lane, false));
        }
        else
        {
            int first = random.Next(3) - 1;
            // 初級のいちばん最初の皿は、はしに流す（まず見て分かるように）
            if (warmed <= 0.02f && first == 0) first = 1;
            row.Add((first, !plain && Elapsed >= Tune.towerAt && Chance(0.4f)));
            if (Chance(Mathf.Lerp(Tune.twoStart, Tune.twoEnd, rush) * warmed)) row.Add(((first + 2 + random.Next(2)) % 3 - 1, !plain && Elapsed >= Tune.towerAt && Chance(0.4f)));
        }

        // 避けられないときは、重ね皿をふつうの皿にする。それでもだめなら数を減らす
        while (row.Count > 0)
        {
            var w = Snapshot();
            foreach (var (lane, tall) in row) w.obstacles.Add(new Solver.Thing { x = lane * Stage.LaneGap, z = SpawnZ, tall = tall });
            if (Safe(w)) break;
            int tower = row.FindIndex(r => r.tall);
            if (tower >= 0) row[tower] = (row[tower].lane, false);
            else row.RemoveAt(row.Count - 1);
        }
        foreach (var (lane, tall) in row)
        {
            if (tall) Add(towerTemplates[Mode], lane, SpawnZ, true);
            else Spawn(lane, RandomKind(), SpawnZ);
        }

        lastRowFull = row.Count == 3;
        // 後半は3皿ならびがあるので、間を少し広めにする。最後はつめる
        float floor = Rush ? 0.46f : Elapsed >= RoundTime - 15f ? 0.52f : Elapsed >= Tune.fullRowAt ? 0.62f : 0f;
        gap = Mathf.Max(gap, lastRowFull ? Mathf.Max(floor, 0.72f) : floor);
        nextRow = gap * Speed;
        SpawnItems(SpawnZ + nextRow * 0.5f);
    }

    // ---- わさびと醤油（ネタの列と列の間に流れてくる） ----
    void SpawnItems(float z)
    {
        if (!HasWasabi && Elapsed >= nextWasabi)
        {
            AddItem(false, random.Next(3) - 1, z);
            nextWasabi = Elapsed + Tune.wasabiEvery + Range(0f, Tune.wasabiEvery * 0.5f);
        }
        else if (Elapsed >= Tune.soyAt && Elapsed >= nextSoy)
        {
            int lane = random.Next(3) - 1;
            var w = Snapshot();
            w.soys.Add(new Solver.Thing { x = lane * Stage.LaneGap, z = z });
            if (!Safe(w)) return;
            AddItem(true, lane, z);
            nextSoy = Elapsed + Tune.soyEvery + Range(0f, 3f);
        }
    }

    void AddItem(bool soy, int lane, float z)
    {
        var t = Instantiate(soy ? soyTemplate : wasabiTemplate, transform);
        t.position = new Vector3(lane * Stage.LaneGap, 0f, z);
        t.gameObject.SetActive(z <= SpawnZ);   // 板前さんが置くまでは見せない
        Goods.Add(new Item { t = t, lane = lane, soy = soy });
    }

    void TickItems(float dt, float speed, bool active)
    {
        for (int i = Goods.Count - 1; i >= 0; i--)
        {
            var item = Goods[i];
            item.t.position += Vector3.back * speed * dt;
            if (!item.t.gameObject.activeSelf && item.t.position.z <= SpawnZ)
            {
                item.t.gameObject.SetActive(true);
                stage.Chef.Place(item.t, item.lane);
            }
            Settle(item.t);
            var p = item.t.position;
            // 醤油はジャンプで飛びこえられる
            if (active && Now == State.Playing && !item.used
                && Mathf.Abs(p.z) < 0.75f && Mathf.Abs(p.x - heroPos.x) < 0.8f && heroPos.y < (item.soy ? 0.15f : 0.7f))
            {
                item.used = true;
                if (item.soy)
                {
                    me.slip = SlipSeconds;
                    shake = Mathf.Max(shake, 0.2f);
                    Say("ツルッ！ すべる！", 1.0f);
                }
                else
                {
                    HasWasabi = true;
                    Say("わさびゲット！ 手を1回撃退できる", 1.4f);
                    Kill(item.t.gameObject);
                    Goods.RemoveAt(i);
                    continue;
                }
            }
            if (p.z < -5f)
            {
                Kill(item.t.gameObject);
                Goods.RemoveAt(i);
            }
        }
    }

    void TickObstacles(float dt, float speed, bool active)
    {
        TickItems(dt, speed, active);
        for (int i = Obstacles.Count - 1; i >= 0; i--)
        {
            var o = Obstacles[i];
            o.t.position += Vector3.back * speed * dt;
            Settle(o.t);
            if (active && Now == State.Playing
                && Mathf.Abs(o.t.position.z) < 0.85f && Mathf.Abs(o.t.position.x - heroPos.x) < 0.85f
                && heroPos.y < (o.tall ? 1.6f : 0.55f))
                Knock("ぶつかったーー！", "レーンから落ちて、廃棄された");
            if (o.t.position.z < -5f)
            {
                Kill(o.t.gameObject);
                Obstacles.RemoveAt(i);
            }
        }

        // 新しい列は、今あるネタを動かしてから考える（位置がずれていると確認を間違える）
        if (active && Now == State.Playing)
        {
            nextRow -= speed * dt;
            if (nextRow <= 0f) SpawnRow();
        }
    }
}
