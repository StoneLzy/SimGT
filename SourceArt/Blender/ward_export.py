"""Stage a Tokyo architecture-only Blender rebuild without touching the course.

Usage: .work/py SourceArt/Blender/ward_export.py .work/treesFix
The complete .blend and .sgmesh are emitted to the chosen staging directory.
Reuses the existing deck, fixed ramps, survey, pole and tunnel geometry.
"""
import argparse
from pathlib import Path
import struct

import bpy
import numpy as np
import geometry as geo
from shiodome import Shiodome


def chunks(path):
    with path.open('rb') as f:
        assert f.read(4)==b'SGM3'
        for _ in range(struct.unpack('<I',f.read(4))[0]):
            pos=f.tell()
            key=f.read(struct.unpack('<H',f.read(2))[0]).decode()
            kind=f.read(struct.unpack('<H',f.read(2))[0]).decode()
            *pivot,n,t=struct.unpack('<3fII',f.read(20))
            header=f.tell()-pos
            f.seek(pos)
            yield key,kind,header,n,f.read(header+36*n+12*t)


def stage(folder):
    assert folder.resolve() not in (geo.DEST.resolve(),geo.SOURCE.resolve())
    folder.mkdir(exist_ok=True,parents=True)
    source=geo.SOURCE/'Shiodome.blend'
    base=geo.DEST/'Shiodome.sgmesh'
    geo.reset()
    g=Shiodome()
    g.sea=g.coast()
    g.bypasses()  # Construct the exact ramp and bridge exclusion polygons.
    bpy.ops.wm.open_mainfile(filepath=str(source),load_ui=True,use_scripts=False)
    active=bpy.context.scene
    old=[ob for ob in active.objects if 'Ward ' in ob.get('sgName','')]
    assert len(old)>80
    # The 610 prefix is the last ramp section. The next group after the
    # district is the original park planting and must retain its numbers.
    g.i=610
    for ob in old:
        mesh=ob.data
        bpy.data.objects.remove(ob,do_unlink=True)
        if mesh.users==0:bpy.data.meshes.remove(mesh)
    g.architecture()
    assert g.i<867
    chunks_new=[ob for ob in active.objects if 'Ward ' in ob.get('sgName','')]
    assert len(chunks_new)>80
    bpy.context.preferences.filepaths.save_version=0
    target=folder/source.name
    bpy.ops.wm.save_as_mainfile(filepath=str(target),copy=True,relative_remap=False,compress=True,check_existing=False)
    bpy.ops.wm.open_mainfile(filepath=str(target),load_ui=True,use_scripts=False)
    meshes={ob['sgName']:ob for ob in bpy.context.scene.objects if ob.type=='MESH' and 'surface'in ob}
    unchanged=0
    for key,kind,header,n,raw in chunks(base):
        if 'Ward ' in key:continue
        ob=meshes[key]
        me=ob.data
        coords=np.empty((len(me.vertices),3),'<f4')
        me.vertices.foreach_get('co',coords.ravel())
        oldv=np.frombuffer(raw,dtype='<f4',count=9*n,offset=header).reshape(-1,9)
        assert kind==ob['surface'] and np.array_equal(coords[:,[0,2,1]],oldv[:,:3]),key
        unchanged+=1
    # Export only district meshes, then splice the unmodified bytes of
    # every other part. This also preserves any existing imported normals.
    for key,ob in meshes.items():
        if 'Ward ' not in key:del ob['surface']
    geo.DEST=folder
    geo.export('WardsOnly')
    fragment=folder/'WardsOnly.sgmesh'
    count=0;inserted=False
    with (folder/base.name).open('wb') as out:
        out.write(b'SGM3'+struct.pack('<I',len(meshes)))
        for key,_,_,_,raw in chunks(base):
            if 'Ward ' in key:
                if not inserted:
                    for name,_,_,_,frag in chunks(fragment):
                        assert 'Ward ' in name
                        out.write(frag)
                        count+=1
                    inserted=True
                continue
            out.write(raw)
            count+=1
    assert count==len(meshes) and inserted
    fragment.unlink()
    print(count,'meshes, unchanged outside Ward',unchanged,'district',len(chunks_new),flush=True)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('folder',type=Path)
    stage(parser.parse_args().folder.resolve())
