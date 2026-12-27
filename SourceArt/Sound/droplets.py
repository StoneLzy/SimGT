"""Individual roof and glass impacts from the original CabinRain effect.
One 24 kHz mono PCM16 bank of 12 * 1920 samples (80 ms each).
"""
from pathlib import Path
import numpy as np
from scipy.signal import butter,sosfiltfilt,resample_poly
from scipy.io.wavfile import read,write
root=Path(__file__).resolve().parents[2]
rate,source=read(root/'SourceArt/Sound/CabinRain.wav')
assert rate==48000
# Avoid the unrelated low rumble at 12.2 s and everything after it.
events=[2.71,3.34,4.23,4.85,5.15,6.81,7.14,7.83,8.38,8.71,10.38,11.46]
y=resample_poly(sosfiltfilt(butter(2,368,fs=rate,btype='highpass',output='sos'),source.mean(axis=1)),1,2)
samples=[]
for t in events:
    origin=int(t*24000)
    p=np.argmax(abs(y[origin-264:origin+400]))+origin-264
    pulse=y[p-353:p-353+1920].copy()
    pulse[:312]*=np.sin(np.linspace(0,np.pi/2,312))**2
    pulse[471:]*=np.cos(np.linspace(0,np.pi/2,len(pulse)-471))**6
    pulse*=min(.89/max(abs(pulse)),.136/np.sqrt(np.mean(pulse*pulse)))
    samples.append(np.rint(pulse*32767).astype('<i2'))
data=np.concatenate(samples)
data.tofile(root/'Assets/Resources/Audio/Impacts.bytes')
write(root/'.work/qa/music/Impacts.wav',24000,np.stack([np.pad(q,(0,3240)) for q in samples]).ravel())
