"""Build constrained racing paths for reference drivers, without editing the course tapes.

Each path is one signed millimetre offset every 2 m of centreline. Actual
vehicle poses and pedal traces are produced only by the physics engine.
Station and width data derived from the project's survey.py tapes.
© OpenStreetMap contributors, ODbL 1.0. See Docs/Sources.md.
"""
import argparse
import struct
from pathlib import Path

import numpy as np
import scipy.optimize as opt
from scipy.interpolate import CubicSpline as Cubic
from scipy.ndimage import gaussian_filter1d as smooth

ROOT=Path(__file__).resolve().parent.parent
RES=ROOT/'Assets/Resources'
CODES="TC LS SZ FJ BH MN SP RB IM YM TK PI DY NN NG NE".split()

def road(c):
    with (RES/'Courses'/(c+'.bytes')).open('rb') as f:
        _,n,*_=struct.unpack('<8i',f.read(32))
        return np.fromfile(f,'<f4',n*15).reshape(n,15)


# Early approach, last straight braking position, direction of the apex.
# In a complex the transition between these anchors is chosen jointly.
approaches={
    "NN":[(165,194,-1),(823,895,-1),(2190,2268,1),(3760,3802,1),
          (6049,6158,-1),(8795,8890,1),(11879,11937,-1),(12477,12533,-1),
          (14409,14444,1),(16920,16964,-1),(17244,17304,1),(20123,20240,-1)],
    "NG":[(355,522,1),(979,1017,-1),(1517,1599,-1),(2110,2305,1),
          (3210,3305,-1),(4277,4449,-1),(4713,4783,1)],
    "NE":[(355,522,1),(1003,1079,-1),(1587,1779,1),(2683,2778,-1),
          (3801,3926,-1),(5079,5151,-1),(6446,6521,1),(8012,8054,1),
          (10300,10409,-1),(13042,13137,1),(16122,16180,-1),(16719,16775,-1),
          (18650,18685,1),(21157,21201,-1),(21480,21540,1),(24355,24472,-1)],
    "TC":[(93,153,1),(1518,1628,1)],
    "LS":[(288,361,-1),(681,717,1),(948,967,1),(1355,1439,-1),(1812,1862,-1),(2326,2364,-1),(2913,2924,1),(3165,3219,-1)],
    "SZ":[(367,525,1),(2170,2209,1),(3631,3664,-1),(4719,4806,-1),(5191,5295,1)],
    "FJ":[(358,625,1),(1111,1182,-1),(2649,2729,1)],
    "BH":[(2,86,1),(478,535,1),(1142,1179,-1),(2264,2276,1),(2641,2670,1),(3270,3338,1)],
    "MN":[(555,818,1),(1823,2060,-1),(2427,2442,1),(2720,2795,1),(3688,3832,-1),(4895,4967,1)],
    "SP":[(170,309,1),(2125,2316,1),(4344,4360,1),(6522,6649,1)],
    "RB":[(170,367,1),(1202,1291,1),(1948,2087,1),(3575,3636,1)],
    "IM":[(459,585,-1),(1139,1217,-1),(1574,1607,-1),(2107,2200,-1),(3143,3252,1),(3947,4004,-1)],
    "YM":[(135,295,-1),(1201,1350,-1),(2318,2552,-1),(3361,3525,-1),(4802,4830,1),(5038,5054,1)],
    "TK":[(102,201,-1),(1515,1573,1),(2031,2064,-1),(3330,3370,-1),(4876,4941,1)],
    "PI":[(228,339,1),(1698,1810,1),(3229,3274,1)]
}
def path(code,d):
    n=len(d)
    t=np.arange(n)
    c=d[:,:2].astype(float);r=d[:,[4,3]]*np.array([1,-1])
    # Follow the banking on the oval with no artificial braking sector.
    if code=='DY':return -1.50-2.65*np.clip(smooth(abs(d[:,5]),58,mode='wrap')*411-.31,0,1)
    step=n/round(n/6.)
    s=np.rint(np.arange(n/step-.1)*step).astype(int)
    u=c[s];across=r[s]
    K=np.abs(smooth(d[:,5],18,mode='wrap'))
    weight=1/(.0025+np.clip(K[s],0,.019))**.31*.22
    # On the straight let the car drift to its next turn-in position without
    # a spring towards the centre. Keep clearance for four wheel contact.
    margin=np.minimum(d[:,6]*.2, (.74 if code!='TK' else 1.16)+np.clip((K-.024)*-30,0,.25))
    if code in ('NN','NG','NE'):
        margin=np.maximum(margin,1.12+.5*np.clip((K-.019)/.022,0,1))
    # Preserve line clearance on the crest above Eau Rouge.
    if code=='SP':margin[1020:1218]+=1.1*np.sin(np.linspace(0,np.pi,198))**2
    lo=np.maximum(-d[:,6]+margin,-d[:,9]+1.66)
    hi=np.minimum(d[:,6]-margin,d[:,10]-1.66)
    # The edge moves in during the long braking phase for Fuji T1.
    if code=='FJ':
        clip=np.arange(489,688)
        lo[clip]=np.maximum(lo[clip],-7.255+.13*np.cos((clip-592)*.024))
    strength=np.zeros(len(s));desired=np.zeros(len(s))
    for first,last,sign in approaches[code]:
        use=(first<=s)&(s<=last)
        strength[use]=.000072
        edge=lo[s[use]]+.49 if sign==1 else hi[s[use]]-.49
        conservative=edge.max() if sign==1 else edge.min()
        desired[use]=.89*conservative+.11*edge
    def energy(a):
        q=u+across*a[:,None]
        v=np.roll(q,-1,axis=0)-q
        speed=np.sqrt((v*v).sum(axis=1)+1e-10)
        f=v/speed[:,None]
        bend=f-np.roll(f,1,axis=0)
        # squared change of tangent instead of squared acceleration of an
        # arbitrarily parametrised point. Use a smooth rate penalty on top.
        jerk=bend-np.roll(bend,1,axis=0)
        costs=(weight[:,None]*bend*bend).sum()+.29*(jerk*jerk).sum()
        grad=2*(weight[:,None]*bend+.29*(jerk-np.roll(jerk,-1,axis=0)))
        df=grad-np.roll(grad,-1,axis=0)
        dv=(df-f*(df*f).sum(axis=1)[:,None])/speed[:,None]
        # mild distance cost. Dissuade looping and long corrections.
        costs+=.00013*speed.sum()
        dv+=.00013*f
        da=((np.roll(dv,1,axis=0)-dv)*across).sum(axis=1)
        diff=a-desired
        costs+=(strength*diff*diff).sum()
        da+=2*strength*diff
        return costs,da
    sol=opt.minimize(energy,d[s,13].astype(float),jac=True,method="L-BFGS-B",bounds=list(zip(lo[s],hi[s])),options={'maxiter':650,'ftol':1e-11,'gtol':1e-6})
    h=Cubic([*s,n],[*sol.x,sol.x[0]],bc_type='periodic')
    a=smooth(np.clip(h(t),lo,hi),2.78,mode='wrap')
    return a


def generate():
    out=bytearray(struct.pack("<4si",b"SGRL",len(CODES)))
    for code in CODES:
        d=road(code)
        line=path(code,d)
        if not (np.abs(line)<d[:,6]).all():
            raise ValueError(f"{code}: invalid path or outside the track")
        out.extend(struct.pack("<2sii",code.encode(),len(line),len(line[::2])))
        out.extend(np.round(line[::2]*1000).astype('<i2').tobytes())
        print(f"{code}  {len(line):4d} m    mean offset / half-width  {np.mean(abs(line)/d[:,6]):.3f}")
    return out


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output",nargs='?',type=Path,default=RES/'School/ProLines.bytes')
    args=parser.parse_args()
    data=generate()
    args.output.write_bytes(data)
    print(f"{len(data)} bytes  {args.output}")
