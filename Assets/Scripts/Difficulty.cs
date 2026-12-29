using UnityEngine;

// 初級・中級・高級の難しさの表。数字を変えると、すぐゲームに反映される。
// 「○○At」は始まる秒数。Never（999）にすると、その仕掛けは出ない。
public enum SeaCreature { Chick, Salmon, Tuna }

public class Difficulty
{
    const float Never = 999f;

    // 皿の色
    static readonly Color Yellow = new Color(1f, 0.70f, 0.06f), Red = new Color(0.78f, 0.08f, 0.04f);
    static readonly Color Crimson = new Color(0.72f, 0.06f, 0.05f), Cream = new Color(0.98f, 0.95f, 0.86f);
    static readonly Color Green = new Color(0.12f, 0.50f, 0.26f), Lime = new Color(0.55f, 0.78f, 0.20f);
    static readonly Color Sky = new Color(0.30f, 0.66f, 0.92f), Pink = new Color(0.95f, 0.50f, 0.62f);
    static readonly Color Black = new Color(0.07f, 0.05f, 0.06f), Gold = new Color(0.95f, 0.72f, 0.28f);
    static readonly Color Navy = new Color(0.05f, 0.08f, 0.22f);

    public string name, note, bestKey;
    public Color color;

    // 見た目
    public string hero, heroName;                         // 自分のネタ（Models.cs の名前）と、画面に出す名前
    public string[] lineup;                               // 流れてくるネタ（自分のネタは入れない）
    public Color[] plates;                                // 流れてくる皿の色（ふちの色, 模様の色 の順にならべる）
    public Color plateRim, plateAccent;                   // 自分の皿の色
    public SeaCreature creature;                          // クリア演出で、海で何になるか

    // ランキング（0 なら、ランキングなし）
    public float rankLine;                                // この秒数を超えるとランキング入り
    public float greatLine, legendLine;                   // 「達人」「伝説」になる秒数

    public float time;                                    // 閉店（クリア）までの秒数
    public float speedStart, speedEnd, finalBoost;        // 流れる速さ（finalBoost は最後の15秒でさらに足す分）
    public float gentle;                                  // はじめの何秒を、慣れるための時間にするか（0 なら、なし）
    public float expressRate;                             // 急行レーンの速さ（何倍か）
    public float rowStart, rowEnd;                        // ネタの列が来る間かく（秒）
    public float twoStart, twoEnd;                        // 1列に2つ並ぶ割合
    public float warnStart, warnEnd;                      // 手の予告の長さ（秒）
    public float restStart, restEnd, rushRest;            // 次の手までの休み（秒）
    public float justEarly, justLate;                     // 手がつかむ瞬間の何秒前〜何秒後のジャンプなら避けられるか
    public float wasabiEvery, soyEvery;                   // わさび・醤油が流れる間かく（秒）
    public float towerAt, fullRowAt, soyAt, chopAt, sweepAt, feintAt, pincerAt, expressAt, darkAt, breakAt, rushAt;
    public string[] banners;                              // 15秒ごとの帯に出す説明（閉店より前の分だけ）

    public static readonly Difficulty[] All =
    {
        new Difficulty
        {
            name = "初級", time = 60f, note = "はじめての方に", bestKey = "BestEasy", color = new Color(0.16f, 0.58f, 0.28f),
            speedStart = 6.5f, speedEnd = 10.5f, finalBoost = 0f, expressRate = 1f, gentle = 20f,
            rowStart = 1.45f, rowEnd = 0.95f, twoStart = 0.30f, twoEnd = 0.55f,
            warnStart = 1.25f, warnEnd = 0.85f, restStart = 4.2f, restEnd = 2.2f, rushRest = 2.2f,
            justEarly = 0.42f, justLate = 0.12f, wasabiEvery = 10f, soyEvery = 8f,
            towerAt = 30f, fullRowAt = Never, soyAt = 45f, chopAt = Never, sweepAt = Never, feintAt = Never,
            pincerAt = Never, expressAt = Never, darkAt = Never, breakAt = Never, rushAt = Never,
            hero = "tamago", heroName = "たまご", creature = SeaCreature.Chick,
            lineup = new[] { "maguro", "salmon", "avocado", "ebi", "ebiten", "hamburg", "kappa", "ika" },
            plates = new[] { Sky, Cream, Pink, Cream, Lime, Cream },
            plateRim = Green, plateAccent = Cream,
            banners = new[] { "レーンが少し速くなる！", "重ね皿が登場！ 跳びこせない！", "醤油の水たまり！ 踏むと滑る！" },
        },
        new Difficulty
        {
            name = "中級", time = 75f, note = "手ごたえがほしい方に", bestKey = "BestNormal", color = new Color(0.90f, 0.55f, 0.05f),
            speedStart = 7.5f, speedEnd = 14f, finalBoost = 1.2f, expressRate = 1.3f,
            rowStart = 1.15f, rowEnd = 0.62f, twoStart = 0.40f, twoEnd = 0.75f,
            warnStart = 1.0f, warnEnd = 0.55f, restStart = 3.0f, restEnd = 0.9f, rushRest = 0.7f,
            justEarly = 0.31f, justLate = 0.10f, wasabiEvery = 15f, soyEvery = 6f,
            towerAt = 30f, fullRowAt = 50f, soyAt = 35f, chopAt = 45f, sweepAt = 45f, feintAt = Never,
            pincerAt = 60f, expressAt = 55f, darkAt = Never, breakAt = Never, rushAt = 65f,
            hero = "salmon", heroName = "サーモン", creature = SeaCreature.Salmon,
            lineup = new[] { "maguro", "bincho", "hamachi", "aji", "saba", "ika", "engawa", "ebi", "hokki", "tamago" },
            plates = new[] { Yellow, Red, Crimson, Cream, Yellow, Red, Green, Cream },
            plateRim = Yellow, plateAccent = Red,
            banners = new[] { "レーンが速くなる！", "重ね皿が登場！ 跳びこせない！", "上から箸！ 全レーンの手も！", "両手はさみうち！ もうすぐ閉店！" },
        },
        new Difficulty
        {
            // 自己ベストの保存名は、難しさを分ける前の記録をそのまま引きつぐ
            name = "高級", time = 90f, note = "60秒以上でランキング入り", rankLine = 60f, greatLine = 75f, legendLine = 85f, bestKey = "BestSeconds2", color = new Color(0.82f, 0.08f, 0.14f),
            speedStart = 8.0f, speedEnd = 17f, finalBoost = 2.5f, expressRate = 1.45f,
            rowStart = 1.0f, rowEnd = 0.47f, twoStart = 0.45f, twoEnd = 0.90f,
            warnStart = 0.82f, warnEnd = 0.40f, restStart = 2.3f, restEnd = 0.35f, rushRest = 0.1f,
            justEarly = 0.22f, justLate = 0.08f, wasabiEvery = 24f, soyEvery = 4f,
            towerAt = 30f, fullRowAt = 45f, soyAt = 30f, chopAt = 30f, sweepAt = 45f, feintAt = 60f,
            pincerAt = 60f, expressAt = 55f, darkAt = 63f, breakAt = 76f, rushAt = 80f,
            hero = "otoro", heroName = "大とろ", creature = SeaCreature.Tuna,
            lineup = new[] { "akaebi", "akagai", "anago", "engawa", "hokki", "ikura", "hamachi", "aburi" },
            plates = new[] { Black, Gold, Crimson, Gold, Navy, Gold },
            plateRim = Black, plateAccent = Gold,
            banners = new[] { "レーンが速くなる！", "重ね皿と、上から箸！ 箸は跳ぶな！", "全レーンの手が登場！ 跳べ！", "ランクイン圏内！ はさみうちと停電！", "レーン故障！ さらに速くなる！" },
        },
    };

    // 慣れるための時間の、どこまで来たか（始まりが 0、終わると 1。gentle が 0 の難しさは、いつも 1）
    public float Warmed(float t) => gentle > 0f ? Mathf.Clamp01(t / gentle) : 1f;

    // ランキングの段位
    public string GradeOf(float seconds) =>
        seconds >= time ? "完全制覇" : seconds >= legendLine ? "伝説" : seconds >= greatLine ? "達人" : "常連";
}
