"""Summarize per-car test windows without reclassifying throttle or contact events."""
from pathlib import Path
import argparse
import csv
from statistics import mean

base=Path(__file__).resolve().parents[2]/".work/SCHOOL/racers"

def read(source):
    root=source if "/" in source else base/(source+".csv")
    with open(root,encoding="utf8") as f:
        return [{k:v if k in ("sky","model","track") else float(v)
                 for k,v in row.items()} for row in csv.DictReader(f)]

def summary(rows):
    def total(k):return sum(r.get(k,0) for r in rows)
    def ratio(a,b):return total(a)/total(b) if total(b) else 0
    return dict(clear=100*ratio("freePedal","free"),power=100*ratio("freePower","free"),
                cruise=100*ratio("cruisePedal","cruise"),delivered=100*ratio("cruisePower","cruise"),
                settled=total("cruise"),
                straight=100*ratio("pedal","straight"),deployed=100*ratio("power","straight"),
                width=100*ratio("travel","n"),wide=100*ratio("wide","bends"),mae=ratio("error","bends"),
                entry=100*ratio("inSum","inN"),apex=100*ratio("apexSum","apexN"),exit=100*ratio("outSum","outN"),
                time=mean(r["time"] for r in rows),dnf=sum(r["time"]<=0 for r in rows),
                passes=total("passes"),aim=total("attempts"),contacts=.5*total("contacts"),walls=total("walls"),
                rubs=total("rubs"),peak=max(r.get("impact",0) for r in rows),
                resets=total("resets"),outside=total("limits")*.1,eligible=total("free"))

def check(rows,controls=False):
    venues={r['track'] for r in rows}
    def require(ok,label):
        if not ok:raise SystemExit("FAIL "+label)
    if controls:
        base_tracks=set("TC LS SZ FJ BH MN SP RB IM YM TK PI DY".split())
        require(base_tracks<=venues and len(rows)==90*len(venues),"expected complete 13+ venue matrix")
        required={"cruiseShift","cruiseTC","cruiseOther"}
        for r in rows:
            require(required<=r.keys(),"vehicle torque-cut counters not recorded; rerun Racers")
            require(0<=r["cruisePower"]<=r["cruisePedal"]<=r["cruise"],"invalid pedal counts")
            require(all(r[k]>=0 for k in required) and
                    r["cruisePedal"]-r["cruisePower"]==sum(r[k] for k in required),
                    "inconsistent throttle-cut counters")
    else:
        require(len(venues)==13 and len(rows)==1170,"expected 13 venues and 1170 classified starts")
    whole=summary(rows)
    for key in ("contacts","walls","resets","dnf","outside"):
        require(whole[key]==0,"regression in "+key)
    for count in (1,8):
        for sky in ("Day","Storm"):
            prior=float("inf")
            for level in range(5):
                cells=[r for r in rows if r['sky']==sky and r['field']==count and r['difficulty']==level]
                label=f"{count} {sky} level {level}"
                expected={7} if count==1 else set(range(8))
                for name in venues:
                    require({r['id'] for r in cells if r['track']==name}==expected,label+" "+name)
                # Exclude B-Spec from opponent pace and pedal statistics.
                rivals=[r for r in cells if r['id']!=0]
                s=summary(rivals)
                require(s['time']<prior,label+" opponent pace")
                require(s['settled']>1000,label+" cruise sample count")
                threshold=96 if sky=="Day" else 92
                if controls:
                    cuts=sum(r['cruiseShift'] for r in rivals)
                    steady=s['settled']-cuts
                    require(steady>1000,label+" in-gear sample count")
                    engaged=100*sum(r['cruisePower'] for r in rivals)/steady
                    print(f"controls {label} full pedal {s['cruise']:.2f}%  engine {s['delivered']:.2f}%  "
                          f"engaged {engaged:.2f}%  shift {cuts:.0f}/{s['settled']:.0f}")
                    require(s['cruise']>threshold,label+" full accelerator request")
                    require(engaged>threshold,label+" open straight power in gear")
                else:
                    require(s['delivered']>threshold,label+" open straight power")
                require(s['mae']<(1.3 if count==1 else 1.94),label+" line tracking")
                prior=s['time']
    print(f"PASS {len(venues)} venues x 5 levels x 2 conditions x 2 fields")

def report(args):
    sets=[read(s) for s in args.files]
    keys=sorted({(int(r['field']),r['sky'],
                  int(r['difficulty']) if args.by=="level" else r["track"] if args.by=="track" else "all")
                 for r in sets[0]})
    for count,sky,group in keys:
        if args.field and args.field!=count:continue
        if args.sky and args.sky!=sky:continue
        records=[]
        for label,source in zip(args.files,sets):
            rows=[r for r in source if r["field"]==count and r["sky"]==sky and
                  (args.by!="level" or r["difficulty"]==group) and
                  (args.by!="track" or r["track"]==group)]
            if not rows:continue
            allcars=summary(rows)
            if args.ai and count==8:rows=[r for r in rows if r['id']!=0]
            stats=summary(rows)
            for name in ("passes","aim","contacts","walls","resets","outside","dnf","rubs","peak"):
                stats[name]=allcars[name]
            records.append((label,stats))
        if args.only_issues and not any(max(s[k] for k in ["dnf","contacts","walls","resets","outside"])>0 for _,s in records):
            continue
        for label,s in records:
            print(f"{label:10} {count} {sky:5} {str(group):3}  clear {s['clear']:5.1f}/{s['power']:5.1f}%  str {s['straight']:5.1f}/{s['deployed']:5.1f}%  "
                  f"wide {s['wide']:5.1f}% ew {s['width']:4.1f}%   in/apex/out {s['entry']:4.1f}/{s['apex']:4.1f}/{s['exit']:4.1f}%  "
                  f"mae {s['mae']:.2f} m   time {s['time']:6.2f}  passes {s['passes']:3.0f}/{s['aim']:4.0f}  "
                  f"C/W/R {s['contacts']:.0f}/{s['walls']:.0f}/{s['resets']:.0f}   out {s['outside']:.1f}s  DNF {s['dnf']}  {s['eligible']:.0f} samples"
                  +(f"  cruise {s['cruise']:.1f}/{s['delivered']:.1f}% ({s['settled']:.0f})" if s['settled'] else "")
                  +(f"  touches {s['rubs']:.0f} peak {s['peak']:.3f}m/s" if s["rubs"] else ""))
    if args.check_controls:check(sets[-1],True)
    if args.check:check(sets[-1])

if __name__=="__main__":
    cli=argparse.ArgumentParser()
    cli.add_argument("files",nargs="+")
    cli.add_argument("--by",choices=("all","track","level"),default="all")
    cli.add_argument("--field",type=int)
    cli.add_argument("--sky")
    cli.add_argument("--ai",action="store_true",help="exclude player driver from throttle and path statistics")
    cli.add_argument("--only-issues",action="store_true")
    cli.add_argument("--check",action="store_true",help="check the complete final standard R34 matrix")
    cli.add_argument("--check-controls",action="store_true",
                     help="check full pedal and engine response excluding measured full-pedal shift cuts")
    report(cli.parse_args())
