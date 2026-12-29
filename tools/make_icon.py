# unityroom 用のアイコン（512×512）を、タイトル画面の画像から作る。
# 使い方：python3 tools/make_icon.py 文字のないタイトル画面.png 出力.png
import sys
from PIL import Image, ImageDraw, ImageFont

FONT = "Assets/Resources/Font/SushiFont.otf"
SCALE = 2          # 大きく描いてから縮めると、文字のふちがなめらかになる
SIZE = 512 * SCALE

shot = Image.open(sys.argv[1]).convert("RGB")
side = shot.height * 0.90                       # 主役のお寿司を中心に、正方形に切り出す
left = (shot.width - side) / 2
img = shot.crop((round(left), round(shot.height - side), round(left + side), shot.height)).resize((SIZE, SIZE), Image.LANCZOS)

draw = ImageDraw.Draw(img)
for text, y in (("食べられて", 0.135), ("たまるか！", 0.335)):
    font = ImageFont.truetype(FONT, 10)
    size = 10
    while draw.textlength(text, font=ImageFont.truetype(FONT, size + 2)) < SIZE * 0.90: size += 2
    font = ImageFont.truetype(FONT, size)
    at = (SIZE / 2, SIZE * y)
    draw.text(at, text, font=font, anchor="mm", fill="white", stroke_width=round(size * 0.12), stroke_fill=(196, 20, 24))
    draw.text(at, text, font=font, anchor="mm", fill="white", stroke_width=round(size * 0.012), stroke_fill="white")
img.resize((512, 512), Image.LANCZOS).save(sys.argv[2])
