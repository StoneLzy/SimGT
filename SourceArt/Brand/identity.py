"""Build the SimGT application icon from the approved cover and vector type.
Use .work/py SourceArt/Brand/identity.py --icon-only --preview with Pillow
and resvg-py. The plate is rendered by bpy in a separate process by default.
An existing 1024px AppIcon.png render may also be supplied with --plate.
Without --icon-only this also rebuilds the fallback still.
The offline source in Brand/Direction is not required by the runtime.
"""
from io import BytesIO
from pathlib import Path
import argparse
import subprocess
import sys
import tempfile
from PIL import Image, ImageDraw, ImageFont
from resvg_py import svg_to_bytes

base = Path(__file__).resolve().parents[2]
source = Path(__file__).resolve().parent / 'Direction'
icon = base / 'Assets/Art/SimGT.png'
insignia = base / 'Assets/Resources/Insignia'


def load_artwork(plate):
    def load(target):
        with Image.open(target) as image:
            if image.size != (1024, 1024):
                raise ValueError('The AppIcon plate must be 1024 × 1024.')
            return image.convert('RGBA')

    if plate is not None:
        return load(plate)
    with tempfile.TemporaryDirectory(prefix='SimGT-AppIcon-') as directory:
        subprocess.run([sys.executable, str(source/'Apex.py'), 'AppIcon', directory], check=True)
        return load(Path(directory)/'AppIcon.png')


def install_icon(plate=None):
    # Keep the alpha silhouette and safe margin of the current app tile.
    mask = Image.open(icon).convert('RGBA').getchannel('A')
    box = mask.getbbox()
    assert mask.size == (1024, 1024) and box and box[0] > 0
    artwork = load_artwork(plate)
    # Preserve the vehicle and the plate's dark arc. Typeset both lines
    # on the inside of the bend with a heavier cut for small app tiles.
    title = (source.parent / 'AppTitle.svg').read_text(encoding='utf-8')
    mark = Image.open(BytesIO(svg_to_bytes(svg_string=title, width=3072,
                      height=3072, skip_system_fonts=True))).convert('RGBA')
    artwork = Image.alpha_composite(artwork, mark.resize(artwork.size, Image.Resampling.LANCZOS))
    width, height = box[2] - box[0], box[3] - box[1]
    canvas = Image.new('RGB', mask.size, '#111b3b')
    canvas.paste(artwork.resize((width, height), Image.Resampling.LANCZOS), box)
    canvas.putalpha(mask)
    canvas.save(icon, optimize=True)
    return canvas


def proof(image):
    canvas = Image.new('RGB', (956, 456), '#101b2a')
    draw = ImageDraw.Draw(canvas)
    draw.rectangle((462, 228, 955, 455), fill='#eef1f7')
    def place(x, y, size):
        small = image.resize((size, size), Image.Resampling.LANCZOS)
        canvas.paste(small, (x - size//2, y - size//2), small)
    place(231, 228, 444)
    font = ImageFont.load_default(size=14)
    for y,ink in ((100, '#b1bfd3'), (328, '#4a596d')):
        for pos,size in ((548,128),(676,96),(772,64),(843,48),(895,32),(934,16)):
            place(pos, y, size)
            draw.text((pos, y+88), str(size), font=font, anchor='mm', fill=ink)
    canvas.save(source.parent/'AppIconSizes.png', optimize=True)


def fallback():
    # Static fallback when the 3D prologue cannot load.
    insignia.mkdir(exist_ok=True)
    Image.open(source / 'Apex.webp').convert('RGB').save(
        insignia / 'SimGTStart.jpg', quality=96, subsampling=0, optimize=True)


def install():
    install_icon()
    fallback()


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--icon-only', action='store_true')
    parser.add_argument('--preview', action='store_true')
    parser.add_argument('--plate', type=Path)
    args = parser.parse_args()
    image = install_icon(args.plate)
    if args.preview:
        proof(image)
    if not args.icon_only:
        fallback()
