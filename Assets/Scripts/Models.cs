using System.Collections.Generic;
using UnityEngine;

// Blender で作った 3D モデル（Assets/Resources/Sushi）を読みこんで、材質を付ける。
// モデルを作り直すときは tools/make_models.py を実行する。
public static class Models
{
    public static readonly string[] Kinds =
    {
        "maguro", "bincho", "salmon", "aburi", "onion", "avocado", "hamachi", "ika", "engawa", "aji", "saba",
        "anago", "ebi", "akaebi", "tamago", "hokki", "akagai", "ebiten", "hamburg", "ikura", "kappa",
    };

    [System.Serializable]
    class MatData
    {
        public string key, tex, bump;
        public float r, g, b, smooth, inner;
    }

    [System.Serializable]
    class MatList { public MatData[] mats; }

    static Dictionary<string, Material> materials;
    static Dictionary<(Color, Color), Material> plateMaterials;

    static void Prepare()
    {
        if (materials != null && materials["rice"] != null && materials["otoro"] != null) return;
        materials = new Dictionary<string, Material>();
        var bumps = new Dictionary<string, Texture2D> { { "fiber", Art.FiberBump() }, { "grain", Art.GrainBump() }, { "score", Art.ScoreBump() } };
        var list = JsonUtility.FromJson<MatList>(Resources.Load<TextAsset>("Sushi/materials").text);
        foreach (var d in list.mats)
        {
            var tex = string.IsNullOrEmpty(d.tex) ? null : Resources.Load<Texture2D>("Sushi/Tex/" + d.tex);
            bumps.TryGetValue(d.bump ?? "", out var bump);
            materials[d.key] = Art.Food(new Color(d.r, d.g, d.b), d.smooth, tex, bump, d.inner);
        }
        materials["otoro"] = Art.Food(Color.white, 0.90f, Otoro(), bumps["fiber"], 0.12f);
    }

    // 大とろ：桃色の身に、白いさし（脂）をたくさん。ところどころに金箔
    static Texture2D Otoro()
    {
        return Art.Paint(512, 256, (u, v) =>
        {
            var c = Color.Lerp(new Color(0.90f, 0.38f, 0.42f), new Color(0.98f, 0.63f, 0.62f), Mathf.PerlinNoise(u * 4f, v * 4f));
            var fat = new Color(1f, 0.91f, 0.88f);
            // ゆるく曲がる、やわらかいすじ（まぐろより多い）
            float x = u * 11f + v * 1.2f + Mathf.PerlinNoise(u * 3f + 3f, v * 3f) * 0.9f;
            c = Color.Lerp(c, fat, Mathf.Clamp01((0.20f - Mathf.Abs(x - Mathf.Floor(x) - 0.5f)) * 6f) * 0.85f);
            // 細かい霜ふり
            float frost = Mathf.PerlinNoise(u * 55f + 9f, v * 26f);
            c = Color.Lerp(c, fat, Mathf.Clamp01((frost - 0.55f) * 3.5f) * 0.75f);
            // 金箔
            float leaf = Mathf.PerlinNoise(u * 15f + 11f, v * 9f + 2f);
            if (leaf > 0.68f)
                c = Color.Lerp(new Color(0.80f, 0.52f, 0.04f), new Color(1f, 0.92f, 0.45f), Mathf.PerlinNoise(u * 90f, v * 60f));
            c.a = 1f;
            return c;
        });
    }

    // モデルを1つ置いて、部品の名前に合った材質を付ける
    static Transform Load(Transform parent, string name)
    {
        Prepare();
        // 大とろは、まぐろの形を使う
        var model = name == "otoro" ? "maguro" : name;
        var go = Object.Instantiate(Resources.Load<GameObject>("Sushi/" + model), parent, false);
        go.name = name;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            // 部品の名前（"grain" など）が材質の名前。部品が1つだけのときは、ファイル名になる
            var key = r.gameObject.name.Split('.')[0];
            if (name == "otoro" && key == "maguro") key = "otoro";
            if (!materials.TryGetValue(key, out var m)) m = materials["rice"];
            var all = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < all.Length; i++) all[i] = m;
            r.sharedMaterials = all;
            // 米つぶは数が多いので、影は落とさない（上のネタと下の皿の影で足りる）
            if (key.StartsWith("grain") || key == "rice") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go.transform;
    }

    // お寿司1貫。下の面が原点で、長い向きが X
    public static Transform Sushi(Transform parent, string kind) => Load(parent, kind);

    // 客の手。指先は -Z を向き、腕は +Z のほうへ長く伸びる
    public static Transform Hand(Transform parent) => Load(parent, "hand");

    public static Transform Plate(Transform parent, Color rim, Color accent)
    {
        var root = new GameObject("Plate").transform;
        root.SetParent(parent, false);
        var side = new[]
        {
            new Vector2(0f, 0.075f), new Vector2(0.46f, 0.075f), new Vector2(0.54f, 0.092f), new Vector2(0.66f, 0.125f),
            new Vector2(0.72f, 0.14f), new Vector2(0.745f, 0.125f), new Vector2(0.71f, 0.098f), new Vector2(0.50f, 0.045f),
            new Vector2(0.44f, 0f), new Vector2(0f, 0f),
        };
        // 同じ色の皿は、材質を使い回す（まとめて描けるように）
        if (plateMaterials == null) plateMaterials = new Dictionary<(Color, Color), Material>();
        if (!plateMaterials.TryGetValue((rim, accent), out var mat) || mat == null)
            plateMaterials[(rim, accent)] = mat = Art.Lit(Color.white, 0.88f, Art.PlateRim(rim, accent));
        var dish = MeshFactory.Lathe(side, 72);
        // この並びの点だと面が裏向きになるので、表と裏を入れかえる（模様の位置は変えない）
        var tris = dish.triangles;
        System.Array.Reverse(tris);
        dish.triangles = tris;
        dish.RecalculateNormals();
        Art.Part(root, "Dish", dish, mat, Vector3.zero);
        // 模様が金色の皿（高級）は、ふちと内側に金の輪をつける
        if (accent.r > 0.9f && accent.g > 0.6f && accent.g < 0.8f && accent.b < 0.35f)
        {
            // 金属の材質だと暗い店内を映して黒く見えるので、少し光る材質にする
            var gold = Art.Glow(new Color(0.95f, 0.70f, 0.20f), new Color(0.42f, 0.28f, 0.05f));
            var edge = new[] { new Vector2(0.752f, 0.127f), new Vector2(0.725f, 0.156f), new Vector2(0.69f, 0.150f), new Vector2(0.655f, 0.127f) };
            var inner = new[] { new Vector2(0.53f, 0.095f), new Vector2(0.505f, 0.092f), new Vector2(0.48f, 0.082f) };
            Art.Part(root, "GoldEdge", MeshFactory.Lathe(edge, 72), gold, Vector3.zero);
            Art.Part(root, "GoldLine", MeshFactory.Lathe(inner, 72), gold, Vector3.zero);
        }
        return root;
    }
}
