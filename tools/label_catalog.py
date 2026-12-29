# 一覧の画像に、ネタの名前を書きこむ（make_models.py のあとに実行）
import json, os, sys
from PIL import Image, ImageDraw, ImageFont

d = os.path.join(sys.argv[1], "Models")
img = Image.open(os.path.join(d, "sushi_catalog.png")).convert("RGB")
font = ImageFont.truetype("/System/Library/Fonts/ヒラギノ角ゴシック W6.ttc", int(img.width / 68))
draw = ImageDraw.Draw(img)
for x, y, label in json.load(open(os.path.join(d, "labels.json"))):
    draw.text((x * img.width, y * img.height), label, font=font, fill=(40, 25, 20), anchor="mm")
img.save(os.path.join(d, "sushi_catalog.png"))
