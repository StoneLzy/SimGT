"""Pack the original authored Koyo Bay routes and Aerial models, no new art.
All route samples retain the source world axes and order. Only closed routes
carry traffic, matching Harbour.cs; the separate photo/depth remain original.
"""
import json,math,struct,sys
from pathlib import Path
import numpy as np
from mesh import ASSETS,mesh
stations=('Race','Garage','Dealer','Works','Cups','Photo','Livery','Archive','School','Salon','Team')

def generate():
    c=json.loads((ASSETS/'Travel/Coast.json').read_text());markers={m['id']:np.array(m['point'])[[0,2,1]] for m in c['markers']}
    markers['Team']=markers['Cups']+.53*(markers['Archive']-markers['Cups'])
    lanes=[r for r in c['roads'] if r['loop']];cars=mesh('Aerial')
    out=bytearray(struct.pack('<4sIII',b'NXHB',len(stations),len(lanes),len(cars)))
    for name in stations:out.extend(np.asarray(markers[name],dtype='<f4').tobytes())
    for road in lanes:
        path=np.asarray([(p['x'],p['z'],p['y']) for p in road['pts']],dtype='<f4');path=np.vstack([path,path[0]])
        d=np.float32(np.r_[0,np.cumsum(np.linalg.norm(np.diff(path,axis=0),axis=1),dtype=np.float32)])
        if np.any(np.diff(d)<=0):raise ValueError(road['name'])
        kind=2 if road['name']=='Raceway' else 1 if road['name']=='Loop' else 0
        out.extend(struct.pack('<II',kind,len(path)));out.extend(np.column_stack([path,d]).astype('<f4').tobytes())
    for p in cars:
        # SGM3 vertex streams are shared with the original asset reader.
        v=np.empty(len(p.xyz),dtype=[('xyz','<3f'),('normal','3i1'),('pad','u1'),('rgba','4u1')]);v['xyz']=p.xyz;v['normal']=np.clip(np.rint(p.normals*127),-127,127);v['pad']=0;v['rgba']=p.color
        if len(v)>65535 or p.faces.max()>=len(v):raise ValueError(p.name)
        out.extend(struct.pack('<II',len(v),p.faces.size));out.extend(v.tobytes());out.extend(p.faces.astype('<u2').tobytes())
    return bytes(out)

if __name__=='__main__':
    out=Path(__file__).resolve().parents[1]/'drive/resources/HarbourMotion.bytes';data=generate()
    if '--check' in sys.argv:
        if not out.exists() or data!=out.read_bytes():sys.exit('HarbourMotion.bytes stale. Run Switch/tools/harbour.py and review the original source change.')
    else:out.write_bytes(data)
    print('Original harbour marker/route/traffic archive:',len(data),'bytes')
