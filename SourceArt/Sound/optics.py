"""Package the lightfilm player's rendered JPEG frames and DSP output.
No grading, overlays, motion interpolation, retiming or generated imagery.
Usage: .work/py SourceArt/Sound/optics.py .work/QA285/lightfilm1920
"""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
import wave

import numpy as np


def ffmpeg(*args):
    subprocess.run(['ffmpeg','-loglevel','error','-nostdin','-y',*map(str,args)],check=True)


def read_streams(path):
    payload=subprocess.check_output(['ffprobe','-loglevel','error','-of','json','-show_streams',str(path)])
    return {s['codec_type']:s for s in json.loads(payload)['streams']}


def encode(source,dest,workspace):
    cuts=sorted(source.glob('??-*.wav'))
    assert len(cuts)==8
    wall=0
    order=[]
    expected=None
    with wave.open(str(workspace/'circuit.wav'),'wb') as soundtrack:
        soundtrack.setparams((2,2,48000,0,'NONE','not compressed'))
        for i,cut in enumerate(cuts,1):
            shots=source/cut.stem
            frames=list(shots.glob("*.jpg"))
            size=len(frames)
            assert size>=90 and int(cut.name[:2])==i
            assert sorted(p.stem for p in frames)==[f"{k:05d}" for k in range(size)]
            with wave.open(str(cut),'rb') as pair:
                assert pair.getparams()[:4]==(2,2,48000,size*800)
                raw=np.frombuffer(pair.readframes(size*800),'<i2').reshape(-1,2)
                assert np.abs(raw).max()<32766 and np.max(np.mean(np.abs(raw),axis=0))>25
                # Tiny fades only on either side of an edit, preserving
                # the original timing and relative engine/rain levels.
                edge=1752
                v=raw.astype('f')
                fade=np.sin(np.linspace(0,np.pi/2,edge))[:,None]**2
                v[:edge]*=fade;v[-edge:]*=fade[::-1]
                soundtrack.writeframes(np.rint(v).astype('<i2').tobytes())
                print(cut.stem,round(wall/60,3),size,round(20*np.log10(np.sqrt(np.mean(v*v))/32768),2),'dBFS',flush=True)
            name=f"part{i:02d}.mp4"
            ffmpeg('-threads',2,'-framerate',60,'-i',shots/'%05d.jpg','-frames:v',size,
                '-vf','scale=in_color_matrix=bt601:in_range=pc:out_color_matrix=bt709:out_range=tv,format=yuv420p',
                '-an','-c:v','libx264','-threads',4,'-preset','fast','-crf',17,
                '-maxrate','23M','-bufsize','35M','-colorspace','bt709','-color_primaries','bt709',
                '-color_trc','bt709','-video_track_timescale',60000,workspace/name)
            video=read_streams(workspace/name)['video']
            shape=video['width'],video['height']
            if expected is None:expected=shape
            assert expected==shape and int(video['nb_frames'])==size
            wall+=size;order.append('file '+name)
    (workspace/'shots.txt').write_text('\n'.join(order))
    result=workspace/'Sunlight.mp4'
    ffmpeg('-f','concat','-safe',0,'-i',workspace/'shots.txt','-i',workspace/'circuit.wav',
           '-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','256k',
           '-metadata','title=SimGT   /   Circuit Light','-movflags','+faststart',result)
    streams=read_streams(result)
    v,a=streams['video'],streams['audio']
    assert int(v['nb_frames'])==wall and v['avg_frame_rate']=='60/1'
    assert a['channels']==2 and a['sample_rate']=='48000'
    assert abs(float(a['duration'])-wall/60)<.023 and abs(float(v['duration'])-wall/60)<.001
    ffmpeg('-xerror','-threads',3,'-i',result,'-f','null','-')
    print('Verified',expected,wall,'frames',wall/60,'s',int(result.stat().st_size/2**20),'MiB')
    result.replace(dest)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    root=Path(__file__).resolve().parents[2]
    parser.add_argument('source',type=Path)
    parser.add_argument('--out',type=Path,default=root/'Docs/Media/Sunlight.mp4')
    args=parser.parse_args()
    with tempfile.TemporaryDirectory(dir=root/'.work',prefix='light-reel-') as temp:
        encode(args.source,args.out,Path(temp))
