"""Check both low-beam exits on the same full-resolution mesh used by the game.

Run from the project root with Python 3 and NumPy. This reads the opaque
headlamp or outer clear pane at each optical axis after the headlamps have
reached their mechanical stops. It never loads reflection or distance LODs.
"""
from pathlib import Path
import numpy as np
import re, struct

def array(code,name):
    return re.search(r'\b'+name+r'\s*=\s*\{([^}]+)\}',code)[1]

def nums(code,name):
    return [float(v.replace('f','')) for v in array(code,name).split(',') if v.strip()]

def cross(a,b):
    return a[...,0]*b[...,1]-a[...,1]*b[...,0]

lights=Path('Assets/Scripts/View/VehicleLights.cs').read_text()
seat=nums(lights,'exitZ')
offsets=re.search(r'ports\[8.*?id switch \{([^}]+)\}',lights)[1]
advance={int(j):float(z)*1000 for j,z in re.findall(r'(\d+)=>(-?\.\d+)f',offsets)}
pool=Path('Assets/Scripts/Simulation/MotorPool.cs').read_text()
garage=Path('Assets/Scripts/Simulation/Garage.cs').read_text()
cars=re.findall(r'new Model\("([^"]+)',garage+pool)
low=[[float(v.replace('f','')) for v in xyz.split(',')] for xyz in re.findall(r'new\(([^)]+)\)',array(lights,'low'))]
proj=np.array(low+list(zip(*[nums(pool,'Beam'+s) for s in 'XYZ'])))
degrees=[31]+[0]*(len(low)-1)+nums(pool,'Raise')
assert len(seat)==len(cars)==len(proj)==len(degrees)
errors=[]
pair=[]
for j,obj in enumerate(cars):
    x0,y0,z0=proj[j]
    hits=[[],[]]
    with open(Path('Assets/Resources/Models')/(obj+'.sgmesh'),'rb') as f:
        def take(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def text():return f.read(take('H')[0]).decode()
        assert f.read(4)==b'SGM3'
        for k in range(take('i')[0]):
            label,surf=text(),text()
            x,y,z,n,m=take('fffii')
            surf=surf.split('@')[0]
            attr=np.frombuffer(f.read(n*36),dtype='<f4').reshape(n,9)
            p=attr[:,:3].astype(float)
            face=np.frombuffer(f.read(m*12),np.uint32).reshape(-1,3)
            if label.startswith('Lift '):
                a=np.radians(degrees[j])
                c,s=np.cos(a),np.sin(a)
                p[:,[1,2]]=p[:,[1,2]]@np.array([[c,-s],[s,c]])
            p+=np.array([x,y,z])
            q=p[face]
            q=q[(q[:,:,2].max(axis=1)>1.) & (q[:,:,1].max(axis=1)>=y0)&(q[:,:,1].min(axis=1)<=y0)]
            if not len(q):continue
            a,b,c=q[:,0],q[:,1],q[:,2]
            den=cross(b-a,c-a)
            den[np.abs(den)<1e-11]=np.nan
            for side,sign in enumerate([-1,1]):
                d=[sign*x0,y0,0]-a
                u,v=cross(d,c-a)/den,cross(b-a,d)/den
                w=1-u-v
                for t in (w*a[:,2]+u*b[:,2]+v*c[:,2])[(u>=0)&(v>=0)&(w>=0)]:
                    hits[side].append((float(t),surf))
    outer=[max(h) for h in hits]
    assert all(surf in {'Clear','Optic','Low','Glass','PopLamp'} for _,surf in outer), (j,obj,outer)
    mm=np.array([v*1000 for v,_ in outer])
    delta=seat[j]+np.array([-1,1])*advance.get(j,0)-mm
    errors.extend(delta)
    pair.append(round(mm.mean()+2))
    print(f'{j:02} {obj:12} L {mm[0]:7.2f} R {mm[1]:7.2f} source {seat[j]:4.0f}  error {delta[0]:+5.2f} / {delta[1]:+5.2f} mm')
print('Mean pane + 2 mm:',','.join(str(x) for x in pair))
print(f'{len(errors)} ports, median absolute gap {np.median(np.abs(errors)):.2f} mm, max {np.max(np.abs(errors)):.2f} mm')
assert min(errors)>0 and max(errors)<3, 'Check the outer lens and housing'
