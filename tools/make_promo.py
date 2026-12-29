# 紹介動画（1080×1080、1秒60こま、音つき）を組み立てる。
# 材料は、Mac 版を -promo を付けて起動して撮ったもの（Assets/Scripts/Promo.cs の説明を参照）。
# 使い方：python3 tools/make_promo.py 材料のフォルダ 文字のフォント 出力.mp4 [確認用の絵.jpg]
#   材料のフォルダ：S（初級）・H（高級）・L（高級で最後に負ける）・E（初級で手につかまる）・still/still.png（文字のないタイトル）
#   曲は Shots/sounds（メニューにはない SushiCheck.Sounds で作る）を使う。動画の変換には imageio-ffmpeg が必要
import subprocess, sys, wave
from multiprocessing import Pool
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont
import imageio_ffmpeg

SRC, FONT, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
FPS, RATE = 60, 48000
BEAT = 60 / 142 * FPS                      # 高級の曲の1拍（こま）。場面の切りかわりを曲に合わせる
SIZE, TOP, GAME = 1080, 190, 810           # 全体の大きさ、上の帯の高さ、ゲームの絵の高さ

RED, DARK, CREAM, GOLD = (150, 16, 20), (74, 8, 12), (255, 247, 230), (255, 214, 64)

# 場面：(材料, 始まりの秒, 長さ（拍）, 説明の文字, 大事な所の色を変えるか)
CUTS = [
    ("S", 3.05, 6, "あなたは、お寿司です。", False),
    ("H", 26.70, 4, "食べられる前に、逃げろ！", False),
    ("E", 4.10, 9, "つかまったら、食べられる。", False),
    ("H", 20.30, 4, "「高級」は、90秒。", True),
    ("H", 32.50, 4, "上から、箸。", False),
    ("H", 60.95, 4, "全レーンに、手。", False),
    ("H", 65.10, 4, "停電。", False),
    ("H", 69.30, 4, "急行レーン。", False),
    ("H", 75.35, 4, "レーン故障。", False),
    ("H", 79.75, 8, "ぜんぶ、いっぺんに来る。", True),
    ("L", None, 12, "あと、3秒…！", False),        # 始まりは、つかまる瞬間から逆算する
]
END = 9                                    # 最後の案内（拍）


def lines(name):
    return [l.split("\t") for l in open(f"{SRC}/{name}/log.tsv", encoding="utf-8").read().splitlines()]


caught = next(i for i, l in enumerate(lines("L")) if l[2] in ("Caught", "Knocked"))   # 負けた瞬間のこま
HIT = 4                                    # 最後の場面の、何拍目で負けるか
plan, at = [], 0.0                         # (動画の始まりのこま, 終わりのこま, 材料, 材料の始まりのこま, 文字, 色)
for name, start, beats, text, hot in CUTS:
    first = round(start * FPS) if start is not None else caught - round(HIT * BEAT)
    plan.append((round(at), round(at + beats * BEAT), name, first, text, hot))
    at += beats * BEAT
end_from, total = round(at), round(at + END * BEAT)
lose_at = plan[-1][0] + (caught - plan[-1][3])


def font(size):
    return ImageFont.truetype(FONT, round(size))


def write(img, xy, text, size, fill, edge=None, width=0.0, bold=0.022):
    d, f = ImageDraw.Draw(img), font(size)
    if edge: d.text(xy, text, font=f, anchor="mm", fill=edge, stroke_width=round(size * width), stroke_fill=edge)
    d.text(xy, text, font=f, anchor="mm", fill=fill, stroke_width=max(1, round(size * bold)), stroke_fill=fill)


def fit(text, size, wide):
    while font(size).getlength(text) > wide: size -= 2
    return size


def frame(i):
    if i >= end_from: return ending(i - end_from)
    start, stop, name, first, text, hot = next(p for p in plan if p[0] <= i < p[1])
    age = i - start
    if name == "L" and i >= lose_at + 1.0 * FPS:       # 負けたあとは、文字を変える
        text, hot, age = "クリアできる人、いる？", True, i - round(lose_at + 1.0 * FPS)
    img = Image.new("RGB", (SIZE, SIZE), DARK)
    shot = Image.open(f"{SRC}/{name}/f_{first + i - start:05d}.jpg").resize((SIZE, GAME), Image.LANCZOS)
    img.paste(shot, (0, TOP))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, SIZE, TOP - 7), fill=RED)
    d.rectangle((0, TOP - 7, SIZE, TOP), fill=GOLD)
    d.rectangle((0, TOP + GAME, SIZE, TOP + GAME + 5), fill=GOLD)
    write(img, (SIZE / 2, TOP + GAME + 43), "食べられてたまるか！　無料・ブラウザですぐ遊べる", 34, CREAM)
    pop = 1 + 0.28 * max(0, 1 - age / 8) ** 2           # 出た瞬間に少し大きく
    if i < 8: pop = 1                                   # 最初の1枚は、止まった絵としても見られる
    size = fit(text, 104, 1000)
    pop = min(pop, 1050 / font(size).getlength(text))
    write(img, (SIZE / 2, 90), text, size * pop, GOLD if hot else (255, 255, 255), (60, 4, 8), 0.10)
    if start > 0 and i - start < 3 and name != "L":     # 切りかわりで一瞬光らせる
        img = Image.blend(img, Image.new("RGB", img.size, "white"), 0.45 * (1 - (i - start) / 3))
    return img.tobytes()


def ending(i):
    base = Image.open(f"{SRC}/still/still.png").convert("RGB")
    zoom = 1 + i / 1800                                 # ゆっくり寄る
    side = base.width / zoom
    x, y = (base.width - side) / 2, (base.height - side)
    img = base.crop((round(x), round(y), round(x + side), round(y + side))).resize((SIZE, SIZE), Image.LANCZOS)
    shade = Image.new("L", (1, SIZE))
    for k in range(SIZE): shade.putpixel((0, k), int(150 * max(0, 1 - k / 700)))
    img.paste(Image.new("RGB", img.size, (40, 4, 8)), (0, 0), shade.resize(img.size))
    pop = 1 + 0.35 * max(0, 1 - i / 10) ** 2
    write(img, (SIZE / 2, 150), "食べられてたまるか！", fit("食べられてたまるか！", 120, 960) * min(pop, 1.07), (255, 255, 255), (196, 20, 24), 0.12)
    for k, (text, size, y, color) in enumerate((("無料・インストールなし", 62, 300, GOLD), ("スマホでも、パソコンでも", 62, 392, GOLD), ("unityroom で公開中", 50, 490, (255, 255, 255)))):
        if i >= 14 + k * 13: write(img, (SIZE / 2, y), text, size, color, (40, 10, 10), 0.13)
    return img.tobytes()


# ---- 音 ----
def song(name):
    with wave.open(f"Shots/sounds/{name}.wav") as w:
        a = np.frombuffer(w.readframes(w.getnframes()), np.int16) / 32768.0
        t = np.arange(int(len(a) * RATE / w.getframerate())) * w.getframerate() / RATE
        return np.interp(t, np.arange(len(a)), a)


def fade(a, head, tail):
    a = a.copy()
    h, t = int(head * RATE), int(tail * RATE)
    if h: a[:h] *= np.linspace(0, 1, h)
    if t: a[-t:] *= np.linspace(1, 0, t)
    return a


def sound():
    out = np.zeros((total * RATE // FPS, 2))
    per = RATE // FPS
    for start, stop, name, first, _, _ in plan:         # 効果音は、場面と同じ所を切り出す
        clip = np.fromfile(f"{SRC}/{name}/sound.f32", np.float32).reshape(-1, 2)[first * per:(first + stop - start) * per]
        for c in (0, 1): out[start * per:start * per + len(clip), c] += fade(clip[:, c], 0.005, 0.03) * 0.95
    play = song("song_play2")
    n = lose_at * per                                   # 負けた瞬間に、曲が止まる
    bed = fade(np.tile(play, n // len(play) + 1)[:n], 0, 0.04) * 0.40
    out[:n] += bed[:, None]
    title = song("song_title")
    m = len(out) - end_from * per
    out[end_from * per:] += fade(np.tile(title, m // len(title) + 1)[:m], 0.01, 0.7)[:, None] * 0.55
    peak = np.abs(out).max()
    out = np.tanh(out * 1.15) / np.tanh(max(1.15 * peak, 1.0)) * 0.94
    print(f"音：いちばん大きい所 {peak:.2f} → {np.abs(out).max():.2f}")
    with wave.open("/tmp/promo_sound.wav", "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes((out * 32767).astype(np.int16).tobytes())


if __name__ == "__main__":
    print(f"長さ {total / FPS:.1f} 秒、負ける瞬間 {lose_at / FPS:.1f} 秒")
    if len(sys.argv) > 4:                               # 確認用：場面ごとの絵を並べる
        picks = [p[0] + 20 for p in plan] + [(p[0] + p[1]) // 2 for p in plan] + [2, lose_at + 5, lose_at + 100, end_from - 5, end_from + 5, total - 5]
        picks = sorted(set(picks))
        sheet = Image.new("RGB", (360 * 7, 360 * ((len(picks) + 6) // 7)))
        for k, i in enumerate(picks):
            sheet.paste(Image.frombytes("RGB", (SIZE, SIZE), frame(i)).resize((360, 360), Image.LANCZOS), (k % 7 * 360, k // 7 * 360))
        sheet.save(sys.argv[4], quality=88)
        sys.exit()
    sound()
    make = subprocess.Popen([imageio_ffmpeg.get_ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{SIZE}x{SIZE}",
        "-r", str(FPS), "-i", "-", "-i", "/tmp/promo_sound.wav", "-vf", "scale=out_color_matrix=bt709:out_range=tv", "-c:v", "libx264", "-preset", "medium", "-crf", "17",
        "-maxrate", "20M", "-bufsize", "30M", "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
        "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-shortest", OUT], stdin=subprocess.PIPE)
    with Pool(6) as pool:
        for data in pool.imap(frame, range(total), chunksize=8): make.stdin.write(data)
    make.stdin.close()
    sys.exit(make.wait())
