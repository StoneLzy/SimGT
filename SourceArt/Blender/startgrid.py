"""Crane shots during standing starts. Assemble after broadcast.py.

The timing line and the grid are hundreds of metres apart in Japan. Work in
signed metres from the front row. Fit a wider composition and a greater angle
above the pack until the field has room to separate. Later laps and single-car
time trials continue to use the normal fixed course cameras.
"""
import sys
import numpy as np
from broadcast import Director, folder, norm, eifel_codes

# (timing offset, cuts from start line, preferred lens stations, preferred side)
schedule = {
    'TC': (0,   [-80, 62],       [-98],      [1]),
    'LS': (0,   [-80, 95],       [-106],     [-1]),
    'SZ': (300, [-80, 65,268],   [-102,217], [-1,1]),
    'BH': (0,   [-80,98],        [-108],     [-1]),
    'MN': (309, [-80,80,303],    [-115,250], [-1,1]),
    'DY': (0,   [-80,95,250],   [-106,210], [1,-1]),
    'PI': (88, [-79,94,262],   [-109,232], [-1,-1]),
    'TK': (82,  [-80,81,240],    [-106,187], [-1,-1]),
    'YM': (115, [-80,76,230],    [-107,185], [-1,-1]),
    'IM': (218, [-80,90,216],    [-108,194], [-1,-1]),
    'RB': (121, [-80,70,178],    [-109,149], [-1,-1]),
    'SP': (124, [-80,61,176],    [-103,159], [-1,-1]),
    'FJ': (307, [-80, 66,264],   [-109,243], [-1,1]),
    'NN': (104, [-80, 67,225],   [-106,214], [-1,1]),
    'NG': (260, [-80, 72,220],   [-112,213], [-1,1]),
    'NE': (260, [-80, 72,220],   [-112,213], [-1,1]),
}
def solve(track,a,b,station,side,index):
    # A clear view to a low centre line is not enough. Keep other cars'
    # roofs below the centre of the subject at normal grid spacing.
    lateral = (11., 20., 21.)[index]
    elevation = (17., 9.8, 11.)[index]
    x = np.arange(station-55,station+55,2.)
    if track.code in ('BH','MN','SP','RB','IM'):x=np.unique(np.r_[x,np.arange(a-21,b+38,5.)])
    loc = track.node(x)
    positions=[]
    for sign in [side,-side]:
        for gap in [2.2,4.,6.,8.,11.,14.,17.,20.]:
            d = sign*(loc[:,6]+gap)
            for h in ([3.42,4.1,4.82,5.5,6.1] if track.code in ('BH','MN','SP','RB','IM') else [])+[6.8,8.5,9.8,11.,12.8,14.,15.8,18.,20.,23.]:
                p = track.point(x,d,h)
                # Keep height relative to the tarmac, independent of crossfall.
                p[:,1]=loc[:,2]+h
                positions.append(np.column_stack([p,x,d,np.full_like(x,h)]))
    options=np.vstack(positions)
    view=options[:,:3]
    survey=np.linspace(a-1,b+1,29)
    subject=track.point(survey,track.node(survey)[:,13],.68)
    v=view[:,None,:]-subject[None,:,:]
    dist=norm(v)
    pitch=np.degrees(np.arcsin(v[:,:,1]/dist))
    min_pitch=np.percentile(pitch,6,axis=1)
    max_pitch=pitch.max(1)
    x,d,h=options[:,3:].T
    score=(np.abs(x-station)/22+np.abs(abs(d)-lateral)/9+np.abs(h-elevation)/4.6)
    score+=np.maximum((8.,7.25,5.6)[index]-min_pitch,0)*.9
    if index==0:score+=np.maximum(max_pitch-23.,0)*.12
    score+=np.maximum(max_pitch-43.,0)*.14
    score+=np.maximum(14.-dist.min(1),0)*.19
    score+=(np.sign(d)!=side)*1.1
    coarse=track.targets(a,b)
    dense=track.targets(a,b,detailed=True)
    # Sub-metre fence posts and distance boards can get between samples.
    # Include the full width around each projected driving line.
    s=np.arange(a-.6,b+.81,.1)
    u=track.node(s)
    detail=np.vstack([track.point(s,offset,z)
        for offset in [u[:,13],*(u[:,6]*t for t in np.linspace(-1.,1.,13))]
        for z in (.205,.24,.46,.64,.72,1.07,1.32,1.39)])
    for keys in np.array_split(np.argsort(score),110):
        ok=keys[~track.obstruct(view[keys],coarse).any(1)]
        for i in ok[:6]:
            if not track.obstruct(view[i:i+1],dense).any() and not track.obstruct(view[i:i+1],detail).any():
                print('%s %4d...%4d s%4d d%+.1f h%.1f pitch %.1f-%.1f° clear %d'%
                      (track.code,a,b,x[i],d[i],h[i],min_pitch[i],max_pitch[i],len(dense)+len(detail)),flush=True)
                return [*view[i],(4.45,2.98,2.51)[index]]
    raise ValueError((track.code,a,b,'no position free of infrastructure'))

def build(code):
    d=Director(code)
    if code in eifel_codes:
        from eifellens import grid_for
        grid_for(d).tofile(folder/(code+'Grid.bytes'))
        return
    origin,cuts,station,sign=schedule[code]
    angles=np.zeros((384,4),'<f4')
    for i,(a,b) in enumerate(zip(cuts,cuts[1:])):
        angles[80+a:80+b]=solve(d,origin+a,origin+b,origin+station[i],sign[i],i)
    angles.tofile(folder/(code+'Grid.bytes'))

if __name__=='__main__':
    for code in sys.argv[1:] or schedule:build(code)

