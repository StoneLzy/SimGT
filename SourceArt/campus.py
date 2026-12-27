"""Distant traffic from the same licensed and calibrated vehicle packages.
Merge meshes offline, retaining original wheels, outline and material IDs.
"""
from detail import load,folder
import struct
import meshoptimizer as opt
import numpy as np
names=['R35','R34','Civic','FD','Turbo','Ferrari']
with (folder/'Aerial.sgmesh').open('wb') as out:
    out.write(b'SGM3'+struct.pack('<i',len(names)))
    for code in names:
        verts=[];indices=[];n=0
        for part,material,p,v,idx in load(code+'Field'):
            m=material.decode().split('@')[0]
            if m in ('Dials','Interior','WheelSkin','TurnDisc','Caliper','FixedBobbins','Rotor','Telemetry','SweepA','SweepB'):continue
            if m in ('Paint','FactoryBase','Factory','Wrap'):h=(247,247,247,255)
            elif m in ('Glass','Mirror','SideMirror'):h=(42,77,108,0)
            elif m in ('RoundStop','ClearRed','Tail','FogRear'):h=(220,24,23,0)
            elif m in ('Projector','Clear','Metal','Rim','Chrome'):h=(226,229,230,0)
            else:h=(21,25,28,0)
            v=v.copy();v['p']+=np.array(p,dtype='f')
            v['rgba']=h
            verts.append(v);indices.append(idx+n);n+=len(v)
        v=np.concatenate(verts)
        ix=np.concatenate(indices)
        dst=np.empty_like(ix)
        count=opt.simplify_sloppy(dst,ix,v['p'].copy(),target_index_count=2400*3,target_error=.052)
        assert count>=1200
        take,tri=np.unique(dst[:count],return_inverse=True)
        a=v[take];b=tri.ravel().astype('<u4')
        for label in (code,'Aerial'):
            data=label.encode();out.write(struct.pack('<H',len(data))+data)
        out.write(struct.pack('<fffii',0,0,0,len(a),len(b)//3));out.write(a.tobytes());out.write(b.tobytes())
        print(code,len(a),'vertices',count//3,'triangles')

