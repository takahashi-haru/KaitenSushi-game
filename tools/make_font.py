# ゲームで使う文字だけを入れた、日本語のフォントを作る。
# ブラウザ版はパソコンの日本語フォントを使えないので、ゲームに入れておく必要がある。
# 元は Blender に付属の Noto Sans CJK（SIL Open Font License 1.1。配布してよい）。
#
# 使い方（fonttools と brotli が必要）:
#   python3 tools/make_font.py
# コードに新しい漢字を足したら、もう一度実行する。
import glob
from fontTools.ttLib import TTFont
from fontTools import subset

SOURCE = glob.glob("/Applications/Blender.app/Contents/Resources/*/datafiles/fonts/Noto Sans CJK Regular.woff2")[0]
OUT = "Assets/Resources/Font/SushiFont.otf"

# 使う文字：コードに書いてある全部の文字と、英数字・ひらがな・カタカナ
chars = {chr(c) for c in range(0x20, 0x7F)}
chars |= {chr(c) for c in range(0x3000, 0x3100)}     # 、。「」と、ひらがな・カタカナ
chars |= {chr(c) for c in range(0xFF01, 0xFF5F)}     # 全角の英数字と記号
chars |= set("←↑→↓★●◀▶■…×")
for path in glob.glob("Assets/Scripts/*.cs"):
    chars |= set(open(path, encoding="utf-8").read())
codes = sorted(ord(c) for c in chars if ord(c) >= 0x20)

font = TTFont(SOURCE)
font.flavor = None

# 元の字形は中国向けなので、「日本語のときはこの字形」の表を見て差し替える
gsub = font["GSUB"].table
japanese = {}
for script in gsub.ScriptList.ScriptRecord:
    if script.ScriptTag != "hani":
        continue
    for lang in script.Script.LangSysRecord:
        if lang.LangSysTag.strip() != "JAN":
            continue
        for index in lang.LangSys.FeatureIndex:
            feature = gsub.FeatureList.FeatureRecord[index]
            if feature.FeatureTag != "locl":
                continue
            for lookup_index in feature.Feature.LookupListIndex:
                for table in gsub.LookupList.Lookup[lookup_index].SubTable:
                    table = getattr(table, "ExtSubTable", table)
                    japanese.update(getattr(table, "mapping", {}))
assert japanese, "日本語の字形の表が見つからない"
for table in font["cmap"].tables:
    for code in codes:
        if code in table.cmap and table.cmap[code] in japanese:
            table.cmap[code] = japanese[table.cmap[code]]

options = subset.Options()
options.layout_features = []
options.name_IDs = ["*"]          # 著作権とライセンスの表示を残す
options.name_languages = ["*"]
cutter = subset.Subsetter(options)
cutter.populate(unicodes=codes)
cutter.subset(font)
font.save(OUT)

missing = [chr(c) for c in codes if c not in font.getBestCmap()]
print(f"{OUT}: {len(codes) - len(missing)} 文字", "／ 入っていない文字: " + "".join(missing) if missing else "")
