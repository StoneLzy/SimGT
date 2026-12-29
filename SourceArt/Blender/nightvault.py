"""Stellar directions and upward light from the circuit luminaires.

Run from root with .work/py SourceArt/Blender/nightvault.py. The input is a
numerical star table, not sky imagery. Calendar is a fixed September equinox.
Hoffleit & Warren (1991), Yale Bright Star Catalogue, fifth revised edition.
https://cdsarc.cds.unistra.fr/viz-bin/ReadMe/V/50?format=html
https://github.com/aduboisforge/Bright-Star-Catalog-JSON
"""
from pathlib import Path
from uuid import uuid4
import json,math,re,struct,sys,zlib
from urllib.request import urlopen
import numpy as np
from scipy.spatial import cKDTree
root=Path(__file__).resolve().parents[2]
dst=root/'Assets/Resources/Radiance'
courses=root/'Assets/Resources/Courses'
catalog='https://raw.githubusercontent.com/aduboisforge/Bright-Star-Catalog-JSON/master/BSC.json'
# Physical fields in file order. The two Nordschleife layouts and GP
# occupy exactly the same Eifel field at slot 13.
codes='TC LS SZ FJ BH MN SP RB IM YM TK PI DY NG'.split()

def hour(s):
    h,m,v=map(float,s.lstrip('+-').split(':'))
    return (-1 if s.startswith('-') else 1)*(h+(m+v/60)/60)

def atlas(data):
    points=[]
    for r in data:
        try:
            mag=float(r['MAG'])
            if not np.isfinite(mag) or mag>5.88:continue
            ra=math.radians(15*hour(r['RA']))
            dec=math.radians(hour(r['DEC']))
            assert -math.pi/2<=dec<=math.pi/2
        except (KeyError,ValueError,TypeError):
            continue
        # Temperatures classify the chromaticity of the PSF only.
        cls=re.search('[OBAFGKM]',r.get('Title HD',''))
        colour=('OBAFGKM'.index(cls[0]) if cls else 3.5)/6
        points.append([math.cos(dec)*math.cos(ra),math.cos(dec)*math.sin(ra),math.sin(dec),mag,colour])
    stars=np.array(points)
    print('Stars',len(stars),'range',stars[:,3].min(),stars[:,3].max())
    # Subtexel directions in the tangent frame of each octahedron cell.
    # No RA seam or pole singularity, low-bit errors under 0.00010 radian.
    z,y=np.mgrid[:512,:512]
    uv=(np.column_stack((y.ravel(),z.ravel()))+.5)/256.-1.
    q=1-np.abs(uv).sum(1)
    d=np.column_stack((uv+np.sign(uv)*np.minimum(0.,q[:,None]),q))
    d/=np.linalg.norm(d,axis=1,keepdims=True)
    t=np.where((abs(d[:,2])>.9995)[:,None],np.array([[0,1,0.]]),np.array([[0.,0,1.]]))
    e=np.cross(t,d);e/=np.linalg.norm(e,axis=1,keepdims=True)
    n=np.cross(d,e)
    dist,idx=cKDTree(stars[:,:3]).query(d,k=3)
    # Keep the brighter PSF where close binary components share a pixel.
    score=dist+np.clip(stars[idx,3]-3,-3.,2.)*.00065
    chosen=idx[np.arange(len(d)),np.argmin(score,axis=1)]
    p=stars[chosen]
    pack=np.zeros((len(d),4))
    pack[:,0]=(p[:,:3]*e).sum(1)*6400.+128.
    pack[:,1]=(p[:,:3]*n).sum(1)*6400.+128.
    pack[:,2]=1.+254.*(5.88-p[:,3])/7.48
    pack[:,3]=p[:,4]*255
    pack[dist[:,0]>.0185]=0
    return np.round(pack).clip(0,255).astype('u1')

def scatter(code):
    # Project each upward contribution onto virtual cloud decks, including
    # the opening angle, inverse square dilution and vertical incidence.
    # The visible emitter itself, road illumination and sky all use the same
    # authored positions. Shielded luminaires under bridges do not emit up.
    b=(courses/(code+'Night.bytes')).read_bytes()
    version,w,h,n=struct.unpack_from('<4siii',b)
    light=np.frombuffer(b,dtype='<f4',offset=28,count=n*4).reshape(-1,4)
    axes=np.frombuffer(b,dtype='<f4',offset=28+n*16,count=n*4).reshape(-1,4)
    if version==b'SGN4':
        warm=np.frombuffer(b,dtype='<f4',offset=28+n*32,count=n*4).reshape(-1,4)[:,3]
    else:
        warm=np.full(n,.47 if code in ('DY','LS','TC') else .21)
    return skyglow(code,light,axes,warm)

def skyglow(code,light,axes,warm):
    n=len(light)
    z,x=np.mgrid[:128,:128]
    base=np.column_stack(((x.ravel()+.5)*196-12544,(z.ravel()+.5)*196-12544))
    lum=np.zeros((len(base),4),'f')
    for origin,axis,tint in zip(light,axes,warm):
        if code=='TK' and axis[3]>.54:continue
        q=base-origin[[0,2]]
        r2=np.sum(q*q,axis=1)
        for i,level in enumerate((1100.,3300.)):
            altitude=level-origin[1]
            d2=r2+altitude**2
            t=(origin[3]*altitude/(d2**1.5))*np.exp(-np.sqrt(d2)/13200.)
            lum[:,2*i]+=t*(1.-tint)
            lum[:,2*i+1]+=t*tint
    # Store a distance-weighted field with inverse gamma for the faint
    # high deck. Ambient pollution is separately bound by venue at runtime.
    lum*=np.array([125,125,680,680])
    print(code,n,'upward',np.round(lum.max(0),3))
    assert lum.max()<1.
    return np.rint(255*np.sqrt(lum)).clip(0,255).astype('u1')

def store(raw):
    if len(raw)!=512*512*4+len(codes)*128*128*4:raise ValueError('Unexpected sky field size')
    c=zlib.compressobj(9,wbits=-15)
    path=dst/'NightVault.bytes'
    payload=struct.pack('<4sII',b'SGK1',len(codes),len(raw))+c.compress(raw)+c.flush()
    if not path.exists() or path.read_bytes()!=payload:
        temp=path.with_suffix('.partial')
        temp.write_bytes(payload)
        temp.replace(path)
    meta=path.with_suffix('.bytes.meta')
    if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid4().hex+'\n')
    print(path.name,path.stat().st_size)

def eifel(field=None):
    """Refresh only the Eifel slice, keeping the stars and other sites exact."""
    data=(dst/'NightVault.bytes').read_bytes()
    tag,count,size=struct.unpack_from('<4sII',data)
    old=zlib.decompress(data[12:],-15)
    if tag!=b'SGK1' or count not in (13,14) or size!=len(old) or size!=512**2*4+count*128**2*4:
        raise ValueError('Invalid source vault')
    if field is None:field=scatter('NG')
    store(old[:512**2*4+13*128**2*4]+field.tobytes())

def build(data):
    store(atlas(data).tobytes()+b''.join(scatter(code).tobytes() for code in codes))

if __name__=='__main__':
    if sys.argv[1:]==['--eifel']:
        eifel()
        sys.exit(0)
    if len(sys.argv)>1:items=json.load(open(sys.argv[1]))
    else:
        with urlopen(catalog,timeout=25) as stream:items=json.load(stream)
    build(items)
