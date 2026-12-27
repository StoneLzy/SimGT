"""Check exported terrain, independently of the Blender height function.
Run .work/py Tests/TerrainEdges.py after rebuilding continental venues.
"""
from pathlib import Path
import sys, csv
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root/'SourceArt/Blender'))
from circuitlight import sites, chunks

def inspect(code):
    raw = root/'Assets/Resources/Courses'/(code+'.bytes')
    n, side, entry, exit, *_ = np.fromfile(raw, '<i4', 7, offset=4)
    data = np.fromfile(raw, '<f4', int(n)*15, offset=32).reshape(-1, 15)
    scene = rtcore_scene.EmbreeScene()
    # Use only the underlying earth. Rays against asphalt or runoff would
    # miss floating embankments and trees seated below the track.
    tri = next(p[f] for name, kind, p, f in chunks(sites[code][0])
               if kind == 'Field' and 'Surrounding landscape' in name)
    mesh = TriangleMesh(scene, np.ascontiguousarray(tri))
    s = np.arange(n)
    signed = (s + n//2) % n - n//2
    for direction, label in [(-1,'left'), (1,'right')]:
        d = data[:, 9 if direction < 0 else 10] * direction
        x = data[:,0] + d*data[:,4]
        z = data[:,1] - d*data[:,3]
        y = data[:,2] - d*data[:,7]
        # The signed service lane has its own topography beside pit entry.
        use = (s % 3 == 0) & ((side != direction)|(signed < entry)|(signed > exit))
        pos = np.column_stack((x,y+30,z))[use].copy()
        down = np.tile(np.float32([0,-1,0]), (len(pos),1))
        gap = scene.run(pos, down, np.full(len(pos), 180, np.float32), query='DISTANCE') - 30
        assert np.isfinite(gap).all() and min(gap)>-1,(code,label,'terrain overlap',min(gap))
        i = int(np.argmax(gap))
        yield [code,label,len(pos),round(float(np.median(gap)),3),
               round(float(np.percentile(gap,99)),3),round(float(gap[i]),3),
               s[use][i],int((gap>2.).sum())]

if __name__=='__main__':
    rows = [row for track in sys.argv[1:] or ['BH','MN','SP','RB','IM'] for row in inspect(track)]
    for row in rows: print(*row)
    assert all(row[-1]==0 for row in rows), "terrain more than 2 m below a perimeter wall"
    if not sys.argv[1:]:
        with open(root/'Docs/Tests/VergeHeights.csv','w',newline='') as f:
            out=csv.writer(f)
            out.writerow(['Course','Side','Samples','MedianGapM','P99GapM','LargestGapM','StationM','Over2m'])
            out.writerows(rows)
