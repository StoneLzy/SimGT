"""Stencil lettering atlas, generated from the project's OFL Barlow face."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent / 'Assets' / 'Resources'
ALPHABET = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .+-_/#&!"
face = ImageFont.truetype(str(ROOT / "Style" / "BarlowCondensed-BoldItalic.ttf"), 112)
# 8 columns, 6 rows. Keep a transparent guard strip on all sides.
atlas = Image.new("RGBA", (8*96, 6*128), (255, 255, 255, 0))
draw = ImageDraw.Draw(atlas)
for i, char in enumerate(ALPHABET):
    x = (i % 8 + .5)*96
    y = (i // 8)*128+101
    left, _, right, _ = face.getbbox(char, anchor="ls")
    draw.text((round(x - (left + right)/2), y), char, anchor="ls",
              font=face, fill=(255, 255, 255, 255))
atlas.save(ROOT / "FX" / "Letterforms.png", optimize=True)
