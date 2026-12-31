"""Pack licensed *engine* recordings as speed-locked 720 degree grains.

Run from the project root. The local source directory is not bundled.
See Assets/StreamingAssets/Notices/Trackside.txt for credits and licences.
Only the listed engine intervals are processed, not the entire source files.
"""
import argparse
import hashlib
import json
from pathlib import Path
from subprocess import check_output
import struct
from fieldwork import BANKS, TAKES
from cycle_balance import balance
import numpy as np
from scipy.signal import butter, sosfiltfilt, resample_poly
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d as blur


ROOT=Path(__file__).resolve().parents[2]
RATE, SIZE = 48000,8192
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
    source,=[p for p in folder.glob(ident+'.*') if p.suffix in ('.ogg','.mp3','.opus','.wav','.flac')]
    a=check_output(['ffmpeg','-v','error','-ss',str(t[0]),'-t',str(t[-1]-t[0]),'-i',str(source),
                    '-ac','2','-ar',str(RATE),'-f','f32le','-'])
    a=np.frombuffer(a,'<f4').astype(float).reshape(-1,2)
    return a.mean(axis=1) if channel=='M' else a[:,int(channel=='R')]

def follow(y,t,hz,cyl):
    # Residual frequency from a bank of demodulated orders. Weight by
    # local line power. Reject bins between harmonics and unvoiced wind.
    f=PchipInterpolator(t,hz)(t[0]+np.arange(len(y))/RATE)
    slide=3 if hz.max()>900 else 12
    for band in [11.,6.8,4.6]:
        turns=np.cumsum(f)/RATE
        # Phase reference at 4 kHz or 16 kHz. The fit uses both main firing and
        # shaft harmonics so that a deep notch in one line cannot derail it.
        a=resample_poly(y,1,slide)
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
    name,ident,n,rows,channel,track,loops=record
    t,freq=np.array(track).T
    y=audio(folder,ident,channel,t)
    if name=='Coil':
        # Demodulate just the selected rising electric order and its
        # sidebands. Do not pitch tyre and cabin noise with the rotor.
        ref=PchipInterpolator(t,freq)(t[0]+np.arange(len(y))/RATE)
        carrier=np.exp(2j*np.pi*np.cumsum(ref)/RATE)
        y=2*np.real(carrier*sosfiltfilt(butter(3,64,fs=RATE,output='sos'),y*carrier.conj()))
        speed=follow(y,t,freq,1)
    else:
        speed=follow(y,t,freq,n)
    cycle=np.cumsum(speed)/(RATE*n)
    # Short, clean idle and lift recordings can support fewer cycles than
    # an extended pull. Allow two extra cycles for the overlap and verify
    # that rows never extend beyond the approved range in the recording.
    if speed.min()<=0 or cycle[-1]<loops+4:
        raise ValueError(f"{name}: {cycle[-1]:.2f} cycles available, need {loops+4}")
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
    if abs(freq[-1]-freq[0])>max(4,.05*freq.mean()):
        targets=np.linspace(exact.min(),exact.max(),rows)
        origins=lo+np.argmin(np.abs(exact[:,None]-targets),axis=0)
    # A close pair of targets can hit the same cycle on a rapid rev.
    # Keep each unique row once. Do not repeat a grain at a band boundary.
    origins=list(dict.fromkeys(np.rint(origins).astype(int)))
    if len(origins)<2: raise ValueError(name+' has no distinct rows')
    rows=len(origins)
    full=[]
    for origin in np.rint(origins):
        x=np.interp(origin+sr,cycle,y)
        strength=blur(x*x,SIZE/(loops*1.8))
        x/=np.sqrt(np.maximum(strength,.2*strength.mean())+1e-11)
        x[:overlap]=x[:overlap]*mix+x[SIZE:]*(1-mix)
        h=np.fft.rfft(x[:SIZE])
        # Taper subsonics, attenuate wind off the engine orders, keep
        # induction and broad mechanical texture between those orders.
        order=np.arange(len(h))/loops
        relative=order/n
        weight=1-np.exp(-.5*(order/.95)**4)
        coherence=np.exp(-.5*(np.sin(order*np.pi)/.46)**2)
        noise={'Circuit':.46,'Lift':.52,'Classic':.49,'Idle':.58,'Ford':.52,'Cabin':.53}.get(name,.74)
        # Distance recordings contain much more wind and other sources.
        # Attenuate energy which does not move with the selected engine.
        if name in ('Rotor','RotorOff','Hachi','Rally','Detroit','SwiftRev','LexusV8','Five','Panda','Crx','Fiesta','S2000','LexusLow'):
            noise=.23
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
        if name in ('Lift','Compression','Back','DiamondBack') or name.endswith('Off'):
            weight*=np.exp(-.5*(relative/12.)**2)*(coherence*.5+.5)
        # Trim the upper orders of notes later played at very high pitch.
        # This also removes the sharp whine on small speakers. Rebuild the
        # fundamental from the actual mic, controlling narrow resonances
        # where the recorder was directly in the tailpipe.
        if name not in ('Idle','BoxIdle') and not name.endswith('Idle'):
            weight*=np.exp(-.5*(relative/(22 if n<=5 else 16))**4)
        if name in ('LexusV8','Rotor','RotorOff','Five','Circuit'):
            weight*=1/(1+(relative/(7 if name=='LexusV8' else 13))**2)
        if name in ('Ford','Crx','Five','LexusLow'):
            weight*=1-.43*np.exp(-.5*(relative/.59)**4)
        h*=weight
        # Some recordings are dominated by a single pipe or roller
        # resonance. Preserve its phase but make room for other orders.
        if name!='Coil':
            peak=np.argmax(np.abs(h))
            power=abs(h[peak])**2
            rest=np.sum(np.abs(h)**2)-power
            if power>1.05*rest:h[peak]*=np.sqrt(1.05*rest/power)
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

LICENSES={
    'CC0 1.0':'https://creativecommons.org/publicdomain/zero/1.0/',
    'CC BY 3.0':'https://creativecommons.org/licenses/by/3.0/',
    'CC BY 4.0':'https://creativecommons.org/licenses/by/4.0/',
}

def check_credits(folder,records):
    """Check approved local masters before reading any excerpts."""
    manifest=json.loads(Path(__file__).with_name('recordings.json').read_text(encoding='utf8'))
    selected={r[1] for r in records}|{'659544'}
    if selected!=manifest.keys() or len({r[0] for r in records})!=len(records):
        raise ValueError('Engine source index or recording name mismatch')
    credits=['SimGT  /  Engine recordings · 赛道录音','',
        'SimGT excerpted, filtered, order-tracked and phase-aligned these',
        'recordings and mixed them with a real-time powertrain model.',
        'The cars may use related engines, other trims or recordings of',
        'modified exhausts. The creators do not endorse SimGT.',
        '以下录音经 SimGT 节选、滤波、转速跟踪和相位校正后与实时动力模型混合。',
        '部分车辆采用同系列、其他型号或改装排气的录音。录音作者未为游戏代言。','']
    for key,data in manifest.items():
        path=folder/data['file']
        license=data['license']
        if (path.stem!=key or license not in LICENSES or
            not all(data.get(k) for k in ('title','author','source')) or
            hashlib.sha256(path.read_bytes()).hexdigest()!=data['sha256']):
            raise ValueError(f'Unverified engine recording: {key}')
        names=[row[0] for row in records if row[1]==key]
        credits.extend(['['+', '.join(names or ['Valve'])+'] '+data['title']+' — '+data['author'],data['source']])
        for label in ('profile','revision'):
            if label in data:credits.append(data[label])
        credits.extend([license+'    '+LICENSES[license],''])
    return '\n'.join(credits)


def assemble():
    parser=argparse.ArgumentParser()
    parser.add_argument('directory',nargs='?',type=Path,default=ROOT/'SourceArt/Sound/Microphones')
    parser.add_argument('--inspect',action='store_true')
    parser.add_argument('--output',type=Path,default=ROOT/'Assets/Resources/Audio/Trackside.bytes')
    parser.add_argument('--notices',action='store_true',help='Also refresh both Trackside credit files')
    args=parser.parse_args()
    records=[(*row,12) for row in SOURCES]+TAKES
    credits=check_credits(args.directory,records)
    chunks=[struct.pack('<4sII',b'TRS4',SIZE,len(records))]
    for record in records:
        samples=make(args.directory,record,args.inspect)
        name=record[0].encode('ascii')
        # Store the actual phase period, including the opposite bank where
        # the recording was tracked at half the firing frequency.
        events=record[2]*(2 if record[0] in BANKS else 1)
        chunks.append(struct.pack('<4B',events,len(samples),record[-1],len(name))+name)
        pcm=np.rint(samples*32767).astype('<i2')
        chunks.append(balance(record[0],pcm,events,record[-1]).tobytes())
    impulse=valve(args.directory)
    chunks.append(struct.pack('<I',len(impulse)//2)+impulse)
    args.output.write_bytes(b''.join(chunks))
    if args.notices:
        for folder in ('Docs/Legal','Assets/StreamingAssets/Notices'):
            (ROOT/folder/'Trackside.txt').write_text(credits,encoding='utf8')
    print('Wrote',args.output)
if __name__=='__main__':assemble()
