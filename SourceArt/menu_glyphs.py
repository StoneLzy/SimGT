"""Bake the SimGT menu repertoire from our bundled, licensed fonts.

Run after adding menu copy, with Pillow, fontTools, NumPy and SciPy. User text outside
the repertoire remains supported by the original Unicode font renderer.
Each texel stores signed distance to the outline, in Unity's UV order.
"""
import gzip
from io import BytesIO
from pathlib import Path
from struct import pack
from fontTools.ttLib import TTFont
from PIL import ImageFont
import numpy as np
from scipy.ndimage import distance_transform_edt

ROOT = Path(__file__).resolve().parents[1]
FONTS = ROOT / 'Assets/Resources/Style'
FACES = ('KoyoSC', 'BarlowCondensed-BoldItalic', 'BarlowCondensed-SemiBold',
         'Barlow-SemiBold', 'Interface', 'Headline', 'Display', 'NotoMedium',
         'Instruments', 'Parade', 'Timing', 'KoyoTitle', 'SimGTGrid')
EM, BORDER, WIDTH = 56, 5, 4096
SPREAD = 3


def field(pixels, w, h):
    # Start at the antialiased coverage, retaining sub-texel edge positions.
    # Propagate the signed nearest-edge distance into the solid interior and
    # the margin. Sample this contour once per pixel at any display density.
    if not w:
        return np.empty((0, 0), dtype='u1')
    ink = np.frombuffer(pixels, dtype='u1').reshape(h, w)
    a = np.pad(ink.astype('f') / 255.0, SPREAD)
    signed = a - .5
    for value, sign in ((0, -1), (1, 1)):
        where = a == value
        if not where.any():
            continue
        dist, indices = distance_transform_edt(where, return_indices=True)
        signed[where] = sign * dist[where] + a[tuple(indices[:,where])] - .5
    return np.rint(np.clip(.5 + signed / (2*SPREAD), 0, 1)*255).astype('u1')


def repertoire():
    chars = set(range(32, 127))
    for path in (ROOT / 'Assets/Scripts').rglob('*.cs'):
        chars.update(ord(c) for c in path.read_text(encoding='utf8') if c.isprintable() and ord(c) <= 0xffff)
    return chars


def bake():
    chars = repertoire()
    glyphs, baselines = [], []
    for index, name in enumerate(FACES):
        file = FONTS / (name + '.ttf')
        font = TTFont(file)
        cmap = font.getBestCmap()
        face = ImageFont.truetype(file, EM, layout_engine=ImageFont.Layout.BASIC)
        upm = font['head'].unitsPerEm
        asc, desc = font['hhea'].ascent, font['hhea'].descent
        baselines.append((asc + desc) / (2 * upm))
        for code in sorted(chars.intersection(cmap)):
            advance = font['hmtx'].metrics[cmap[code]][0] / upm
            glyph, (left, top) = face.getmask2(chr(code), mode='L', anchor='ls')
            bounds = glyph.getbbox()
            if bounds:
                x0, y0, x1, y1 = bounds
                left, top = left + x0, top + y0
                data = glyph.crop(bounds)
                w, h = data.size
                pixels = bytes(data)
            else:
                w, h, pixels = 0, 0, b''
            glyphs.append((h, w, index, code, left, top, advance, pixels))
        font.close()

    texture = np.zeros((WIDTH, WIDTH), dtype='u1')
    stream = BytesIO()
    stream.write(pack('<4sHHHHIH', b'SGT3', WIDTH, WIDTH, EM, len(FACES), len(glyphs), SPREAD))
    stream.write(pack('<' + len(FACES)*'f', *baselines))
    y = x = row = 0
    for h, w, index, code, left, top, advance, pixels in sorted(glyphs, reverse=True):
        if x + w + 2 * BORDER > WIDTH:
            x, y, row = 0, y + row, 0
        row = max(row, h + 2 * BORDER)
        if y + row > WIDTH:
            raise ValueError('Menu atlas full. Increase dimensions or split into pages.')
        u, v = x + BORDER, y + BORDER
        if w:
            tile = field(pixels, w, h)
            texture[v-SPREAD:v+h+SPREAD,u-SPREAD:u+w+SPREAD] = tile[::-1]
        stream.write(pack('<HHHHBBbbf', index, code, u, v, w, h, left, top, advance))
        x += w + 2 * BORDER
    stream.write(texture.tobytes())
    result = gzip.compress(stream.getvalue(), compresslevel=4, mtime=0)
    (FONTS/'MenuGlyphs.bytes').write_bytes(result)
    print(f'{len(glyphs)} glyphs, {y+row}/{WIDTH} rows, {len(result):,} bytes')


if __name__ == '__main__':
    bake()
