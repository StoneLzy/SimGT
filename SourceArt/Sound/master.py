"""Master the original take. Run from the project root using .work/py."""
import numpy as np
import subprocess
from pathlib import Path
from scipy.io import wavfile
from scipy.signal import butter,sosfilt

name='HarbourRun'
folder=Path('Docs/Media')
game=Path('Assets/Resources/Audio')
game.mkdir(parents=True,exist_ok=True)
sr,pcm=wavfile.read(Path(__file__).with_name(name+'.wav'))
assert (sr,pcm.shape,pcm.dtype)==(48000,(5529600,2),np.int16)
signal=pcm.astype(float)/32768
def lp(x,hz,order=1):
    return sosfilt(butter(order,hz,fs=sr,output='sos'),x,axis=0)
# Leave the rounded attack of the bass intact while making some room for UI cues.
signal=sosfilt(butter(2,23,fs=sr,btype='highpass',output='sos'),signal,axis=0)
signal+=.112*(signal-lp(signal,1950))-.135*lp(signal,96)
signal*=10**(1.87/20)
def export(file,x):
    assert np.isfinite(x).all() and abs(x).max()<.88
    wavfile.write(file,sr,np.round(32767*x).astype('<i2'))
def convert(audio,out,*codec):
    subprocess.run(['ffmpeg','-nostdin','-loglevel','error','-n','-i',str(audio),
        '-metadata','title=Harbour Run','-metadata','album=SimGT','-metadata','artist=SimGT',
        *codec,str(out)],check=True)
# The listening copy has a natural outro. The game keeps the final change
# of harmony under the first bass note and plays continuously.
out=signal.copy()
out[-4*sr:]*=np.cos(np.linspace(0,np.pi/2,4*sr)[:,None])**2
master=folder/(name+'.wav')
export(master,out)
convert(master,folder/(name+'.mp3'),'-c:a','libmp3lame','-q:a','2')
join=round(.152*sr)
phase=np.linspace(0,np.pi/2,join)[:,None]
loop=signal[:-join].copy()
loop[:join]=loop[:join]*np.sin(phase)+signal[-join:]*np.cos(phase)
wav=game/(name+'.wav')
wav.parent.mkdir(parents=True,exist_ok=True)
export(wav,loop)
# Unity's importer encodes this PCM source once, with exact loop markers.
print('loop length',len(loop)/sr,'s, seam step',abs(loop[0]-loop[-1]).max())
