"""Inspect the actual Unity mix and separated stems of the E36/R34 pass.
Run with the output folder of -simSuite passing. Use --baseline to measure a
previous build without applying the new acceptance thresholds.
"""
from scipy.io import wavfile
from scipy import signal
import argparse,csv
import numpy as np
from pathlib import Path

def power(x):
    return float(10*np.log10(1e-15+np.mean(x*x)))

def readw(f):
    rate,a=wavfile.read(f)
    assert rate==48000 and a.ndim==2 and a.shape[1]==2
    return a.astype(float)/(32768. if a.dtype==np.int16 else 1.)

def width(x):
    return power((x[:,0]-x[:,1])*.5)-power(x.mean(axis=1))
def balance(x):
    return power(x[:,1])-power(x[:,0])
def lead(x):
    # Positive = right ear leads. Use a broadband peak for a time delay,
    # not the first periodic side lobe of the exhaust fundamental.
    hp=signal.sosfilt(signal.butter(2,550,fs=48000,output='sos',btype='highpass'),x,axis=0)
    u,v=hp.T
    lag=signal.correlate(u,v,method='fft')
    m=len(v)-1
    return float((np.argmax(lag[m-43:m+44])-43)/48)
def analyse(folder,baseline=False):
    print(folder)
    tag='prior' if baseline else 'current'
    data=[]
    names=['Right','Left','Cabin','Roll','Inside','Fixed']
    def add(shot,seg,t1,t2,mix,motor,other):
        def segment(x): return x[round(t1*48000):round(t2*48000)]
        a,m,o=map(segment,[mix,motor,other])
        d=dict(build=tag,mic=shot,interval=seg,start_s=t1,end_s=t2,
            all_dBFS=power(a),motor_dBFS=power(m),rival_dBFS=power(o),relative_dB=power(o)-power(m),
            right_minus_left_dB=balance(o),right_lead_ms=lead(o),
            side_mid_dB=width(a),own_side_mid_dB=width(m),corr=np.corrcoef(a.T)[0,1],
            peak_dBTP=20*np.log10(1e-14+abs(signal.resample_poly(a,4,1,axis=0)).max()))
        data.append(d)
        print('%6s %-8s  all%6.1f  motor%6.1f  rival%6.1f  delta%+5.1f  pan%+5.1f  lag%+5.2f  S/M%6.1f  own%6.1f  corr%5.2f TP%6.1f' %
            (shot,seg,*list(d.values())[5:]))
        return d
    for name in names:
        def wav(bus):return readw(folder/((name if name!='Left' or bus!='Motor' else 'Right')+bus+'.wav'))
        a,m,o=wav('All'),wav('Motor'),wav('Other')
        assert np.isfinite(a).all()
        if name in ('Right','Left','Cabin'):
            # The chase mic is 3.39 m further aft than the listener in the cabin.
            at=5 if name=='Cabin' else 5-.56*6.05/15
            slices=[('45m',at-3,.2),('30m',at-2,.18),('15m',at-1,.17),('side',at,.135),('ahead',at+1,.17)]
            records=[add(name,lab,x-w,x+w,a,m,o) for lab,x,w in slices]
            far,near,close,passing,ahead=records
            if not baseline:
                direction=-1 if name=='Left' else 1
                assert direction*passing['right_minus_left_dB']>4
                assert direction*passing['right_lead_ms']>.28
                assert -7<passing['relative_dB']<1.5
                assert -12.5<close['relative_dB']<-.8
                assert -18<near['relative_dB']<-4
                assert far['rival_dBFS']<near['rival_dBFS']<close['rival_dBFS']<passing['rival_dBFS']
        else:
            d=add(name,'field',.35,len(a)/48000,a,m,o)
            if not baseline: assert -.12<d['corr']<.985 and d['peak_dBTP']<-1.5
    return data

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('folder',type=Path)
    parser.add_argument('--original',type=Path)
    parser.add_argument('--baseline',action='store_true')
    parser.add_argument('--out',type=Path)
    a=parser.parse_args()
    result=analyse(a.original,True) if a.original else []
    result+=analyse(a.folder,a.baseline)
    if a.out:
        with a.out.open('w') as f:
            writer=csv.DictWriter(f,fieldnames=list(result[0].keys()))
            writer.writeheader()
            for d in result:writer.writerow({k:round(v,4) if isinstance(v,float) else v for k,v in d.items()})
