"""Validate HDR backbuffer UI against SDR without comparing raw PQ to sRGB."""
from pathlib import Path
from PIL import Image
import numpy as np
import sys,csv,re

def srgb(x):
    return np.where(x<.0031308,x*12.92,1.055*np.maximum(x,0)**(1/2.4)-.055)
def linear(x):
    return np.where(x<.04045,x/12.92,((x+.055)/1.055)**2.4)
def decode(x,white=160.):
    # ST 2084 and inverse of D65 Rec.709 to Rec.2020 primary conversion.
    p=x**(32/2523)
    v=(np.maximum(0,p-3424/4096)/(2413/128-2392/128*p))**(16384/2610)
    return v@np.array([[1.660491,-.587641,-.07285],[-.12455,1.1329,-.00835],[-.01815,-.10058,1.11873]]).T*(10000./white)
def load(p):
    return np.asarray(Image.open(p).convert('RGB'),np.float32)*(1/255.)
def read(a,head):
    return srgb(np.clip(decode(a,head),0,1))
def strip(a):
    h,w,_=a.shape
    def point(i,j):
        return a[int(h*(472+j*100)/1080),int(w*(484+i*136)/1920)]
    return np.array([[point(i,j) for i in range(8)] for j in range(2)])

def code(nits):
    # The image readback quantizes the 10-bit swapchain to 8 bits.
    p=(np.maximum(0,nits)/10000.)**(2610/16384)
    return 255*((3424/4096+(2413/128)*p)/(1+(2392/128)*p))**(2523/32)
def levels(folder):
    log=(folder/'player.log').read_text(errors='replace')
    hit=re.search(r'HDR LEVELS ([0-9.]+) ([0-9]+) ([0-9]+) tracks ([0-9]+) ([0-9]+) peaks ([0-9]+) ([0-9]+)',log)
    if hit:
        system,menu,hud,normal,bright,auto,high=map(float,hit.groups())
        assert 100<=normal<=bright<=350 and normal*1.249<=auto<=normal*6.251
        assert bright*1.249<=high<=bright*6.251
        return bright,menu,hud,auto,high,True
    hit=re.search(r'HDR LEVELS ([0-9.]+) ([0-9]+) ([0-9]+) ([0-9]+) ([0-9]+)',log)
    assert hit, 'need the SDR white and configured targets from the HDR test log'
    return tuple(float(t) for t in hit.groups())+(False,)
def validate_targets(folder,dest=None):
    ref,menu,hud,auto,high,manual=levels(folder)
    assert 60<=menu<=100 and 60<=hud<=110 and ref<=auto<=high
    rows=[]
    def compare(page,region,measured,target,tol=1.2):
        actual=decode(np.array([measured/255.]*3),1.)[1]
        err=abs(measured-code(target))
        print(f'{page:12s} {region:16s} code {measured:3.0f}   {actual:7.2f} / {target:6.2f} cd/m²   Δ {err:4.2f}')
        assert err<=tol,(page,region,'got',measured,'wanted',code(target))
        rows.append([page,region,round(target,2),round(measured,2),round(actual,2),round(err,3)])
    for page,paper,meter,top in [('Calibration',menu,hud,high),('Custom',80,150,400)]:
        a=load(folder/(page+'.png'))*255
        h,w,_=a.shape
        unit=min(w/1920,h/1080)
        def roi(x,y,dx=8,dy=8):
            c=round((x-960)*unit+w/2)
            r=round((y-540)*unit+h/2)
            return a[r-round(dy*unit):r+round(dy*unit),c-round(dx*unit):c+round(dx*unit)]
        for j,k in enumerate([.02,.09,.18,.40,.75,1]):
            compare(page,'paper '+str(k),np.median(roi(1094.5+125*j,332 if manual else 352)),k*paper)
        compare(page,'instruments',roi(1224,473 if manual else 557,155,32).min(axis=2).max(),meter)
        if manual:
            for j,k in enumerate([.025,.055,.11,.18,.38,.68,1]):
                compare(page,'track '+str(k),np.median(roi(1032+750*(j+.5)/7,635)),k*(210 if page=='Custom' else ref))
        for j,k in enumerate([.25,.50,.75,.90,1]):
            compare(page,'highlights '+str(k),np.median(roi(1107+150*j,773 if manual else 738)),k*top)
    profile=[]
    for meter in (80,180):
        page='HUD'+str(meter)
        a=load(folder/(page+'.png'))
        compare(page,'paper',strip(a)[0,7].mean()*255,meter)
        patches=[]
        for j,k in enumerate([.18,1.,2.,4.]):
            x0=int((j+.2)*a.shape[1]/4)
            x1=int((j+.8)*a.shape[1]/4)
            sample=np.median(a[int(.615*a.shape[0]):int(.685*a.shape[0]),x0:x1])*255
            compare(page,'scene '+str(k),sample,k*ref)
            patches.append(sample)
        profile.append(patches)
    assert np.max(np.abs(np.diff(profile,axis=0)))<=1,'HUD brightness changed track pixels'
    for page,peak in [('BrightHome',menu),('HighTrack',high),('Limit400',400)]:
        a=load(folder/(page+'.png'))
        maximum=a.max()*255
        assert maximum<=code(peak)+2.0,(page,peak,maximum)
        if page=='BrightHome':compare(page,'menu',maximum,menu)
        else:
            print('Scene',page,'max code',round(maximum),'ceiling',round(code(peak)))
            assert maximum>code(ref*1.1),page+' did not exercise highlights'
    if dest:
        with open(dest,'w') as f:
            w=csv.writer(f)
            w.writerow(['image','patch','targetNits','pq8','decodedNits','errorCodes'])
            w.writerows(rows)
    return ref,menu,hud,auto,high


def check(hdr,sdr,white=None,dest=None,targets=None):
    suffix=hdr.name.split("panel")[-1]
    chart=hdr.parent/('hdr-adjustable'+suffix)
    if chart.is_dir():
        ref,white,hud,auto,high=validate_targets(chart,targets)
    else:
        # The old interop test covers 160 nits. Pass --legacy to run it on
        # historical screenshots of the uncompensated user interface.
        white=100. if white is None else white
        hud=110. if white==100 else white
        auto=520. if white==100 else 536.

    high=load(hdr/'Swatches.png')
    low=load(sdr/'Swatches.png')
    raw=strip(high)
    a=strip(low);b=read(raw,white)
    print('Raw HDR',np.rint(raw[0]*255).astype(int).tolist())
    print('RGB    ',np.rint(a[0]*255).astype(int).tolist())
    print('Mapped ',np.rint(b[0]*255).astype(int).tolist())
    print('Blends ',np.rint(b[1]*255).astype(int).tolist())
    errors=abs(b-a)*255
    print('max errors',errors.max(axis=(1,2)))
    rows=[]
    for j in range(2):
        for i in range(8):
            rows.append((i,1-.5*j,*np.round(a[j,i]*255).astype(int),*np.round(raw[j,i]*255).astype(int),*np.round(b[j,i]*255).astype(int),round(errors[j,i].max(),3)))
    if dest:
        with open(dest,'w') as f:
            out=csv.writer(f)
            out.writerow(['swatch','opacity','sdrR','sdrG','sdrB','pqR','pqG','pqB','decodedR','decodedG','decodedB','maxCodeError'])
            out.writerows(rows)
    for page in ('Home','Return','Options0','Options1','Options2','Options3','Options4','Options5','Garage','Workshop'):
        r=load(hdr/(page+'.png'))
        g=load(sdr/(page+'.png'))
        v=read(r[::2,::2],white)
        g=g[::2,::2]
        # The display tab deliberately offers a slider and transfer chart
        # on SDR or a calibration link on HDR. Compare only matching content.
        if page=='Options1':
            y,x=np.indices(v.shape[:2])
            x=(x+.5)*1920/v.shape[1];y=(y+.5)*1080/v.shape[0]
            shared=~(((x<990)&(y>=525)&(y<=640))|((x>990)&(y>=610)&(y<=775)))
            v=v[shared].reshape(-1,1,3);g=g[shared].reshape(-1,1,3)
        print('%-10s maxPQ %d, mean error %.2f, p90 %.2f, bright %d/%d' % (page,r.max()*255,abs(v-g).mean()*255,np.percentile(abs(v-g),90)*255,np.count_nonzero(v.min(2)>.83),np.count_nonzero(g.min(2)>.83)))
        assert r.max()*255<=code(white)+2, page+' exceeds interface reference white'
        # Separate captures can be a few pixels apart during an entrance
        # animation. Enforce absolute colour on the static swatches. Use
        # both broad-area and bright-letter coverage on the moving image.
        moving=page in ['Garage','Workshop']
        assert np.percentile(abs(v-g),90)*255 < (10 if moving else 2)
        assert abs(v-g).mean()*255 < (6 if moving else 4)
        assert abs((v.min(2)>.83).mean()/(g.min(2)>.83).mean()-1)<.095
    assert errors.max()<7
    for root in [sdr,hdr]:
        fixed=read(strip(load(root/'SwitchHDR.png')),white)
        basic=strip(load(root/'SwitchSDR.png'))
        err=abs(basic-fixed).max()*255
        print('Mode switches in',root.name,round(err,2))
        assert err<7
    dash=hdr.parent/('hdr-dash'+suffix)
    if dash.exists():
        for name in ['Full','Stop']:
            q=load(dash/(name+'.png'))
            lap=q[:150,:200].max()*255
            road=q.max()*255
            print('Track',name,'lap white',round(lap),'peak',round(road))
            assert abs(lap-code(hud))<=3 and road>code(white*1.2) and road<=code(auto)+2
    menus=hdr.parent/('hdr-menus'+suffix)
    if menus.exists():
        for page in sorted(menus.glob('*.png')):
            r=load(page)
            assert r.max()*255<=code(white)+2, page.name+' leaked linear interface'
        print('Full menu tour',len(list(menus.glob('*.png'))),'pages')
if __name__=='__main__':
    import argparse
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('hdr',type=Path)
    p.add_argument('sdr',type=Path,nargs='?')
    p.add_argument('palette',type=Path,nargs='?')
    p.add_argument('--targets',type=Path)
    p.add_argument('--legacy',action='store_true')
    arg=p.parse_args()
    if arg.sdr:
        check(arg.hdr,arg.sdr,160. if arg.legacy else None,arg.palette,arg.targets)
    else:validate_targets(arg.hdr,arg.targets)
