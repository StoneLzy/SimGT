"""Stream newly rendered QA frames in order. Only keep the final MP4.
Usage (from project root): .work/py Tests/Clip.py mapmotion Bay Map
"""
import argparse
from pathlib import Path
import os, subprocess, tempfile, time
base=Path(__file__).resolve().parents[1]
work=base/'.work'
parser=argparse.ArgumentParser()
parser.add_argument('suite')
parser.add_argument('name')
parser.add_argument('folders',nargs='+')
parser.add_argument('--local',action='store_true')
parser.add_argument('--height',type=int,default=1080)
args=parser.parse_args()
target=(work/'Review' if args.local else base/'Docs/Media')/(args.name+'.mp4')
target.parent.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=work,prefix='clip-') as tmp:
    src=Path(tmp)
    output=src/'clip.mp4'
    command=['ffmpeg','-v','error','-nostdin','-framerate','60','-f','mjpeg','-i','pipe:0',
             '-vf','scale=out_color_matrix=bt709,format=yuv420p','-an','-threads','4',
             '-c:v','libx264','-crf','19','-maxrate','17M','-bufsize','23M','-preset','fast','-movflags','+faststart',
             '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',str(output)]
    with subprocess.Popen(command,stdin=subprocess.PIPE) as encoder:
        with subprocess.Popen([str(work/'test'),args.suite,src.name,'1920',str(args.height)],cwd=base) as game:
            try:
                for folder in args.folders:
                    folder=src/folder
                    frame=0
                    while True:
                        # Once the NEXT file exists the previous write has
                        # completed. Do not consume an incomplete final JPEG.
                        upcoming=folder/f'{frame+1:05}.jpg'
                        if not upcoming.is_file() and game.poll() is None:
                            time.sleep(.028)
                            continue
                        f=folder/f'{frame:05}.jpg'
                        if not f.is_file():break
                        data=f.read_bytes()
                        if not data.endswith(b'\xff\xd9'):raise ValueError(f)
                        encoder.stdin.write(data)
                        f.unlink()
                        frame+=1
                    print(folder.name,frame,'frames',flush=True)
                    if not frame:raise ValueError(folder)
                if game.wait():raise RuntimeError('player')
            finally:
                if game.poll() is None:game.terminate()
                encoder.stdin.close()
        if encoder.wait():raise RuntimeError('ffmpeg')
    os.replace(output,target)
    print(target,target.stat().st_size,flush=True)
