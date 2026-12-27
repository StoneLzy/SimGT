"""Make compact, synchronous pressure residuals for PowerVoice.
These are original Sound effects, not recordings of the named vehicles.
No free-running baked shift, pitch or acceleration survives into the mixer.
Run with .work/py SourceArt/Sound/orders.py from the repository root.
"""
import numpy as np
from pathlib import Path
from scipy.signal import butter,sosfiltfilt
from scipy.interpolate import PchipInterpolator
from scipy.io.wavfile import read,write
from scipy.ndimage import gaussian_filter1d

root=Path(__file__).resolve().parents[2]
folder=root/'SourceArt/Sound'
# Follow only the monotonic section. The measured main tone is the pulse
# rate in Hz. Knots seed a complex demodulator, which refines local phase.
sources={
    'InlineSix':(6,[(2.55,71),(2.9,89),(3.4,118),(3.8,143),(4.3,173),
                    (4.8,197),(5.2,223),(5.7,249),(6.1,266),(6.6,283),(7.1,303),(7.5,317),(7.75,326)]),
    'CrossPlane':(8,[(5.49,99),(5.7,106),(6,138),(6.3,168),(6.6,198),(6.9,222),
                     (7.2,242),(7.5,269),(7.8,296),(8.1,331),(8.4,362),(8.7,382),(8.87,386)]),
    'RaceTen':(10,[(6.82,484),(7.35,485),(7.98,491),(8.65,495),(9.9,498),(10.65,501),(11.77,505)])
}
cycles,steps,rows=8,512,16

def extract(name):
    n,a=read(folder/(name+'.wav'))
    cylinders,knots=sources[name]
    u,hz=np.array(knots).T
    t=np.arange(len(a))/n
    y=a.mean(axis=1)/32768
    keep=(t>=u[0])&(t<=u[-1])
    t=t[keep];y=y[keep]
    f=PchipInterpolator(u,hz)(t)
    phase=np.cumsum(f)/n
    base=sosfiltfilt(butter(3,14,fs=n,output='sos'),y*np.exp(-2j*np.pi*phase))
    phase+=np.unwrap(np.angle(base))/(2*np.pi)
    # Time -> angle in 720 degree cycles. Down-sample conservatively after
    # removing DC, wind and intermodulation above the local Nyquist rate.
    order=phase/cylinders
    assert np.all(np.diff(order)>0)
    y=sosfiltfilt(butter(3,(49,min(6600,hz[0]*steps/cylinders*.45)),btype='bandpass',fs=n,output='sos'),y)
    origin=int(np.ceil(order[0]+.4))
    end=int(order[-1]-.4)
    print(name,origin,end,'cycles',end-origin,'pulse rate',hz[0],hz[-1])
    angle=np.arange(origin*steps,end*steps,dtype=float)/steps
    wave=np.interp(angle,order,y).reshape(-1,steps)
    norm=np.sqrt(np.mean(wave**2,axis=1))
    wave/=np.maximum(1e-6,gaussian_filter1d(norm,1.63))[:,None]
    freq=np.interp(np.arange(origin,end)+.5,order,f)
    return wave,freq,cylinders

def make(name):
    wave,f,cyl=extract(name)
    rows_out=[]
    # Eight complete 720 degree cycles and a one-cycle overlap. Phase zero
    # is aligned by the filtered first firing order, not by the loudest
    # partial (which changes between induction and exhaust on a pull).
    for origin in np.linspace(0,len(wave)-cycles-1,rows).round().astype(int):
        run=wave[origin:origin+cycles+1].copy()
        k=np.arange(steps)
        fade=np.sin((k+.5)*np.pi/(2*steps))**2
        run[0]=run[0]*fade+run[-1]*(1-fade)
        x=run[:-1].ravel()
        h=np.fft.rfft(x)
        order=np.arange(len(h))/cycles
        # Most of the steady firing tone is supplied by the manifold.
        # Retain uneven pulses, non-integral sidebands and valve texture.
        h*=1-np.exp(-.5*(order/1.21)**4)
        h*=1-.81*np.exp(-.5*((order-cyl)/.21)**2)
        h*=1+.57*np.clip((order-1.7*cyl)/18,0,1)
        h*=np.exp(-.5*(order/98)**4)
        # Cosine in the demodulated coordinates, sine in PowerVoice.
        h*=np.exp(-.5j*np.pi*order/cyl)
        y=np.fft.irfft(h)
        y/=max(1e-4,np.sqrt(np.mean(y*y)))
        y=np.tanh(y*.258)
        rows_out.append(y)
    return np.array(rows_out)

if __name__=='__main__':
    out=np.array([make(name) for name in sources])
    assert out.shape==(3,16,4096)
    np.rint(out*32767).astype('<i2').tofile(root/'Assets/Resources/Audio/Orders.bytes')
    print('peak / rms per family',np.max(abs(out),axis=(1,2)),np.std(out,axis=(1,2)))
