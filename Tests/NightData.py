"""Check shipped night grids without opening Unity."""
from pathlib import Path
from struct import unpack_from
import zlib
import numpy as np

def check(path):
    raw=path.read_bytes()
    tag,n,k,m,x,z,scale=unpack_from('<4s3i3f',raw)
    assert tag in (b'SGN2',b'SGN3',b'SGN4',b'SGN5') and 1<m<=(384 if tag==b'SGN4' else 128) and k<=512 and 0<n<=4096 and scale>0
    poles=np.frombuffer(raw,'<f4',m*4,28).reshape(m,4)
    axes=np.frombuffer(raw,'<f4',m*4,28+16*m).reshape(m,4)
    assert np.isfinite(poles).all() and np.all(poles[:,3]>0)
    assert np.isfinite(axes).all() and np.all(axes[:,2:]>0)
    assert np.max(abs(np.linalg.norm(axes[:,:2],axis=1)-1))<.0001
    pos=28+32*m
    if tag==b'SGN4':
        spectrum=np.frombuffer(raw,'<f4',m*4,pos).reshape(m,4)
        assert np.isfinite(spectrum).all() and np.all(spectrum[:,:3]>0)
        assert spectrum[:,3].min()>=0 and spectrum[:,3].max()<=1
        pos+=16*m
    bars=unpack_from('<i',raw,pos)[0]
    assert 0<=bars<48
    rows=np.frombuffer(raw,'<f4',bars*8,pos+4).reshape(bars,8)
    assert np.isfinite(rows).all()
    assert np.all(abs(np.linalg.norm(rows[:,4:7],axis=1)-1)<.0001)
    assert np.all(rows[:,3]>0) and np.all(abs(rows[:,7])>=rows[:,3])
    pos+=4+32*bars
    cells=np.frombuffer(raw,'u1',k*k*4,pos).reshape(k,k,4)
    cells=cells.astype('i4')
    cells[:,:,:2]|=(cells[:,:,2:]>>7)<<8
    cells[:,:,2:]&=127
    assert np.all(cells[:,:,:2]<m) and np.all(cells[:,:,2:]<=bars)
    assert np.all(cells[:,:,0]!=cells[:,:,1])
    idx=((poles[:,[0,2]]-[x,z])*scale*k).astype(int)
    assert (idx>=0).all() and (idx<k).all()
    covered=(cells[idx[:,1],idx[:,0],:2]==np.arange(m)[:,None]).any(axis=1)
    assert covered.all(),(path,'coverage',np.flatnonzero(~covered))
    data=zlib.decompress(raw[pos+4*k*k:],-15)
    field=np.frombuffer(data,'u1').reshape(n,n,2 if tag==b'SGN2' else 4)
    if tag==b'SGN5':
        lit=field[:,:,0]>=12
        vectors=field[:,:,2:][lit].astype('f')*(2/255)-1
        assert np.max(np.linalg.norm(vectors,axis=1))<1.006
        assert np.std(vectors,axis=0).min()>.1
        if path.stem=='YMNight':
            assert n==1536 and not field[:640,:320,:2].any()
            cover=field[:320,:320,3]>250
            assert cover.sum()>6800
            strips=field[320:640,:320,2][cover]
            assert np.median(strips)>42 and (strips==0).mean()<.03
    if tag==b'SGN4':
        assert m>256 and 0<np.count_nonzero(field[:,:,2])<n*n//10
        assert np.max(field[:,:,3][field[:,:,2]==0])>180
        stations=np.fromfile(path.with_name('TK.bytes'),'<f4',offset=32,count=15*5200).reshape(-1,15)
        cx,cz=np.int32((stations[:,:2]-(x,z))*(scale*n)).T
        assert field[cz[4600:5099],cx[4600:5099],2].min()>230
        assert field[cz[:3610],cx[:3610],2].max()<2
        values=(field[cz[:3610],cx[:3610],0].astype(float)/255)**2*1.82
        print('  elevated transfer percentiles',np.round(np.percentile(values,[10,25,50,75,95]),3))
        assert np.percentile(values,95)<.45
    assert np.any(field[:,:,0]>80)
    print(path.stem,m,'banks',bars,'pit spans',n,'texels per side')

if __name__=='__main__':
    for path in sorted(Path('Assets/Resources/Courses').glob('*Night.bytes')):check(path)

