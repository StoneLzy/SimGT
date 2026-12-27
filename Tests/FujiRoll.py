"""Compare the same interval on a dry Fuji sunset lap in three cameras.

Baseline files are the FJ frames of -simSuite eastfilm. The fujiroll
suite reuses the same race and Take recorder, restricted to these shots.
Frames in the optional movie retain simulation time, order and colours.
"""
import argparse
import csv
from pathlib import Path
import subprocess
import tempfile
import json

import numpy as np
from PIL import Image


CLIPS=("FJ-472-3","FJ-1540-5","FJ-3501-0")
N=180
# Surveyed windows in these fixed takes. Avoid cuts, tyres, paint and
# dashboard edges. Follow the low beam below the windscreen's horizon,
# the moving spot beside a car, then the red wash while braking.
WINDOWS={
    CLIPS[0]:(96,159,(784,475,897,481)),
    CLIPS[1]:(60,120,(196,393,418,475)),
    CLIPS[2]:(74,171,(704,828,927,865)),
}


def grey(path):
    with Image.open(path) as f:
        assert f.size==(1600,900)
        return np.asarray(f.convert("L"),dtype="f")


def movie(roots,path):
    cmd=["ffmpeg","-loglevel","error","-nostdin","-y"]
    graph=[]
    for i,clip in enumerate(CLIPS):
        for k,root in enumerate(roots):
            cmd+=["-threads","2","-framerate","60","-i",str(root/clip/"%05d.jpg")]
            graph.append(f"[{2*i+k}:v]trim=end_frame={N},setpts=PTS-STARTPTS,"
                         "scale=1152:648:flags=lanczos+accurate_rnd:in_range=full:out_range=tv:"
                         f"in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p[a{i}{k}]")
        graph.append(f"[a{i}0][a{i}1]vstack=inputs=2[b{i}]")
    graph.append("".join(f"[b{i}]" for i in range(len(CLIPS)))+"concat=n=3:v=1:a=0[final]")
    cmd+=["-filter_complex",";".join(graph),"-map","[final]","-an","-c:v","libx264",
          "-b:v","0","-crf","18","-preset","fast","-threads","4","-r","60","-color_range","tv",
          "-colorspace","bt709","-color_primaries","bt709","-color_trc","bt709","-movflags","+faststart"]
    with tempfile.TemporaryDirectory(dir=path.parent) as work:
        tmp=Path(work)/"Fuji.mp4"
        subprocess.run(cmd+[str(tmp)],check=True)
        meta=json.loads(subprocess.check_output(["ffprobe","-v","error","-show_streams",
             "-of","json",str(tmp)]))["streams"][0]
        assert meta["avg_frame_rate"]=="60/1" and int(meta["nb_frames"])==len(CLIPS)*N,meta
        assert abs(float(meta["duration"])-len(CLIPS)*N/60)<.005
        tmp.replace(path)


def main():
    cli=argparse.ArgumentParser()
    cli.add_argument("before",type=Path)
    cli.add_argument("after",type=Path)
    cli.add_argument("--movie",type=Path)
    cli.add_argument("--out",type=Path)
    a=cli.parse_args()
    roots=(a.before,a.after)
    for root in roots:
        log=(root/"player.log").read_text()
        assert "CHECK DRAINED 0" in log and "CHECK FAIL" not in log and "READY Sprint FJ Sunset 5 8" in log
    rows=[]
    for clip in CLIPS:
        scores=[]
        light=[]
        first,stop,(x,y,u,v)=WINDOWS[clip]
        for i in range(N):
            old,new=(grey(r/clip/f"{i:05d}.jpg") for r in roots)
            if first<=i<stop:
                light.append([float(np.median(shot[y:v,x:u])) for shot in (old,new)])
            # Compare strong silhouette edges independently of overall gain.
            # This catches shots taken one car length apart or with the wrong
            # camera. It does not measure the luminance of the asphalt.
            e0=np.diff(old[::3,::2],axis=1)
            e1=np.diff(new[::3,::2],axis=1)
            mask=(abs(e0)>18)|(abs(e1)>18)
            energy=np.mean(e0[mask]*e0[mask])*np.mean(e1[mask]*e1[mask])
            corr=np.mean(e0[mask]*e1[mask])/np.sqrt(energy)
            scores.append(float(corr))
        print(clip,"matching edges, min/median",round(min(scores),3),round(float(np.median(scores)),3))
        assert min(scores)>.74 and np.median(scores)>.90, "camera or simulation mismatch"
        luma=np.asarray(light)
        median=np.median(luma,axis=0)
        peak=luma.max(axis=0)
        step=abs(np.diff(luma,axis=0)).max(axis=0)
        print("road window",first,stop-1,"median",median,"peak",peak,"largest step",step)
        rows.append((clip,N,round(min(scores),5),round(float(np.median(scores)),5),
                     first,stop-1,*median,*peak,*step))
    if a.out:
        with a.out.open("w",newline="") as f:
            csv.writer(f).writerows([["take","frames","minEdgeCorrelation","medianEdgeCorrelation",
                "windowFirst","windowLast","oldY50","newY50","oldPeak","newPeak","oldStep","newStep"],*rows])
    if a.movie:
        movie(roots,a.movie)


if __name__=="__main__":
    main()
