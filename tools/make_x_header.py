"""X（旧Twitter）のプロフィールの上に置く横長の画像（1500×500）を作る。

使い方: python3 tools/make_x_header.py 横長の1枚.png 文字のファイル.otf 出力.png
横長の1枚は、Mac 版を「-promo フォルダ -mode 2 -seed 1 -still -size 1500x500」で起動すると撮れる。
"""
import sys
from PIL import Image, ImageDraw, ImageFont

src, otf, out = sys.argv[1:4]
img = Image.open(src).convert("RGB").resize((1500, 500), Image.LANCZOS)

# 文字が読めるように、上のほうだけ暗い赤を重ねる
shade = Image.new("L", (1, 500))
for y in range(500): shade.putpixel((0, y), int(190 * max(0, 1 - y / 400)))
img.paste(Image.new("RGB", img.size, (50, 4, 8)), (0, 0), shade.resize(img.size))


def write(text, y, size, fill, edge):
    d, f = ImageDraw.Draw(img), ImageFont.truetype(otf, size)
    d.text((750, y), text, font=f, anchor="mm", fill=edge, stroke_width=round(size * 0.12), stroke_fill=edge)
    d.text((750, y), text, font=f, anchor="mm", fill=fill, stroke_width=max(1, round(size * 0.022)), stroke_fill=fill)


# スマホでは上下が切れ、左下にはアイコンが重なるので、文字は真ん中に寄せる
write("食べられてたまるか！", 150, 116, (255, 255, 255), (196, 20, 24))
write("お寿司になって、閉店まで逃げきれ。", 260, 50, (255, 214, 74), (40, 10, 10))
img.save(out)
