"""Validate and condense the full-fleet kitfit and wheelgrid captures to CSV.

    .work/py Tests/VehicleFit.py kitfit_dir wheelgrid_dir > fleet.csv

No image processing. A rotor face runout estimate is not its transform error.
Columns labelled pp use the first harmonic's peak to peak value on stock
parts. Dynamic values are maxima across every tested combination.
"""
from collections import defaultdict
from itertools import product
from pathlib import Path
import csv
import sys

from Rolling import fleet


def load(directory, name):
    source = Path(directory)
    assert 'CHECK DRAINED 0' in (source / 'player.log').read_text(errors='replace'), directory
    groups = defaultdict(list)
    with (source / (name + '.csv')).open(newline='') as data:
        for row in csv.DictReader(data):
            assert row.get('pass', 'True') == 'True', row
            groups[row['model']].append(row)
    return groups


def cover(group, fields, *axes):
    keys = [tuple(row[field] for field in fields) for row in group]
    assert len(set(keys)) == len(group) and set(keys) == set(product(*axes)), group[0]


def peak(group, field):
    return max(float(row[field]) for row in group)


def main(kit, grid):
    aero, stance, runout = [load(kit, key) for key in ('aero', 'stance', 'runout')]
    motion = load(grid, 'fleet')
    assert set(fleet()) == aero.keys() == stance.keys() == runout.keys() == motion.keys()
    surfaces = ('Tyre', 'Rim', 'Rotor')
    harmonic = ('radial_1_pp_mm', 'axial_1_pp_mm')
    out = csv.writer(sys.stdout, lineterminator='\n')
    out.writerow(['model', 'aero_combos', 'stance_windows', 'drive_windows', 'wheel_samples',
                  *(part.lower()+'_'+field for part in surfaces for field in harmonic),
                  'stance_tyre_centre_pp_mm', 'stance_rim_centre_pp_mm', 'motion_hub_mm',
                  'motion_tyre_mm', 'motion_rim_mm', 'axle_deg', 'sign_checks', 'reversed',
                  'binding_errors'])
    for key in aero:
        a, s, r, m = aero[key], stance[key], runout[key], motion[key]
        fits = {row['rims'] for row in s}
        assert '0' in fits and len(fits) >= 2, key
        cover(a, ('splitter', 'skirts', 'diffuser'), '012', '012', '012')
        cover(s, ('rims', 'phase'), fits, ('Fixed', 'ReverseTurn', 'Loaded'))
        cover(r, ('rims', 'wheel', 'part'), fits, '0123', surfaces)
        cover(m, ('fit', 'phase'), '01234', ('Launch', 'Fast', 'Turn'))
        assert all(row['tiers']=='15' and int(row['switches'])>=6 for row in m), key
        assert all(row['same_after_lod']=='True' and row['submeshes'] in ('0','1') for row in a), key
        readings = [peak([row for row in r if row['rims']=='0' and row['part']==part], field)
                    for part in surfaces for field in harmonic]
        out.writerow([key, len(a), len(s), len(m), sum(int(row['wheel_samples']) for row in m),
                      *readings, peak(s,'tyre_centre_pp_mm'), peak(s,'rim_centre_pp_mm'),
                      *(peak(m,field) for field in ('hub_mm','tyre_mm','rim_mm','axle_deg')),
                      sum(int(row['sign_checks']) for row in s+m),
                      sum(int(row['flipped']) for row in s)+sum(int(row['reversed']) for row in m),
                      sum(int(row['binding_errors']) for row in m)])


if __name__=='__main__':
    main(*sys.argv[1:])
