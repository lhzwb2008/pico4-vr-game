#!/usr/bin/env python3
"""Build Assets/Resources/Fonts/UIFont.ttf: a small subset of Noto Sans SC (SIL OFL 1.1) that covers
every non-ASCII character used in the game's C# sources, plus printable ASCII.

Usage: python3 unity/tools/make_font.py
Needs: pip install fonttools   (no brotli needed)
"""
import io, os, re, sys, urllib.request

ROOT = os.path.join(os.path.dirname(__file__), "..", "OrbBlaster")
SRC_DIR = os.path.join(ROOT, "Assets", "Scripts")
OUT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "UIFont.ttf")
CACHE = os.path.expanduser("~/.cache/NotoSansSC-VF.ttf")
URL = "https://github.com/google/fonts/raw/main/ofl/notosanssc/NotoSansSC%5Bwght%5D.ttf"

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

chars = set(chr(c) for c in range(0x20, 0x7F))
for dp, _, fns in os.walk(SRC_DIR):
    for fn in fns:
        if fn.endswith(".cs"):
            chars.update(ch for ch in open(os.path.join(dp, fn), encoding="utf-8").read() if ord(ch) > 0x7F)
chars.update("×·…★☆—–“”‘’")
chars.discard("\n")

if not os.path.exists(CACHE):
    print("downloading", URL)
    os.makedirs(os.path.dirname(CACHE), exist_ok=True)
    with urllib.request.urlopen(URL, timeout=120) as r, open(CACHE, "wb") as f:
        f.write(r.read())

font = TTFont(CACHE)
if "fvar" in font:
    font = instancer.instantiateVariableFont(font, {"wght": 500})
cmap = font.getBestCmap()
missing = sorted(c for c in chars if ord(c) not in cmap)
if missing:
    print("WARNING glyphs missing from font:", "".join(missing))

opts = subset.Options()
opts.layout_features = ["kern"]
opts.name_IDs = [1, 2, 3, 4, 6]
opts.notdef_outline = True
opts.hinting = False
sub = subset.Subsetter(opts)
sub.populate(text="".join(sorted(chars)))
sub.subset(font)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
font.save(OUT)
print(f"wrote {OUT}: {os.path.getsize(OUT)/1024:.0f} KB, {len(chars)} characters")
