"""Draws the icon font from the paths below. Run it after changing one:

    python3 -m venv /tmp/assets && /tmp/assets/bin/pip install fonttools skia-pathops
    /tmp/assets/bin/python apps/windows/Branding/make-icon-font.py

The line icons are those of the site (apps/web/src/components/icon.tsx), on the same 24-unit grid. As a font they take the
color of the text around them and stay sharp at every scale. Their code points are in Controls/Glyphs.cs.
"""

from pathlib import Path

import pathops
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.svgLib.path import parse_path

HERE = Path(__file__).parent
FONT = HERE.parent / "src/Lintumi.App/Assets/Fonts/LintumiIcons.ttf"
UNITS = 1200
SCALE = UNITS / 24


def circle(x, y, r):
    return f"M{x - r} {y}a{r} {r} 0 1 0 {2 * r} 0a{r} {r} 0 1 0 {-2 * r} 0Z"


def box(x, y, w, h, r):
    return (
        f"M{x + r} {y}h{w - 2 * r}a{r} {r} 0 0 1 {r} {r}v{h - 2 * r}a{r} {r} 0 0 1 {-r} {r}"
        f"h{2 * r - w}a{r} {r} 0 0 1 {-r} {-r}v{2 * r - h}a{r} {r} 0 0 1 {r} {-r}Z"
    )


def dot(x, y, r):
    return ("fill", circle(x, y, r))


# In the order of Glyphs.cs, from U+E000. A pair is filled, a text is a line.
ICONS = {
    "inbox": ["M4 13l3-8h10l3 8v6H4v-6Z", "M4 13h5l1 3h4l1-3h5"],
    "code": ["M9 4 7 20M17 4l-2 16M4 9h16M3.5 15h16"],
    "person": [circle(12, 8, 4), "M4 20c1-4 4-6 8-6s7 2 8 6"],
    "archive": ["M4 5h16v4H4Z", "M5.5 9v10h13V9M10 13h4"],
    "unarchive": ["M4 14v5h16v-5M12 15V4M8 8l4-4 4 4"],
    "pencil": ["M4 20h4L19 9l-4-4L4 16v4Z"],
    "search": [circle(11, 11, 7), "M20 20l-4-4"],
    "close": ["M6 6l12 12M18 6 6 18"],
    "phone": [box(7, 2.5, 10, 19, 2.5), "M11 18.5h2"],
    "offline": [
        "M4 4l16 16M5 13a10 10 0 0 1 5-2.7M14.6 10.500a10 10 0 0 1 4.400 2.500M8.500 16.500a5 5 0 0 1 7 0",
        "M2 9.500a15 15 0 0 1 4.600-3M10.500 5.300a15 15 0 0 1 11.500 4.200",
        dot(12, 20, 1.2),
    ],
    "lock": [box(5, 11, 14, 9, 2.5), "M8 11V8a4 4 0 0 1 8 0v3"],
    "copy": [box(9, 9, 11, 11, 2.5), "M5 15V6a2 2 0 0 1 2-2h8"],
    "check": ["M5 12.5l4.500 4.500L19 7.500"],
    "send": ["M12 19V5M6 11l6-6 6 6"],
    "more": [dot(12, 5, 1.6), dot(12, 12, 1.6), dot(12, 19, 1.6)],
    "alert": [circle(12, 12, 9), "M12 7v6", dot(12, 16.5, 1.15)],
    "clock": [circle(12, 12, 9), "M12 7v5l3.500 2"],
    "link": [
        "M9.500 14.500l5-5",
        "M8 11l-2.500 2.500a3.900 3.900 0 0 0 5.500 5.500L13.500 16.500",
        "M10.500 7.500 13 5a3.900 3.900 0 0 1 5.500 5.500L16 13",
    ],
    "open": ["M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"],
    "file": ["M6 3h8l4 4v14H6V3Z", "M14 3v4h4"],
    "photo": [box(3.5, 5, 17, 14, 2.5), circle(9, 10, 1.6), "M4.500 17l4.500-3.500 3 2.500 4.500-4.500 4 4"],
    "settings": ["M4 7h10M18 7h2M4 17h2M10 17h10", circle(16, 7, 2), circle(8, 17, 2)],
    "info": [circle(12, 12, 9), "M12 11v5.500", dot(12, 7.6, 1.15)],
    "chats": ["M3.500 4h12v8.500H8l-4.500 3.500Z", "M18.500 8.500h2V20l-4-3.500h-6"],
    "qr": ["M4 4h6v6H4ZM14 4h6v6h-6ZM4 14h6v6H4Z", "M14 14h2v2M20 14v6M14 20h2"],
}
LINE = 1.8


def outline(parts):
    whole = pathops.Path()
    for part in parts:
        filled = isinstance(part, tuple)
        path = pathops.Path()
        parse_path(part[1] if filled else part, path.getPen(glyphSet=None))
        if not filled:
            path.stroke(LINE, pathops.LineCap.ROUND_CAP, pathops.LineJoin.ROUND_JOIN, 4)
            path.convertConicsToQuads()
        path.simplify(fix_winding=True)
        whole = pathops.op(whole, path, pathops.PathOp.UNION)
    whole.simplify(fix_winding=True, keep_starting_points=False)
    return whole


def make_font():
    names = [".notdef", *ICONS]
    glyphs = {".notdef": TTGlyphPen(None).glyph()}
    for name, parts in ICONS.items():
        pen = TTGlyphPen(None)
        # y grows up in a font. The square of the icon is the whole line, so it centers by itself.
        flip = TransformPen(Cu2QuPen(pen, 0.5), (SCALE, 0, 0, -SCALE, 0, UNITS))
        outline(parts).draw(flip)
        glyphs[name] = pen.glyph()
    font = FontBuilder(UNITS, isTTF=True)
    font.setupGlyphOrder(names)
    font.setupCharacterMap({0xE000 + index: name for index, name in enumerate(ICONS)})
    font.setupGlyf(glyphs)
    font.setupHorizontalMetrics({name: (UNITS, 0) for name in names})
    font.setupHorizontalHeader(ascent=UNITS, descent=0)
    font.setupOS2(sTypoAscender=UNITS, sTypoDescender=0, sTypoLineGap=0, usWinAscent=UNITS, usWinDescent=0)
    font.setupNameTable({"familyName": "lintumi Icons", "styleName": "Regular"})
    font.setupPost()
    font.save(FONT)


if __name__ == "__main__":
    make_font()
