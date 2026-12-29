using System.Collections.Generic;
using UnityEngine;

// 3D の形（メッシュ）をコードで作る部品。画像やモデルのファイルは使わない。
public static class MeshFactory
{
    // 角の丸さを変えられる丸い形。e が小さいほど四角く、1 で普通の玉になる。
    public static Mesh Superellipsoid(Vector3 half, float e1, float e2, int latSteps = 32, int lonSteps = 48)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i <= latSteps; i++)
        {
            float v = Mathf.PI * i / latSteps - Mathf.PI / 2f;
            for (int j = 0; j <= lonSteps; j++)
            {
                float u = 2f * Mathf.PI * j / lonSteps - Mathf.PI;
                float x = half.x * Pow(Mathf.Cos(v), e1) * Pow(Mathf.Cos(u), e2);
                float y = half.y * Pow(Mathf.Sin(v), e1);
                float z = half.z * Pow(Mathf.Cos(v), e1) * Pow(Mathf.Sin(u), e2);
                verts.Add(new Vector3(x, y, z));
                // 上から見た位置をそのまま絵の位置にする（魚の筋がきれいに乗る）
                uvs.Add(new Vector2(x / (2f * half.x) + 0.5f, z / (2f * half.z) + 0.5f));
            }
        }
        Grid(tris, latSteps, lonSteps);
        return Finish(verts, uvs, tris);
    }

    static float Pow(float a, float e) => Mathf.Sign(a) * Mathf.Pow(Mathf.Abs(a), e);

    // 横顔の線（半径と高さ）をぐるっと回して作る形。皿・湯のみ・ちょうちん用。
    public static Mesh Lathe(Vector2[] profile, int segments = 64)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i < profile.Length; i++)
        {
            for (int j = 0; j <= segments; j++)
            {
                float a = 2f * Mathf.PI * j / segments;
                verts.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x));
                uvs.Add(new Vector2((float)j / segments, (float)i / (profile.Length - 1)));
            }
        }
        Grid(tris, profile.Length - 1, segments);
        return Finish(verts, uvs, tris);
    }

    // 太さが変わる、両はしが丸いくだ。指や腕に使う。
    public static Mesh Tube(Vector3[] points, float[] radii, int sides = 20)
    {
        var path = new List<Vector3>();
        var rad = new List<float>();
        Vector3 first = (points[0] - points[1]).normalized;
        Vector3 last = (points[points.Length - 1] - points[points.Length - 2]).normalized;
        const int cap = 6;
        for (int i = cap; i >= 1; i--)
        {
            float a = Mathf.PI / 2f * i / cap;
            path.Add(points[0] + first * radii[0] * Mathf.Sin(a));
            rad.Add(radii[0] * Mathf.Cos(a));
        }
        for (int i = 0; i < points.Length; i++) { path.Add(points[i]); rad.Add(radii[i]); }
        for (int i = 1; i <= cap; i++)
        {
            float a = Mathf.PI / 2f * i / cap;
            path.Add(points[points.Length - 1] + last * radii[radii.Length - 1] * Mathf.Sin(a));
            rad.Add(radii[radii.Length - 1] * Mathf.Cos(a));
        }

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3 side = Vector3.zero;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 dir = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            if (side == Vector3.zero)
                side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            side = (side - dir * Vector3.Dot(side, dir)).normalized;
            Vector3 up = Vector3.Cross(dir, side);
            for (int j = 0; j <= sides; j++)
            {
                float a = 2f * Mathf.PI * j / sides;
                verts.Add(path[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * rad[i]);
                uvs.Add(new Vector2((float)j / sides, (float)i / (path.Count - 1)));
            }
        }
        Grid(tris, path.Count - 1, sides);
        var mesh = Finish(verts, uvs, tris);
        // 面の向きが内側になっていたら裏返す
        var n = mesh.normals;
        int mid = (path.Count / 2) * (sides + 1);
        if (Vector3.Dot(n[mid], verts[mid] - path[path.Count / 2]) < 0f) Flip(mesh);
        return mesh;
    }

    // ご飯の表面に、米つぶをたくさん貼りつけた形を作る。向きや出っぱりを少しずつばらす
    public static Mesh RiceGrains(Vector3 half, float e1, float e2, int count, int seed)
    {
        var grain = Superellipsoid(new Vector3(0.062f, 0.028f, 0.032f), 0.9f, 0.9f, 6, 8);
        var rnd = new System.Random(seed);
        float R(float a) => ((float)rnd.NextDouble() * 2f - 1f) * a;
        var list = new CombineInstance[count];
        for (int i = 0; i < count; i++)
        {
            // 玉の上にまんべんなく点をとる
            float t = (i + 0.5f) / count;
            float v = Mathf.Asin(2f * t - 1f);
            float u = Mathf.Repeat(i * 2.39996f + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
            var p = new Vector3(
                half.x * Pow(Mathf.Cos(v), e1) * Pow(Mathf.Cos(u), e2),
                half.y * Pow(Mathf.Sin(v), e1),
                half.z * Pow(Mathf.Cos(v), e1) * Pow(Mathf.Sin(u), e2));
            var normal = new Vector3(p.x / (half.x * half.x), p.y / (half.y * half.y), p.z / (half.z * half.z)).normalized;
            var rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(R(16f), rnd.Next(360), R(16f));
            list[i] = new CombineInstance { mesh = grain, transform = Matrix4x4.TRS(p + normal * R(0.016f), rot, Vector3.one * (1f + R(0.14f))) };
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(list, true, true);
        mesh.RecalculateBounds();
        return mesh;
    }

    // 寿司の切り身。長さ・幅・厚み・両はしのたれ方を指定する。ふちは薄くなる
    public static Mesh Neta(float len, float wid, float thick, float droop, int seed)
    {
        const int nu = 56, nv = 28;
        Vector3 Point(float u, float v, bool top)
        {
            float end = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(u), 6f)), 0.22f);
            float w = wid * Mathf.Max(0.12f, end) * (1f + (Mathf.PerlinNoise(u * 2f + seed, 0.5f) - 0.5f) * 0.14f);
            float t = thick * Mathf.Pow(Mathf.Max(0f, 1f - v * v * v * v), 0.5f) * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(u), 8f)), 0.4f);
            // 切り口がななめになるように、少しずらす
            float x = len * u + v * 0.07f * u * u;
            float c = -droop * Mathf.Pow(Mathf.Abs(u), 2.6f) - droop * 0.35f * v * v
                + (Mathf.PerlinNoise(u * 3f + seed, v * 3f) - 0.5f) * 0.035f;
            return new Vector3(x, c + (top ? t : -t * 0.3f), v * w);
        }

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        // 上の面
        for (int i = 0; i <= nv; i++)
            for (int j = 0; j <= nu; j++)
            {
                float u = j * 2f / nu - 1f, v = i * 2f / nv - 1f;
                verts.Add(Point(u, v, true));
                uvs.Add(new Vector2(u * 0.5f + 0.5f, v * 0.5f + 0.5f));
            }
        Grid(tris, nv, nu);
        // 下の面
        int start = verts.Count;
        for (int i = 0; i <= nu; i++)
            for (int j = 0; j <= nv; j++)
            {
                float u = i * 2f / nu - 1f, v = j * 2f / nv - 1f;
                verts.Add(Point(u, v, false));
                uvs.Add(new Vector2(u * 0.5f + 0.5f, v * 0.5f + 0.5f));
            }
        var under = new List<int>();
        Grid(under, nu, nv);
        foreach (var k in under) tris.Add(k + start);
        return Finish(verts, uvs, tris);
    }

    // 角がとがった、ふつうの箱。絵は面ごとに貼る
    public static Mesh Cube(Vector3 h)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        void Face(Vector3 n, Vector3 a, Vector3 b)
        {
            int s = verts.Count;
            var c = Vector3.Scale(n, h);
            var da = Vector3.Scale(a, h);
            var db = Vector3.Scale(b, h);
            verts.Add(c - da - db); verts.Add(c + da - db); verts.Add(c - da + db); verts.Add(c + da + db);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
            tris.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 });
        }
        Face(Vector3.up, Vector3.right, Vector3.forward);
        Face(Vector3.down, Vector3.forward, Vector3.right);
        Face(Vector3.right, Vector3.forward, Vector3.up);
        Face(Vector3.left, Vector3.up, Vector3.forward);
        Face(Vector3.forward, Vector3.up, Vector3.right);
        Face(Vector3.back, Vector3.right, Vector3.up);
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    // 地面に置く1枚の板（上向き、はしからはしまで -1〜1）。影や湯気に使う
    public static Mesh Quad()
    {
        var verts = new List<Vector3> { new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f) };
        var uvs = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        var tris = new List<int> { 0, 2, 1, 1, 2, 3 };
        return Finish(verts, uvs, tris);
    }

    // できた形の点を動かして、でこぼこやいびつな形にする
    public static Mesh Wobble(Mesh source, System.Func<Vector3, Vector3> move)
    {
        var verts = new List<Vector3>(source.vertices);
        for (int i = 0; i < verts.Count; i++) verts[i] = move(verts[i]);
        return Finish(verts, new List<Vector2>(source.uv), new List<int>(source.triangles));
    }

    static void Grid(List<int> tris, int rows, int cols)
    {
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                int a = i * (cols + 1) + j;
                int b = a + cols + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        }
    }

    static Mesh Finish(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        // 重なっている点（つなぎ目）の向きをそろえて、線が見えないようにする
        var normals = mesh.normals;
        var sum = new Dictionary<Vector3Int, Vector3>();
        for (int i = 0; i < verts.Count; i++)
        {
            var key = Vector3Int.RoundToInt(verts[i] * 2000f);
            sum.TryGetValue(key, out var s);
            sum[key] = s + normals[i];
        }
        for (int i = 0; i < verts.Count; i++)
            normals[i] = sum[Vector3Int.RoundToInt(verts[i] * 2000f)].normalized;
        mesh.normals = normals;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void Flip(Mesh mesh)
    {
        var t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3) (t[i], t[i + 1]) = (t[i + 1], t[i]);
        mesh.triangles = t;
        var n = mesh.normals;
        for (int i = 0; i < n.Length; i++) n[i] = -n[i];
        mesh.normals = n;
    }
}
