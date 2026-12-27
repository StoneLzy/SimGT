"""Encode a complete, uninterrupted -simSuite nighttake capture from frame zero.

The game records the default instant replay at 60 Hz. No camera edits,
effects, interface, music, remapping or audio time changes are applied here.
"""
import argparse
import csv
from fractions import Fraction
import json
from pathlib import Path
import subprocess

import numpy as np
from scipy.signal import correlate
from Showreel import stereo


def inspect(root):
    log = (root/'player.log').read_text(errors='replace')
    assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log
    with (root/'nightreview.csv').open() as f:
        rows = [row for row in csv.DictReader(f) if row['mode']=='Storm-Broadcast']
    n = len(rows)
    assert n == 900
    assert all(r['file']==f'Storm-Broadcast-{i:03d}.jpg' and
               (root/r['file']).is_file() for i,r in enumerate(rows))
    assert all(r['view']=='Trackside' and int(r['running']) and int(r['subject'])==0
               and float(r['rate'])==1. for r in rows)
    t = np.array([float(r['t']) for r in rows])
    step = np.abs(np.diff(t)-1/60.)
    assert step.max()<1e-4
    edit = np.array([int(r['cut']) for r in rows])
    changes = np.flatnonzero(np.diff([int(r['shot']) for r in rows]))+1
    assert edit[0] and len(changes)>0 and np.all(edit[changes])
    assert all(int(row['age'])<=1 for row in rows if int(row['cut']))
    print('Replay',n,'frames, game clock',t[0],t[-1],', cut frames',np.flatnonzero(edit))
    print('Largest step error',step.max(),'s')
    original = stereo(root/'Broadcast.wav')
    assert len(original)==n*800
    return original


def encode(root,out):
    chain = ('scale=iw:ih:flags=lanczos+accurate_rnd:in_range=full:out_range=tv:'
             'in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p,'
             'setparams=range=limited:color_primaries=bt709:color_trc=bt709:colorspace=bt709')
    subprocess.run([
        'ffmpeg','-nostdin','-v','error','-xerror','-y',
        '-framerate','60','-start_number','0','-i',str(root/'Storm-Broadcast-%03d.jpg'),
        '-i',str(root/'Broadcast.wav'),'-map','0:v:0','-map','1:a:0',
        '-vf',chain,'-c:v','libx264','-threads','5','-preset','fast','-crf','16',
        '-maxrate','34M','-bufsize','45M','-profile:v','high','-level:v','4.2',
        '-g','120','-colorspace','bt709','-color_primaries','bt709',
        '-color_trc','bt709','-color_range','tv','-pix_fmt','yuv420p',
        '-c:a','aac','-b:a','256k','-ar','48000','-ac','2',
        '-map_metadata','-1','-movflags','+faststart',str(out)],check=True)


def verify(path,reference):
    stats = json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams',
                                               '-of','json',str(path)]))['streams']
    video, audio = stats
    assert (video['width'],video['height'],video['codec_name'])==(1920,1080,'h264')
    assert video['nb_frames']=='900' and Fraction(video['avg_frame_rate'])==60
    assert audio['sample_rate']=='48000' and audio['channels']==2 and audio['codec_name']=='aac'
    for stream in stats:
        assert abs(float(stream['start_time']))<1/48000
        assert abs(float(stream['duration'])-15)<1/48000
    decoded = np.frombuffer(subprocess.check_output([
        'ffmpeg','-v','error','-xerror','-i',str(path),'-vn','-f','f32le','pipe:1']),
        dtype='<f4').reshape(-1,2)
    lag=[];scores=[]
    for second in range(15):
        ix=second*48000
        a=decoded[ix:ix+48000].mean(1)
        b=reference[ix+800:ix+47200].mean(1)
        p=int(np.argmax(correlate(a,b,mode='valid',method='fft')))
        lag.append(p-800)
        scores.append(np.corrcoef(a[p:p+len(b)],b)[0,1])
    print('Per-second lags',lag,'minimum correlation',min(scores))
    assert max(abs(x) for x in lag)<12 and min(scores)>.97


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root',type=Path)
    parser.add_argument('--movie',type=Path)
    args=parser.parse_args()
    wave=inspect(args.root)
    if args.movie:
        encode(args.root,args.movie)
        verify(args.movie,wave)

