"""Reference integration of the Honda e and Ferrari 458 projector profiles.

Sweep 16 offsets on each axis. The area under the original emitter is the
target integral. Optional --mesh runs the same calculation on the two
actual cover apertures. The in-game tests include exposure and scattering.
"""
import argparse
import numpy as np


def rise(a,b,x):
    t=np.clip((x-a)/(b-a),0,1)
    return t*t*(3-2*t)


def source(x,y):
    radius=np.hypot(x,y)
    edge=1-rise(.51,.73,radius)
    frame=np.exp2(-136*(radius-.454)**2)
    bar=np.exp2(-19*x*x-175*(y+.036)**2)
    cutoff=1-rise(-.092,.065,y-.115*x)
    window=1-rise(.27,.55,radius)
    return edge*(.063+.23*frame+(.33+.81*cutoff)*window+3.71*bar)


def fit():
    step=.002
    x,y=np.meshgrid(np.arange(-1,1,step),np.arange(-1,1,step))
    w=source(x,y)
    m=w.sum()
    centre=np.array([(v*w).sum()/m for v in (x,y)])
    variance=np.array([((v-mean)**2*w).sum()/m for v,mean in zip((x,y),centre)])
    return m*step**2,centre,variance


def phase(height,distance,clip=None):
    px,py=(2*np.tan(np.deg2rad(18))*distance/height)/np.array([.059,.058])
    def samples(pitch):
        span=int(np.ceil(2.15/pitch))
        return (np.arange(-span,span+1)[None,:]+np.arange(16)[:,None]/16)*pitch
    x=samples(px)[None,:,None,:]
    y=samples(py)[:,None,:,None]
    def fraction(q,d,k):
        def edge(t):return 1/(1+np.exp2(np.clip(t*k,-32,32)))
        return edge(q-.5*d)-edge(q+.5*d)
    valid=1. if clip is None else clip(x*.059,y*.058)
    prior=px*py*(source(x,y)*valid).sum(axis=(-1,-2))
    target=.871*(fraction(x-.0052,px,10.36)*fraction(y+.0569,py,11.85)*valid).sum(axis=(-1,-2))
    final=prior+rise(.297,.493,max(px,py))*(target-prior)
    return prior,final


def fitted(total):
    from LensGeometry import names,static_parts,load,makeScene
    for tier in ('','Field'):
        parts=list(static_parts(names.index('City'),tier,load('City','')))
        glass=makeScene(np.concatenate([p for g,p,_,_ in parts if g==3]))
        body=makeScene(np.concatenate([p for g,p,_,_ in parts if g==0]))
        for side in (-1,1):
            def visible(x,y):
                x,y=np.broadcast_arrays(x,y)
                o=np.ascontiguousarray(np.c_[side*(x.ravel()+.564),y.ravel()+.710,np.full(x.size,2.05)],'f')
                d=np.tile(np.float32([0.,0.,-1.]),(len(o),1))
                depth=glass[0].run(o,d,query='DISTANCE')
                solid=body[0].run(o,d,query='DISTANCE')
                return ((depth<solid)&(depth<2.05-1.813)).reshape(x.shape)
            for h,d in [(720,46),(720,78),(1080,46),(1080,78),(1440,78),(2160,78)]:
                before,after=phase(h,d,visible)
                print('Aperture',tier or 'Own',side,h,d,'minima',
                      round(before.min()/total,4),round(after.min()/total,4))
                assert abs(after.mean()/total-1)<.001
                assert after.min()/total>(.80 if h==2160 else .98)


def projector():
    # The 458 uses a solid 65 mm cap. At a projection distance of
    # 78 m the 4x MSAA pattern still covers the mesh. The centre of
    # the shaded pixel, however, can fall outside the bright portion.
    # Keep a representative view-axis response fixed on all trials.
    from LensGeometry import names,static_parts,load,makeScene
    levels=('','Field')
    for tier in levels:
        parts=list(static_parts(names.index('Ferrari'),tier,load('Ferrari','')))
        lens=makeScene(np.concatenate([p for g,p,m,_ in parts if m==b'Lamp']))
        body=makeScene(np.concatenate([p for g,p,m,_ in parts if g==0]))
        for side in (-1,1):
            for height,dist in [(720,46),(720,61),(720,78),(1080,78)]:
                step=(2*np.tan(np.deg2rad(18))*dist/height)
                pos=(np.arange(-2,3)[None,:]+np.arange(16)[:,None]/16)*step
                x,y=np.meshgrid(pos,pos)
                left=.67320 if side<0 else .67645
                x0=side*(left+x.ravel());y0=.59645+y.ravel()
                valid=np.zeros(len(x0))
                for a,b in ((-.125,-.375),(.375,-.125),(-.375,.125),(.125,.375)):
                    o=np.ascontiguousarray(np.c_[x0+step*a,y0+step*b,np.full(x.size,2.32)],'f')
                    d=np.tile(np.float32([0.,0.,-1.]),(len(o),1))
                    depth=lens[0].run(o,d,query='DISTANCE')
                    solid=body[0].run(o,d,query='DISTANCE')
                    valid+=.25*((depth<solid)&(depth<.36))
                x=x/.034;y=y/.034
                r2=x*x+y*y
                radius=np.sqrt(r2)
                sigma=min(1,(step/.034)**2*.86)
                iris=np.exp2(-9*r2/(1+sigma*9))/(1+sigma*9)
                core=np.exp2(-39*r2/(1+sigma*39))/(1+sigma*39)
                band=np.exp2(-3.45*x*x-29*y*y)
                chrome=np.exp2(-36*(radius-.54)**2)
                axis=1.33
                bowl=np.maximum(.026,(.413+.391*chrome-.323*y)*.914)
                raw=(1-rise(.71,1.05,radius))*(bowl*(.057+.636*axis)+
                     (.254*chrome+.779*band+3.26*iris+12.96*core)*axis)
                gain=.756+(.467-.756)*rise(.036,.070,step)
                filtered=raw+rise(.040,.062,step)*(.018+gain*axis-raw)
                def weighted(a):
                    return (a.ravel()*valid).reshape(16,5,16,5).sum(axis=(-1,-3))
                u=weighted(raw);v=weighted(filtered)
                ratio=v.mean()/u.mean()
                print('458',tier or 'Own',side,height,dist,'minima',
                      round(u.min(),4),round(v.min(),4),'mean ratio',round(ratio,4))
                assert v.min()>.28 and .94<ratio<1.01
                assert v.std()/v.mean()<u.std()/u.mean()


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--mesh',action='store_true')
    args=ap.parse_args()
    total,centre,var=fit()
    print('Integral',round(total,6),'centre',centre.round(6),'variance',var.round(6))
    assert abs(total-.871)<.001
    assert np.max(abs(centre-[.0052,-.0569]))<.0001
    for h in (720,1080,1440,2160):
        for d in (19,46,78,108):
            before,after=phase(h,d)
            print(h,d,*(f'{x.min()/total:.4f}..{x.max()/total:.4f} mean {x.mean()/total:.5f} CV {x.std()/x.mean():.4f}' for x in (before,after)))
            assert abs(after.mean()/total-1)<.001
            if d>=78 and h<=1440:assert after.std()/total<.01
            if d>=46 and h<=1080:assert after.std()/total<.015
            if d<=19:assert np.array_equal(before,after)
    if args.mesh:
        fitted(total)
        projector()
