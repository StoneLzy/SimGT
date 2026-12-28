"""Compare sdrlevel and hdr-sdrlevel screenshots at the actual display output."""
from pathlib import Path
import argparse, sys
import numpy as np
sys.path.insert(0,str(Path('Tests').resolve()))
from PanelOutput import linear, srgb, load

def response(rgb, level):
    value=(level-100)/100
    gain=2**(3*value)
    white=1+.5*min(value,0)
    rgb=linear(rgb)
    return srgb(rgb*(gain/(1+(gain/white-1)*rgb.max(axis=-1,keepdims=True))))

def patch(image,x,y):
    h,w=image.shape[:2]
    scale=min(w/1920,h/1080)
    c=round((x-960)*scale+w/2)
    r=round((y-540)*scale+h/2)
    s=max(1,round(5*scale))
    return np.median(image[r-s:r+s,c-s:c+s,:],axis=(0,1))

def check(folder,hdr=False):
    def read(key,level):
        return load(folder/(key+'-'+str(level)+'.png'))
    def strip(level):
        image=read('Patches',level)
        return np.array([patch(image,484+i*136,472+j*100) for j in range(2) for i in range(8)])
    def staircase(level):
        image=read('Settings',level)
        return np.array([patch(image,1061+i*37,765)[1] for i in range(14)])
    reference=strip(100)
    if not hdr:
        neutral=staircase(100)
    print('HDR10' if hdr else 'SDR',folder)
    for mark,level in ((100,100),(60,60),(140,140),('Reset',100)):
        target=reference if hdr else response(reference,level)
        error=255*np.abs(strip(mark)-target).max()
        print(f'{str(mark):5s}: solid and blended swatches, maximum error {error:.2f} code values')
        if not hdr:
            grey=staircase(mark)
            print('   grey steps:',np.rint(255*grey).astype(int).tolist())
            assert grey[0]<=1/255 and np.min(np.diff(grey))>0,'black or white clipping'
            wanted=response(neutral[:,None],level)[:,0]
            assert np.max(np.abs(grey-wanted))*255<=2.0,'incorrect display step'
        assert error<=2.5,'incorrect brightness or alpha blending'
    for key in ['Title','Harbour','Settings','Garage','HUD']:
        # Animation, the track and the clock remain live. Use robust whole-frame
        # statistics. The fixed patches above are the exact numerical reference.
        base=read(key,100)[::3,::3]
        values=[]
        for mark in [60,100,140,'Reset']:
            c=read(key,mark)[::3,::3]
            values.append(float(c.mean()*255))
        print(f'{key:10s}',[round(v,2) for v in values])
        if not hdr:
            assert values[0]+1<values[1]<values[2]-1,'no response on '+key
        if key=='Title':
            for n in [60,140]:
                wanted=base if hdr else response(base,n)
                error=np.abs(read(key,n)[::3,::3]-wanted)*255
                print('   held title P95 error',round(float(np.percentile(error,95)),2))
                assert np.percentile(error,95)<=2,'held title transfer'
    log=folder/'player.log'
    if not log.is_file():log=folder.with_suffix('.txt')
    assert 'CHECK DRAINED 0' in log.read_text(errors='replace')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('sdr',type=Path)
    p.add_argument('hdr',type=Path,nargs='?')
    a=p.parse_args()
    check(a.sdr)
    if a.hdr:check(a.hdr,True)
