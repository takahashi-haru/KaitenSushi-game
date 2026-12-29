using UnityEngine;

// 生き残った時間ごとの段階表。秒数・名前を変えると、すぐゲームに反映される。
// 帯の下に出す説明は、難しさごとに違うので Difficulty.cs にある。
public static class RankTable
{
    public struct Rank
    {
        public float time;      // この秒数まで生き残ると、この段階
        public string name;     // 終わったときの称号
        public string banner;   // 到達した瞬間の大きな文字
        public Color color;     // 称号の色
        public int confetti;    // 終わったときの紙ふぶきの数
        public int fireworks;   // 終わったときの花火の数
    }

    static Rank R(float time, string name, string banner, Color color, int confetti, int fireworks)
        => new Rank { time = time, name = name, banner = banner, color = color, confetti = confetti, fireworks = fireworks };

    public static readonly Rank[] All =
    {
        R(0f,  "開店早々の残念ネタ", "", new Color(0.35f, 0.42f, 0.55f), 0, 0),
        R(15f, "かっぱ巻き級", "15秒突破！", new Color(0.18f, 0.55f, 0.22f), 30, 0),
        R(30f, "たまご級", "30秒突破！", new Color(0.86f, 0.58f, 0.02f), 70, 0),
        R(45f, "サーモン級", "45秒突破！", new Color(0.95f, 0.40f, 0.10f), 120, 0),
        R(60f, "中とろ級", "60秒突破！", new Color(0.88f, 0.12f, 0.30f), 180, 2),
        R(75f, "大とろ級", "75秒突破！", new Color(0.72f, 0.05f, 0.50f), 240, 4),
        R(90f, "伝説の看板ネタ", "完全制覇！", new Color(0.85f, 0.62f, 0.05f), 320, 8),
    };

    public static int IndexOf(float seconds)
    {
        int index = 0;
        for (int i = 1; i < All.Length; i++)
            if (seconds >= All[i].time) index = i;
        return index;
    }
}
