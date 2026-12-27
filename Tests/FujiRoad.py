"""Sample visible surveyed patches on matched dry, wet and moving-sun laps.

    .work/py Tests/FujiRoad.py .work/QA318/fujiroad1600 --out .work/AAfix/pave/fuji318.csv

Full is the actual presentation. Locked, NoSun, NoBeam and NoMirror share
the same camera and manual exposure. One contribution to asphalt alone
is removed at a time. Their display code differences are not additive.
"""
import argparse
import csv
from collections import defaultdict
from pathlib import Path

import numpy as np
from PIL import Image


def read(path):
    with path.open() as f:
        return list(csv.DictReader(f))


def patches(path):
    points=defaultdict(list)
    with path.open() as f:
        reader=csv.reader(f)
        next(reader)
        for row in reader:
            if len(row)==6:
                points[row[0]].append(tuple(map(float,row[1:])))
    return points


def samples(root,record,x,y):
    with Image.open(root/(record["file"]+".png")) as im:
        w,h=im.size
        assert (w,h)==(1600,900)
        rgb=np.asarray(im.convert("RGB"))
    # Resolve bright trim outliers on subpixel sight lines using a cross
    # median. Keep the centre and its immediate neighbours for roughness.
    taps=rgb[y[:,None]+(0,-1,1,0,0),x[:,None]+(0,0,0,-1,1),:]
    taps=taps.astype("f")
    luma=taps@np.array([.2126,.7152,.0722],dtype="f")
    value=np.median(luma,axis=1)
    detail=abs(luma[:,0]-luma[:,1:].mean(axis=1))
    return value,detail,taps[:,0,:]


def analyse(root,records,coords):
    run=records["Full"]
    if not coords:
        print("No road samples for",run["file"])
        return
    points=np.array(coords)
    if run["view"]=="Cockpit":
        # The low camera can project the closest patches onto the bonnet,
        # dashboard and A pillar. Use the central clear R35 windscreen
        # aperture, fixed in both versions and independent of pixel tone.
        xx,yy=points[:,2:4].T
        points=points[(xx>=570)&(xx<=1284)&(yy>=330)&(yy<=474)]
    x,y=points[:,2:4].round().astype(int).T
    index=np.unique(x+1600*y,return_index=True)[1]
    x,y=x[index],y[index]
    p=points[index]
    d=p[:,0]
    for rec in records.values():
        for key in ("sky","period","view","time","station","hour","alignment"):
            assert run[key]==rec[key],(run["file"],key,run[key],rec[key])
    shots={key:samples(root,r,x,y) for key,r in records.items()}
    y0,tex,rgb=shots["Full"]
    zones={"all":d>0,"near":d<18,"mid":(d>=18)&(d<46),"far":d>=46,"sun":p[:,4]>.94}
    for zone,mask in zones.items():
        if mask.sum()<20:
            continue
        a=y0[mask]
        row=dict(name=run["file"][:-5],zone=zone,**{k:v for k,v in run.items() if k not in ("file","mode")})
        row.update(samples=int(mask.sum()),p10=np.percentile(a,10),p50=np.median(a),
                   p90=np.percentile(a,90),p99=np.percentile(a,99),
                   warm=np.median(rgb[mask,0]-rgb[mask,2]),detail=np.median(tex[mask]),
                   visible150=100*np.mean(a>150))
        for label in ("NoSun","NoMirror","NoBeam"):
            if label not in shots:
                continue
            delta=shots["Locked"][0][mask]-shots[label][0][mask]
            prefix=label[2:].lower()
            row[prefix+"P50"]=np.median(delta)
            row[prefix+"P95"]=np.percentile(delta,95)
            row[prefix+"P99"]=np.percentile(delta,99)
            row[prefix+"Rms"]=np.sqrt(np.mean(delta*delta))
            row[prefix+"Gt15"]=100*np.mean(delta>15)
        yield {k:round(float(v),3) if isinstance(v,(float,np.floating)) else v for k,v in row.items()}


def compare(current,baseline,out):
    reference={r["name"]:r for r in read(baseline) if r["zone"]=="all"}
    assert set(reference)=={r["name"] for r in current}
    metrics=("alignment","samples","skyG","sunG","filmEV","p50","p90","p99","detail","visible150",
             "sunP95","mirrorP95","beamP95")
    rows=[]
    for r in current:
        label=r["name"]
        old=reference[label]
        for k in ("view","time","hour","station"):
            assert old[k]==str(r[k]),(label,k,old[k],r[k])
        live=r["period"]=="Cycle" and r["view"]=="Chase"
        if live:
            # The live chase spring advances with render time. These
            # snapshots cover the full clock, not exact pixel reprojection.
            assert abs(float(old["alignment"])-float(r["alignment"]))<.005,label
            assert abs(int(old["samples"])/r["samples"]-1)<.06,label
        else:
            for k in ("alignment","samples"):
                assert old[k]==str(r[k]),(label,k,old[k],r[k])
        row={k:r[k] for k in ("name","view","hour","station")}
        row["comparison"]="live" if live else "fixed"
        for k in metrics:
            if k in r:
                row["old_"+k],row[k]=old[k],r[k]
        rows.append(row)
        if "-Dry-Axial-Bumper" in label or "-Dusk-Dry-" in label or label=="FJ-Cycle-Dry-22":
            print(label,*(f"{k} {float(old[k]):.1f} to {r[k]:.1f}" for k in
                          ("p50","p90","sunP95","beamP95") if k in r))
    # Measure the directional change using the matched lighting passes.
    # Retain a visible return, instead of simply removing all highlights.
    for state,key in (("Dusk","beamP95"),("Morning","sunP95"),("Noon","sunP95")):
        label=f"FJ-{state}-Dry-Axial-Bumper"
        shot=next(r for r in rows if r["name"]==label)
        assert 1<shot[key]<.63*float(shot["old_"+key]),(label,key,shot)
    for state in ("Dawn","Morning","Noon","Dusk"):
        label=f"FJ-{state}-Wet-Axial-Bumper"
        shot=next(r for r in rows if r["name"]==label)
        # The canopy can change with the sun even under total cloud.
        # Require an actual return in the same shot. Only compare the
        # absolute amount across builds if the incident sky is unchanged.
        assert shot["mirrorP95"]>3,(label,shot)
        if shot["skyG"]==shot["old_skyG"] and shot["filmEV"]==shot["old_filmEV"]:
            assert shot["mirrorP95"]>.5*float(shot["old_mirrorP95"]),(label,shot)
    if out:
        keys=list(dict.fromkeys(k for r in rows for k in r))
        with out.open("w",newline="") as f:
            writer=csv.DictWriter(f,fieldnames=keys)
            writer.writeheader()
            writer.writerows(rows)


def main():
    cli=argparse.ArgumentParser()
    cli.add_argument("root",type=Path)
    cli.add_argument("--out",type=Path)
    cli.add_argument("--partial",action="store_true")
    cli.add_argument("--compare",type=Path,help="compare with the earlier run's --out CSV")
    cli.add_argument("--paired",type=Path,help="save the per-camera comparison")
    args=cli.parse_args()
    root=args.root
    if not args.partial:
        log=(root/"player.log").read_text()
        assert "CHECK DRAINED 0" in log and "CHECK FAIL" not in log
    shots=defaultdict(dict)
    for row in read(root/"fuji.csv"):
        if row.get("mode") and row.get("filmEV") and row["file"].endswith("-"+row["mode"]):
            shots[row["file"].rsplit("-",1)[0]][row["mode"]]=row
    grid=patches(root/"patches.csv")
    rows=[]
    for label,records in shots.items():
        if "Full" not in records or args.partial and label not in grid:
            continue
        if not args.partial and "-Dusk-" in label:
            assert set(records)=={"Full","Locked","NoSun","NoMirror","NoBeam"}
        rows.extend(analyse(root,records,grid[label]))
    main=[r for r in rows if r["zone"]=="all"]
    if not args.partial:
        assert len(main)>0
        if "CHECK COMPLETE fujiroad " in log:
            for state in ("Dry","Wet"):
                for period in ("Dawn","Morning","Noon","Dusk","Night","Cycle"):
                    episode=[r for r in main if r["name"].startswith(f"FJ-{period}-{state}-")]
                    assert len(episode)>=5,(period,state,len(episode))
                    assert {"Chase","Cockpit"}<={r["view"] for r in episode},(period,state)
                    if period=="Cycle":
                        assert max(float(r["time"]) for r in episode)>709
                        assert max(float(r["night"]) for r in episode)>.95
    print("label                               n     Y50    Y90    Y99   sun95  mirror95 beam95")
    for r in main:
        if "-Dusk-" in r["name"] or "-Axial-" in r["name"] and r["view"]=="Bumper":
            print(f"{r['name']:34s} {r['samples']:4d}",*[f"{r.get(k,np.nan):6.1f}" for k in
                ("p50","p90","p99","sunP95","mirrorP95","beamP95")])
    print(len(main),"shots",len(rows),"zones",sum(r["samples"] for r in main),"surveyed pixels")
    if args.out and rows:
        keys=list(dict.fromkeys(k for r in rows for k in r))
        with args.out.open("w",newline="") as f:
            out=csv.DictWriter(f,fieldnames=keys)
            out.writeheader()
            out.writerows(rows)
    if args.compare:
        assert not args.partial
        compare(main,args.compare,args.paired)


if __name__=="__main__":
    main()
