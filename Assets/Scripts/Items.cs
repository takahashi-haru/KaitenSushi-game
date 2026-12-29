using UnityEngine;

// レーンを流れてくる「わさび」と「醤油の水たまり」の形を作る。
public static class Items
{
    public static Transform Wasabi(Transform parent)
    {
        var root = new GameObject("Wasabi").transform;
        root.SetParent(parent, false);

        // 遠くからでも分かるように、下に緑の光をしく
        var glow = Art.Fade(new Color(0.25f, 1f, 0.3f, 0.6f), Art.Blob(0.25f));
        Art.Part(root, "Glow", MeshFactory.Quad(), glow, Vector3.up * 0.006f, null, Vector3.one * 0.75f, false);

        // 下にしく葉っぱ
        Art.Part(root, "Leaf", MeshFactory.Superellipsoid(new Vector3(0.50f, 0.014f, 0.34f), 0.4f, 1.3f, 8, 40),
            Art.Lit(new Color(0.06f, 0.30f, 0.08f), 0.6f), new Vector3(0f, 0.025f, 0f), Quaternion.Euler(0f, 25f, 0f));

        // 山の形のわさび。表面をでこぼこにする
        var mound = MeshFactory.Lathe(new[]
        {
            // 下から上の順に並べる（逆だと裏返って、黒い穴に見える）
            new Vector2(0f, 0f), new Vector2(0.33f, 0.02f), new Vector2(0.34f, 0.13f), new Vector2(0.25f, 0.28f),
            new Vector2(0.15f, 0.42f), new Vector2(0.07f, 0.56f), new Vector2(0f, 0.62f),
        }, 56);
        mound = MeshFactory.Wobble(mound, v =>
        {
            float n = Mathf.PerlinNoise(v.x * 11f + 3.1f, v.z * 11f + v.y * 9f) - 0.5f;
            float side = 1f + n * 0.45f;
            return new Vector3(v.x * side, v.y * (1f + n * 0.12f), v.z * side);
        });
        Art.Part(root, "Mound", mound, Art.Food(new Color(0.46f, 0.70f, 0.20f), 0.4f, null, Art.GrainBump(), 0.28f), Vector3.up * 0.03f);
        return root;
    }

    // 上から刺さる2本の箸。原点が箸の先
    public static Transform Chopsticks(Transform parent)
    {
        var root = new GameObject("Chopsticks").transform;
        root.SetParent(parent, false);
        var lacquer = Art.Lit(new Color(0.09f, 0.02f, 0.015f), 0.9f);
        var gold = Art.Lit(new Color(0.95f, 0.72f, 0.22f), 0.85f, null, 0.7f);
        for (int s = -1; s <= 1; s += 2)
        {
            // 先は細く、手もとは太く。少し開いた形にする
            var stick = MeshFactory.Tube(new[] { new Vector3(0.20f * s, 0.06f, 0f), new Vector3(0.27f * s, 1.2f, -0.12f), new Vector3(0.37f * s, 3.0f, -0.34f) },
                new[] { 0.045f, 0.075f, 0.11f }, 16);
            Art.Part(root, "Stick", stick, lacquer, Vector3.zero);
            var band = MeshFactory.Tube(new[] { new Vector3(0.335f * s, 2.35f, -0.254f), new Vector3(0.352f * s, 2.68f, -0.296f) }, new[] { 0.107f, 0.113f }, 16);
            Art.Part(root, "Band", band, gold, Vector3.zero);
        }
        return root;
    }

    public static Transform Soy(Transform parent)
    {
        var root = new GameObject("SoySpill").transform;
        root.SetParent(parent, false);
        var soy = Art.Lit(new Color(0.11f, 0.030f, 0.006f), 0.97f);

        // ふちがいびつな水たまり
        var puddle = MeshFactory.Superellipsoid(new Vector3(0.52f, 0.016f, 0.62f), 0.5f, 1f, 10, 64);
        puddle = MeshFactory.Wobble(puddle, v =>
        {
            float a = Mathf.Atan2(v.z, v.x);
            float r = 1f + (Mathf.PerlinNoise(Mathf.Cos(a) * 2.6f + 5f, Mathf.Sin(a) * 2.6f + 5f) - 0.5f) * 0.6f;
            return new Vector3(v.x * r, v.y, v.z * r);
        });
        Art.Part(root, "Puddle", puddle, soy, Vector3.up * 0.012f);
        var drop = MeshFactory.Superellipsoid(new Vector3(0.09f, 0.016f, 0.09f), 0.5f, 1f, 8, 24);
        Art.Part(root, "Drop", drop, soy, new Vector3(0.40f, 0.012f, -0.55f));
        Art.Part(root, "Drop", drop, soy, new Vector3(-0.28f, 0.012f, -0.72f), null, Vector3.one * 0.6f);

        // 倒れた醤油差し
        var tipped = new GameObject("Bottle").transform;
        tipped.SetParent(root, false);
        tipped.localPosition = new Vector3(0.16f, 0.17f, 0.42f);
        tipped.localRotation = Quaternion.Euler(0f, 32f, 0f) * Quaternion.Euler(0f, 0f, 90f);
        tipped.localScale = Vector3.one * 0.85f;
        var bottle = MeshFactory.Lathe(new[]
        {
            new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.20f, 0.05f), new Vector2(0.19f, 0.34f),
            new Vector2(0.11f, 0.45f), new Vector2(0.09f, 0.52f), new Vector2(0f, 0.52f),
        }, 32);
        Art.Part(tipped, "Body", bottle, Art.Lit(new Color(0.20f, 0.06f, 0.02f), 0.95f), Vector3.down * 0.3f);
        Art.Part(tipped, "Cap", MeshFactory.Superellipsoid(new Vector3(0.11f, 0.08f, 0.11f), 0.35f, 0.35f, 12, 24),
            Art.Lit(new Color(0.80f, 0.06f, 0.04f), 0.8f), Vector3.up * 0.27f);
        return root;
    }
}
