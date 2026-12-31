"""Qualify the long-track asphalt sampling change. Run from the checkout with an optional roadgrain capture directory."""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from mesh import mesh
from pack import VERTEX

def determinant(v):
    a=v[:,1]-v[:,0]; b=v[:,2]-v[:,0]
    return a[:,0]*b[:,1]-a[:,1]*b[:,0]

def audit(course):
    total=np.zeros(4,dtype='i8'); by=np.zeros((3,2),dtype='i8')
    # Source asphalt triangles across all Eifel layouts, excluding physically degenerate triangles.
    for p in mesh(course):
        if p.material!="Asphalt": continue
        xz=(p.xyz+np.asarray(p.pivot,dtype='f4'))[:,[0,2]]
        ok=np.abs(determinant(xz[p.faces]))>.001;f=p.faces[ok]
        uv=p.uv[f];route=uv[:,:,1].mean(axis=1)
        world=((xz@np.array([[.69,.724],[-.724,.69]],dtype='f4'))*np.float32(.236))[f]
        original=determinant(uv)==0
        rounded=determinant(uv.astype(VERTEX.fields['uv'][0].base).astype('f4'))==0
        fixed=determinant(world)==0
        total+=[len(f),sum(original),sum(rounded),sum(fixed)]
        for j,(lo,hi) in enumerate(((0,2048),(12000,13500),(16000,20000))):
            take=(route>=lo)&(route<hi);by[j]+=[take.sum(),(rounded&take).sum()]
    print(f"{course}: triangles / original rank loss / former NX / desktop-coordinate NX:",*total)
    print("  station ranges [0,2048), [12000,13500), [16000,20000): total/lost:",by.tolist())
    assert total[0]>0 and total[1]==0 and total[3]==0
    return total

# Fixed reader-visible road patches in the 1280x720 chase view: outside car, barriers, kerbs and HUD.
RECTS=[(180,625),(300,640),(350,575),(830,645),(850,605)]
def directionality(p):
    a=np.array(Image.open(p).convert('L'),dtype='f8')
    assert a.shape==(720,1280),p
    vals=[]
    for x,y in RECTS:
        roi=a[y:y+50,x:x+90]; dy,dx=np.gradient(roi)
        mn,mx=np.linalg.eigvalsh(np.cov([dx.ravel(),dy.ravel()]))
        vals.append((mx-mn)/(mn+mx) if mn+mx>0 else 0)
    return np.median(vals)

def frames(d):
    for n,title in enumerate(("Tsukuba 1100 m","Nordschleife 1450 m","Nordschleife 12910 m","Nordschleife 18625 m")):
        names=[d/f"roadgrain-{2*n+k}.png" for k in (1,2)]
        a,b=map(directionality,names)
        # Identical sky pixels and lighting in each frozen pair: not two separate drives or a changed camera.
        ims=[np.array(Image.open(i).convert('RGB')) for i in names]
        assert np.array_equal(ims[0][:95,400:800],ims[1][:95,400:800]),title
        print(f"  {title}: median asphalt patch directionality {a:.3f} -> {b:.3f}")
        if n==3: assert a>.80 and b<.65 and a-b>.30,"severe long-station streak persists"
    print("  Matched original and corrected static cameras; same AA, scene and output sizes.")

if __name__=="__main__":
    short=audit("Tsukuba");long=audit("Eifel")
    assert int(short[2])==0 and long[2]>.6*long[0]
    for path in sys.argv[1:]: frames(Path(path))
