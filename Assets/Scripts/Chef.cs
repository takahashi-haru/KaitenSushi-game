using System.Collections.Generic;
using UnityEngine;

// レーンの奥の板前さん。ふだんは両手で握っていて、新しい皿が出るときに腕をのばしてレーンへ置く。
// 見た目だけの役で、ゲームの難しさ（皿の場所や速さ）には何も影響しない。
public class Chef
{
    // 腕1本ぶん。皿を置いている間は target が入る
    class Arm
    {
        public float side;              // -1 が左、1 が右（画面で見て）
        public Transform upper, lower, hand;
        public Transform target;        // いま置いている皿
        public Vector3 at;              // 手の場所
        public float busy;              // 置き始めてからの秒数
    }

    static readonly Vector3 Stand = new Vector3(0f, 0f, 29.15f);   // 立つ場所
    const float ReachEnd = 25.6f;       // 皿がここまで流れたら手をはなす
    const float ReachTime = 0.22f;      // 皿に手をそえる、いちばん長い秒数

    // 色の表（1枚の絵に全部の色を入れて、材質を1つで済ませる。描く回数を減らすため）
    enum Ink { Coat, Navy, Skin, Shade, Dark, Pink, Rice, Salmon }
    static readonly Color[] inks =
    {
        new Color(0.96f, 0.95f, 0.92f), new Color(0.10f, 0.15f, 0.36f), new Color(0.95f, 0.72f, 0.54f), new Color(0.88f, 0.58f, 0.42f),
        new Color(0.10f, 0.06f, 0.05f), new Color(0.95f, 0.48f, 0.42f), new Color(1f, 0.98f, 0.92f), new Color(1f, 0.45f, 0.22f),
    };

    Transform root, body, head, nigiri;
    readonly Arm[] arms = new Arm[2];
    Material mat;
    float beat, lean, duck, surprise;
    int turn;

    public void Build(Transform parent)
    {
        mat = Art.Lit(Color.white, 0.25f, Art.Paint(128, 8, (u, v) => inks[Mathf.Clamp((int)(u * inks.Length), 0, inks.Length - 1)]));
        root = new GameObject("Chef").transform;
        root.SetParent(parent, false);
        root.localPosition = Stand;

        // 体：白い上着、紺のえりと前かけ
        body = Piece(root, "Body",
            (Ball(0.95f, 0.98f, 0.55f, 0.7f), At(0f, 0.8f, 0f), Ink.Coat),
            (Ball(1.02f, 0.40f, 0.50f, 0.8f), At(0f, 1.45f, 0f), Ink.Coat),
            (Ball(0.80f, 0.62f, 0.12f, 0.5f), At(0f, 0.42f, -0.52f), Ink.Navy),
            (Ball(0.09f, 0.40f, 0.06f, 0.5f), At(-0.17f, 1.42f, -0.50f, 0f, 0f, 24f), Ink.Navy),
            (Ball(0.09f, 0.40f, 0.06f, 0.5f), At(0.17f, 1.42f, -0.50f, 0f, 0f, -24f), Ink.Navy),
            (Ball(0.26f, 0.25f, 0.24f, 1f), At(0f, 1.78f, -0.02f), Ink.Shade));

        // 頭：丸い顔、太いまゆ、口ひげ、白い帽子
        head = Piece(root, "Head",
            (Ball(0.62f, 0.58f, 0.55f, 0.95f), At(0f, 0.46f, 0f), Ink.Skin),
            (Ball(0.13f, 0.16f, 0.10f, 1f), At(-0.63f, 0.44f, 0f), Ink.Shade),
            (Ball(0.13f, 0.16f, 0.10f, 1f), At(0.63f, 0.44f, 0f), Ink.Shade),
            (Ball(0.64f, 0.26f, 0.50f, 0.9f), At(0f, 0.72f, 0.12f), Ink.Dark),
            (Ball(0.12f, 0.10f, 0.12f, 1f), At(0f, 0.40f, -0.57f), Ink.Shade),
            (Ball(0.075f, 0.11f, 0.06f, 1f), At(-0.23f, 0.54f, -0.51f), Ink.Dark),
            (Ball(0.075f, 0.11f, 0.06f, 1f), At(0.23f, 0.54f, -0.51f), Ink.Dark),
            (Ball(0.19f, 0.055f, 0.06f, 0.7f), At(-0.25f, 0.74f, -0.49f, 0f, 0f, -14f), Ink.Dark),
            (Ball(0.19f, 0.055f, 0.06f, 0.7f), At(0.25f, 0.74f, -0.49f, 0f, 0f, 14f), Ink.Dark),
            (Ball(0.19f, 0.065f, 0.07f, 1f), At(-0.15f, 0.25f, -0.53f, 0f, 0f, 14f), Ink.Dark),
            (Ball(0.19f, 0.065f, 0.07f, 1f), At(0.15f, 0.25f, -0.53f, 0f, 0f, -14f), Ink.Dark),
            (Ball(0.13f, 0.06f, 0.05f, 1f), At(0f, 0.12f, -0.47f), Ink.Pink),
            (Ball(0.12f, 0.08f, 0.05f, 1f), At(-0.42f, 0.36f, -0.42f), Ink.Pink),
            (Ball(0.12f, 0.08f, 0.05f, 1f), At(0.42f, 0.36f, -0.42f), Ink.Pink),
            (Ball(0.60f, 0.30f, 0.54f, 0.35f), At(0f, 1.10f, 0.02f), Ink.Coat),
            (Ball(0.63f, 0.07f, 0.57f, 0.5f), At(0f, 0.88f, 0.02f), Ink.Navy));

        for (int i = 0; i < 2; i++)
        {
            float s = i * 2 - 1;
            var arm = arms[i] = new Arm { side = s };
            // 腕は長さ1の棒で作り、肩・ひじ・手の間の長さに合わせてのばす
            arm.upper = Piece(root, "Upper", (Ball(0.27f, 0.27f, 0.58f, 0.8f), At(0f, 0f, 0.5f), Ink.Coat));
            arm.lower = Piece(root, "Lower",
                (Ball(0.17f, 0.17f, 0.54f, 0.8f), At(0f, 0f, 0.5f), Ink.Skin),
                (Ball(0.29f, 0.29f, 0.20f, 0.6f), At(0f, 0f, 0.08f), Ink.Coat));
            arm.hand = Piece(root, "Hand",
                (Ball(0.23f, 0.12f, 0.25f, 0.8f), At(0f, 0f, 0f), Ink.Skin),
                (Ball(0.06f, 0.07f, 0.18f, 0.9f), At(-0.15f, -0.02f, -0.30f), Ink.Skin),
                (Ball(0.06f, 0.07f, 0.20f, 0.9f), At(0f, -0.02f, -0.33f), Ink.Skin),
                (Ball(0.06f, 0.07f, 0.18f, 0.9f), At(0.15f, -0.02f, -0.30f), Ink.Skin),
                (Ball(0.07f, 0.07f, 0.17f, 0.9f), At(-0.25f * s, -0.02f, -0.10f, 0f, 45f * s, 0f), Ink.Shade));
            arm.at = Knead(arm, 0f);
        }

        nigiri = Piece(root, "Nigiri",
            (Ball(0.30f, 0.13f, 0.17f, 0.7f), At(0f, 0f, 0f), Ink.Rice),
            (Ball(0.36f, 0.07f, 0.19f, 0.7f), At(0f, 0.14f, 0f), Ink.Salmon));
        Tick(0f, 1f);
    }

    static Mesh Ball(float x, float y, float z, float e) => MeshFactory.Superellipsoid(new Vector3(x, y, z), e, e, 10, 18);
    static Matrix4x4 At(float x, float y, float z, float rx = 0f, float ry = 0f, float rz = 0f) =>
        Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);

    // 部品をまとめて1つの形にする。色は、色の表のどこを見るかで決める
    Transform Piece(Transform parent, string name, params (Mesh mesh, Matrix4x4 at, Ink ink)[] parts)
    {
        var list = new List<CombineInstance>();
        foreach (var (mesh, at, ink) in parts)
        {
            var uv = new Vector2[mesh.vertexCount];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(((int)ink + 0.5f) / inks.Length, 0.5f);
            mesh.uv = uv;
            list.Add(new CombineInstance { mesh = mesh, transform = at });
        }
        var all = new Mesh();
        all.CombineMeshes(list.ToArray(), true, true);
        return Art.Part(parent, name, all, mat, Vector3.zero, null, null, false).transform;
    }

    public void Show(bool on) => root.gameObject.SetActive(on);

    // はじめの姿にもどす
    public void Reset()
    {
        foreach (var a in arms) { a.target = null; a.busy = 0f; }
        surprise = duck = 0f;
    }

    // 新しい皿をレーンに置く。近いほうの手を使い、ふさがっていたら反対の手で置く
    public void Place(Transform plate, int lane)
    {
        int i = lane < 0 ? 0 : lane > 0 ? 1 : turn++ % 2;
        if (arms[i].target != null && lane == 0) i = 1 - i;
        if (arms[i].target != null && lane == 0) return;
        arms[i].target = plate;
        arms[i].busy = 0f;
    }

    // お寿司が飛んできたら、びっくりしてしゃがむ
    public void Duck() => surprise = 1f;

    // ふだんの手の場所：胸の前で、上の手が押して、下の手が受ける
    Vector3 Knead(Arm a, float t)
    {
        float press = Mathf.Abs(Mathf.Sin(t));
        return a.side > 0f
            ? new Vector3(0.16f, 1.42f + press * 0.24f, -0.98f)
            : new Vector3(-0.16f + Mathf.Sin(t * 0.5f) * 0.05f, 1.02f - press * 0.03f, -0.98f);
    }

    // speed はレーンの速さ。速いほど、いそがしく握る
    public void Tick(float dt, float speed)
    {
        beat += dt * Mathf.Lerp(5f, 13f, Mathf.InverseLerp(1f, 22f, speed));
        duck = Mathf.MoveTowards(duck, surprise, dt * 5f);

        float want = 0f;
        foreach (var a in arms)
        {
            var goal = Knead(a, beat);
            float quick = 16f;
            if (a.target != null)
            {
                a.busy += dt;
                var p = a.target.position;
                if (!a.target.gameObject.activeInHierarchy || p.z < ReachEnd || a.busy > ReachTime) a.target = null;
                else
                {
                    // 皿の奥のふちに手をそえて、いっしょに前へ出す
                    goal = root.InverseTransformPoint(p + new Vector3(0f, 0.24f, 0.62f));
                    quick = 45f;
                    want += p.x * 0.5f;
                }
            }
            a.at = Vector3.Lerp(a.at, goal, 1f - Mathf.Exp(-quick * dt));
        }

        // 置く側へ体をかたむけて、のぞきこむ
        lean = Mathf.Lerp(lean, want, 1f - Mathf.Exp(-14f * dt));
        float down = Mathf.SmoothStep(0f, 1f, duck) * 2.9f;
        float bob = Mathf.Abs(Mathf.Sin(beat)) * 0.05f;
        var sink = new Vector3(lean * 0.35f, bob - down, 0f);
        body.localPosition = sink;
        body.localRotation = Quaternion.Euler(-Mathf.Abs(lean) * 8f, 0f, -lean * 9f);
        head.localPosition = sink + body.localRotation * new Vector3(0f, 1.90f, -0.04f);
        head.localRotation = Quaternion.Euler(-7f - bob * 60f, -lean * 22f, -lean * 12f + Mathf.Sin(beat * 0.5f) * 3f);

        foreach (var a in arms)
        {
            var shoulder = sink + body.localRotation * new Vector3(0.88f * a.side, 1.50f, -0.05f);
            var hand = a.at + Vector3.down * down;
            // ひじは、肩と手の真ん中から外と下へ出す（手を遠くへのばすほど、まっすぐになる）
            float bend = Mathf.Clamp01(1.4f - (hand - shoulder).magnitude * 0.4f);
            var elbow = (shoulder + hand) * 0.5f + new Vector3(0.42f * a.side, -0.38f, 0.05f) * bend;
            Bone(a.upper, shoulder, elbow);
            Bone(a.lower, elbow, hand);
            a.hand.localPosition = hand;
            // 握っている間は手のひらを向かい合わせ、置くときは指先を前へ
            a.hand.localRotation = a.target != null ? Quaternion.Euler(-12f, 0f, 0f) : Quaternion.Euler(a.side > 0f ? -14f : 14f, -48f * a.side, 0f);
        }

        // 握っているお寿司。片手でも置きに行っている間は見せない
        bool both = arms[0].target == null && arms[1].target == null && (arms[0].at - Knead(arms[0], beat)).sqrMagnitude < 0.1f;
        nigiri.gameObject.SetActive(both);
        nigiri.localPosition = new Vector3(0f, 1.20f - down, -1.02f);
        nigiri.localRotation = Quaternion.Euler(0f, Mathf.Floor(beat / Mathf.PI) * 90f + Mathf.SmoothStep(0f, 90f, Mathf.Repeat(beat, Mathf.PI) / Mathf.PI), 0f);
    }

    static void Bone(Transform t, Vector3 from, Vector3 to)
    {
        var d = to - from;
        t.localPosition = from;
        t.localRotation = Quaternion.LookRotation(d.sqrMagnitude < 0.0001f ? Vector3.back : d);
        t.localScale = new Vector3(1f, 1f, d.magnitude);
    }
}
