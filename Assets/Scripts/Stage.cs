using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 回転寿司のお店（レーン・客席・天井・明かり・カメラ）を作る。
public class Stage
{
    public const float LaneGap = 1.4f;     // となりのレーンとの間かく
    public const float HalfWidth = 2.18f;  // レーン全体の幅の半分
    public static readonly Vector3 SoySet = new Vector3(0f, 40f, 0f); // しょうゆの場面を作る場所
    public static readonly Vector3 TrashSet = new Vector3(0f, 80f, 0f); // ゴミ箱の場面を作る場所
    readonly List<Light> lamps = new List<Light>();
    Material ceilingLine;
    Transform lid;
    int mood;
    float time, dark;
    Light sunLight;
    readonly List<Transform> norens = new List<Transform>();
    bool sunset;
    Color sky = new Color(0.60f, 0.48f, 0.50f);

    const float RollerStep = 0.26f;
    public Camera Cam { get; private set; }
    public readonly Chef Chef = new Chef();   // 奥でお寿司を握る板前さん
    Transform rollers;
    float run;

    static Mesh Box(float x, float y, float z, float e = 0.12f) => e < 0.11f
        ? MeshFactory.Cube(new Vector3(x, y, z))
        : MeshFactory.Superellipsoid(new Vector3(x, y, z), e, e, 16, 32);

    public void Build(Transform root)
    {
        Lights(root);
        CameraAndPost(root);
        // 場面ごとに入れものを分けて作り、あとで同じ材質の部品をまとめる（描く回数を減らす）
        Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }
        var shop = Group("Shop");
        var soyScene = Group("SoyScene");
        var trashScene = Group("TrashScene");
        Lane(shop);
        Booths(shop);
        CeilingAndBack(shop);
        Soy(soyScene);
        Trash(trashScene);
        // ブラウザ版（スマホ）は、店の飾りの影を省く。お寿司と皿と手の影は残る
        if (Application.platform == RuntimePlatform.WebGLPlayer)
            foreach (var r in shop.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        Merge.Children(shop, t => t == rollers || norens.Contains(t));
        Merge.Children(soyScene);
        Merge.Children(trashScene, t => t.IsChildOf(lid));
        Chef.Build(root);
    }

    void Lights(Transform root)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.transform.rotation = Quaternion.Euler(56f, -28f, 0f);
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.94f, 0.88f);
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.68f;
        sunLight = sun;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.60f, 0.48f, 0.50f);
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.34f, 0.33f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.16f, 0.13f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Art.Reflection();

        // 明かりは4つ（多いほど、描くのが重くなる）
        foreach (float z in new[] { 3.5f, 14f })
            for (int s = -1; s <= 1; s += 2)
            {
                var l = new GameObject("PinkLight").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.position = new Vector3(3.2f * s, 3.2f, z);
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.70f);
                l.intensity = 6.5f;
                l.range = 12f;
                lamps.Add(l);
            }
    }

    void CameraAndPost(Transform root)
    {
        Cam = new GameObject("Camera").AddComponent<Camera>();
        Cam.gameObject.tag = "MainCamera";
        Cam.gameObject.AddComponent<AudioListener>();
        Cam.transform.SetParent(root, false);
        Cam.fieldOfView = 52f;
        Cam.nearClipPlane = 0.1f;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = new Color(0.12f, 0.07f, 0.07f);

        var data = Cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        // ふちのギザギザ消しは、描画設定の MSAA だけにする（二重にかけない）
        data.antialiasing = AntialiasingMode.None;

        var volume = new GameObject("Post").AddComponent<Volume>();
        volume.transform.SetParent(root, false);
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = Resources.Load<VolumeProfile>("Post");
        Lighten(volume);
    }

    // 画面効果を軽くする。元の設定は書きかえないように、写しを使う
    static void Lighten(Volume volume)
    {
        if (!Application.isPlaying) return;
        var profile = volume.profile;
        bool web = Application.platform == RuntimePlatform.WebGLPlayer;
        if (profile.TryGet(out DepthOfField dof))
        {
            dof.highQualitySampling.Override(false);
            if (web) dof.active = false;   // 奥のぼかしは、スマホではやめる
        }
        if (web && profile.TryGet(out Bloom bloom))
        {
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);
        }
    }

    // 白いローラーのレーン（3本ならび）
    void Lane(Transform root)
    {
        var steel = Art.Lit(new Color(0.80f, 0.80f, 0.83f), 0.85f, null, 0.9f);
        var dark = Art.Lit(new Color(0.09f, 0.08f, 0.09f), 0.3f);
        var white = Art.Lit(new Color(0.83f, 0.80f, 0.78f), 0.62f);

        var bar = MeshFactory.Superellipsoid(new Vector3(0.62f, 0.07f, 0.105f), 0.9f, 0.15f, 10, 24);
        var list = new List<CombineInstance>();
        for (int lane = -1; lane <= 1; lane++)
            for (float z = -6f; z < 30f; z += RollerStep)
                list.Add(new CombineInstance { mesh = bar, transform = Matrix4x4.Translate(new Vector3(lane * LaneGap, -0.07f, z)) });
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(list.ToArray(), true, true);
        // レーンは影を受けるだけでよい（形が細かいので、影を落とすと重い）
        rollers = Art.Part(root, "Rollers", mesh, white, Vector3.zero, null, null, false).transform;

        Art.Part(root, "Bed", Box(HalfWidth, 0.2f, 20f, 0.05f), dark, new Vector3(0f, -0.3f, 12f));
        for (int s = -1; s <= 1; s += 2)
        {
            Art.Part(root, "Divider", Box(0.04f, 0.03f, 19f, 0.4f), steel, new Vector3(LaneGap * 0.5f * s, -0.035f, 12f));
            Art.Part(root, "Rail", Box(0.07f, 0.05f, 19f, 0.5f), steel, new Vector3((HalfWidth + 0.03f) * s, -0.03f, 12f));
            Art.Part(root, "Side", Box(0.05f, 0.45f, 19f, 0.05f), steel, new Vector3((HalfWidth + 0.08f) * s, -0.58f, 12f));
        }
    }

    // 両がわの客席：テーブル、赤いソファ、しきり、しょうゆ
    void Booths(Transform root)
    {
        var lightWood = Art.Lit(Color.white, 0.6f, Art.Wood(new Color(0.62f, 0.43f, 0.24f), new Color(0.90f, 0.70f, 0.46f)));
        var darkWood = Art.Lit(Color.white, 0.45f, Art.Wood(new Color(0.20f, 0.09f, 0.04f), new Color(0.40f, 0.20f, 0.09f)));
        var sofa = Art.Lit(Color.white, 0.3f, Art.Sofa());
        var soy = Art.Lit(new Color(0.09f, 0.025f, 0.012f), 0.95f);
        var redCap = Art.Lit(new Color(0.75f, 0.06f, 0.04f), 0.8f);
        var cup = Art.Lit(new Color(0.86f, 0.84f, 0.78f), 0.8f);
        var screen = Art.Glow(new Color(0.5f, 0.7f, 0.9f), new Color(0.35f, 0.55f, 0.8f));
        var floor = Art.Lit(new Color(0.16f, 0.10f, 0.08f), 0.4f);
        var wall = Art.Lit(new Color(0.66f, 0.42f, 0.36f), 0.2f);
        var lamp = Art.Glow(new Color(1f, 0.90f, 0.74f), new Color(1.15f, 0.88f, 0.60f));

        var bottle = MeshFactory.Lathe(new[]
        {
            new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.20f, 0.05f), new Vector2(0.19f, 0.34f),
            new Vector2(0.11f, 0.45f), new Vector2(0.09f, 0.52f), new Vector2(0f, 0.52f),
        }, 32);
        var cupMesh = MeshFactory.Lathe(new[]
        {
            new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.22f, 0.4f), new Vector2(0.20f, 0.42f), new Vector2(0.18f, 0.36f), new Vector2(0f, 0.36f),
        }, 32);

        Art.Part(root, "Floor", Box(14f, 0.1f, 24f, 0.03f), floor, new Vector3(0f, -2.0f, 14f));
        for (int s = -1; s <= 1; s += 2)
        {
            for (int n = 0; n < 5; n++)
            {
                float z = -1f + n * 5.6f;
                Art.Part(root, "Table", Box(1.35f, 0.1f, 2.3f, 0.1f), lightWood, new Vector3(3.75f * s, -0.62f, z));
                // ソファ（背もたれと座るところ）
                Art.Part(root, "SofaBack", Box(2.3f, 0.06f, 1.05f, 0.25f), sofa, new Vector3(6.0f * s, 0.25f, z),
                    Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-90f, 0f, 0f));
                Art.Part(root, "SofaTop", Box(0.2f, 0.13f, 2.35f, 0.5f), sofa, new Vector3(6.0f * s, 1.38f, z));
                Art.Part(root, "Seat", Box(0.5f, 0.2f, 2.3f, 0.3f), sofa, new Vector3(5.45f * s, -0.95f, z));
                // 席と席のしきり
                Art.Part(root, "Partition", Box(1.5f, 1.15f, 0.08f, 0.05f), darkWood, new Vector3(5.0f * s, -0.1f, z + 2.8f));
                Art.Part(root, "PartitionTop", Box(1.55f, 0.06f, 0.12f, 0.2f), lightWood, new Vector3(5.0f * s, 1.08f, z + 2.8f));

                var at = new Vector3(2.85f * s, -0.52f, z + 1.3f);
                Art.Part(root, "Soy", bottle, soy, at);
                Art.Part(root, "SoyCap", Box(0.11f, 0.08f, 0.11f, 0.35f), redCap, at + Vector3.up * 0.57f);
                Art.Part(root, "Cup", cupMesh, cup, at + new Vector3(0.55f * s, 0f, -0.3f));
                // 注文の画面
                Art.Part(root, "Frame", Box(0.06f, 0.36f, 0.52f, 0.15f), darkWood, new Vector3(5.2f * s, 0.75f, z - 0.2f));
                Art.Part(root, "Screen", Box(0.02f, 0.30f, 0.45f, 0.08f), screen, new Vector3(5.13f * s, 0.75f, z - 0.2f), null, null, false);
            }
            Art.Part(root, "OuterWall", Box(0.1f, 3f, 22f, 0.03f), wall, new Vector3(6.9f * s, 1f, 14f));
            for (int n = 0; n < 9; n++)
            {
                var at = new Vector3(6.72f * s, 2.45f, -1f + n * 3.2f);
                Art.Part(root, "Andon", Box(0.04f, 0.55f, 0.9f, 0.03f), lamp, at, null, null, false);
                for (int k = -1; k <= 1; k++)
                    Art.Part(root, "Lattice", Box(0.03f, 0.57f, 0.025f, 0.03f), darkWood, at + new Vector3(-0.04f * s, 0f, k * 0.45f), null, null, false);
                Art.Part(root, "Lattice", Box(0.03f, 0.022f, 0.92f, 0.03f), darkWood, at + new Vector3(-0.04f * s, 0f, 0f), null, null, false);
            }
        }
    }

    // ピンクの光の天井と、奥の壁とのれん
    void CeilingAndBack(Transform root)
    {
        var ceil = Art.Lit(new Color(0.62f, 0.50f, 0.47f), 0.15f);
        var beam = Art.Lit(new Color(0.24f, 0.08f, 0.09f), 0.5f);
        var pink = ceilingLine = Art.Glow(new Color(1f, 0.75f, 0.85f), new Color(2.4f, 0.55f, 1.25f));
        var warm = Art.Glow(new Color(1f, 0.95f, 0.85f), new Color(2.2f, 1.8f, 1.3f));

        Art.Part(root, "Ceiling", Box(8f, 0.1f, 22f, 0.03f), ceil, new Vector3(0f, 4.6f, 14f), null, null, false);
        for (int s = -1; s <= 1; s += 2)
        {
            Art.Part(root, "PinkLine", Box(0.16f, 0.03f, 20f, 0.3f), pink, new Vector3(1.7f * s, 4.45f, 13f), null, null, false);
            Art.Part(root, "Beam", Box(0.45f, 0.3f, 22f, 0.05f), beam, new Vector3(3.3f * s, 4.3f, 14f), null, null, false);
            for (int n = 0; n < 8; n++)
                Art.Part(root, "DownLight", Box(0.22f, 0.03f, 0.22f, 0.9f), warm, new Vector3(4.8f * s, 4.45f, 0.5f + n * 3.6f), null, null, false);
        }

        var cloth = Art.Lit(Color.white, 0.06f, Art.Noren());
        // 奥の出入口。ここのうしろからお寿司が流れてくる
        Art.Part(root, "GateBar", Box(2.5f, 0.09f, 0.09f, 0.4f), beam, new Vector3(0f, 4.02f, 26f));
        for (int k = 0; k < 5; k++)
            norens.Add(Art.Part(root, "Noren", Box(0.45f, 0.02f, NorenHalf, 0.08f), cloth, new Vector3(-1.88f + k * 0.94f, NorenTop - NorenHalf, 26f), Quaternion.Euler(-90f, 0f, 0f)).transform);
        Kitchen(root, warm);
        for (int s = -1; s <= 1; s += 2)
            Art.Part(root, "GatePost", Box(0.16f, 2.85f, 0.16f, 0.2f), beam, new Vector3(2.55f * s, 1.25f, 26f));
        Art.Part(root, "BackWall", Box(9f, 4f, 0.2f, 0.03f), Art.Lit(new Color(0.55f, 0.36f, 0.26f), 0.2f), new Vector3(0f, 2f, 30f));
        var sofa = Art.Lit(Color.white, 0.3f, Art.Sofa());
        for (int s = -1; s <= 1; s += 2)
            Art.Part(root, "BackSofa", Box(1.9f, 0.06f, 1.1f, 0.25f), sofa, new Vector3(4.6f * s, 0.6f, 27f), Quaternion.Euler(-90f, 0f, 0f));
    }

    const float NorenHalf = 0.36f;   // のれんの長さの半分（板前さんの顔が見えるように短い）
    const float NorenTop = 3.95f;

    // のれんの奥の板場：まな板の台、おひつ、皿の山、棚。板前さんはこの台の向こうに立つ
    void Kitchen(Transform root, Material warm)
    {
        var wood = Art.Lit(Color.white, 0.55f, Art.Wood(new Color(0.62f, 0.43f, 0.24f), new Color(0.92f, 0.74f, 0.50f)));
        var dark = Art.Lit(new Color(0.17f, 0.10f, 0.08f), 0.2f);
        var shelf = Art.Lit(new Color(0.42f, 0.24f, 0.13f), 0.3f);
        var rice = Art.Lit(new Color(0.98f, 0.96f, 0.90f), 0.3f);
        var cup = Art.Lit(new Color(0.62f, 0.70f, 0.74f), 0.7f);
        Art.Part(root, "KitchenWall", Box(3.0f, 2.4f, 0.05f, 0.03f), dark, new Vector3(0f, 2.1f, 29.75f));
        Art.Part(root, "Counter", Box(2.35f, 0.35f, 0.42f, 0.08f), wood, new Vector3(0f, -0.02f, 28.25f));

        // おひつ（ご飯の入れもの）
        var tub = MeshFactory.Lathe(new[] { new Vector2(0f, 0f), new Vector2(0.38f, 0f), new Vector2(0.42f, 0.42f), new Vector2(0.38f, 0.42f), new Vector2(0.36f, 0.3f), new Vector2(0f, 0.3f) }, 24);
        Art.Part(root, "Tub", tub, wood, new Vector3(1.25f, 0.33f, 28.2f));
        Art.Part(root, "TubRice", Box(0.35f, 0.16f, 0.35f, 0.9f), rice, new Vector3(1.25f, 0.70f, 28.2f));

        // 使う前の皿の山
        var colors = new[] { new Color(0.80f, 0.10f, 0.06f), new Color(1f, 0.70f, 0.06f), new Color(0.10f, 0.42f, 0.20f) };
        for (int i = 0; i < 5; i++)
        {
            var plate = Models.Plate(root, colors[i % 3], Color.white);
            plate.localScale = Vector3.one * 0.62f;
            plate.position = new Vector3(-1.45f, 0.33f + i * 0.10f, 28.2f);
        }

        // 棚と湯のみ、両わきのちょうちん
        for (int s = -1; s <= 1; s += 2)
        {
            Art.Part(root, "Shelf", Box(0.62f, 0.05f, 0.2f, 0.1f), shelf, new Vector3(1.85f * s, 1.75f, 29.5f));
            for (int k = -1; k <= 1; k++)
                Art.Part(root, "ShelfCup", Box(0.13f, 0.17f, 0.13f, 0.4f), cup, new Vector3(1.85f * s + k * 0.36f, 1.97f, 29.45f));
            Art.Part(root, "Lantern", Box(0.27f, 0.36f, 0.27f, 0.8f), warm, new Vector3(1.85f * s, 2.85f, 29.3f), null, null, false);
        }
    }

    // 最後の場面：しょうゆの小皿と、まわりの黄色い皿
    void Soy(Transform root)
    {
        var table = Art.Lit(Color.white, 0.6f, Art.Wood(new Color(0.55f, 0.36f, 0.20f), new Color(0.86f, 0.64f, 0.40f)));
        Art.Part(root, "SoyTable", Box(6f, 0.2f, 4f, 0.05f), table, SoySet + new Vector3(0f, -0.2f, 1f));
        Art.Part(root, "SoySofa", Box(6f, 0.06f, 1.8f, 0.2f), Art.Lit(Color.white, 0.3f, Art.Sofa()), SoySet + new Vector3(0f, 1.6f, 4.2f), Quaternion.Euler(-90f, 0f, 0f));

        var dish = MeshFactory.Lathe(new[]
        {
            new Vector2(0f, 0.07f), new Vector2(0.72f, 0.08f), new Vector2(0.95f, 0.24f), new Vector2(1.02f, 0.26f),
            new Vector2(1.0f, 0.22f), new Vector2(0.78f, 0f), new Vector2(0f, 0f),
        }, 64);
        Art.Part(root, "SoyDish", dish, Art.Lit(new Color(0.93f, 0.91f, 0.86f), 0.9f), SoySet);
        Art.Part(root, "SoyPool", MeshFactory.Superellipsoid(new Vector3(0.79f, 0.02f, 0.79f), 0.3f, 1f, 8, 48),
            Art.Lit(new Color(0.11f, 0.028f, 0.008f), 0.97f), SoySet + Vector3.up * 0.12f);

        var yellow = new Color(1f, 0.70f, 0.06f);
        var red = new Color(0.78f, 0.08f, 0.04f);
        var side = Models.Plate(root, yellow, red);
        side.position = SoySet + new Vector3(-2.2f, 0f, 1.4f);
        var side2 = Models.Plate(root, yellow, red);
        side2.position = SoySet + new Vector3(2.3f, 0f, 1.1f);
        var food = Models.Sushi(side2, "salmon");
        food.localScale = Vector3.one * 0.8f;
        food.localPosition = Vector3.up * 0.08f;
        food.localRotation = Quaternion.Euler(0f, 25f, 0f);
    }

    // ゴミ箱の場面
    void Trash(Transform root)
    {
        var steel = Art.Lit(new Color(0.62f, 0.64f, 0.68f), 0.72f, null, 0.75f);
        var tile = Art.Lit(new Color(0.34f, 0.36f, 0.38f), 0.35f);
        var wall = Art.Lit(new Color(0.20f, 0.22f, 0.27f), 0.15f);
        var red = Art.Lit(new Color(0.75f, 0.05f, 0.03f), 0.6f);
        var paper = Art.Lit(new Color(0.80f, 0.78f, 0.72f), 0.1f);
        Art.Part(root, "TrashFloor", Box(7f, 0.1f, 5f, 0.03f), tile, TrashSet + new Vector3(0f, -0.1f, 0.5f));
        Art.Part(root, "TrashWall", Box(7f, 3.5f, 0.1f, 0.03f), wall, TrashSet + new Vector3(0f, 2f, 3.2f));

        var bin = MeshFactory.Lathe(new[]
        {
            new Vector2(0f, 0.2f), new Vector2(0.90f, 0.2f), new Vector2(1.04f, 1.58f), new Vector2(1.09f, 1.66f),
            new Vector2(1.17f, 1.58f), new Vector2(1.04f, 0f), new Vector2(0f, 0f),
        }, 64);
        Art.Part(root, "Bin", bin, steel, TrashSet);
        Art.Part(root, "BinLabel", Box(0.55f, 0.3f, 0.06f, 0.2f), red, TrashSet + new Vector3(0f, 0.85f, -1.11f));
        // 中のごみ（紙くずと、割れた皿）
        var ball = MeshFactory.Superellipsoid(Vector3.one * 0.19f, 0.6f, 0.6f, 6, 8);
        var rnd = new System.Random(4);
        for (int i = 0; i < 14; i++)
        {
            float a = i * 2.4f, r = 0.68f * Mathf.Sqrt((i + 0.5f) / 14f);
            Art.Part(root, "Scrap", ball, paper, TrashSet + new Vector3(Mathf.Cos(a) * r, 0.3f + rnd.Next(10) * 0.012f, Mathf.Sin(a) * r),
                Quaternion.Euler(rnd.Next(360), rnd.Next(360), rnd.Next(360)), new Vector3(1f, 0.7f, 0.85f));
        }
        var junk = Models.Plate(root, new Color(1f, 0.70f, 0.06f), new Color(0.78f, 0.08f, 0.04f));
        junk.position = TrashSet + new Vector3(0.35f, 0.5f, 0.3f);
        junk.rotation = Quaternion.Euler(25f, 0f, -20f);
        junk.localScale = Vector3.one * 0.7f;

        // ふた（奥のふちを軸にして閉まる）
        lid = new GameObject("Lid").transform;
        lid.SetParent(root, false);
        lid.position = TrashSet + new Vector3(0f, 1.66f, 1.12f);
        var disc = MeshFactory.Lathe(new[] { new Vector2(0f, 0.2f), new Vector2(0.9f, 0.15f), new Vector2(1.18f, 0.03f), new Vector2(1.16f, 0f), new Vector2(0f, 0f) }, 64);
        Art.Part(lid, "LidDisc", disc, steel, new Vector3(0f, 0f, -1.12f));
        Art.Part(lid, "Knob", Box(0.28f, 0.07f, 0.09f, 0.5f), red, new Vector3(0f, 0.27f, -1.12f));
        SetLid(105f);
    }

    // ふたの角度（0 で閉まる）
    public void SetLid(float angle) => lid.localRotation = Quaternion.Euler(angle, 0f, 0f);

    // 時間の段階ごとに、店の明かりを変える
    public void SetMood(int level)
    {
        mood = level;
        var colors = new[]
        {
            new Color(1f, 0.62f, 0.70f), new Color(1f, 0.66f, 0.30f), new Color(0.45f, 0.70f, 1f),
            new Color(1f, 0.82f, 0.25f), new Color(1f, 0.15f, 0.12f), new Color(0.75f, 0.30f, 1f), new Color(1f, 0.82f, 0.25f),
        };
        var c = colors[Mathf.Clamp(level, 0, colors.Length - 1)];
        foreach (var l in lamps)
        {
            l.color = c;
            l.intensity = 6.5f + level * 2f;
        }
        ceilingLine.SetColor("_EmissionColor", level == 0 ? new Color(2.4f, 0.55f, 1.25f) : c * 2.4f);
        sky = Color.Lerp(new Color(0.60f, 0.48f, 0.50f), c * 0.6f, level == 0 ? 0f : 0.55f);
        RenderSettings.ambientSkyColor = sky;
    }

    // のれんがはね上がる（0 でもとどおり）
    public void Flutter(float angle)
    {
        for (int i = 0; i < norens.Count; i++)
        {
            // 真ん中ほど大きくはね上げる
            float a = angle * (1f - Mathf.Abs(i - 2) * 0.28f);
            var hinge = new Vector3(-1.88f + i * 0.94f, NorenTop, 26f);
            var turn = Quaternion.Euler(-a, 0f, 0f);
            norens[i].localPosition = hinge + turn * (Vector3.down * NorenHalf);
            norens[i].localRotation = turn * Quaternion.Euler(-90f, 0f, 0f);
        }
    }

    // クリア演出の海では、夕日の光に変える
    public void Sunset(bool on)
    {
        if (on == sunset) return;
        sunset = on;
        sunLight.color = on ? new Color(1f, 0.70f, 0.46f) : new Color(1f, 0.94f, 0.88f);
        sunLight.intensity = on ? 1.45f : 1.15f;
        sunLight.transform.rotation = on ? Quaternion.Euler(24f, -28f, 0f) : Quaternion.Euler(56f, -28f, 0f);
        RenderSettings.ambientSkyColor = on ? new Color(0.62f, 0.46f, 0.62f) : sky;
        RenderSettings.ambientEquatorColor = on ? new Color(0.70f, 0.40f, 0.30f) : new Color(0.46f, 0.34f, 0.33f);
        Cam.backgroundColor = on ? new Color(0.16f, 0.10f, 0.34f) : new Color(0.12f, 0.07f, 0.07f);
    }

    // 停電。0 でふつう、1 でまっ暗に近い
    public void SetDark(float amount)
    {
        if (amount <= 0f && dark <= 0f) return;
        dark = amount;
        float light = 1f - 0.8f * dark;
        sunLight.intensity = 1.15f * light;
        foreach (var l in lamps) l.intensity = (5f + mood * 1.6f) * (1f - dark);
        RenderSettings.ambientSkyColor = sky * light;
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.34f, 0.33f) * light;
    }

    public void Tick(float dt, float speed)
    {
        time += dt;
        // 後半は明かりが点滅する（赤い警報 → 色が次々に変わる）
        if (mood == 4)
            foreach (var l in lamps) l.intensity = 8f + Mathf.Sin(time * 8f) * 6f;
        if (mood == 5)
        {
            var c = Color.HSVToRGB(Mathf.Repeat(time * 0.45f, 1f), 0.75f, 1f);
            foreach (var l in lamps) l.color = c;
            ceilingLine.SetColor("_EmissionColor", c * 2.6f);
        }
        if (dark > 0f)
            foreach (var l in lamps) l.intensity = (5f + mood * 1.6f) * (1f - dark);
        run = Mathf.Repeat(run + speed * dt, RollerStep);
        rollers.localPosition = new Vector3(0f, 0f, -run);
        Chef.Tick(dt, speed);
    }
}
