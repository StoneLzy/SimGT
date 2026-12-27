"""Settled clean overtakes in normal (manual player) sprints.

Run Tests/run duels TC,LS,SZ,FJ,BH,MN,SP,RB,IM,YM,TK,PI,DY 3 first.
All seven rivals must use regular controls. Do not count swaps on the grid,
at a pit stop, after an incident or while the cars still overlap.
"""
from pathlib import Path
import argparse
import csv
import itertools
import numpy as np


def write(path, rows):
    with path.open("w", newline="") as f:
        writer=csv.DictWriter(f,fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


def trace(file):
    with file.open() as f:
        labels=next(f).strip().split(',')
        rows=[line.rstrip().split(',') for line in f]
    assert len(rows)%8==0 and len(rows)>2000
    assert all(r[11]=='Launch' or r[11]=='Finish' for r in rows[::8]),'Player must not race autonomously'
    strings={"model","intent"}
    block={k:np.array(col,str if k in strings else float).reshape((-1,8))
           for k,col in zip(labels,zip(*rows))}
    assert np.all(block['id']==np.arange(8))
    assert np.allclose(np.diff(block['time'],axis=0),.1)
    assert all(np.isfinite(v).all() for k,v in block.items() if k not in strings)
    return block


def longest(mask):
    edges=np.flatnonzero(np.diff(np.r_[False, mask, False]))
    return int(max(edges[1::2]-edges[::2],default=0))


def race(row, filename):
    a=trace(filename)
    s=a['station']
    d=a['d']
    vel=a['kph']/3.6
    t=a['time'][:,0]
    assert a['model'][0,0]=='R35' and int(row['finishers'])==8
    active=(s>=a['grid']+240)&(a['finished']==0)&(a['pit']==0)&(a['outside']<4)
    incident=a['contact']+a['barrier']+a['reset']
    right=left=retakes=side=corner=0
    cover=waiting=0
    following=0
    result=dict(track=row['track'],weather=row['weather'],level=row['level'])
    events=[]
    for i,j in itertools.combinations(range(1,8),2):
        eligible=active[:,i]&active[:,j]
        gap=s[:,i]-s[:,j]
        dx=np.abs(d[:,i]-d[:,j])
        overlap=(np.abs(gap)<4.26)&(dx<5.64)&eligible
        side+=int(overlap.sum())
        queue=eligible&(np.abs(gap)>=5)&(np.abs(gap)<np.maximum(12,np.minimum(vel[:,i],vel[:,j])*.46))&(
            dx<1.88)&(np.abs(vel[:,i]-vel[:,j])<2.35)
        waiting+=int(queue.sum())
        following=max(following,longest(queue))
        for p,q in ((i,j),(j,i)):
            cover+=int((eligible&(a['target'][:,p]==q)&np.isin(a['intent'][:,p],['CoverLeft','CoverRight'])).sum())
        # The order is latched at +/-5 m. The new leader must also
        # remain ahead by at least a car length for another half second.
        stable=np.flatnonzero(eligible&(np.abs(gap)>=5))
        turns=np.flatnonzero(np.diff(np.sign(gap[stable])))
        prior=None
        for k in turns:
            x,y=stable[k:k+2]
            leader,other=(i,j) if gap[y]>0 else (j,i)
            if y+5>=len(t) or np.min(s[y:y+6,leader]-s[y:y+6,other])<5:continue
            span=slice(x,y+6)
            if not eligible[span].all() or not overlap[span].any():continue
            if (incident[y+5,[i,j]]!=incident[max(0,x-10),[i,j]]).any():continue
            cross=x+int(np.argmin(np.abs(gap[x:y+1])))
            side_m=d[cross,leader]-d[cross,other]
            if abs(side_m)<1.6:continue
            turn=a['turn'][cross,leader]
            is_turn=abs(turn)>.0055
            if is_turn:corner+=1
            if side_m>0:right+=1
            else:left+=1
            reply=prior==other
            if reply:retakes+=1
            prior=leader
            events.append(dict(**result,time=t[cross],station=s[cross,leader],passer=a['model'][cross,leader],
                         opponent=a['model'][cross,other],side='R' if side_m>0 else 'L',
                         gap_m=round(side_m,3),kph=a['kph'][cross,leader],other_kph=a['kph'][cross,other],
                         corner=int(is_turn),retake=int(reply),settled=t[y+5]))
    # Compare trajectories at the same track station, interpolating by
    # distance so the outside lane of one corner isn't mixed with the next.
    start=float(a['grid'][0,0])+240
    end=min(s[active[:,j],j].max() for j in range(1,8))
    grid=np.arange(start,end,20)
    samples=[]
    for j in range(1,8):
        use=active[:,j]
        stations=s[use,j]
        assert np.all(np.diff(stations)>0)
        samples.append(np.interp(grid,stations,d[use,j]))
    spread=np.ptp(samples,axis=0)
    assert len(grid)>40
    assert len(events)==left+right
    return dict(**result,finishers=int(row['finishers']),passes=left+right,left=left,right=right,
                repasses=retakes,corners=corner,alongside_pair_s=side/10,cover_driver_s=cover/10,
                queue_pair_s=waiting/10,longest_follow_s=following/10,
                line_span_median_m=round(float(np.median(spread)),3),
                line_span_p90_m=round(float(np.percentile(spread,90)),3),
                bot_contacts=int(row['botContacts']),player_contacts=int(row['playerContacts']),
                walls=int(row['wall']),resets=int(row['resets'])),events


def main(root, out):
    with (root/'runs.csv').open() as src:
        runs=list(csv.DictReader(src))
    previous={}
    records=[]
    events=[]
    for row in runs:
        code=row['track']
        slot=previous.get(code,0)
        previous[code]=slot+1
        summary,passes=race(row,root/f'{code}-{slot}-cars.csv')
        records.append(summary)
        events.extend(passes)
        print(*summary.values(),flush=True)
    assert len(records)==39 and len(previous)==13 and set(previous.values())=={3}
    for k,group in itertools.groupby(records,key=lambda r:(r['weather'],r['level'])):
        pack=list(group)
        assert len(pack)==13
        print(k, 'races with a clean pass',sum(r['passes']>0 for r in pack),
              'passes, retakes, corners, seconds alongside, contacts',
              *[round(sum(r[v] for r in pack),1) for v in ('passes','repasses','corners','alongside_pair_s','bot_contacts')])
    print('Total',len(records),'sprints,',len(events),'passes,',sum(r['repasses'] for r in records),'retakes')
    if out:
        write(out/'Rivalry.csv',records)
        write(out/'RivalPasses.csv',events)


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('root',nargs='?',type=Path,default=Path('.work/logs/duels'))
    p.add_argument('--out',type=Path)
    opts=p.parse_args()
    main(opts.root,opts.out)
