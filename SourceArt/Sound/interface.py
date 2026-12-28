"""Master the seven original Club recordings into one indexed stereo bank.

The SGT1 header includes cue names deliberately. Missing or renamed entries
are detected while booting rather than silently playing the next sound.
Run this script with --preview to export a QA audition outside Resources.
"""
from pathlib import Path
from fractions import Fraction
import argparse
import struct
import numpy as np
from scipy.io.wavfile import read, write
from scipy.signal import butter, resample_poly, sosfiltfilt

ROOT = Path(__file__).resolve().parents[2]
SRC = Path(__file__).resolve().parent
RATE = 32000
bank, raw = {}, {}
def sec(s):
    return round(RATE*s)


def take(key, start, stop, rate=1., fade=.033, attack=.003, lo=64, hi=11500):
    if key not in raw:
        hz, pcm = read(SRC / ('Club'+key+'.wav'))
        assert hz == 48000 and pcm.shape[1] == 2 and pcm.dtype == np.int16
        raw[key] = pcm.astype(np.float64)/32768
    clip = raw[key][round(start*48000):round(stop*48000)]
    r = Fraction(RATE/48000/rate).limit_denominator(420)
    z = resample_poly(clip, r.numerator, r.denominator, axis=0)
    z = sosfiltfilt(butter(2, [lo, hi], btype='bandpass', fs=RATE, output='sos'), z, axis=0)
    p = min(sec(attack),len(z)//2)
    n = min(sec(fade),len(z)-2)
    z[:p] *= np.sin(np.linspace(0,np.pi*.5,p))[:,None]**2
    z[-n:] *= np.cos(np.linspace(0,np.pi*.5,n))[:,None]**2
    return z/max(.0001,np.max(abs(z)))


def mix(total, *events):
    out = np.zeros((sec(total), 2))
    for start, layer, volume in events:
        offset = sec(start)
        n = min(len(out)-offset,len(layer))
        out[offset:offset+n] += layer[:n]*volume
    out[-90:] *= np.linspace(1,0,90)[:,None]
    return out


def add(name, sound, peak, room=0.):
    # A short pair of early reflections, independent of vehicle perspective.
    z = sound.copy()
    if room:
        for ms, ch, level in [(12,0,.8),(17,1,.92),(29,0,.41),(36,1,.31)]:
            n = sec(ms/1000)
            z[n:,ch] += room*level*sound[:-n,1-ch]
    z *= peak/max(.001,np.max(abs(z)))
    assert np.all(np.isfinite(z)) and .035 < abs(z).max() < .89
    bank[name] = np.rint(z*32767).astype('<i2')
    print('%-14s %7.3fs %5.1f dBFS %4.2f peak'%(name,len(z)/RATE,20*np.log10(np.mean(z*z)**.5),abs(z).max()))


def dial(rate=1, alt=False):
    t = 5.321 if alt else 2.32
    return take('Controls',t,t+.102,rate,.034,.002,165,6300)


def glass(rate=1, length=.265, falling=False):
    t = .763 if falling else .235
    return take('Toast',t,t+length,rate,min(length*.56,.25),.003,136,7450)


def air(rate=1):
    return take('Entry',.17,.931,rate,.168,.102,310,7860)


def stamp(rate=1):
    return take('Results',.175,.96,rate,.293,.004,179,7210)


def latch():
    # Dry hardware for switches, camera and replay transport. Use two
    # different physical detents instead of transposing the menu notes.
    add('Relay',mix(.142,(0,dial(1.26,True),.9),(.032,dial(.91),.49)),.126,.055)
    add('Rack',mix(.141,(0,dial(1.18),.71),(.008,air(1.7),.068)),.105,.08)
    add('Transport',mix(.186,(0,dial(.841),.76),(.049,dial(1.31,True),.32)),.117,.14)
    add('Shutter',mix(.313,(0,dial(1.29,True),.62),(.017,dial(.712),.83),
        (.077,dial(1.45),.71),(.108,dial(.919,True),.34),(.013,air(1.6),.095)),.168,.11)


def title():
    # The car moves from a close detail to the right side of the frame.
    # Follow PrologueRig.Stage's 5.35 m arc. The recorded engine recedes
    # with the lens, without winding up into another gear at the stop.
    hz,pcm=read(SRC/'RaceTen.wav')
    assert hz==48000 and pcm.shape[1]==2 and pcm.dtype==np.int16
    track=pcm[round(hz*7.12):round(hz*10.88)].astype('f')/32768.
    track=sosfiltfilt(butter(3,[78,6450],btype='bandpass',fs=hz,output='sos'),track,axis=0)
    t=np.arange(sec(2.25))/RATE
    f=1-(1-t/2.25)**2.3
    speed=1.006-.188*f-.123*np.tanh((t-.451)*7.4)
    at=np.cumsum(speed)*hz/RATE
    assert at[-1]<len(track)
    motor=np.stack([np.interp(at,np.arange(len(track)),c) for c in track.T],axis=1)
    pan=.12+.40*f-.32*np.exp(-3.7*t)
    field=np.stack([np.sqrt(1-pan),np.sqrt(1+pan)],axis=1)
    gain=(1-np.exp(-(t/.133)**2))*(.24+.76*np.exp(-((t-.292)/.47)**2))*(1-f**2)
    motor*=field*gain[:,None]
    motor/=np.max(abs(motor))
    airwash=take('Entry',.12,1.365,.74,.55,.113,112,4040)
    airwash*=field[:len(airwash)]
    # A quiet body reflection rolls off the opposite wall. The pan stays
    # centred enough for the image to survive mono downmixing.
    add('Approach',mix(2.25,(0,motor,.84),(.039,motor[:,::-1],.16),
        (.012,airwash,.45),(.126,air(.89),.136)),.312,.095)
    # Non-musical insignia: a padded impact to the left at 1.04 s,
    # brushed metal at the subtitle and a short spring bounce at rest.
    hit=take('Results',.169,.911,.752,.48,.006,58,3850)
    edge=take('Controls',2.288,2.432,.735,.067,.004,212,5920)
    # A short damped mechanical resonance under the brushed-metal impact.
    # Its frequency falls with the contact pressure. Remove all DC at rest.
    u=np.arange(sec(.69))/RATE
    pulse=np.sin(2*np.pi*(52*u+4.7*(1-np.exp(-u*19))))
    pulse*=np.exp(-u*10.4)*(1-np.exp(-u*169))
    pulse=(pulse-pulse.mean())[:,None]*np.array([1.,.93])
    add('Insignia',mix(1.095,(0,hit*[1.,.74],.55),(.015,edge,.14),(.002,pulse,.76),
        (.183,air(1.23)[:,::-1],.102),(.210,glass(.68,.26),.224)),.244,.18)
    add('Settle',mix(.729,(0,pulse[:,::-1],.47),(.008,dial(.676),.145),
        (.052,dial(.91,True),.083),(.006,air(1.33),.054)),.116,.15)


def ui():
    add('Move',mix(.124,(0,dial(1.02),1),(.003,glass(.88,.094),.127)),.134,.137)
    add('Adjust',mix(.117,(0,dial(.98,True),1),(.002,glass(1.14,.083,True),.115)),.119,.122)
    add('Confirm',mix(.311,(0,dial(.83,True),.73),(.003,glass(1.035,.30),.59)),.161,.31)
    latch()
    add('Back',mix(.338,(0,dial(.77),.54),(.004,glass(.929,.301,True),.71)),.149,.21)
    add('Save',mix(.433,(0,dial(.8),.74),(.006,glass(1,.276,True),.45),(.079,glass(1,.349),.68)),.164,.21)
    add('Purchase',mix(.878,(0,dial(.87),.52),(.008,glass(1,.26,True),.47),
        (.105,glass(1,.417),.71),(.112,stamp(1.32),.4)),.194,.27)
    add('Radio',mix(.19,(0,dial(.944),.44),(.013,glass(.97,.159),.71)),.196,.1)
    add('Pit',mix(.25,(0,dial(.92,True),.64),(.009,glass(.85,.19,True),.65)),.194,.14)
    add('Ready',mix(.387,(0,dial(.82),.35),(.003,glass(.76,.281,True),.73)),.157,.24)
    add('Split',mix(.271,(0,dial(1.04),.38),(.004,glass(1.22,.295,True),.74)),.187,.15)
    add('Record',mix(.511,(0,glass(1,.252,True),.41),(.063,glass(1,.397),.65)),.214,.22)
    add('Finish',mix(.794,(0,glass(.854,.34),.75),(.122,stamp(1.27),.31)),.184,.28)
    add('Retry',mix(.36,(0,dial(.79),.34),(.011,glass(.684,.218,True),.57)),.149,.2)
    # Keep each of the three recorded attacks, with identical loudness but
    # different transients. Shorten the last held note to leave room for revs.
    for i, t in enumerate([.025,1.19,2.391,3.59]):
        green = i==3
        note = take('Signal',t,t+(.45 if green else .305),.975,
                    .325 if green else .217,.006,110,4300)
        velvet = take('Signal',t,t+.156,.493,.21,.011,100,2750)
        add(['Three','Two','One','Go'][i],mix(.536 if green else .374,
            (0,dial(.749),.244),(.002,note,.692),(.009,velvet,.26)),.231 if green else .194,.11)


def ceremonies():
    # Separate music and mechanical accents so the user can mute either bus.
    # The order on the rostrum is third, second, first. Use three increasing
    # heights of the same metal-on-wood impact and a short reflection.
    gold=take('Laurel',.042,7.754,1,.716,.074,45,14200)
    add('Laurel',gold,.566)
    add('Trophies',mix(5.64,
        (2.12,air(1.51),.125),(2.718,stamp(.859),.33),
        (2.556,air(1.64),.134),(3.145,stamp(.962),.44),
        (2.958,air(1.62),.143),(3.56,stamp(1.04),.57),
        (3.888,stamp(1.425),.194)),.193,.38)
    add('Medal',mix(1.72,(0,air(1.17),.099),(.568,stamp(.841),.52),(.811,stamp(1.26),.115)),.207,.28)
    for name,speed,duration,peak in [('Bronze',.938,2.326,.383),('Silver',1,3.17,.435),('Gold',1.061,3.78,.53)]:
        music=take('Merit',.042,duration,speed,.587,.033,57,13500)
        add(name,music,peak)


def emit(path,preview):
    out=bytearray(struct.pack('<4sII',b'SGT1',RATE,len(bank)))
    for label,pcm in bank.items():
        out+=struct.pack('<16sI',label.encode('ascii'),len(pcm))
        out+=pcm.tobytes()
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(out)
    if preview:
        z=[]
        for key in bank:
            z.extend([bank[key],np.zeros((sec(.194),2),dtype=np.int16)])
        write(path.with_name('Preview.wav'),RATE,np.concatenate(z))


if __name__=='__main__':
    args=argparse.ArgumentParser()
    args.add_argument('--preview',action='store_true')
    args.add_argument('--out',type=Path,default=ROOT/'Assets/Resources/Audio/ClubCues.bytes')
    opt=args.parse_args()
    ui()
    title()
    ceremonies()
    emit(opt.out,opt.preview)
