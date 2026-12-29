# X などにリンクを貼ったときに出る画像（1200×630）を、タイトル画面の画像から作る。
# 使い方：python3 tools/make_ogp.py 文字のないタイトル画面.png 出力.png
import sys
from PIL import Image, ImageDraw, ImageFont

FONT = "Assets/Resources/Font/SushiFont.otf"
S = 2                                  # 大きく描いてから縮めると、文字のふちがなめらかになる
W, H = 1200 * S, 630 * S

shot = Image.open(sys.argv[1]).convert("RGB")
tall = shot.width * 630 / 1200         # 下をそろえて切り出す（主役のお寿司を残す）
img = shot.crop((0, round(shot.height - tall), shot.width, shot.height)).resize((W, H), Image.LANCZOS)
draw = ImageDraw.Draw(img)

def words(text, y, size, edge, fill="white"):
    font = ImageFont.truetype(FONT, size * S)
    draw.text((W / 2, y * S), text, font=font, anchor="mm", fill=fill, stroke_width=round(size * S * 0.11), stroke_fill=edge)
    draw.text((W / 2, y * S), text, font=font, anchor="mm", fill=fill, stroke_width=round(size * S * 0.012), stroke_fill=fill)

words("食べられてたまるか！", 120, 104, (196, 20, 24))
words("お寿司になって90秒逃げ切れたら、すごい！", 235, 44, (40, 20, 16), (255, 222, 90))
img.resize((1200, 630), Image.LANCZOS).convert("RGB").save(sys.argv[2], quality=90)
