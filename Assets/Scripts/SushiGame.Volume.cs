using UnityEngine;
using UnityEngine.InputSystem;

// 音量の調整。曲と効果音を、別々に 0〜10 で決める。
// 開けるのはタイトルと結果の画面だけ（遊んでいる間に開くと、その間に負けてしまうため）。
public partial class SushiGame
{
    public const int VolumeMax = 10;
    static readonly string[] VolumeKeyNames = { "MusicLevel", "EffectLevel" };
    readonly int[] volumes = { VolumeMax, VolumeMax };   // 0 が曲、1 が効果音
    int slideRow = -1;                                   // 指（マウス）で動かしている棒

    public bool VolumeOpen { get; private set; }
    public int VolumeRow { get; private set; }           // キーで選んでいる棒
    public int VolumeOf(int row) => volumes[row];
    public bool VolumeReady => Now == State.Title || CanRestart && !RankHold && !NamePending;

    // 目盛りの半分で、耳にも半分くらいに聞こえるようにする
    static float Loudness(int level) => level * level / (float)(VolumeMax * VolumeMax);

    public (float music, float effects) LoudNow => sound?.LoudNow ?? (0f, 0f);   // 確認用

    void LoadVolumes()
    {
        for (int i = 0; i < volumes.Length; i++)
            volumes[i] = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKeyNames[i], VolumeMax), 0, VolumeMax);
    }

    void ApplyVolumes() => sound?.SetLevels(Loudness(volumes[0]), Loudness(volumes[1]));

    public void ToggleVolume()
    {
        VolumeOpen = !VolumeOpen && VolumeReady;
        slideRow = -1;
    }

    void SetVolume(int row, int level)
    {
        VolumeRow = row;
        level = Mathf.Clamp(level, 0, VolumeMax);
        // 「音：なし」のまま動かしても聞こえないので、音を出す
        if (!SoundOn && level > 0) ToggleSound();
        if (level == volumes[row]) return;
        volumes[row] = level;
        ApplyVolumes();
        if (!NoSave)
        {
            PlayerPrefs.SetInt(VolumeKeyNames[row], level);
            PlayerPrefs.Save();
        }
        if (row == 1) sound?.Play(Sound.Sfx.Tap);   // 今の大きさを聞かせる（曲は流れているので分かる）
    }

    public void DebugVolume(int row, int level) => SetVolume(row, level);   // 確認用

    void VolumeKeys(Keyboard k)
    {
        if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) VolumeRow = 0;
        if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) VolumeRow = 1;
        if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) SetVolume(VolumeRow, volumes[VolumeRow] - 1);
        if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) SetVolume(VolumeRow, volumes[VolumeRow] + 1);
        if (k.mKey.wasPressedThisFrame) ToggleSound();
        if (k.vKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame) ToggleVolume();
    }

    // 音量の窓を押したとき。窓の外を押すと閉じる
    void PressVolume(string id, float x)
    {
        slideRow = -1;
        switch (id)
        {
            case "less0": case "less1": SetVolume(id[4] - '0', volumes[id[4] - '0'] - 1); break;
            case "more0": case "more1": SetVolume(id[4] - '0', volumes[id[4] - '0'] + 1); break;
            case "bar0": case "bar1": slideRow = id[3] - '0'; SlideVolume(x); break;
            case "sound": ToggleSound(); sound?.Play(Sound.Sfx.Tap); break;
            case "panel": break;
            default: ToggleVolume(); sound?.Play(Sound.Sfx.Tap); break;
        }
    }

    // 棒の上をなぞっている間。左のはしより外なら 0
    void SlideVolume(float x)
    {
        if (slideRow < 0) return;
        float s = Screen.height / 720f;
        var bar = Hud.VolumeBar(Screen.width / s, slideRow);
        SetVolume(slideRow, Mathf.CeilToInt((x / s - bar.x) / bar.width * VolumeMax));
    }
}
