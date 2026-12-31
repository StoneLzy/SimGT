"""Check visibility locality without losing, rewinding or merging terrain triangles."""
from pathlib import Path
import sys

import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from pack import CHUNK_TRIANGLES, VERTEX, groups, mesh


def triangles(vertices, index):
    # Sort whole oriented triangles, never the vertices within a triangle.
    raw = np.ascontiguousarray(vertices[index.ravel()])
    return np.sort(raw.view(np.dtype("V"+str(3*VERTEX.itemsize))))


def extent(vertices, faces):
    p = vertices["xyz"][faces.ravel()]
    i = np.arange(0,len(p),3*CHUNK_TRIANGLES)
    bounds = np.maximum.reduceat(p,i)-np.minimum.reduceat(p,i)
    return np.median(np.linalg.norm(bounds,axis=1))


def compare():
    terrain, = (p for p in mesh("Tsukuba") if p.material=="Field" and "landscape" in p.name)
    orig = np.empty(len(terrain.xyz),VERTEX)
    orig["xyz"] = terrain.xyz + terrain.pivot
    orig["normal"] = np.clip(np.rint(terrain.normals*127), -127, 127)
    orig["mat"] = 2
    orig["rgba"] = terrain.color
    orig["uv"] = terrain.uv
    (group, vertices, faces), = groups([terrain])
    assert group == 10 and len(vertices) == len(np.unique(terrain.faces))
    assert faces.shape == terrain.faces.shape and int(faces.max()) < len(vertices)
    assert np.array_equal(triangles(orig, terrain.faces), triangles(vertices,faces))
    before, after = extent(orig,terrain.faces), extent(vertices,faces)
    assert after < before
    print(f"Terrain: {len(faces)} oriented triangles unchanged, median box diagonal {before:.1f} -> {after:.1f} m.")


if __name__ == "__main__":
    compare()
