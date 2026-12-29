"""Measure the cadence of fine detail in matched 60 Hz NN captures.

Pass one or more directories of numbered 1080p JPEG frames from the
corresponding camera. For instance, pass --shot Trees before the directories
containing 00000.jpg ... 00242.jpg. Measurements exclude the title fade.
Compare the detail column alongside pulsation to catch softened images.
"""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image


# Source frame numbers, including the 15-frame lead. Pan out of the
# OverCrest region after frame 81 exposes a different stand and the sky.
SHOTS={
    "Trees":(range(36,220),{"right":(1250,80,1880,600),"left":(50,100,580,700)}),
    "Concrete":(range(36,220),{"ridge":(30,8,1840,238)}),
    "OverCrest":(range(16,82),{"upper":(30,38,1030,270)}),
    # Fast chase includes sky/fence transitions. Keep it as a separate
    # stress case rather than comparing these values with the fixed Vista.
    "Trace":(range(16,134),{"skyline":(40,14,1880,220)})
}


def sample(image,rect):
    y=np.asarray(image.crop(rect),dtype=np.float32)
    # A changed tree silhouette or shadow can change both the amount
    # of texture and its contrast. Report the ratio to local edge strength
    # as well as the absolute Laplacian response.
    grid=y[9:-9,9:-9]
    left,right=grid[1:-1,:-2],grid[1:-1,2:]
    up,down=grid[:-2,1:-1],grid[2:,1:-1]
    lap=np.mean(abs(left+right+up+down-4*grid[1:-1,1:-1]))
    diagonal=grid[2:,2:]-grid[:-2,:-2]
    across=grid[:-2,2:]-grid[2:,:-2]
    edge=np.hypot(diagonal+across+2*(right-left),diagonal-across+2*(down-up)).mean()
    return y.mean(),lap,lap/max(edge,1.e-6)


def run(folder,shot):
    frames,regions=SHOTS[shot]
    rows={key:[] for key in regions}
    for frame in frames:
        with Image.open(folder/f"{frame:05d}.jpg") as source:
            assert source.size==(1920,1080),folder
            source.draft("L",source.size)
            image=source.convert("L")
            for key,rect in regions.items():
                rows[key].append(sample(image,rect))
    for key,data in rows.items():
        luma,detail,ratio=np.asarray(data,dtype=np.float64).T
        delta=np.diff(detail)
        spectrum=abs(np.fft.rfft(delta))*2/len(delta)
        light=np.diff(luma)
        light_spectrum=abs(np.fft.rfft(light))*2/len(light)
        yield (key,len(detail),np.median(luma),np.median(detail),np.median(ratio),
               np.percentile(abs(delta),95),spectrum[round(len(delta)/8)],
               np.percentile(abs(light),95),light_spectrum[round(len(light)/8)])


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--shot",choices=SHOTS,default="Trees")
    parser.add_argument("folders",nargs="+",type=Path)
    args=parser.parse_args()
    print("shot area frames luma detail detail_per_edge detail_step_p95 eight_phase_amplitude "
          "luma_step_p95 luma_eight_phase_amplitude directory")
    for path in args.folders:
        for region,size,*values in run(path,args.shot):
            print(args.shot,region,size,*(f"{value:.4f}" for value in values),path)
