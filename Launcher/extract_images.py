"""Extract title/logo, intro, menu, loading (intermission) and ending images per game.
Usage: python extract_images.py <WADs dir> <output dir>
Each game's set is what that game shows: IWAD first, add-on WADs layered on top (last wins)."""
import os, re, struct, sys
from PIL import Image

wads_dir, out_dir = sys.argv[1], sys.argv[2]

GAMES = [
    ("DOOM (1993)", ["doom.wad"]),
    ("DOOM II (1994)", ["doom2/doom2.wad"]),
    ("DOOM II (1994)/No Rest for the Living (nerve.wad)", ["doom2/doom2.wad", "doom2/nerve.wad"], True),
    ("Master Levels for DOOM II (1995)", ["doom2/doom2.wad", "masterlevels.wad"]),
    ("Final DOOM - The Plutonia Experiment (1996)", ["plutonia.wad"]),
    ("Final DOOM - TNT - Evilution (1996)", ["tnt.wad"]),
    ("Sigil (2019)", ["doom.wad", "sigil.wad"]),
    ("DOOM II - Legacy of Rust (2024)", ["doom2/doom2.wad"] + ["legacyofrust/%s.wad" % n for n in
        ["id24res", "extras", "iddm1", "id1-mus", "id1-tex", "id1-res", "id1-weap", "id1"]]),
    ("Sigil II (2025)", ["doom.wad", "sigil2.wad"]),
]

CATS = [
    ("Title & Logo", re.compile(r"^(TITLEPIC|M_DOOM|DMENUPIC)$")),
    ("Intro", re.compile(r"^(CREDIT|HELP\d?)$")),
    ("Loading (Intermission)", re.compile(r"^(INTERPIC|X?WIMAP\d|SIGILINT|SIGILIN2)$")),
    ("Ending", re.compile(r"^(BOSSBACK|VICTORY2|ENDPIC|PFUB\d|END\d|SIGILEND)$")),
    ("Menu", re.compile(r"^M_[A-Z0-9_]+$")),
]

def read_wad(path):
    d = open(path, "rb").read()
    _, n, o = struct.unpack("<4sii", d[:12])
    for i in range(n):
        p, s, nm = struct.unpack("<ii8s", d[o + 16 * i:o + 16 * i + 16])
        yield nm.split(b"\0")[0].decode("latin1").upper(), d[p:p + s]

def patch_to_image(data, pal):
    if data[:4] == b"\x89PNG":
        import io
        return Image.open(io.BytesIO(data)).convert("RGBA")
    w, h, _, _ = struct.unpack("<hhhh", data[:8])
    if not (0 < w <= 4096 and 0 < h <= 4096) or len(data) < 8 + 4 * w:
        return None
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0)); px = img.load()
    for x in range(w):
        p = struct.unpack_from("<i", data, 8 + 4 * x)[0]
        top = -1
        while 0 <= p < len(data):
            row = data[p]
            if row == 0xFF: break
            # Tall patches: a topdelta <= the previous one is relative to it.
            top = row if row > top else top + row
            ln = data[p + 1]
            for j in range(ln):
                y = top + j
                if y < h and p + 3 + j < len(data):
                    c = data[p + 3 + j]
                    px[x, y] = (pal[3 * c], pal[3 * c + 1], pal[3 * c + 2], 255)
            p += ln + 4
    return img

total = 0
for entry in GAMES:
    title, files = entry[0], entry[1]; only_last = len(entry) > 2
    lumps, src, pal = {}, {}, None
    for fi, f in enumerate(files):
        path = os.path.join(wads_dir, f)
        if not os.path.exists(path):
            print("missing", path); continue
        for nm, data in read_wad(path):
            if nm == "PLAYPAL": pal = data[:768]
            if only_last and fi < len(files) - 1: continue
            for _, rx in CATS:
                if rx.match(nm):
                    lumps[nm] = data; src[nm] = os.path.basename(f); break
    lines = []
    for nm in sorted(lumps):
        cat = next(c for c, rx in CATS if rx.match(nm))
        img = patch_to_image(lumps[nm], pal)
        if img is None: continue
        d = os.path.join(out_dir, title, cat); os.makedirs(d, exist_ok=True)
        img.save(os.path.join(d, nm + ".png"))
        lines.append("%-24s %-10s %4dx%-4d %s" % (cat, nm, img.width, img.height, src[nm]))
        total += 1
    with open(os.path.join(out_dir, title, "sources.txt"), "w") as fh:
        fh.write("Category                 Image      Size      From\n" + "\n".join(lines) + "\n")
    print(title, len(lines))
print("total", total)
