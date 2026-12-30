"""Export the final December 30 pixel components. Needs Pillow, Node 24+, kiwi-schema 0.5."""
import base64
import hashlib
import json
import struct
import subprocess
import sys
import zipfile
from collections import defaultdict
from pathlib import Path
from PIL import Image, ImageDraw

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
if hashlib.sha256(source.read_bytes()).hexdigest() != "54d8c68e11835c6631ad6059cf8abddcc516a674568ba957b7a2bda95f143a21":
    raise ValueError("Unexpected .fig revision. Check layer IDs before exporting.")
with zipfile.ZipFile(source) as archive:
    nodes, blobs = json.loads(subprocess.check_output(
        ["node", "-e", decoder], input=archive.read("canvas.fig")))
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
        if not paint.get("visible", True):
            continue
        c = paint["color"]
        color = tuple(round(255 * c[k]) for k in "rgb") + (round(255 * paint["opacity"] * c["a"]),)
        for geometry in a.get("fillGeometry", []):
            vector(im, geometry, color)
    for child in children[key]:
        if child not in omit and data[child].get("visible", True):
            im.alpha_composite(render(child, omit), xy(child))
    if a.get("opacity", 1) != 1:
        im.putalpha(im.getchannel("A").point(lambda n: round(n * a.get("opacity", 1))))
    return im



def export(session, parent, names, output):
    global data, children
    data = {node["guid"]["localID"]: node for node in nodes if node["guid"]["sessionID"] == session}
    children = defaultdict(list)
    for key, node in data.items():
        children[node["parentIndex"]["guid"]["localID"]].append(key)
    for keys in children.values():
        keys.sort(key=lambda key: data[key]["parentIndex"]["position"])
    for key in children[parent]:
        name = data[key]["name"]
        if name not in names:
            continue
        try:
            im = render(key)
            if im.getbbox() is None:
                raise ValueError("empty texture")
            if name == "CutLine":
                tile = Image.new("RGBA", (im.width + 6, im.height))
                tile.alpha_composite(im)
                im = tile
            dest = output / (names[name] + ".png")
            dest.parent.mkdir(parents=True, exist_ok=True)
            im.save(dest)
        except (KeyError, AssertionError, ValueError) as error:
            raise ValueError(f"Could not export {name}") from error


if __name__ == "__main__":
    output = Path(sys.argv[2])
    names = {name: name for name in (
        "App Trend Profile Status Note Draft Letter Judge JudgeWrong Upload Summary "
        "ProfileIcon StatusIcon FeedIcon TrendIcon DraftIcon LetterIcon CalendarIcon NoteIcon "
        "WindowPink WindowPurple WindowShadow PhotoFrame SlotImageEmpty SlotImageFilled SlotTextEmpty "
        "Tape Scissors ScissorsSelected CutLine PostHeart PostComment PostShare "
        "ScrollTrack ScrollThumb Bar Feed Settings Keyboard Sun MoonIcon DayCalendar DayBox BarDivider OpenMark NotePaper NoteDrawing "
        "ProfileKey StatusKey TrendKey CalendarKey People Closed Watching Alert Heart JudgeHeart JudgeBoard "
        "KaomojiSlip InputCard CountRing ReplyInputBox BubbleDone BubbleNow BubbleLeft Sky Night"
    ).split()}
    for base in ("Write", "Send", "Back", "Next", "Moon", "EndDay", "Delete", "Close", "Minimize", "KaomojiKey"):
        for state in ("", "Hover", "Down", "Selected", "Disabled"):
            names[base + state] = ("Erase" if base == "Delete" else base) + state
    names.update(KaomojiView="BigPreview", DraftKey="Edit", LetterKey="Reply", DaySheet="TearBack")
    export(1, 3, names, output)
    names = {name: name for name in (
        "Calendar Memory Totals DateSelected DateOpen CalendarLines CalendarFlag DayThumbFrame DayArtFrame PickedDay "
        "StartDay StartDayHover StartDayDown StartDayDisabled"
    ).split()}
    names.update({"Pale" + str(i): "Pale" + str(i) for i in range(10)})
    names["PhotoIcon"] = "CalendarPhotoIcon"
    export(10, 3, names, output)
