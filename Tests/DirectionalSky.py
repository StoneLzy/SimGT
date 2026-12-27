"""Independent integration of moving sky transfer through a wall or a canopy."""
from pathlib import Path
import sys
import argparse
import csv
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt"))
import sky_moments as sky


def fields(folder):
    uv,meta,rgb=sky.read(folder/'Air.bytes')
    shape=np.fromfile(folder/'SkyShape.bytes',dtype='<f4',offset=12).reshape(len(meta),4,3)
    # Project the entire hemisphere, with the original horizon and solar
    # alignment. No clamping is applied to the reference transport.
    u,v=uv
    dirs=sky.plane(np.r_[u,-u[::-1]],v).reshape(-1,3)
    weights=np.outer(np.diff(np.sin(sky.edges(v))),np.diff(sky.edges(u))/np.pi)
    weights=np.column_stack([weights,weights[:,::-1]]).ravel()
    layers=[]
    for p,layer in zip(meta,rgb):
        layers.append(np.concatenate([layer,layer[:,::-1]],axis=1).reshape(-1,3)/p[4:])
    return dirs,weights,np.array(layers),shape


def report(folder):
    dirs,weights,radiance,shape=fields(folder)
    answer=[]
    x,y,z=dirs.T
    walls={'open':np.ones_like(y),'low':y>.23,'roof':y<.24,'left':z<0,'right':z>0,
           'port':(x>.65)&(y>.22),'north':x<0,'south':x>0,'cover':y>.65}
    cases=[]
    for yaw in np.arange(16)*np.pi/8:
        for axis,n in (('sky',y),('wall',np.maximum(0,x*np.cos(yaw)+z*np.sin(yaw)))):
            if axis=='sky' and yaw>0:continue
            for wall,mask in walls.items():
                cases.append((axis,wall,yaw,weights*n*mask))
    w=np.array([c[-1] for c in cases])
    opened=w.sum(1)
    moments=w@sky.factors(dirs)
    # The encoded directional moments use signed bytes, whereas the
    # hemispheric visible area uses an unsigned byte in the same record.
    q=sky.decode(sky.encode(moments,opened))
    quantized=np.rint(opened*255)/255
    truth=(w@radiance).transpose(1,0,2)
    base=quantized[:,None,None]
    predicted=base*(1+(q[:,[0,1,2,4]]@shape).transpose(1,0,2))
    scalar=np.array([.864 if c[0]=='wall' else 1. for c in cases])[:,None,None]*base
    assert np.isfinite(predicted).all() and np.min(predicted)>-1.e-5
    for axis in ['wall','sky']:
        for label in walls:
            sel=np.array([case[0]==axis and case[1]==label for case in cases])
            a=truth[sel]
            p=predicted[sel]
            b=scalar[sel]
            err=np.abs(a-p)
            ref=np.abs(a-b)
            answer.append(dict(axis=axis,screen=label,mean_light=round(a.mean(),6),
                      old=round(ref.mean(),6),new=round(err.mean(),6),
                      p95=round(np.percentile(err,95),6),peak=round(err.max(),6)))
    total=abs(predicted-truth).mean()
    before=abs(scalar-truth).mean()
    print('reference',truth.mean(),'mean absolute errors',before,total,'p95',np.percentile(abs(predicted-truth),95))
    assert total<before*.68
    return answer


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('folder',type=Path)
    cli.add_argument('--out',type=Path)
    args=cli.parse_args()
    rows=report(args.folder)
    for row in rows:print(*row.values())
    if args.out:
        with args.out.open('w',newline='') as f:
            w=csv.DictWriter(f,fieldnames=rows[0].keys())
            w.writeheader();w.writerows(rows)
