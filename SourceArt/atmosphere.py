"""Build the linked SimGT solar irradiance, angular-sky and six-moment tables.

Use .work/py SourceArt/atmosphere.py --out <staging directory>.
Without --out, refresh the existing Unity resources and the audit CSV.
"""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse
import os
import sky_transport
import sky_moments

ROOT=Path(__file__).resolve().parents[1]


def atomic_copy(path,source):
    path.parent.mkdir(parents=True,exist_ok=True)
    temp=path.with_name(path.name+'.partial')
    temp.write_bytes(source.read_bytes())
    os.replace(temp,path)


def write(folder=None):
    assets=folder or ROOT/'Assets'/'Resources'/'Radiance'
    reports=folder or ROOT/'Docs'/'Tests'
    with TemporaryDirectory() as scratch:
        bake=Path(scratch)
        sky_transport.save(bake)
        sky_moments.build(bake)
        for key in ('Air.bytes','SkyShape.bytes'):
            atomic_copy(assets/key,bake/key)
        atomic_copy(reports/'Atmosphere.csv',bake/'Atmosphere.csv')


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--out',type=Path,help='Staging directory for both tables and the report')
    write(parser.parse_args().out)

