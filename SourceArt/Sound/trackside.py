"""Pack licensed *engine* recordings as speed-locked 720 degree grains.

Run from the project root. The local source directory is not bundled.
See Assets/StreamingAssets/Notices/Trackside.txt for credits and licences.
There is no speech, music or game audio in these tracks.
"""
import argparse
from pathlib import Path
from subprocess import check_output
import struct
import numpy as np
from scipy.signal import butter, sosfiltfilt, resample_poly
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d as blur


ROOT=Path(__file__).resolve().parents[2]
RATE, SIZE = 48000,16384
# name, source ID, beats per 720°, output grains, channel, (seconds, firing Hz)
# For engines with separate banks the track follows the frequency of the
# stronger bank. The other bank's harmonics remain in the recording.
SOURCES=[
('TwinCam','162499',4,14,'M',[(.80,50),(1.2,68),(1.6,90),(2,112),(2.4,134),(2.8,161),(3.2,189),(3.6,214),(4.1,236),(4.21,239)]),
('Lift','162503',4,13,'M',[(.27,229),(.68,215),(1,204),(2,174),(3,143),(4,118),(5,96),(6.25,70),(7,55),(7.4,48),(7.86,37)]),
('Tail','754775',6,17,'M',[(.66,65),(1.2,74),(2,81),(3,90),(4,98),(5,110),(6,122),(7,144),(7.55,171),(8,188),(9,211),(10,234),(11.08,257)]),
('Ford','455926',8,8,'M',[(4.04,202),(4.26,218),(4.6,234),(4.7,242),(5.1,256),(5.5,275),(6,296),(6.5,311),(6.76,310)]),
('Circuit','429099',5,10,'M',[(27.38,202),(27.7,206),(28,212),(28.6,225),(29,232),(29.4,240),(29.8,248),(30.04,253)]),
('Vtec','F20C',4,11,'M',[(117.9,214),(118.5,230),(119,240),(120,259),(121,277),(121.4,284),(122.02,293)]),
('Casing','669622',4,8,'R',[(5.71,137),(6,148),(6.5,165),(7,185),(7.5,200),(7.67,204)]),
('Classic','472610',6,8,'M',[(10.5,67),(10.9,79),(11.5,93),(12,103),(12.6,114),(13.6,122),(13.81,122)]),
('Cabin','345329',6,8,'M',[(1.45,64),(3,66),(4,68),(5.4,70),(7,72),(7.7,74)]),
('Idle','754777',6,3,'M',[(.48,34.4),(4,34),(7.7,34.4),(9.5,34.2)]),
('Back','754775',6,7,'M',[(21.96,147),(23,134),(24,128),(25,121),(26,114),(26.7,110)]),
('Mount','669622',4,8,'L',[(5.71,137),(6,148),(6.5,165),(7,185),(7.5,200),(7.67,204)]),
# Use the early and middle part of the straight-six pull. Do not use
# the clipped peak or its subsequent lift as a high-rpm source.
('Six','496171',6,14,'M',[(11.72,161),(13,165),(15,172),(17,177),(18.5,183),(19.4,190),(20,200),(20.5,209),(21.5,235),(22,251),(22.3,263),(22.55,273)]),
('Bavaria','343369',4,9,'M',[(14.72,165),(15.0,170),(15.45,181),(16,194),(16.45,203),(17,214),(17.49,224)]),
('Opposed','273334',4,7,'M',[(22.84,124),(23,129),(23.4,116),(24,113),(24.5,126),(24.9,131),(25.14,145)]),
('BoxIdle','273334',4,3,'M',[(.38,24),(2.1,24),(4.2,24),(6.47,24)]),
('Induction','669623',4,13,'R',[(4.37,88),(5,100),(6,125),(7,155),(8,186),(9.15,212)]),
('Compression','669623',4,9,'L',[(45.68,151),(46,150),(47.1,140),(48,132),(49,124),(50,116),(50.8,110)])]

def audio(folder,ident,channel,t):
    source=folder/(ident+('.ogg' if ident=='F20C' else '.mp3'))
    a=check_output(['ffmpeg','-v','error','-ss',str(t[0]),'-t',str(t[-1]-t[0]),'-i',str(source),
                    '-ac','2','-ar',str(RATE),'-f','f32le','-'])
    a=np.frombuffer(a,'<f4').astype(float).reshape(-1,2)
    return a.mean(axis=1) if channel=='M' else a[:,int(channel=='R')]

def follow(y,t,hz,cyl):
    # Residual frequency from a bank of demodulated orders. Weight by
    # local line power. Reject bins between harmonics and unvoiced wind.
    f=PchipInterpolator(t,hz)(t[0]+np.arange(len(y))/RATE)
    slide=12
    for band in [11.,6.8,4.6]:
        turns=np.cumsum(f)/RATE
        # Phase reference at 4 kHz. The fit uses both main firing and
        # shaft harmonics so that a deep notch in one line cannot derail it.
        a=y[::slide]
        u=turns[::slide]
        filt=butter(3,band,fs=RATE/slide,output='sos')
        delta=weight=0.
        for k in range(1,4*cyl+1):
            frac=k/cyl
            if frac*hz.min()<25:continue
            z=sosfiltfilt(filt,a*np.exp(-2j*np.pi*u*frac))
            p=np.angle(z[1:]*z[:-1].conj())*RATE/(slide*2*np.pi*frac)
            p=np.r_[p,p[-1]]
            g=np.minimum(.9,frac)*np.abs(z)**1.32*(1 if k%cyl==0 else .6)
            g*=1/(1+(p*frac/(1.32*band))**4)
            delta+=g*np.clip(p,-band,band)
            weight+=g
        change=blur(delta,74)/np.maximum(1e-12,blur(weight,74))
        f+=np.interp(np.arange(len(y)),np.arange(len(a))*slide,change)
    return f

def make(folder,record,inspect):
    name,ident,n,rows,channel,track=record
    t,freq=np.array(track).T
    y=audio(folder,ident,channel,t)
    speed=follow(y,t,freq,n)
    cycle=np.cumsum(speed)/(RATE*n)
    # Twelve complete 720° cycles with two more for a phase-matched
    # overlap. Consecutive rows share the same fitted crank reference.
    loops=12
    assert cycle[-1]>loops+3
    y=sosfiltfilt(butter(3,(27,min(13100,freq.min()/n*SIZE/loops*.43)),fs=RATE,output='sos',btype='bandpass'),y)
    lo=1
    hi=int(cycle[-1])-loops-2
    table=[]
    sr=np.arange(SIZE+SIZE*2//loops)*loops/SIZE
    overlap=len(sr)-SIZE
    mix=np.sin((np.arange(overlap)+.5)*np.pi/(2*overlap))**2
    origins=np.linspace(lo,hi,rows)
    if freq[-1]<freq[0]:origins=origins[::-1]
    # Uneven acceleration should not make half the pack a single pitch.
    exact=np.interp(np.arange(lo,hi+1)+loops/2,cycle,speed)
    if abs(freq[-1]-freq[0])>4:
        targets=np.linspace(exact.min(),exact.max(),rows)
        origins=lo+np.argmin(np.abs(exact[:,None]-targets),axis=0)
    full=[]
    for origin in np.rint(origins):
        x=np.interp(origin+sr,cycle,y)
        strength=blur(x[::16]**2,26)
        x/=np.sqrt(np.interp(np.arange(len(x))/16,np.arange(len(strength)),strength)+1e-11)
        x[:overlap]=x[:overlap]*mix+x[SIZE:]*(1-mix)
        h=np.fft.rfft(x[:SIZE])
        # Taper subsonics, attenuate wind off the engine orders, keep
        # induction and broad mechanical texture between those orders.
        order=np.arange(len(h))/loops
        relative=order/n
        weight=1-np.exp(-.5*(order/.95)**4)
        coherence=np.exp(-.5*(np.sin(order*np.pi)/.46)**2)
        noise={'Circuit':.46,'Lift':.52,'Classic':.49,'Idle':.58,'Ford':.52,'Cabin':.53}.get(name,.74)
        weight*=noise+(1-noise)*coherence
        weight*=np.exp(-.5*(relative/(31 if name!='Idle' else 48))**4)
        # Uneven or paired pulses, including odd orders, should survive.
        # Reduce very strong mic resonances and rebalance weak upper air.
        weight*=1+np.clip((relative-1.55)*.175,0,.58)
        weight*=1-.16*np.exp(-.5*((relative-1)/.074)**2)
        if name in ['Mount','Casing','Induction','Compression']:weight*=1/(1+(relative/12)**2)
        if name in ['Ford','Cabin','Bavaria']:weight*=1+np.clip(relative-1,0,1.7)
        if name=='Six':
            weight*=.78+.22*coherence
            weight*=np.exp(-.5*(relative/17)**3)
        if name in ['Opposed','BoxIdle']:weight*=1+.35*np.clip(relative-1.4,0,1.4)
        if name=='Circuit':weight*=1-.48*np.exp(-.5*((relative-1)/.072)**2)
        if name in ('Lift','Compression','Back'):
            weight*=np.exp(-.5*(relative/12.)**2)*(coherence*.5+.5)
        h*=weight
        # Align adjacent rows by correlation, not a zero crossing. This
        # avoids a disappearing bass note in a long slow acceleration.
        if full:
            corr=np.fft.irfft(np.conj(np.fft.rfft(full[-1]))*h)
            shift=np.argmax(corr)
            h*=np.exp(2j*np.pi*shift*np.arange(len(h))/SIZE)
        a=np.fft.irfft(h)
        a=np.tanh(a/(4.15*a.std()))
        a-=a.mean()
        a*=.214/a.std()
        a=np.clip(a,-.9999,.9999)
        full.append(a)
        if inspect:
            print(name,int(origin),round(np.interp(origin+loops*.5,cycle,speed),2),round(a.max(),2))
    out=np.array(full)
    print('%-10s %4d cycles %3d..%-3d Hz | %2d grains | least adjacent correlation %+.2f' %
          (name,cycle[-1],speed.min(),speed.max(),rows,min((out[:-1]*out[1:]).mean(axis=1)/.214**2)))
    return out

def valve(folder):
    # Short, non-periodic surge and release from a passing turbo car.
    # Isolate the valve above the engine orders. Keep the natural flutter.
    wave=audio(folder,'659544','M',(.78,1.77))
    wave=sosfiltfilt(butter(4,(1850,9200),fs=RATE,btype='bandpass',output='sos'),wave)
    wave=resample_poly(wave,1,2)
    t=np.arange(len(wave))/(RATE*.5)
    wave*=np.minimum(1,t/.035)**2*np.clip((t[-1]-t)/.17,0,1)**2
    wave=np.tanh(wave*(.14/wave.std()))
    return np.rint(wave*32767).astype('<i2').tobytes()

def assemble():
    parser=argparse.ArgumentParser()
    parser.add_argument('directory',nargs='?',type=Path,default=ROOT/'SourceArt/Sound/Microphones')
    parser.add_argument('--inspect',action='store_true')
    parser.add_argument('--output',type=Path,default=ROOT/'Assets/Resources/Audio/Trackside.bytes')
    args=parser.parse_args()
    chunks=[struct.pack('<4sIII',b'TRS3',SIZE,len(SOURCES),12)]
    for record in SOURCES:
        samples=make(args.directory,record,args.inspect)
        chunks.append(struct.pack('<II',record[2],record[3]))
        chunks.append(np.rint(samples*32767).astype('<i2').tobytes())
    impulse=valve(args.directory)
    chunks.append(struct.pack('<I',len(impulse)//2)+impulse)
    args.output.write_bytes(b''.join(chunks))
    print('Wrote',args.output)
if __name__=='__main__':assemble()
