"""Audit a minute of in-game footage after audio and video encoding.

Run .work/py Tests/ShowreelAudit.py Docs/Media/SimGT-60s.mp4 --out report.csv
Add --mix for a full, uncompressed stereo reference aligned from frame zero.
Requires the ffmpeg and ffprobe tools. An optional contact sheet is for QA.
"""
from pathlib import Path
import argparse
import csv
import json
import subprocess
import re
from fractions import Fraction

import numpy as np
from PIL import Image

RATE=48000
SAMPLES=800
FPS=60
FRAMES=3600
SIDE=(256,144)


def check(*command):
    return subprocess.check_output(list(map(str,command)))


def probe(path):
    result=json.loads(check('ffprobe','-v','error','-show_streams','-show_format','-of','json',path))
    video,audio=([s for s in result['streams'] if s['codec_type']==kind] for kind in ('video','audio'))
    assert len(audio)==len(video)==1
    v,a=video[0],audio[0]
    print('Picture',v['codec_name'],v['width'],v['height'],v['pix_fmt'],v['r_frame_rate'],v.get('color_space','unmarked'),v.get('color_transfer','unmarked'))
    print('Audio',a['codec_name'],a['sample_rate'],a['channels'],a.get('bit_rate','VBR'))
    assert (v['width'],v['height'])==(1920,1080)
    assert v['codec_name']=='h264' and v['pix_fmt']=='yuv420p'
    assert int(a['sample_rate'])==RATE and a['channels']==2
    assert Fraction(v['r_frame_rate'])==Fraction(v['avg_frame_rate'])==FPS
    for stream in (a,v):
        assert abs(float(stream['start_time']))<.0001
        print(stream['codec_type'],'duration',stream['duration'])
    assert abs(float(v['duration'])-60.)<.0005
    assert abs(float(a['duration'])-60.)<=1/RATE
    packets=json.loads(check('ffprobe','-v','error','-select_streams','v:0','-show_entries','packet=pts,duration','-of','json',path))['packets']
    base=Fraction(v['time_base'])
    assert len(packets)==FRAMES and len(set(p['pts'] for p in packets))==FRAMES
    assert all(p['duration']*base*FPS==1 for p in packets)
    assert all(p*base*FPS==i for i,p in enumerate(sorted(p['pts'] for p in packets)))


def sample_map(cuts,folder):
    result={}
    if not cuts:return result
    cursor=0
    with cuts.open() as stream:
        for row in csv.DictReader(stream):
            start,end,first,last=[int(row[k]) for k in ('in','out','source_in','source_out')]
            assert start==cursor and end-start==last-first and first>=0 and end>start
            assert row['take'].isalnum()
            for i in (start,(start+end)//2,end-1):
                if i<FRAMES-12:result[i]=folder/row['take']/f"{first+i-start:05d}.jpg"
            cursor=end
    assert cursor==FRAMES
    return result


def decode(path,contact,cuts,folder):
    samples=sample_map(cuts,folder)
    errors=[]
    args=['ffmpeg','-v','error','-xerror','-i',str(path),'-an','-vf','scale=256:144:flags=area,format=rgb24','-fps_mode','passthrough','-f','rawvideo','pipe:1']
    prior=None;series=[];preview=Image.new('RGB',(SIDE[0]*6,SIDE[1]*10)) if contact else None
    n=SIDE[0]*SIDE[1]*3
    with subprocess.Popen(args,stdout=subprocess.PIPE,bufsize=n*4) as proc:
        try:
            while True:
                raw=proc.stdout.read(n)
                if not raw:break
                assert len(raw)==n
                index=len(series)
                rgb=np.frombuffer(raw,'u1').reshape(SIDE[1],SIDE[0],3)
                if index in samples:
                    with Image.open(samples[index]) as frame:
                        expected=np.asarray(frame.convert('RGB').resize(SIDE,Image.Resampling.BOX),'f')
                    errors.append(np.abs(rgb.astype('f')-expected).mean())
                if contact and index%FPS==30:
                    t=index//FPS
                    preview.paste(Image.fromarray(rgb),((t%6)*SIDE[0],(t//6)*SIDE[1]))
                r,g,b=np.moveaxis(rgb.astype('f'),-1,0)
                luma=.2126*r+.7152*g+.0722*b
                contrast=float(luma.std())
                mae=0 if prior is None else float(np.abs(prior-luma).mean())
                series.append([luma.mean(),contrast,(luma>=251.).mean(),(luma<2.).mean(),mae])
                prior=luma
        finally:
            proc.stdout.close()
            if proc.wait()!=0:raise RuntimeError('Movie decode failed')
    assert len(series)==FRAMES
    if samples:
        print('Image time references',len(errors),'RGB MAE mean/worst',round(float(np.mean(errors)),3),round(float(max(errors)),3))
        assert len(errors)==len(samples) and max(errors)<7.
    if preview:preview.save(contact,quality=91)
    return np.array(series)


def pcm(path):
    return np.frombuffer(check('ffmpeg','-v','error','-xerror','-i',path,'-vn','-ac','2','-ar',RATE,'-f','f32le','pipe:1'),'<f4').reshape(-1,2)


def loudness(path):
    process=subprocess.run(['ffmpeg','-hide_banner','-nostats','-i',str(path),'-vn','-filter:a','ebur128=peak=true','-f','null','-'],stderr=subprocess.PIPE,check=True,text=True)
    report=process.stderr.rsplit('Summary:',1)[-1]
    def read(key):
        return float(re.search(key+r'\s*:\s*(-?[0-9.]+)',report).group(1))
    return [read('I'),read('LRA'),read('Peak')]


def compare(mixed,reference):
    from scipy.signal import correlate
    assert abs(len(reference)-RATE*60)<=1
    lag=[];coeffs=[]
    for j in range(60):
        a=mixed[j*RATE:(j+1)*RATE].mean(1).astype(float)
        b=reference[j*RATE+SAMPLES:(j+1)*RATE-SAMPLES].mean(1).astype(float)
        if b.std()<1e-4:continue
        score=correlate(a,b,mode='valid',method='fft')
        i=int(np.argmax(score))
        rho=np.corrcoef(b,a[i:i+len(b)])[0,1]
        lag.append(i-SAMPLES);coeffs.append(rho)
    assert len(lag)>48
    print('Aligned seconds',len(lag),'AAC sample lags',min(lag),max(lag),'minimum correlation',round(min(coeffs),5))
    assert max(map(abs,lag))<SAMPLES//4 and min(coeffs)>.945


def db(x):
    return 20*np.log10(np.maximum(x,1.e-9))


def longest(mask):
    edges=np.diff(np.r_[0,mask,0].astype('i'))
    beg=np.flatnonzero(edges>0);end=np.flatnonzero(edges<0)
    if len(beg)==0:return (0,0)
    i=np.argmax(end-beg)
    return int(beg[i]),int(end[i]-beg[i])


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('path',type=Path)
    parser.add_argument('--mix',type=Path,help='Reference from original SimGT stereo prints')
    parser.add_argument('--out',type=Path)
    parser.add_argument('--contact',type=Path)
    parser.add_argument('--timeline',type=Path)
    parser.add_argument('--source',type=Path)
    args=parser.parse_args()
    if args.timeline and not args.source:parser.error('Timeline requires its source folder')
    probe(args.path)
    result=decode(args.path,args.contact,args.timeline,args.source)
    sound=pcm(args.path)
    assert len(sound)>=FRAMES*SAMPLES and len(sound)<=FRAMES*SAMPLES+1024
    sound=sound[:FRAMES*SAMPLES]
    assert np.isfinite(sound).all()
    if args.mix:compare(sound,pcm(args.mix))
    bank=sound.reshape(FRAMES,SAMPLES,2)
    mid=bank.mean(-1)
    side=.5*(bank[:,:,0]-bank[:,:,1])
    def level(a):
        return db(np.sqrt(np.mean(a**2,axis=-1)))
    full=level(bank.reshape(FRAMES,-1))
    radial=level(side)-level(mid)
    rms=level(sound.T)
    loud,lra,pk=loudness(args.path)
    luma,std,white,black,delta=result.T
    freeze=longest(delta<.018)
    empty=longest((std<1.)&(luma<4))
    sil=longest(full<-72)
    print('Integrated',loud,'LUFS, range',lra,'LU, peak',pk,'dBTP. L/R RMS',rms.round(2),'dBFS')
    print('Side/Mid median',round(float(np.median(radial)),2),'dB. Loudest individual PCM sample',float(db(np.max(np.abs(sound)))))
    print('Longest near-stationary, black, silent runs (frame, count)',freeze,empty,sil)
    print('Luma distribution p01/p50/p99',np.percentile(luma,[1,50,99]).round(2))
    print('Luma delta p10/p50/p99',np.percentile(delta,[10,50,99]).round(2))
    print('Largest transitions (seconds)',(np.sort(np.argsort(delta)[-16:])/FPS).round(3))
    if args.out:
        with args.out.open('w',newline='') as f:
            w=csv.writer(f)
            w.writerow(['start_s','luma','p50_contrast','highlight_pct','shadow_pct','median_motion','peak_motion','motion_peak_frame','left_rms_dB','right_rms_dB','side_mid_dB','max_dBFS'])
            for second in range(60):
                ix=slice(second*FPS,(second+1)*FPS)
                both=bank[ix].reshape(-1,2).T
                data=[second,luma[ix].mean(),np.median(std[ix]),100*white[ix].mean(),100*black[ix].mean(),np.median(delta[ix]),
                      delta[ix].max(),ix.start+int(delta[ix].argmax()),*level(both),np.median(radial[ix]),db(abs(both).max())]
                w.writerow([round(float(x),5) for x in data])
    assert pk<0. and -27<loud<-11 and min(rms)>-36
    assert abs(rms[0]-rms[1])<3. and np.median(radial)>-40
    assert freeze[1]<=6 and empty[1]<=5 and sil[1]<=10
    print('PASS',len(result),'frames and',len(sound),'stereo pairs.')


if __name__=='__main__':main()
