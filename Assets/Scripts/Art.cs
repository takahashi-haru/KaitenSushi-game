using System;
using UnityEngine;

// 絵（テクスチャ）と材質（マテリアル）をコードで作る部品。
public static class Art
{
    // 画面に物を1つ置く
    public static GameObject Part(Transform parent, string name, Mesh mesh, Material mat,
        Vector3 pos, Quaternion? rot = null, Vector3? scale = null, bool shadow = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale ?? Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ふつうの材質。smooth が大きいほどツヤツヤ
    public static Material Lit(Color color, float smooth = 0.4f, Texture2D tex = null, float metal = 0f)
    {
        var m = new Material(Resources.Load<Material>("BaseLit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        return m;
    }

    // 自分で光る材質（ちょうちんなど）
    public static Material Glow(Color color, Color light, Texture2D tex = null)
    {
        var m = new Material(Resources.Load<Material>("BaseGlow"));
        m.SetColor("_BaseColor", color);
        m.SetColor("_EmissionColor", light);
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
        return m;
    }

    // 食べ物の材質。ツヤとでこぼこがあり、少しだけ内側から光って「身」らしく見える
    public static Material Food(Color color, float smooth, Texture2D tex, Texture2D bump, float inner)
    {
        var m = new Material(Resources.Load<Material>("BaseFood"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smooth);
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
        if (bump != null) m.SetTexture("_BumpMap", bump);
        m.SetColor("_EmissionColor", color * inner);
        return m;
    }

    // すける材質（影・湯気）
    public static Material Fade(Color color, Texture2D tex)
    {
        var m = new Material(Resources.Load<Material>("BaseFade"));
        m.SetColor("_BaseColor", color);
        m.SetTexture("_BaseMap", tex);
        return m;
    }

    public static Texture2D Paint(int w, int h, Func<float, float, Color> f, bool repeat = true)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
        tex.SetPixels(px);
        tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        tex.anisoLevel = 8;
        tex.Apply();
        return tex;
    }

    static float Noise(float x, float y) => Mathf.PerlinNoise(x, y);

    // 木目
    public static Texture2D Wood(Color dark, Color light)
    {
        return Paint(512, 512, (u, v) =>
        {
            float bend = Noise(u * 3f, v * 5f) * 0.9f;
            float ring = Mathf.Sin((v * 22f + bend * 3f) * Mathf.PI);
            float fine = Noise(u * 12f, v * 190f);
            var c = Color.Lerp(dark, light, Mathf.Clamp01(0.55f + ring * 0.28f + (fine - 0.5f) * 0.7f));
            c.a = 1f;
            return c;
        });
    }

    static float Frac(float x) => x - Mathf.Floor(x);

    // すじ（繊維）の細かい濃い・薄い
    static float Fiber(float u, float v) => Noise((u + v * 0.5f) * 7f, (v - u * 0.35f) * 70f);

    static float Band(float x, float width) => Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(Frac(x) - 0.5f) / width);

    static Color Solid(Color c) { c.a = 1f; return c; }

    // 表面のでこぼこ（高さの式から、光の当たり方の絵を作る）
    public static Texture2D Bump(Func<float, float, float> height, float strength)
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        var px = new Color[size * size];
        const float d = 1f / size;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) * d, v = (y + 0.5f) * d;
                var n = new Vector3((height(u - d, v) - height(u + d, v)) * strength, (height(u, v - d) - height(u, v + d)) * strength, 1f).normalized;
                px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        tex.SetPixels(px);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;
        tex.Apply();
        return tex;
    }

    public static Texture2D FiberBump() => Bump((u, v) => Fiber(u, v) + Noise(u * 30f, v * 30f) * 0.35f, 0.45f);
    public static Texture2D GrainBump() => Bump((u, v) => Noise(u * 36f, v * 36f) + Noise(u * 90f, v * 90f) * 0.5f, 0.9f);
    // いかの、ななめの切れ目
    public static Texture2D ScoreBump() => Bump((u, v) => Mathf.Min(1f, Mathf.Abs(Frac((u + v * 0.8f) * 9f) - 0.5f) * 5f), 1.4f);

    // 赤い帯（手が伸びてくる場所の知らせ）
    public static Texture2D Strip()
    {
        return Paint(64, 64, (u, v) =>
        {
            float edge = Mathf.Clamp01((0.5f - Mathf.Abs(v - 0.5f)) * 14f);
            float line = 1f - Mathf.Clamp01((0.5f - Mathf.Abs(v - 0.5f) - 0.04f) * 18f);
            return new Color(1f, 1f, 1f, edge * Mathf.Max(0.5f, line));
        }, false);
    }

    // 皿の色と、ふちの筆でかいたような模様（オリジナル）
    public static Texture2D PlateRim(Color body, Color brush)
    {
        return Paint(1024, 128, (u, v) =>
        {
            var c = body * (0.96f + Noise(u * 60f, v * 30f) * 0.08f);
            float stroke = Noise(u * 26f, 2.5f);
            float wobble = (Noise(u * 40f, 7f) - 0.5f) * 0.06f;
            if (stroke > 0.45f && Mathf.Abs(v - 0.35f - wobble) < 0.015f + (stroke - 0.45f) * 0.16f && Noise(u * 300f, v * 90f) > 0.25f) c = brush;
            if (v > 0.215f && v < 0.228f) c = brush;
            return Solid(c);
        });
    }

    // ソファ：赤い布に、ひし形のぬい目
    public static Texture2D Sofa()
    {
        return Paint(512, 512, (u, v) =>
        {
            var c = new Color(0.40f, 0.035f, 0.06f) * (0.88f + Noise(u * 120f, v * 120f) * 0.24f);
            float a = Mathf.Abs(Frac((u + v) * 9f) - 0.5f);
            float b = Mathf.Abs(Frac((u - v) * 9f) - 0.5f);
            float seam = Mathf.Max(Mathf.Clamp01((a - 0.44f) * 20f), Mathf.Clamp01((b - 0.44f) * 20f));
            c = Color.Lerp(c, c * 0.55f, seam);
            return Solid(c);
        });
    }

    // 波の模様（青海波）ののれん
    public static Texture2D Noren()
    {
        return Paint(512, 512, (u, v) =>
        {
            var c = new Color(0.04f, 0.10f, 0.27f) * (0.85f + Noise(u * 80f, v * 80f) * 0.3f);
            if (v < 0.42f)
            {
                float row = Mathf.Floor(v * 12f);
                float x = Frac(u * 5f + (row % 2f) * 0.5f) - 0.5f;
                float y = Frac(v * 12f) * 0.42f;
                float d = Mathf.Sqrt(x * x + y * y);
                if (Frac(d * 7f) < 0.35f) c = new Color(0.93f, 0.92f, 0.86f);
            }
            return Solid(c);
        });
    }

    // まんなかが濃くて、ふちがぼんやりした丸（影・湯気）
    public static Texture2D Blob(float hard)
    {
        return Paint(128, 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) / (1f - hard)));
        }, false);
    }

    // 手が下りてくる場所の印（うすい丸と、はっきりした輪）
    public static Texture2D Target()
    {
        return Paint(256, 256, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float fill = Mathf.Clamp01((0.86f - d) * 8f) * 0.55f;
            float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.87f) / 0.09f);
            return new Color(1f, 1f, 1f, Mathf.Max(fill, ring));
        }, false);
    }

    // ツヤのある物に映りこむ、店内の明かり
    public static Cubemap Reflection()
    {
        const int size = 64;
        var cube = new Cubemap(size, TextureFormat.RGBAHalf, true);
        var lamps = new[] { new Vector3(-0.6f, 0.7f, -0.3f).normalized, new Vector3(0.5f, 0.5f, 0.6f).normalized, new Vector3(0f, 0.9f, 0.1f).normalized };
        for (int face = 0; face < 6; face++)
        {
            var f = (CubemapFace)face;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float a = (x + 0.5f) / size * 2f - 1f;
                    float b = (y + 0.5f) / size * 2f - 1f;
                    Vector3 d = f switch
                    {
                        CubemapFace.PositiveX => new Vector3(1f, -b, -a),
                        CubemapFace.NegativeX => new Vector3(-1f, -b, a),
                        CubemapFace.PositiveY => new Vector3(a, 1f, b),
                        CubemapFace.NegativeY => new Vector3(a, -1f, -b),
                        CubemapFace.PositiveZ => new Vector3(a, -b, 1f),
                        _ => new Vector3(-a, -b, -1f),
                    };
                    d.Normalize();
                    var c = Color.Lerp(new Color(0.13f, 0.08f, 0.05f), new Color(0.70f, 0.52f, 0.52f), Mathf.Clamp01(d.y * 0.7f + 0.5f));
                    foreach (var l in lamps)
                        c += new Color(2.6f, 2.0f, 1.9f) * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, l)), 90f);
                    cube.SetPixel(f, x, y, c);
                }
            }
        }
        cube.Apply(true);
        return cube;
    }
}
