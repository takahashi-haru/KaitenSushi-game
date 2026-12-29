using System.Collections.Generic;
using UnityEngine;

// 90秒クリアの演出で使う、夕日の海と生き物（マグロ・鮭・ひよこ）。
public class Sea
{
    public static readonly Vector3 Origin = new Vector3(0f, 120f, 0f); // 海を作る場所（店のずっと上）

    Transform root, fish;
    Transform[] creatures, tails;                  // SeaCreature の順（ひよこ・鮭・マグロ）
    readonly Transform[] wings = new Transform[2];
    SeaCreature chosen = SeaCreature.Tuna;
    Mesh water;
    Vector3[] rest, verts;
    Vector2[] uvRest, uv;
    readonly List<Transform> drops = new List<Transform>();
    readonly List<Vector3> speeds = new List<Vector3>();
    readonly List<float> lives = new List<float>();
    int nextDrop;

    public Transform Fish => fish;

    public void Build(Transform parent)
    {
        root = new GameObject("Sea").transform;
        root.SetParent(parent, false);
        root.localPosition = Origin;

        // 夕焼けの空（下ほど明るいオレンジ、上ほど紫）
        var sky = Art.Paint(8, 256, (u, v) =>
        {
            var low = new Color(1f, 0.62f, 0.22f);
            var mid = new Color(0.96f, 0.36f, 0.34f);
            var high = new Color(0.16f, 0.10f, 0.34f);
            var c = v < 0.3f ? Color.Lerp(low, mid, v / 0.3f) : Color.Lerp(mid, high, (v - 0.3f) / 0.7f);
            c.a = 1f;
            return c;
        }, false);
        Board("Sky", Art.Fade(Color.white, sky), new Vector3(0f, 26f, 90f), new Vector2(120f, 30f));
        Board("Halo", Art.Fade(new Color(1f, 0.75f, 0.35f, 0.75f), Art.Blob(0.05f)), new Vector3(0f, 3f, 89f), new Vector2(26f, 16f));
        Board("Sun", Art.Fade(new Color(1f, 0.93f, 0.62f, 1f), Art.Blob(0.9f)), new Vector3(0f, 2.6f, 88f), new Vector2(7f, 7f));
        var cloud = Art.Fade(new Color(1f, 0.55f, 0.45f, 0.55f), Art.Blob(0.1f));
        var rnd = new System.Random(5);
        for (int i = 0; i < 14; i++)
            Board("Cloud", cloud, new Vector3(rnd.Next(-55, 55), 8f + rnd.Next(0, 16), 87f - i * 0.1f), new Vector2(6f + rnd.Next(0, 9), 0.7f + rnd.Next(0, 10) * 0.1f));

        // 海。点を上下に動かして波にする
        const int cols = 90, rows = 90;
        rest = new Vector3[(cols + 1) * (rows + 1)];
        uvRest = new Vector2[rest.Length];
        var tris = new List<int>();
        for (int i = 0; i <= rows; i++)
        {
            float z = -8f + 98f * Mathf.Pow((float)i / rows, 1.6f);
            for (int j = 0; j <= cols; j++)
            {
                int n = i * (cols + 1) + j;
                rest[n] = new Vector3(-60f + 120f * j / cols, 0f, z);
                uvRest[n] = new Vector2((float)j / cols, (z + 8f) / 98f);
            }
        }
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                int a = i * (cols + 1) + j, b = a + cols + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        verts = (Vector3[])rest.Clone();
        water = new Mesh();
        water.MarkDynamic();
        water.vertices = verts;
        water.triangles = tris.ToArray();
        uv = (Vector2[])uvRest.Clone();
        water.uv = uv;
        water.bounds = new Bounds(new Vector3(0f, 0f, 40f), new Vector3(130f, 6f, 110f));
        // 水の色は絵でぬる（手前は深い青紫、遠くは夕焼けを映してオレンジ）。夕日の道と波のすじもここに描く
        var surface = Art.Paint(1024, 1024, (u, v) =>
        {
            float x = (u - 0.5f) * 120f, z = -8f + 98f * v;
            float far = Mathf.Clamp01((z - 3f) / 70f);
            var near = new Color(0.05f, 0.07f, 0.20f);
            var middle = new Color(0.27f, 0.13f, 0.34f);
            var horizon = new Color(0.93f, 0.44f, 0.30f);
            float k = Mathf.Pow(far, 0.55f);
            var c = k < 0.55f ? Color.Lerp(near, middle, k / 0.55f) : Color.Lerp(middle, horizon, (k - 0.55f) / 0.45f);
            float wave = Mathf.PerlinNoise(x * 0.55f + 40f, z * 1.9f + 10f);
            c = Color.Lerp(c, new Color(0.95f, 0.50f, 0.45f), Mathf.Clamp01((wave - 0.56f) * 3.2f) * (0.35f + far * 0.3f));
            c = Color.Lerp(c, new Color(0.02f, 0.03f, 0.12f), Mathf.Clamp01((0.44f - wave) * 3f) * (0.7f - far * 0.5f));
            float column = Mathf.Clamp01(1f - Mathf.Abs(x) / (1.1f + Mathf.Max(0f, z) * 0.075f));
            float glint = Mathf.Clamp01((Mathf.PerlinNoise(x * 1.6f + 7f, z * 3.1f) - 0.46f) * 5f);
            c = Color.Lerp(c, new Color(1f, 0.55f, 0.22f), column * 0.45f);
            c = Color.Lerp(c, new Color(1f, 0.88f, 0.48f), Mathf.Clamp01(column * 1.6f) * glint);
            c.a = 1f;
            return c;
        }, false);
        Art.Part(root, "Water", water, Art.Fade(Color.white, surface), Vector3.zero, null, null, false);

        // 水しぶき
        var drop = MeshFactory.Superellipsoid(Vector3.one * 0.075f, 1f, 1f, 8, 12);
        var foam = Art.Glow(new Color(0.9f, 0.95f, 1f), new Color(0.55f, 0.50f, 0.50f));
        for (int i = 0; i < 90; i++)
        {
            var d = Art.Part(root, "Drop", drop, foam, Vector3.zero, null, null, false).transform;
            d.gameObject.SetActive(false);
            drops.Add(d);
            speeds.Add(Vector3.zero);
            lives.Add(0f);
        }

        creatures = new Transform[3];
        tails = new Transform[3];
        BuildChick();
        BuildFish(SeaCreature.Salmon);
        BuildFish(SeaCreature.Tuna);
        Choose(chosen);
        root.gameObject.SetActive(false);
    }

    // カメラのほう（-Z）を向いた板
    void Board(string name, Material mat, Vector3 pos, Vector2 half) =>
        Art.Part(root, name, MeshFactory.Quad(), mat, pos, Quaternion.Euler(-90f, 0f, 0f), new Vector3(half.x, 1f, half.y), false);

    // 出す生き物を決める
    public void Choose(SeaCreature kind)
    {
        chosen = kind;
        for (int i = 0; i < creatures.Length; i++) creatures[i].gameObject.SetActive(false);
        fish = creatures[(int)kind];
    }

    // ひよこ。くちばしが +X を向く
    void BuildChick()
    {
        var chick = new GameObject("Chick").transform;
        chick.SetParent(root, false);
        creatures[(int)SeaCreature.Chick] = chick;

        var down = Art.Lit(new Color(1f, 0.84f, 0.16f), 0.35f);
        var deep = Art.Lit(new Color(0.98f, 0.70f, 0.08f), 0.35f);
        var orange = Art.Lit(new Color(1f, 0.45f, 0.05f), 0.7f);
        var black = Art.Lit(new Color(0.02f, 0.02f, 0.03f), 0.95f);
        var white = Art.Glow(Color.white, new Color(0.8f, 0.8f, 0.8f));
        var ball = MeshFactory.Superellipsoid(Vector3.one, 1f, 1f, 20, 32);
        void Ball(Transform parent, Material mat, Vector3 at, Vector3 size) => Art.Part(parent, "Ball", ball, mat, at, null, size);

        Ball(chick, down, Vector3.zero, new Vector3(0.52f, 0.42f, 0.44f));
        Ball(chick, down, new Vector3(0.30f, 0.46f, 0f), Vector3.one * 0.33f);
        Ball(chick, deep, new Vector3(-0.48f, 0.12f, 0f), new Vector3(0.18f, 0.12f, 0.16f));
        Ball(chick, orange, new Vector3(0.66f, 0.43f, 0f), new Vector3(0.14f, 0.07f, 0.11f));
        Ball(chick, deep, new Vector3(0.30f, 0.82f, 0f), new Vector3(0.05f, 0.10f, 0.04f));
        for (int s = -1; s <= 1; s += 2)
        {
            Ball(chick, black, new Vector3(0.55f, 0.55f, 0.17f * s), Vector3.one * 0.065f);
            Ball(chick, white, new Vector3(0.60f, 0.58f, 0.18f * s), Vector3.one * 0.022f);
            var wing = new GameObject("Wing").transform;
            wing.SetParent(chick, false);
            wing.localPosition = new Vector3(-0.02f, 0.14f, 0.40f * s);
            Ball(wing, deep, new Vector3(-0.08f, -0.06f, 0.05f * s), new Vector3(0.30f, 0.17f, 0.09f));
            wings[s < 0 ? 0 : 1] = wing;
        }
        chick.localScale = Vector3.one * 1.35f;
    }

    // 魚（マグロと鮭）。頭が +X を向く
    void BuildFish(SeaCreature kind)
    {
        bool salmonFish = kind == SeaCreature.Salmon;
        var fish = new GameObject(salmonFish ? "Salmon" : "Tuna").transform;
        fish.SetParent(root, false);
        creatures[(int)kind] = fish;
        var body = new GameObject("Body").transform;
        body.SetParent(fish, false);

        // マグロは背中が濃い青で、おなかは銀色。鮭は背中が深い緑で、横がうすい桃色
        var skin = Art.Paint(256, 8, (u, v) =>
        {
            float back = 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI * 2f); // 0 がおなか、1 が背中
            var belly = new Color(0.86f, 0.89f, 0.92f);
            var side = salmonFish ? new Color(0.92f, 0.56f, 0.52f) : new Color(0.38f, 0.52f, 0.68f);
            var navy = salmonFish ? new Color(0.10f, 0.26f, 0.24f) : new Color(0.04f, 0.09f, 0.24f);
            var c = back < 0.5f ? Color.Lerp(belly, side, Mathf.SmoothStep(0f, 1f, (back - 0.25f) / 0.25f))
                : Color.Lerp(side, navy, Mathf.SmoothStep(0f, 1f, (back - 0.5f) / 0.22f));
            // 鮭には、背中に黒い点
            if (salmonFish && back > 0.62f && Mathf.PerlinNoise(u * 60f, v * 7f) > 0.66f) c = new Color(0.02f, 0.04f, 0.05f);
            c.a = 1f;
            return c;
        }, false);
        var shape = MeshFactory.Lathe(new[]
        {
            new Vector2(0.04f, -1.02f), new Vector2(0.075f, -0.84f), new Vector2(0.17f, -0.60f), new Vector2(0.30f, -0.28f),
            new Vector2(0.385f, 0.12f), new Vector2(0.375f, 0.46f), new Vector2(0.29f, 0.78f), new Vector2(0.16f, 1.02f), new Vector2(0f, 1.16f),
        }, 48);
        // 作った形を横にたおして、厚みをうすくする（曲がりの角度 0 がおなか側になる）
        var hull = Art.Part(body, "Hull", shape, Art.Lit(Color.white, 0.82f, skin, 0.45f), Vector3.zero, Quaternion.Euler(0f, 0f, -90f));
        var holder = new GameObject("Flat").transform;
        holder.SetParent(body, false);
        holder.localScale = new Vector3(1f, 1f, 0.62f);
        hull.transform.SetParent(holder, false);

        var navyMat = Art.Lit(salmonFish ? new Color(0.18f, 0.28f, 0.26f) : new Color(0.05f, 0.09f, 0.22f), 0.7f, null, 0.3f);
        var yellow = Art.Lit(new Color(1f, 0.80f, 0.12f), 0.7f);

        // 尾びれ（三日月の形）
        var tail = new GameObject("Tail").transform;
        tail.SetParent(body, false);
        tails[(int)kind] = tail;
        tail.localPosition = new Vector3(-0.98f, 0f, 0f);
        Fin(tail, navyMat, new Vector2(-0.10f, 0f), new Vector2(0.06f, 0.07f), new Vector2(-0.16f, 0.30f), new Vector2(-0.48f, 0.58f),
            new Vector2(-0.24f, 0.16f), new Vector2(-0.20f, 0f), new Vector2(-0.24f, -0.16f), new Vector2(-0.48f, -0.58f), new Vector2(-0.16f, -0.30f), new Vector2(0.06f, -0.07f));
        // 背びれと腹びれ
        Fin(body, navyMat, new Vector2(0.15f, 0.36f), new Vector2(0.45f, 0.35f), new Vector2(0.10f, 0.72f), new Vector2(0.14f, 0.46f));
        Fin(body, navyMat, new Vector2(-0.20f, 0.30f), new Vector2(0.02f, 0.34f), new Vector2(-0.42f, 0.62f), new Vector2(-0.18f, 0.36f));
        Fin(body, navyMat, new Vector2(-0.16f, -0.30f), new Vector2(0.02f, -0.34f), new Vector2(-0.38f, -0.58f), new Vector2(-0.16f, -0.36f));
        // 尾の近くの黄色い小さなひれ（マグロだけ）
        for (int i = 0; i < (salmonFish ? 0 : 4); i++)
        {
            float x = -0.50f - i * 0.11f, r = 0.21f - i * 0.034f;
            Fin(body, yellow, new Vector2(x, r), new Vector2(x + 0.06f, r + 0.005f), new Vector2(x - 0.05f, r + 0.11f));
            Fin(body, yellow, new Vector2(x, -r), new Vector2(x + 0.06f, -r - 0.005f), new Vector2(x - 0.05f, -r - 0.11f));
        }

        // 胸びれと目（左右）
        var white = Art.Lit(new Color(0.96f, 0.95f, 0.88f), 0.9f);
        var black = Art.Lit(new Color(0.02f, 0.02f, 0.03f), 0.95f);
        var eye = MeshFactory.Superellipsoid(Vector3.one * 0.075f, 1f, 1f, 12, 20);
        var pupil = MeshFactory.Superellipsoid(Vector3.one * 0.046f, 1f, 1f, 10, 16);
        for (int s = -1; s <= 1; s += 2)
        {
            var side = new GameObject("Pectoral").transform;
            side.SetParent(body, false);
            side.localPosition = new Vector3(0.36f, -0.06f, 0.235f * s);
            side.localRotation = Quaternion.Euler(-18f * s, 14f * s, 0f);
            Fin(side, navyMat, new Vector2(0.04f, 0.05f), new Vector2(0.06f, -0.05f), new Vector2(-0.46f, -0.20f), new Vector2(-0.14f, 0.02f));
            var at = new Vector3(0.82f, 0.07f, 0.158f * s);
            Art.Part(body, "Eye", eye, white, at, null, new Vector3(1f, 1f, 0.5f));
            Art.Part(body, "Pupil", pupil, black, at + new Vector3(0.008f, 0f, 0.032f * s), null, new Vector3(1f, 1f, 0.55f));
        }
        fish.localScale = Vector3.one * 1.25f;
    }

    // うすい板のひれ。表と裏の両方を作る
    static void Fin(Transform parent, Material mat, params Vector2[] points)
    {
        var center = Vector2.zero;
        foreach (var p in points) center += p / points.Length;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Length];
            foreach (var face in new[] { new[] { center, a, b }, new[] { center, b, a } })
            {
                foreach (var p in face)
                {
                    tris.Add(verts.Count);
                    verts.Add(new Vector3(p.x, p.y, 0f));
                }
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        Art.Part(parent, "Fin", mesh, mat, Vector3.zero);
    }

    public bool Shown => root.gameObject.activeSelf;

    public void Show(bool on)
    {
        root.gameObject.SetActive(on);
        if (on) return;
        fish.gameObject.SetActive(false);
        for (int i = 0; i < drops.Count; i++)
        {
            lives[i] = 0f;
            drops[i].gameObject.SetActive(false);
        }
    }

    // 水しぶきを上げる。at は海の中の位置（海の原点から）
    public void Splash(Vector3 at, float power)
    {
        var rnd = new System.Random(nextDrop * 31 + 7);
        float Next() => (float)rnd.NextDouble();
        for (int i = 0; i < 30; i++)
        {
            int n = nextDrop++ % drops.Count;
            float a = Next() * Mathf.PI * 2f, out_ = (0.4f + Next() * 2.2f) * power;
            drops[n].localPosition = at + new Vector3(Mathf.Cos(a) * 0.3f, 0.05f, Mathf.Sin(a) * 0.3f);
            drops[n].localScale = Vector3.one * (0.6f + Next() * 1.4f) * power;
            drops[n].gameObject.SetActive(true);
            speeds[n] = new Vector3(Mathf.Cos(a) * out_, (2.5f + Next() * 4.5f) * power, Mathf.Sin(a) * out_);
            lives[n] = 1.2f;
        }
    }

    // 魚は尾びれをふる。ひよこは羽をぱたぱたする
    public void Swim(float time)
    {
        if (chosen == SeaCreature.Chick)
        {
            float flap = Mathf.Abs(Mathf.Sin(time * 16f)) * 55f;
            for (int s = 0; s < 2; s++) wings[s].localRotation = Quaternion.Euler(s == 0 ? flap : -flap, 0f, 0f);
        }
        else tails[(int)chosen].localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 14f) * 24f, 0f);
    }

    public void Tick(float dt, float time)
    {
        for (int i = 0; i < verts.Length; i++)
        {
            var p = rest[i];
            p.y = Mathf.Sin(p.x * 0.55f + time * 1.7f) * 0.09f + Mathf.Sin(p.z * 0.9f - time * 2.3f) * 0.07f + Mathf.Sin((p.x + p.z) * 1.7f + time * 3f) * 0.025f;
            verts[i] = p;
            // 水の絵を少しゆらして、波が動いて見えるようにする
            uv[i] = uvRest[i] + new Vector2(Mathf.Sin(p.z * 1.3f + time * 1.5f) * 0.004f, Mathf.Sin(p.x * 0.7f + time * 2f) * 0.004f);
        }
        water.vertices = verts;
        water.uv = uv;

        for (int i = 0; i < drops.Count; i++)
        {
            if (lives[i] <= 0f) continue;
            lives[i] -= dt;
            speeds[i] += Vector3.down * 11f * dt;
            drops[i].localPosition += speeds[i] * dt;
            if (lives[i] <= 0f || drops[i].localPosition.y < -0.2f) drops[i].gameObject.SetActive(false);
        }
    }
}
