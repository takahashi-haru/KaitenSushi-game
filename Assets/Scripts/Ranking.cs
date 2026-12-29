using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// 高級のランキング（100位まで）。このパソコンの中に保存する。
public static class Ranking
{
    public const int Size = 100;
    const string Key = "Ranking";

    public class Entry { public string name; public float time; }

    static List<Entry> list;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() => list = null;

    public static IReadOnlyList<Entry> All => Load();

    static List<Entry> Load()
    {
        if (list != null) return list;
        list = new List<Entry>();
        foreach (var line in PlayerPrefs.GetString(Key, "").Split('\n'))
        {
            var p = line.Split('\t');
            if (p.Length == 2 && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var time))
                list.Add(new Entry { name = p[0], time = time });
        }
        return list;
    }

    // 記録を入れて、何番目か（0 が1位）を返す。100位に入れなければ -1
    public static int Add(float time, string name)
    {
        var l = Load();
        int at = l.FindIndex(e => time > e.time);   // 同じ秒数なら、先に出した人が上
        if (at < 0) at = l.Count;
        if (at >= Size) return -1;
        l.Insert(at, new Entry { name = name, time = time });
        if (l.Count > Size) l.RemoveAt(Size);
        Save();
        return at;
    }

    public static void Rename(int at, string name)
    {
        Load()[at].name = name;
        Save();
    }

    static void Save()
    {
        if (SushiGame.NoSave) return;   // テスト中は書きかえない
        var lines = new List<string>();
        foreach (var e in list) lines.Add(e.name + "\t" + e.time.ToString("0.000", CultureInfo.InvariantCulture));
        PlayerPrefs.SetString(Key, string.Join("\n", lines));
        PlayerPrefs.Save();
    }

    // テストと画面の確認用：見本の記録を作る（保存はしない）
    public static void Demo(int count)
    {
        SushiGame.NoSave = true;
        list = new List<Entry>();
        for (int i = 0; i < count; i++) list.Add(new Entry { name = "PLAYER" + (i + 1), time = 88f - i * 0.27f });
    }
}
