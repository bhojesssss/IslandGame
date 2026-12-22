"""Writes PulauKristalPixel.ttf, the game's 5x7 pixel font (menus and headings).

Lowercase letters use the uppercase shapes. Needs only the Python standard library:
    python Tools/FontGen/generate_font.py
"""
import os
import struct

NAME = "Pulau Kristal Pixel"
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Fonts", "PulauKristalPixel.ttf")
PX = 100           # font units per pixel
EM = 1000          # so font size 10 = one screen unit per pixel
ASCENT, DESCENT = 800, 200

# Seven rows per glyph, top to bottom.
GLYPHS = {
    "0": ".###. #...# #..## #.#.# ##..# #...# .###.",
    "1": ".#. ##. .#. .#. .#. .#. ###",
    "2": ".###. #...# ....# ...#. ..#.. .#... #####",
    "3": "####. ....# ....# .###. ....# ....# ####.",
    "4": "...#. ..##. .#.#. #..#. ##### ...#. ...#.",
    "5": "##### #.... ####. ....# ....# #...# .###.",
    "6": ".###. #.... #.... ####. #...# #...# .###.",
    "7": "##### ....# ...#. ..#.. .#... .#... .#...",
    "8": ".###. #...# #...# .###. #...# #...# .###.",
    "9": ".###. #...# #...# .#### ....# ....# .###.",
    "A": ".###. #...# #...# ##### #...# #...# #...#",
    "B": "####. #...# #...# ####. #...# #...# ####.",
    "C": ".###. #...# #.... #.... #.... #...# .###.",
    "D": "####. #...# #...# #...# #...# #...# ####.",
    "E": "##### #.... #.... ####. #.... #.... #####",
    "F": "##### #.... #.... ####. #.... #.... #....",
    "G": ".###. #...# #.... #.### #...# #...# .####",
    "H": "#...# #...# #...# ##### #...# #...# #...#",
    "I": "### .#. .#. .#. .#. .#. ###",
    "J": "..### ...#. ...#. ...#. #..#. #..#. .##..",
    "K": "#...# #..#. #.#.. ##... #.#.. #..#. #...#",
    "L": "#.... #.... #.... #.... #.... #.... #####",
    "M": "#...# ##.## #.#.# #.#.# #...# #...# #...#",
    "N": "#...# ##..# #.#.# #..## #...# #...# #...#",
    "O": ".###. #...# #...# #...# #...# #...# .###.",
    "P": "####. #...# #...# ####. #.... #.... #....",
    "Q": ".###. #...# #...# #...# #.#.# #..#. .##.#",
    "R": "####. #...# #...# ####. #.#.. #..#. #...#",
    "S": ".#### #.... #.... .###. ....# ....# ####.",
    "T": "##### ..#.. ..#.. ..#.. ..#.. ..#.. ..#..",
    "U": "#...# #...# #...# #...# #...# #...# .###.",
    "V": "#...# #...# #...# #...# #...# .#.#. ..#..",
    "W": "#...# #...# #...# #.#.# #.#.# ##.## #...#",
    "X": "#...# #...# .#.#. ..#.. .#.#. #...# #...#",
    "Y": "#...# #...# .#.#. ..#.. ..#.. ..#.. ..#..",
    "Z": "##### ....# ...#. ..#.. .#... #.... #####",
    "!": "# # # # # . #",
    "?": ".###. #...# ....# ...#. ..#.. ..... ..#..",
    ".": ". . . . . . #",
    ",": ".. .. .. .. .. .# #.",
    ":": ". . # . . # .",
    "-": "... ... ... ### ... ... ...",
    "/": "....# ...#. ...#. ..#.. .#... .#... #....",
    "&": ".#... #.#.. #.#.. .#... #.#.# #..#. .##.#",
    "+": "..... ..#.. ..#.. ##### ..#.. ..#.. .....",
    "[": "## #. #. #. #. #. ##",
    "]": "## .# .# .# .# .# ##",
    "(": ".# #. #. #. #. #. .#",
    ")": "#. .# .# .# .# .# #.",
    "%": "##..# ##..# ...#. ..#.. .#... #..## #..##",
    "'": "# # . . . . .",
    "\"": "#.# #.# ... ... ... ... ...",
}


def contours(rows):
    """One rectangle per horizontal run of pixels."""
    out = []
    for r, row in enumerate(rows):
        x = 0
        while x < len(row):
            if row[x] != "#":
                x += 1
                continue
            start = x
            while x < len(row) and row[x] == "#":
                x += 1
            top, bottom = (7 - r) * PX, (6 - r) * PX
            out.append([(start * PX, bottom), (start * PX, top), (x * PX, top), (x * PX, bottom)])
    return out


def glyf(rects):
    if not rects:
        return b""
    points = [p for rect in rects for p in rect]
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    data = struct.pack(">hhhhh", len(rects), min(xs), min(ys), max(xs), max(ys))
    data += b"".join(struct.pack(">H", i * 4 + 3) for i in range(len(rects)))
    data += struct.pack(">H", 0) + b"\x01" * len(points)  # no hinting; every point is on the curve
    for axis in (0, 1):
        last = 0
        for p in points:
            data += struct.pack(">h", p[axis] - last)
            last = p[axis]
    return data + b"\0" * (-len(data) % 4)


def cmap(mapping):
    codes = sorted(mapping)
    n = len(codes) + 1
    power = 1
    while power * 2 <= n:
        power *= 2
    log = power.bit_length() - 1
    ends = codes + [0xFFFF]
    deltas = [(mapping[c] - c) % 65536 for c in codes] + [1]
    body = struct.pack(">HHHH", n * 2, power * 2, log, (n - power) * 2)
    body += struct.pack(f">{n}H", *ends) + b"\0\0" + struct.pack(f">{n}H", *ends)
    body += struct.pack(f">{n}H", *deltas) + b"\0\0" * n
    sub = struct.pack(">HHH", 4, len(body) + 6, 0) + body
    return struct.pack(">HHHHL", 0, 1, 3, 1, 12) + sub


def name_table():
    entries = [(1, NAME), (2, "Regular"), (3, NAME + " 1.0"), (4, NAME), (5, "Version 1.0"), (6, NAME.replace(" ", ""))]
    records, text = b"", b""
    for ident, value in entries:
        raw = value.encode("utf-16-be")
        records += struct.pack(">HHHHHH", 3, 1, 0x409, ident, len(raw), len(text))
        text += raw
    return struct.pack(">HHH", 0, len(entries), 6 + len(records)) + records + text


def checksum(data):
    data += b"\0" * (-len(data) % 4)
    return sum(struct.unpack(f">{len(data) // 4}L", data)) & 0xFFFFFFFF


def build():
    shapes = [([], 6 * PX), ([], 4 * PX)]  # .notdef, space
    mapping = {32: 1}
    for ch, rows in GLYPHS.items():
        rows = rows.split(" ")
        assert len(rows) == 7 and len({len(r) for r in rows}) == 1, ch
        mapping[ord(ch)] = len(shapes)
        if ch.isalpha():
            mapping[ord(ch.lower())] = len(shapes)
        shapes.append((contours(rows), (len(rows[0]) + 1) * PX))

    glyphs = [glyf(rects) for rects, _ in shapes]
    offsets = [0]
    for g in glyphs:
        offsets.append(offsets[-1] + len(g))
    n, widest = len(shapes), max(w for _, w in shapes)
    most = max(len(r) for r, _ in shapes)

    os2 = struct.pack(">HhHHH", 4, 5 * PX, 400, 5, 0) + struct.pack(">10h", 650, 600, 0, 75, 650, 600, 0, 350, 50, 300)
    os2 += struct.pack(">h", 0) + b"\0" * 10 + struct.pack(">4L", 1, 0, 0, 0) + b"NONE"
    os2 += struct.pack(">HHHhhhHH", 0x40, 32, max(mapping), ASCENT, -DESCENT, 0, ASCENT, DESCENT)
    os2 += struct.pack(">2L", 1, 0) + struct.pack(">hhHHH", 500, 700, 0, 32, 1)
    tables = {
        b"OS/2": os2,
        b"cmap": cmap(mapping),
        b"glyf": b"".join(glyphs),
        b"head": struct.pack(">LLLLHHqqhhhhHHhhh", 0x10000, 0x10000, 0, 0x5F0F3CF5, 3, EM, 0, 0,
                             0, 0, widest, 7 * PX, 0, 8, 2, 1, 0),
        b"hhea": struct.pack(">LhhhHhhhhhh4hhH", 0x10000, ASCENT, -DESCENT, 0, widest, 0, 0, widest, 1, 0, 0, 0, 0, 0, 0, 0, n),
        b"hmtx": b"".join(struct.pack(">Hh", w, 0) for _, w in shapes),
        b"loca": struct.pack(f">{n + 1}L", *offsets),
        b"maxp": struct.pack(">L14H", 0x10000, n, most * 4, most, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0),
        b"name": name_table(),
        b"post": struct.pack(">LlhhLLLLL", 0x30000, 0, -100, 50, 0, 0, 0, 0, 0),
    }
    count = len(tables)
    power = 1 << (count.bit_length() - 1)
    header = struct.pack(">LHHHH", 0x10000, count, power * 16, power.bit_length() - 1, (count - power) * 16)
    offset, directory, body = 12 + 16 * count, b"", b""
    head_at = 0
    for tag in sorted(tables):
        data = tables[tag]
        if tag == b"head":
            head_at = offset + len(body)
        directory += struct.pack(">4sLLL", tag, checksum(data), offset + len(body), len(data))
        body += data + b"\0" * (-len(data) % 4)
    font = bytearray(header + directory + body)
    struct.pack_into(">L", font, head_at + 8, (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF)
    return bytes(font)


if __name__ == "__main__":
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as f:
        f.write(build())
    print("wrote", os.path.normpath(OUT))
