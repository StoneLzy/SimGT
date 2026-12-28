"""Read-only checks on local donor art and its fitted road models.

    .work/py Tests/DonorMaps.py [model ...] [--sources DIR] [--report file.csv]

The report joins source credit and material to the exact texture bytes and
the UV-bearing parts at each tier. No original GLB or image is copied.
"""
import argparse
import csv
import hashlib
import json
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'SourceArt'))
import detail

CREDITS = ROOT/'SourceArt/Vehicles/Credits.json'
MAPS = ROOT/'Assets/Resources/CarMaps'
TIERS = ('', *detail.levels)


def digest(path):
    value = hashlib.sha256()
    with path.open('rb') as source:
        while chunk := source.read(1024*1024):
            value.update(chunk)
    return value.hexdigest()


def source_maps(path, credit):
    assert digest(path) == credit['sha256'], f'Source mismatch: {path.name}'
    with path.open('rb') as source:
        magic, version, size, length, kind = struct.unpack('<4sIIII', source.read(20))
        assert (magic, version, kind, size) == (b'glTF', 2, 0x4e4f534a, path.stat().st_size)
        doc = json.loads(source.read(length))
        length, kind = struct.unpack('<II', source.read(8))
        start = source.tell()
        assert kind == 0x004e4942 and start+length == size
        for key in ('author', 'license', 'source', 'title'):
            assert doc['asset']['extras'][key] == credit[key], (path.name, key)
        surfaces = {}
        for material in doc['materials']:
            tex = material.get('pbrMetallicRoughness', {}).get('baseColorTexture')
            if tex is None:
                tex = material.get('extensions', {}).get('KHR_materials_pbrSpecularGlossiness', {}).get('diffuseTexture')
            if tex is not None:
                surfaces.setdefault(tex['index'], []).append(material['name'])
        result = {}
        for i, tex in enumerate(doc.get('textures', [])):
            img = doc['images'][tex['source']]
            block = doc['bufferViews'][img['bufferView']]
            source.seek(start+block.get('byteOffset', 0))
            checksum = hashlib.sha256(source.read(block['byteLength'])).hexdigest()
            result[i] = (checksum, ' / '.join(surfaces.get(i, [])))
        return result


def maps(key, source, credit):
    path = source/(key+'.glb')
    if not path.exists():
        path = source/credit['localFile']
    images = source_maps(path, credit)
    mapped = {}
    for filename in sorted(MAPS.glob(key+'_*')):
        if filename.suffix not in ('.jpg', '.png', '.jpeg'):
            continue
        i = int(filename.stem[len(key)+1:])
        original, material = images[i]
        assert original == digest(filename), f'Modified or resampled map: {filename.name}'
        with Image.open(filename) as image:
            size = image.size
            assert size[0] > 0 and size[1] > 0
            coverage = ''
            if 'A' in image.getbands() or image.info.get('transparency'):
                hist = image.convert('RGBA').getchannel('A').histogram()
                cut = 27 if filename.stem == 'MustangGT3_48' else 100
                coverage = round(sum(hist[cut:])/sum(hist), 6)
        mapped[filename.stem] = dict(model=key, map=filename.stem, source_material=material,
                                     width=size[0], height=size[1], coverage_at_cut=coverage,
                                     sha256=original, author=credit['author'], license=credit['license'],
                                     source=credit['source'])
    return mapped


def check_model(key, source, credit):
    mapped = maps(key, source, credit)
    signatures = None
    rows = []
    active = set()
    for level in TIERS:
        current = []
        for name, tag, pivot, vertices, triangles in detail.load(key+level):
            current.append((name, tag, pivot))
            if b'@' not in tag:
                continue
            kind, texture = tag.decode().split('@', 1)
            assert texture in mapped, (key, level, tag)
            active.add(texture)
            uv = vertices['uv']
            assert np.isfinite(uv).all() and triangles.max() < len(uv), (key, level, tag)
            sheet = mapped[texture]
            span = np.ptp(uv, 0) * [sheet['width'], sheet['height']]
            if kind in ('Badges', 'Wrap', 'Cluster', 'Low'):
                assert min(span) > 0, (key, level, tag, 'degenerate UV')
            rows.append(dict(**sheet, tier=level or 'Showroom', part=name.decode(),
                             role=kind, triangles=len(triangles)//3, span_u_px=round(span[0], 2),
                             span_v_px=round(span[1], 2)))
        if signatures is None:
            signatures = current
        assert current == signatures, (key, level, 'binding/pivot changed')
    print(f'{key:15s} {len(active):2d} original maps, {len(rows):3d} part bindings in four tiers')
    return rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('models', nargs='*')
    parser.add_argument('--sources', type=Path, default=ROOT/'.work/vehicles')
    parser.add_argument('--report', type=Path)
    args = parser.parse_args()
    credits = json.loads(CREDITS.read_text())
    models = args.models or [k for k, v in credits.items() if v.get('localOnly') and
                             (detail.folder/(k+'.sgmesh')).is_file()]
    assert models, 'Supply the keys of at least one local model.'
    rows = []
    for key in models:
        rows.extend(check_model(key, args.sources, credits[key]))
    if args.report and rows:
        with args.report.open('w', newline='', encoding='utf8') as handle:
            writer = csv.DictWriter(handle, fieldnames=rows[0])
            writer.writeheader()
            writer.writerows(rows)


if __name__ == '__main__':
    main()
