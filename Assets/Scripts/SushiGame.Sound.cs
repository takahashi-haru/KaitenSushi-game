using UnityEngine;

// ゲームの様子を見て、曲と効果音を鳴らす。
// 毎こま「前のこまと何が変わったか」を調べるので、ゲームの動きのコードは変えなくてよい。
public partial class SushiGame
{
    const string SoundKey = "SoundOff";
    Sound sound;

    public bool SoundOn { get; private set; } = true;
    public Sound.Song SongNow => sound?.Playing ?? Sound.Song.None;   // 確認用

    // 前のこまの様子
    State heardState;
    float heardTime, heardElapsed, heardJump, heardSlip, heardDark;
    int heardLane, heardHands, heardLevel, heardMode, heardBroken;
    HandState heardHand;
    bool heardWasabi, heardDodged, heardExpress;

    public void ToggleSound()
    {
        SoundOn = !SoundOn;
        if (!NoSave) PlayerPrefs.SetInt(SoundKey, SoundOn ? 0 : 1);
        PhoneSound(SoundOn);
    }

    void StartSound()
    {
        SoundOn = PlayerPrefs.GetInt(SoundKey, 0) == 0;
        PhoneSound(SoundOn);
        sound = new Sound(transform);
        LoadVolumes();
        ApplyVolumes();
        heardState = (State)(-1);
        heardMode = Mode;
    }

    // 曲は作るのに少し時間がかかる。起動を待たせないように、タイトル画面の裏で1つずつ作っておく
    int prepared, prepareWait;
    int awakeFrames;             // 音の仕組みが起きてから、何こまたったか

    void PrepareSongs()
    {
        if (prepared > Difficulty.All.Length || ++prepareWait < 20) return;
        prepareWait = 0;
        if (prepared == 0) sound.Prepare(Sound.Song.Play, Mode);
        else if (prepared == 1) sound.Prepare(Sound.Song.Sea);
        else sound.Prepare(Sound.Song.Play, (Mode + prepared - 1) % Difficulty.All.Length);
        prepared++;
    }

    // その秒を、いまのこまで通りすぎた（飛ばしたときは鳴らさない）
    bool Heard(float time) => heardTime < time && StateTime >= time && StateTime - heardTime < 0.5f;

    void Listen(float dt)
    {
        if (sound == null) StartSound();
        AudioListener.pause = false;
        // 自動テストの間は、音を出さない
        AudioListener.volume = SoundOn && !NoSave ? 1f : 0f;

        // 音の仕組みが起きてから、少しだけ（3こま）待って鳴らし始める
        awakeFrames = AudioAwake() ? awakeFrames + 1 : 0;
        bool wasAwake = sound.Awake;
        sound.SetAwake(awakeFrames >= 3);
        // 最初のタップで開店したときは、開店の合図がまだ鳴っていないので、ここで鳴らす
        if (sound.Awake && !wasAwake && Now == State.Playing && Elapsed < 1.5f) sound.Play(Sound.Sfx.Start);

        bool entered = Now != heardState || (Now == State.Playing && Elapsed < heardElapsed);
        if (entered) heardTime = 0f;

        switch (Now)
        {
            case State.Title:
                sound.Music(Sound.Song.Title);
                PrepareSongs();
                if (!entered && Mode != heardMode) sound.Play(Sound.Sfx.Tap);
                break;

            case State.Playing:
                if (entered)
                {
                    sound.Stop();
                    sound.Play(Sound.Sfx.Start);
                }
                else ListenPlay();
                // 毎こま呼んでよい（もう流れていれば何もしない）。音が眠っていたときは、起きたところで流れ始める
                sound.Music(Sound.Song.Play, Mode);
                // 30秒から太鼓が加わる。急行とラッシュは速くなる
                float speed = 1f + (Rush ? 0.08f : 0f) + (ExpressNow ? 0.08f : 0f);
                sound.Mix(Elapsed >= 30f, Darkness, speed, dt);
                break;

            case State.Knocked:
                if (entered) { sound.Stop(); sound.Play(Sound.Sfx.Fall); }
                break;

            case State.Caught:
                if (entered) { sound.Stop(); sound.Play(Sound.Sfx.Grab); }
                break;

            case State.Eaten:
                if (entered) sound.Stop();
                if (Heard(1.5f)) sound.Play(Sound.Sfx.Eaten);
                break;

            case State.Trashed:
                if (entered) sound.Stop();
                if (Heard(0.9f)) sound.Play(Sound.Sfx.Lid);
                if (Heard(1.1f)) sound.Play(Sound.Sfx.Chin);
                break;

            case State.Clear when PracticeEnd:
                if (entered) { sound.Stop(); sound.Play(Sound.Sfx.Chin); }
                break;

            case State.Clear:
                if (entered) { sound.Stop(); sound.Play(Sound.Sfx.Fanfare); }
                // 海に切りかわったら、波の音と曲
                if (StateTime >= SeaAt) sound.Music(Sound.Song.Sea);
                if (Heard(JumpAt)) sound.Play(Sound.Sfx.Jump);
                if (Heard(DiveAt) || Heard(FishAt) || Heard(FishAt + 1.5f) || Heard(FishAt + 3.6f)) sound.Play(Sound.Sfx.Splash);
                break;
        }

        heardState = Now;
        heardTime = StateTime;
        heardElapsed = Elapsed;
        heardMode = Mode;
        heardJump = me.jumpedAt;
        heardLane = me.lane;
        heardSlip = me.slip;
        heardDodged = me.dodged;
        heardHands = HandChanges;
        heardHand = Hand;
        heardLevel = Level;
        heardWasabi = HasWasabi;
        heardExpress = ExpressComing;
        heardDark = Darkness;
        heardBroken = brokenLane;
    }

    // 遊んでいる間の効果音
    void ListenPlay()
    {
        if (me.jumpedAt > heardJump) sound.Play(Sound.Sfx.Jump);
        if (me.lane != heardLane) sound.Play(Sound.Sfx.Move);
        if (me.slip > heardSlip + 0.5f) sound.Play(Sound.Sfx.Slip);
        if (me.dodged && !heardDodged) sound.Play(Sound.Sfx.Dodge);

        // 手や箸が来る合図。フェイントで向きが変わったときも鳴らす
        if (HandChanges != heardHands && Hand == HandState.Warn)
            sound.Play(Kind == Attack.Chop ? Sound.Sfx.WarnChop : Kind == Attack.Hand ? Sound.Sfx.WarnHand : Sound.Sfx.WarnSweep);
        if (Hand == HandState.Strike && heardHand == HandState.Warn) sound.Play(Sound.Sfx.Strike);
        if (Hand == HandState.Spicy && heardHand != HandState.Spicy) sound.Play(Sound.Sfx.Spicy);

        if (HasWasabi && !heardWasabi) sound.Play(Sound.Sfx.Wasabi);
        if (Level > heardLevel) sound.Play(Sound.Sfx.Level);
        if (ExpressComing && !heardExpress) sound.Play(Sound.Sfx.Express);
        if (Darkness > 0f && heardDark <= 0f) sound.Play(Sound.Sfx.Power);
        if (brokenLane != 0 && heardBroken == 0) sound.Play(Sound.Sfx.Buzzer);
    }
}
