"""Export the December 26 pixel components. Needs Pillow, Node 24+, kiwi-schema 0.5."""
import base64
import hashlib
import json
import struct
import subprocess
import sys
import zipfile
from collections import defaultdict
from pathlib import Path
from PIL import Image, ImageDraw, ImageEnhance

ROOT = Path(__file__).resolve().parents[1] / "Assets/Resources/Kaoline"
ART = ROOT / "Art/Figma"
decoder = """
const k = require('kiwi-schema'), z = require('node:zlib');
const b = require('node:fs').readFileSync(0);
let i = 12;
function section() {
    const length = b.readUInt32LE(i);
    i += 4;
    const v = b.subarray(i, i += length);
    return v[0] === 40 ? z.zstdDecompressSync(v) : z.inflateRawSync(v);
}
const m = k.compileSchema(k.decodeBinarySchema(section())).decodeMessage(section());
process.stdout.write(JSON.stringify([m.nodeChanges, m.blobs.map(x => Buffer.from(x.bytes).toString('base64'))]));
"""
# The IDs are file-local. Never apply these omissions to another revision.
source = Path(sys.argv[1])
if hashlib.sha256(source.read_bytes()).hexdigest() != "3da1e27ad5f6ae0a1de9d31f01b1c7b99af94175172de488dcf8a421a12b4ac0":
    raise ValueError("Unexpected .fig revision. Check layer IDs before exporting.")
with zipfile.ZipFile(source) as archive:
    nodes, blobs = json.loads(subprocess.check_output(
        ["node", "-e", decoder], input=archive.read("canvas.fig")))
data = {a["guid"]["localID"]: a for a in nodes if a["guid"]["sessionID"] == 1}
children = defaultdict(list)
for key, node in data.items():
    children[node["parentIndex"]["guid"]["localID"]].append(key)
for ids in children.values():
    ids.sort(key=lambda key: data[key]["parentIndex"]["position"])


def xy(key):
    t = data[key]["transform"]
    return int(t["m02"]), int(t["m12"])


def vector(im, geometry, color):
    # These pixel outlines are orthogonal. Fill non-zero winding spans at pixel centres.
    buf = base64.b64decode(blobs[geometry["commandsBlob"]])
    rows = defaultdict(list)
    i = 0
    while i < len(buf):
        op = buf[i]
        i += 1
        if op == 0:
            continue
        if op not in (1, 2):
            raise ValueError(f"Unexpected path operation {op}")
        x, y = map(round, struct.unpack_from("<ff", buf, i))
        i += 8
        if op == 2 and y != py:
            assert x == px, (x, y, px, py)
            for row in range(min(py, y), max(py, y)):
                rows[row].append((x, 1 if y > py else -1))
        px, py = x, y
    draw = ImageDraw.Draw(im)
    for y, events in rows.items():
        winding = 0
        for x, direction in sorted(events):
            if winding and x > start:
                draw.line((start, y, x - 1, y), fill=color)
            start = x
            winding += direction
        assert not winding


def render(key, omit=()):
    a = data[key]
    im = Image.new("RGBA", tuple(map(int, a["size"].values())))
    for paint in a.get("fillPaints", []):
        if not paint["visible"]:
            continue
        c = paint["color"]
        color = tuple(round(255 * c[k]) for k in "rgb") + (round(255 * paint["opacity"] * c["a"]),)
        for geometry in a.get("fillGeometry", []):
            vector(im, geometry, color)
    for child in children[key]:
        if child not in omit and data[child]["visible"]:
            im.alpha_composite(render(child, omit), xy(child))
    if a["opacity"] != 1:
        im.putalpha(im.getchannel("A").point(lambda n: round(n * a["opacity"])))
    return im


parts = {}
def add(name, image):
    assert image.getbbox(), name
    parts[name] = image


for line in """
Profile 927 928 929 930 937
Status 951 952 953 954 959
App 1009 1010 1011 1012 1018
Trend 1127 1128 1129 1130 1139
Triple 1450 1451 1452 1453 1462
Draft 2785 2786 2787 2788 2793
Letter 3437 3438 3439 3440 3446
CalendarFlag 167
DateCircle 147
StatArrow 220
DaySheet 239 251
TutorialBox 549 564
TutorialMove 890 904
TutorialNext 564
TutorialHand 572
TutorialFocus 546
TutorialBar 887
ProfileSpotlight 274
FollowerUnderline 303
PostHeart 416
PostComment 418
PostShare 420
CutLine 390
ScrollThumb 474
SlotImageEmpty 359
SlotTextEmpty 361
WatchAlert1 1692
WatchAlert2 1703
WatchAlert3 1648
WatchAlert4 1659
WatchAlert5 1670
WatchAlert6 1681
Sticker1 1885
Sticker2 1895
JudgeBoard 2297
JudgeHeart 2320
JudgeBroken 2691
DetachedSlot 2682
InputCard 2795
BigPreview 2848
EmojiPad 2868
PhotoIcon 2827
SmileIcon 2832
RemovePhoto 2823
CountRing 2836
TabRecent 2932 2933
TabFace 2937
TabFood 2939
TabHeart 2941
TabStar 2942
KaomojiSlip 3334 3336
ResultBrace 3340
BigUnderline 3344
ReplyInputBox 3607 3610 3611
CommentHeart 3525
BubbleDone 3658
BubbleNow 3664
BubbleLeft 3668
ScoreBox 4029
BedIcon 5952
TearBack 4318 4330
TearFront 4331
ChartGrid 4364
BgmIcon 5067
SfxIcon 5075
FullscreenIcon 5084
SliderKnob 5072
ToggleOn 5086 5089
ToggleKnob 5089
""".strip().splitlines():
    name, key, *omit = line.split()
    add(name, render(int(key), list(map(int, omit))))
for i, (key, label) in enumerate(zip(
        (2871, 2877, 2883, 2887, 2892, 2896, 2900, 2907, 2913, 2918, 2923, 2927),
        "Laugh Cry Heart Fire Star Drop Pudding Cake Berry Cup Spoon Moon".split()), 1):
    add(f"Emoji{i:02}_{label}", render(key))
# Scene 14 flattens the sample day into the dark ink vector. Clear only the
# interior number so a dynamic SpriteNumber can follow the turning page.
page = parts["TearFront"]
ImageDraw.Draw(page).rectangle((60, 44, 138, 140), fill="#fffafc")
grip = render(479)
grip.alpha_composite(render(480), (4, 2))
add("ResizeGrip", grip)
for suffix, key in zip(("", "Hover", "Down"), (6092, 6099, 6106)):
    base = render(key, [key + 5])
    base.alpha_composite(render(6257), (20, xy(key + 5)[1] - 4))
    add("TitleSettings" + suffix, base)
for suffix, start, end in zip(("", "Hover", "Down", "Disabled"),
                              (5830, 5851, 5872, 5893), (5947, 5968, 5989, 6010)):
    add("StartDay" + suffix, render(start, [start + (18 if suffix == "Disabled" else 20)]))
    add("EndDay" + suffix, render(end, [end + (18 if suffix == "Disabled" else 20)]))


# The sheet has no separate hover/pressed drawings for the small title controls.
# Derive their tints from the original shapes while preserving pixel boundaries.
def muted(image):
    return ImageEnhance.Color(image).enhance(0.12)


add("ContinueDisabled", muted(render(46, [50])))
add("ToggleOff", muted(parts["ToggleOn"]))
for name, key in (("StartCircle", 63), ("Start", 71)):
    source = render(key)
    for suffix, level in (("Hover", 1.10), ("Down", 0.84)):
        add(name + suffix, ImageEnhance.Brightness(source).enhance(level))
    add(name + "Disabled", muted(source))

# Keep the same ink for every glyph. The comma descends four pixels below baseline.
digits = {"0": render(6189).crop((24, 0, 44, 40)),
          "Plus": render(3338).crop((0, 0, 24, 40)),
          "Comma": render(1284).crop((24, 0, 32, 44)),
          "Man": render(6189).crop((72, 0, 108, 44)),
          "Eok": render(6200).crop((48, 0, 80, 44))}
for digit, key in enumerate((132, 146, 149, 150, 151, 152, 153, 154, 155), 1):
    glyph = render(key)
    digits[str(digit)] = glyph if digit < 4 else glyph.resize((20, 40), Image.Resampling.NEAREST)
minus = Image.new("RGBA", (24, 40))
ImageDraw.Draw(minus).rectangle((0, 18, 23, 21), fill="white")
digits["Minus"] = minus
for name, glyph in digits.items():
    ink = Image.new("RGBA", glyph.size, "#392952")
    ink.putalpha(glyph.getchannel("A"))
    add("Digits/" + name, ink)

(ART / "Digits").mkdir(exist_ok=True)
sheet = ROOT / "Parts.uss"
styles = sheet.read_text(encoding="utf8")
for name, image in sorted(parts.items()):
    path = ART / (name + ".png")
    if not path.exists() or Image.open(path).convert("RGBA").tobytes() != image.tobytes():
        image.save(path)
    selector = ".art-" + name.replace("/", "-")
    if selector + " {" not in styles:
        styles += (f'{selector} {{ background-image: url("Art/Figma/{name}.png"); '
                   'background-size: contain; background-repeat: no-repeat; background-position: center; }\n')
if styles != sheet.read_text(encoding="utf8"):
    sheet.write_text(styles, encoding="utf8", newline="\n")
print(f"Exported {len(parts)} components")
