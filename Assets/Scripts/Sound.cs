using System.Collections.Generic;
using UnityEngine;

// 曲と効果音を、全部プログラムで作って鳴らす。
// 音のファイルは使わないので、他の人の曲の権利を気にしなくてよく、ゲームも大きくならない。
public class Sound
{
    public enum Song { None, Title, Play, Sea }

    public enum Sfx
    {
        Tap, Start, Jump, Move, WarnHand, WarnSweep, WarnChop, Strike, Dodge, Wasabi, Spicy, Slip,
        Fall, Grab, Lid, Chin, Eaten, Express, Power, Buzzer, Level, Fanfare, Splash
    }

    public const int Rate = 32000;          // 1秒あたりの波の数
    const float MusicVolume = 0.42f;
    public static float MusicScale = 1f;    // 紹介動画の材料を撮るときだけ、曲を消す（0）
    const float EffectVolume = 0.8f;

    float musicLevel = 1f;                  // 遊ぶ人が決めた曲の大きさ（0〜1）。効果音のほうは effects.volume に入れる
    float MusicLoud => MusicScale * MusicVolume * musicLevel;

    readonly AudioSource music, drums, muffled, effects;
    readonly Dictionary<Sfx, AudioClip> sounds = new Dictionary<Sfx, AudioClip>();
    readonly Dictionary<string, AudioClip[]> songs = new Dictionary<string, AudioClip[]>();
    Song playing = Song.None;
    int playingLevel = -1;
    float drumLevel;

    public Song Playing => playing;

    // 音を鳴らせる状態か。眠っている間に鳴らした曲は、起きても鳴らないことがあるので、起きるまで待つ
    public bool Awake { get; private set; } = true;

    public void SetAwake(bool on)
    {
        if (on == Awake) return;
        if (!on) Stop();
        Awake = on;
    }

    public Sound(Transform parent)
    {
        var holder = new GameObject("Sound");
        holder.transform.SetParent(parent, false);
        AudioSource Make(bool loop)
        {
            var a = holder.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            return a;
        }
        music = Make(true);
        drums = Make(true);
        muffled = Make(true);
        effects = Make(false);
        foreach (Sfx s in System.Enum.GetValues(typeof(Sfx))) sounds[s] = Clip(s.ToString(), Render(s));
    }

    // 遊ぶ人が決めた大きさ（0〜1）。鳴っている途中でも、すぐ変わる
    public void SetLevels(float songs, float effect)
    {
        musicLevel = songs;
        effects.volume = effect;
        if (playing != Song.Play) music.volume = MusicLoud;   // 遊んでいる間の曲は、Mix が毎こま決める
    }

    public (float music, float effects) LoudNow => (music.volume, effects.volume);   // 確認用

    public void Play(Sfx s, float volume = 1f)
    {
        if (Awake) effects.PlayOneShot(sounds[s], EffectVolume * volume);
    }

    // 曲を流す。同じ曲が流れていれば何もしない。level は難しさ（0〜2）
    public void Music(Song song, int level = 0)
    {
        if (!Awake) return;
        if (song != Song.Play) level = 0;
        if (song == playing && level == playingLevel) return;
        Stop();
        playing = song;
        playingLevel = level;
        if (song == Song.None) return;

        var clips = Prepare(song, level);
        music.clip = clips[0];
        drums.clip = clips[1];
        muffled.clip = clips[2];
        music.pitch = drums.pitch = muffled.pitch = 1f;
        music.volume = MusicLoud;
        drums.volume = muffled.volume = 0f;
        drumLevel = 0f;
        // 同じ瞬間に流し始めると、重ねた音がずれない
        music.Play();
        if (drums.clip != null) drums.Play();
        if (muffled.clip != null) muffled.Play();
    }

    // 曲を作っておく（作るのに少し時間がかかるので、流す前に済ませる）。一度作った曲は取っておく
    public AudioClip[] Prepare(Song song, int level = 0)
    {
        if (song != Song.Play) level = 0;
        string key = song + "_" + level;
        if (songs.TryGetValue(key, out var clips)) return clips;
        if (song == Song.Play)
        {
            RenderPlay(level, out var main, out var extra);
            clips = new[] { Clip(key, main), Clip(key + "_drums", extra), Clip(key + "_dark", Muffle(main)) };
        }
        else clips = new[] { Clip(key, song == Song.Title ? RenderTitle() : RenderSea()), null, null };
        return songs[key] = clips;
    }

    public void Stop()
    {
        music.Stop();
        drums.Stop();
        muffled.Stop();
        playing = Song.None;
        playingLevel = -1;
    }

    // 遊んでいる間の曲の調整。drum=太鼓を足す、dark=停電の暗さ(0〜1)、speed=曲の速さ
    public void Mix(bool drum, float dark, float speed, float dt)
    {
        if (playing != Song.Play) return;
        drumLevel = Mathf.MoveTowards(drumLevel, drum ? 1f : 0f, dt / 0.8f);
        music.volume = MusicLoud * (1f - dark);
        drums.volume = MusicLoud * drumLevel * (1f - dark * 0.8f);
        muffled.volume = MusicLoud * dark * 0.7f;
        music.pitch = drums.pitch = muffled.pitch = Mathf.MoveTowards(music.pitch, speed, dt * 0.4f);
    }

    static AudioClip Clip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ───────── 楽器 ─────────

    static System.Random noise = new System.Random(7);
    static float Noise() => (float)noise.NextDouble() * 2f - 1f;

    // 足しこむ。はみ出した分は頭に回すので、曲のつなぎ目が切れない
    static void Put(float[] to, int at, float v) => to[at % to.Length] += v;

    static int Samples(float seconds) => (int)(seconds * Rate);

    // 弦をはじいた音（三味線・琴）。bright が大きいほど固い音、keep が大きいほど長くのびる
    static void Pluck(float[] to, int at, float hz, float volume, float seconds, float bright, float keep)
    {
        float period = Rate / hz - 0.5f;
        int n = Samples(seconds);
        var y = new float[n];
        float soft = 0f;
        for (int i = 0; i < n; i++)
        {
            if (i < period)
            {
                soft += (Noise() - soft) * bright;
                y[i] = soft;
            }
            else
            {
                float p = i - period;
                int k = (int)p;
                float f = p - k;
                float a = y[k] + (y[k + 1] - y[k]) * f;
                float b = k > 0 ? y[k - 1] + (y[k] - y[k - 1]) * f : a;
                y[i] = (a + b) * 0.5f * keep;
            }
            float fade = Mathf.Clamp01((n - i) / (n * 0.15f));
            Put(to, at + i, y[i] * volume * fade);
        }
    }

    // 高さが hz から hz2 へ変わる音。decay が大きいほどすぐ消える
    static void Tone(float[] to, int at, float hz, float hz2, float seconds, float volume, float decay, float edge = 0f)
    {
        int n = Samples(seconds);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)n;
            phase += Mathf.Lerp(hz, hz2, k) / Rate * Mathf.PI * 2f;
            float v = Mathf.Sin(phase) + edge * Mathf.Sin(phase * 3f);
            float env = Mathf.Min(1f, i / (Rate * 0.003f)) * Mathf.Exp(-decay * i / Rate) * Mathf.Clamp01((n - i) / (Rate * 0.01f));
            Put(to, at + i, v * volume * env);
        }
    }

    // 雑音。low は通す高さ（1で全部、小さいほどこもる）。swell は山なりの音量
    static void Hiss(float[] to, int at, float seconds, float volume, float low, float decay, bool swell = false)
    {
        int n = Samples(seconds);
        float v = 0f;
        for (int i = 0; i < n; i++)
        {
            v += (Noise() - v) * low;
            float env = swell ? Mathf.Sin(Mathf.PI * i / n) : Mathf.Exp(-decay * i / Rate) * Mathf.Clamp01((n - i) / (Rate * 0.005f));
            Put(to, at + i, v * volume * env);
        }
    }

    // 笛
    static void Flute(float[] to, int at, float hz, float seconds, float volume)
    {
        int n = Samples(seconds);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float shake = t > 0.25f ? Mathf.Sin(t * Mathf.PI * 2f * 5.2f) * 0.007f : 0f;
            phase += hz * (1f + shake) / Rate * Mathf.PI * 2f;
            float env = Mathf.Min(1f, t / 0.07f) * Mathf.Clamp01((seconds - t) / 0.12f);
            Put(to, at + i, (Mathf.Sin(phase) + 0.22f * Mathf.Sin(phase * 2f) + 0.05f * Noise()) * volume * env);
        }
    }

    static void Taiko(float[] to, int at, float volume)
    {
        Tone(to, at, 140f, 52f, 0.4f, volume, 8f, 0.12f);
        Hiss(to, at, 0.03f, volume * 0.7f, 0.25f, 90f);
    }

    static void Shime(float[] to, int at, float volume)
    {
        Tone(to, at, 430f, 320f, 0.09f, volume, 45f);
        Hiss(to, at, 0.07f, volume * 0.8f, 0.6f, 60f);
    }

    // お祭りの鉦（チャンチキ）
    static void Kane(float[] to, int at, float volume)
    {
        Tone(to, at, 1180f, 1180f, 0.14f, volume, 28f);
        Tone(to, at, 2844f, 2844f, 0.1f, volume * 0.6f, 40f);
        Tone(to, at, 4602f, 4602f, 0.06f, volume * 0.3f, 60f);
    }

    // 拍子木
    static void Clack(float[] to, int at, float volume)
    {
        Tone(to, at, 1900f, 1860f, 0.12f, volume, 55f);
        Tone(to, at, 2730f, 2700f, 0.08f, volume * 0.6f, 80f);
        Hiss(to, at, 0.008f, volume, 0.9f, 200f);
    }

    // ───────── 曲 ─────────

    // 音の番号 → 高さ。scale は1オクターブの中の5つの音。番号5は1オクターブ上
    static float Pitch(int[] scale, int degree, float root)
    {
        int octave = Mathf.FloorToInt(degree / 5f);
        return root * Mathf.Pow(2f, (scale[degree - octave * 5] + octave * 12) / 12f);
    }

    static readonly int[] Bright = { 0, 2, 4, 7, 9 };   // 初級：のどか
    static readonly int[] Matsuri = { 0, 2, 5, 7, 9 };  // 中級：お祭り
    static readonly int[] Tense = { 0, 1, 5, 7, 8 };    // 高級：緊張感（都節）
    const float Root = 293.66f;                         // もとになる高さ（レ）

    // 遊んでいる間の主旋律。8小節。数字は音の番号、点は休み
    const string Theme =
        "5 5 7 . 8 7 5 .   4 5 7 5 4 . 3 .   5 5 7 . 8 9 10 .   9 8 7 8 5 . . . " +
        "10 . 10 9 8 . 9 8   7 . 8 7 5 . 4 5   7 7 8 . 9 8 7 5   4 3 4 5 5 . . .";

    static readonly int[] BassLine = { 0, 3, 0, 3, 0, 3, 2, 3, 0, 3, 0, 3, 2, 3, 0, 0, 0, 3, 2, 3, 2, 3, 0, 3, 2, 3, 0, 3, 2, 3, 0, 0 };

    static string[] Words(string text) => text.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);

    public static void RenderPlay(int level, out float[] main, out float[] extra)
    {
        var scale = level == 0 ? Bright : level == 1 ? Matsuri : Tense;
        float bpm = level == 0 ? 116f : level == 1 ? 128f : 142f;
        int step = Samples(30f / bpm);          // 8分音符ひとつ分
        main = new float[step * 64];
        extra = new float[step * 64];
        noise = new System.Random(11 + level);

        var notes = Words(Theme);
        for (int i = 0; i < 64; i++)
        {
            int at = i * step, beat = i % 8;
            if (notes[i] != ".")
            {
                float hz = Pitch(scale, int.Parse(notes[i]), Root);
                Pluck(main, at, hz, 0.55f, 0.5f, 0.85f, 0.992f);       // 三味線
                Tone(main, at, hz, hz, 0.1f, 0.1f, 25f);
            }
            if (i % 2 == 0)
            {
                float low = Pitch(scale, BassLine[i / 2] - 5, Root) * 0.5f;
                Tone(main, at, low, low, 0.3f, 0.3f, 7f, 0.15f);
            }
            if (beat == 2 || beat == 6) Shime(main, at, 0.2f);
            if (beat == 3 || beat == 7) Kane(main, at, 0.05f);
            if (i == 62 || i == 63) Clack(main, at, 0.18f);

            // ここから下は、30秒たつと加わる太鼓
            if (beat == 0) Taiko(extra, at, 0.75f);
            if (beat == 3) Taiko(extra, at, 0.4f);
            if (beat == 4) Taiko(extra, at, 0.6f);
            if (beat == 6 || beat == 7) Clack(extra, at, 0.08f);
            if (i % 2 == 0) Kane(extra, at, 0.07f);
            if (level == 2) { Shime(extra, at + step / 2, 0.07f); }   // 高級はこまかく刻む
        }
        Level(main, extra, 0.85f);
    }

    // タイトル：のんびりした店内の曲（琴と笛）
    public static float[] RenderTitle()
    {
        int step = Samples(30f / 92f);
        var to = new float[step * 64];
        noise = new System.Random(3);
        int[][] chords = { new[] { 0, 2, 3 }, new[] { 2, 3, 5 }, new[] { -1, 1, 3 }, new[] { 0, 2, 3 } };
        int[] shape = { 0, 1, 2, 1, 3, 2, 1, 2 };
        for (int i = 0; i < 64; i++)
        {
            var c = chords[(i / 8) % 4];
            int k = shape[i % 8];
            int degree = k == 3 ? c[0] + 5 : c[k];
            Pluck(to, i * step, Pitch(Bright, degree, Root), i % 8 == 0 ? 0.45f : 0.3f, 1.1f, 0.45f, 0.997f);
        }
        // 笛：数字の長さは、次の数字まで
        Melody(to, step, Bright, "7 - - - 8 - 7 -   5 - - - - - . .   8 - - - 10 - 9 -   8 - 7 - - - . .   " +
                                 "7 - - - 8 - 7 -   9 - - - 8 - - -   7 - 5 - 4 - 7 -   5 - - - - - . .", 0.16f);
        Level(to, null, 0.8f);
        return to;
    }

    // クリア：波の音と、ゆったりした曲
    public static float[] RenderSea()
    {
        int step = Samples(30f / 72f);
        var to = new float[step * 64];
        noise = new System.Random(5);
        int[] roots = { 0, -2, -1, -3, 0, -2, -3, 0 };
        int[] shape = { 0, 3, 5, 7, 8, 7, 5, 3 };
        for (int i = 0; i < 64; i++)
            Pluck(to, i * step, Pitch(Bright, roots[i / 8] + shape[i % 8], Root * 0.5f), 0.32f, 1.6f, 0.35f, 0.998f);
        Melody(to, step, Bright, "10 - - - - - 9 -   8 - - - - - - -   9 - - - 10 - 12 -   10 - - - - - . .   " +
                                 "12 - - - 10 - 9 -   8 - - - 9 - 7 -   8 - 9 - 10 - 9 -   10 - - - - - - -", 0.15f);
        // 寄せては返す波（曲の長さの中でちょうど4回）
        float v = 0f;
        for (int i = 0; i < to.Length; i++)
        {
            v += (Noise() - v) * 0.07f;
            float swell = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * 2f * 4f * i / to.Length);
            to[i] += v * 0.55f * swell * swell;
        }
        Level(to, null, 0.8f);
        return to;
    }

    static void Melody(float[] to, int step, int[] scale, string text, float volume)
    {
        var notes = Words(text);
        for (int i = 0; i < notes.Length; i++)
        {
            if (notes[i] == "-" || notes[i] == ".") continue;
            int end = i + 1;
            while (end < notes.Length && notes[end] == "-") end++;
            Flute(to, i * step, Pitch(scale, int.Parse(notes[i]), Root), (end - i) * step / (float)Rate, volume);
        }
    }

    // いちばん大きいところが peak になるようにそろえる（2つ渡すと、重ねた大きさでそろえる）
    static void Level(float[] a, float[] b, float peak)
    {
        float max = 0.001f;
        for (int i = 0; i < a.Length; i++) max = Mathf.Max(max, Mathf.Abs(a[i] + (b != null ? b[i] : 0f)));
        float k = peak / max;
        for (int i = 0; i < a.Length; i++)
        {
            a[i] *= k;
            if (b != null) b[i] *= k;
        }
    }

    // 停電中の、こもった音
    static float[] Muffle(float[] from)
    {
        var to = new float[from.Length];
        float a = 0f, b = 0f;
        for (int pass = 0; pass < 2; pass++)     // 2回目で、頭とお尻がつながる
            for (int i = 0; i < from.Length; i++)
            {
                a += (from[i] - a) * 0.1f;
                b += (a - b) * 0.1f;
                to[i] = Mathf.Clamp(b * 1.5f, -1f, 1f);
            }
        return to;
    }

    // ───────── 効果音 ─────────

    public static float[] Render(Sfx s)
    {
        noise = new System.Random(100 + (int)s);
        float[] d;
        float loud = 0.8f;
        float[] New(float seconds) => new float[Samples(seconds)];
        int At(float seconds) => Samples(seconds);

        switch (s)
        {
            case Sfx.Tap:
                d = New(0.08f); Tone(d, 0, 900f, 600f, 0.07f, 1f, 45f); loud = 0.35f; break;
            case Sfx.Start:     // 拍子木「カン、カン！」
                d = New(0.5f); Clack(d, 0, 1f); Clack(d, At(0.18f), 1f); break;
            case Sfx.Jump:      // ピョン
                d = New(0.2f); Tone(d, 0, 330f, 880f, 0.18f, 1f, 9f, 0.15f); loud = 0.55f; break;
            case Sfx.Move:      // シュッ
                d = New(0.14f); Hiss(d, 0, 0.13f, 1f, 0.35f, 0f, true); loud = 0.45f; break;
            case Sfx.WarnHand:  // ピピッ
                d = New(0.24f); Tone(d, 0, 1320f, 1320f, 0.07f, 1f, 5f, 0.3f); Tone(d, At(0.11f), 1760f, 1760f, 0.1f, 1f, 5f, 0.3f); loud = 0.7f; break;
            case Sfx.WarnSweep: // ビビビッ（跳ぶしかないときは、ちがう音）
                d = New(0.4f); for (int i = 0; i < 3; i++) Tone(d, At(0.12f * i), 620f + 90f * i, 620f + 90f * i, 0.09f, 1f, 4f, 0.5f); break;
            case Sfx.WarnChop:  // カチカチッ（箸）
                d = New(0.26f); Clack(d, 0, 1f); Clack(d, At(0.09f), 1f); loud = 0.75f; break;
            case Sfx.Strike:    // ブンッ
                d = New(0.3f); Hiss(d, 0, 0.16f, 1f, 0.18f, 0f, true); Tone(d, At(0.1f), 120f, 60f, 0.18f, 0.8f, 16f); break;
            case Sfx.Dodge:     // キラッ
                d = New(0.6f); for (int i = 0; i < 4; i++) Tone(d, At(0.055f * i), 1568f * Mathf.Pow(2f, i * 4 / 12f), 1568f * Mathf.Pow(2f, i * 4 / 12f), 0.35f, 0.7f, 10f); loud = 0.7f; break;
            case Sfx.Wasabi:    // シャキーン
                d = New(0.6f); Hiss(d, 0, 0.1f, 0.5f, 0.9f, 30f); Tone(d, 0, 700f, 2100f, 0.18f, 0.8f, 3f); Tone(d, At(0.16f), 2093f, 2093f, 0.4f, 0.8f, 8f); Tone(d, At(0.16f), 3136f, 3136f, 0.3f, 0.5f, 10f); loud = 0.65f; break;
            case Sfx.Spicy:     // ジュワッ、ヒー！
                d = New(0.8f); Hiss(d, 0, 0.6f, 0.8f, 0.7f, 5f); Tone(d, At(0.12f), 700f, 1500f, 0.22f, 0.8f, 2f, 0.3f); Tone(d, At(0.34f), 1500f, 900f, 0.35f, 0.8f, 4f, 0.3f); break;
            case Sfx.Slip:      // ツルーッ
                d = New(0.45f); Tone(d, 0, 1500f, 300f, 0.4f, 1f, 4f); Hiss(d, 0, 0.3f, 0.25f, 0.5f, 0f, true); loud = 0.65f; break;
            case Sfx.Fall:      // ドンッ、ヒュー
                d = New(0.8f); Taiko(d, 0, 1f); Tone(d, At(0.1f), 800f, 220f, 0.65f, 0.4f, 2.5f); break;
            case Sfx.Grab:      // ガシッ
                d = New(0.4f); Hiss(d, 0, 0.09f, 1f, 0.5f, 40f); Tone(d, 0, 180f, 70f, 0.25f, 1f, 14f, 0.3f); break;
            case Sfx.Lid:       // バタン
                d = New(0.4f); Hiss(d, 0, 0.2f, 1f, 0.2f, 22f); Tone(d, 0, 110f, 55f, 0.3f, 1f, 12f); Tone(d, 0, 640f, 600f, 0.12f, 0.25f, 30f); break;
            case Sfx.Chin:      // チーン
                d = New(2.2f); Tone(d, 0, 2093f, 2093f, 2.1f, 0.8f, 2.2f); Tone(d, 0, 2104f, 2104f, 2.1f, 0.5f, 2.2f); Tone(d, 0, 5650f, 5650f, 0.8f, 0.25f, 6f); loud = 0.7f; break;
            case Sfx.Eaten:     // さみしい三つの音
                d = New(2.2f); Flute(d, 0, 587.33f, 0.38f, 0.7f); Flute(d, At(0.42f), 466.16f, 0.38f, 0.7f); Flute(d, At(0.84f), 392f, 1.1f, 0.7f); Pluck(d, At(0.84f), 196f, 0.6f, 1.2f, 0.4f, 0.997f); loud = 0.65f; break;
            case Sfx.Express:   // ピンポーン
                d = New(1.1f); Tone(d, 0, 1318.5f, 1318.5f, 0.5f, 1f, 5f, 0.1f); Tone(d, At(0.28f), 1046.5f, 1046.5f, 0.8f, 1f, 4f, 0.1f); break;
            case Sfx.Power:     // バツン
                d = New(0.7f); Hiss(d, 0, 0.05f, 1f, 0.8f, 60f); Tone(d, 0, 420f, 40f, 0.65f, 0.9f, 3f, 0.4f); break;
            case Sfx.Buzzer:    // ブーッ、ブーッ
                d = New(0.7f); for (int i = 0; i < 2; i++) { Tone(d, At(0.32f * i), 196f, 196f, 0.24f, 1f, 1f, 0.6f); Tone(d, At(0.32f * i), 208f, 208f, 0.24f, 0.7f, 1f, 0.6f); } loud = 0.6f; break;
            case Sfx.Level:     // ジャジャン！
                d = New(0.9f);
                Pluck(d, 0, 587.33f, 1f, 0.3f, 0.9f, 0.993f); Taiko(d, 0, 0.7f);
                Pluck(d, At(0.14f), 880f, 1f, 0.7f, 0.9f, 0.995f); Pluck(d, At(0.14f), 1174.66f, 0.8f, 0.7f, 0.9f, 0.995f); Taiko(d, At(0.14f), 1f); Kane(d, At(0.14f), 0.3f); break;
            case Sfx.Fanfare:   // クリアの合図
                d = New(2.4f);
                float[] up = { 587.33f, 739.99f, 880f, 1174.66f };
                for (int i = 0; i < up.Length; i++) { Pluck(d, At(0.13f * i), up[i], 0.9f, 1.2f, 0.85f, 0.997f); Taiko(d, At(0.13f * i), 0.5f); }
                Flute(d, At(0.52f), 1174.66f, 1.3f, 0.5f); Flute(d, At(0.52f), 880f, 1.3f, 0.35f); Taiko(d, At(0.52f), 1f); Kane(d, At(0.52f), 0.3f); break;
            default:            // ザブーン
                d = New(1.1f); Hiss(d, 0, 1f, 1f, 0.3f, 4f); Hiss(d, 0, 0.5f, 0.8f, 0.04f, 3f); Tone(d, 0, 140f, 50f, 0.3f, 0.6f, 10f); break;
        }
        Level(d, null, loud);
        return d;
    }
}
