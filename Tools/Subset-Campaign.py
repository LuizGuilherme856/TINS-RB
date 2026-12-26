# Requires Python, fonttools, PyYAML and the official Google Fonts variable NotoSans{JP,SC,KR} files.
# Pass the font directory and a temporary OUTPUT directory. Does not replace project assets.
from pathlib import Path
import argparse
import yaml
from fontTools.ttLib import TTFont
from fontTools import subset
from fontTools.varLib.instancer import instantiateVariableFont

args = argparse.ArgumentParser()
args.add_argument("sources", type=Path)
args.add_argument("output", type=Path)
opt = args.parse_args()
loc = Path(__file__).resolve().parents[1] / "Assets/Localization"
opt.output.mkdir(exist_ok=True, parents=True)
for region, code in (("JP", "ja"), ("SC", "zh-Hans"), ("KR", "ko")):
    family = "TinsUI" + region
    previous = TTFont(loc / "Fonts" / (family + ".ttf"))
    raw = (loc / ("Campaign_" + code + ".asset")).read_text(encoding="utf-8-sig")
    entries = yaml.safe_load(raw.split("MonoBehaviour:", 1)[1])["m_TableData"]
    text = "".join(str(row["m_Localized"]) for row in entries)
    keep = set(previous.getBestCmap())
    chars = keep | {ord(c) for c in text + text.upper() + text.lower() if c.isprintable()}
    source = TTFont(opt.sources / ("NotoSans" + region + ".ttf"))
    missing = chars - source.getBestCmap().keys()
    if missing:
        raise ValueError((region, sorted(missing)))
    options = subset.Options()
    options.hinting = False
    options.name_IDs = ["*"]
    subsetter = subset.Subsetter(options=options)
    subsetter.populate(unicodes=chars)
    subsetter.subset(source)
    instantiateVariableFont(source, {"wght": 500}, inplace=True)
    for record in source["name"].names:
        if record.nameID in (1, 3, 4, 6, 16, 25):
            record.string = family.encode(record.getEncoding())
        elif record.nameID in (2, 17):
            record.string = "Regular".encode(record.getEncoding())
    out = opt.output / (family + ".ttf")
    source.save(out)
    check = TTFont(out)
    if not chars.issubset(check.getBestCmap()) or check["OS/2"].usWeightClass != 500:
        raise RuntimeError(f"Invalid font {out}")
    print(f"{family} {len(chars)} characters, {len(chars - keep)} added")
