"""Mac ringbench report. Supply one completed run for a smoke test or
two directories from the same player, first reference then normal:
  export SIMGT_BENCH_VENUES=SP,NN,SZ,NG,FJ,NE,RB,TK SIMGT_BENCH_FRAMES=240
  export SIMGT_BENCH_FRAMESHOT=1 SIMGT_BUILD=/path/to/SimGT.app
  SIMGT_BENCH_REFERENCE=1 Tests/player ringbench 1920
  SIMGT_BENCH_REFERENCE=0 Tests/player ringbench 1920
  .work/py Tests/RingBench.py before after --csv .work/paired.csv

Run with no venue override to check all 16. The reference requests every
driver's entire speed table. All angles, lights, shadows, materials and
physical clock steps remain active. FPS and 1% low use wall time, never
Unity's delayed GPU timestamps. Screenshots follow the timing intervals.
"""
import argparse
import re
from pathlib import Path

import numpy as np

import FrameBudget as fb

def read(folder):
    tag,size,groups=fb.source(folder,True)
    log=(folder/'player.log').read_text()
    assert tag=='ringbench' and size=='1920x1080'
    hardware=re.search(r'^RING hardware (.*)$',log,re.M).group(1)
    cars=dict(re.findall(r'^RING cars (\S+) (\S+)',log,re.M))
    assert len(set(cars.values()))==1 and len(next(iter(cars.values())).split(','))==8
    ref=set(re.findall(r'^RING pacing \S+ reference=(\w+)',log,re.M))
    assert len(ref)==1,(folder,'ambiguous pace setting')
    assert set(groups)=={c+'-'+s for c in cars for s in ('Grid','Fast','Turns')}
    report={}; poses={}; models={}
    for code in cars:
        rows=[];sensor=[];tris=[];passes=[];running=[]
        for section in ('Grid','Fast','Turns'):
            name=code+'-'+section
            clock,loads=groups[name]
            render=fb.read(folder/(name+'-render.csv'))
            check=re.search(r'^RING frame '+name+r' (.*)$',log,re.M).group(1).split()
            assert len(render)==len(clock)==int(next(x[6:] for x in check if x.startswith('count=')))
            assert {'canvas=1920x1080','scaled=1920x1080','resolved=1920x1080','msaa=4','temporal=True'}<=set(check)
            assert np.max(np.abs(np.diff(fb.values(clock,'time_s'))-1/60))<.0002,(folder,name)
            path=folder/(name+'-cpu.csv')
            if path.is_file():
                cpu=fb.read(path)
                assert len(cpu)==len(clock)
                running.extend(fb.values(cpu,'main_running_ns')/1e6)
                for i,(v,r) in enumerate(zip(cpu,clock)):
                    if float(r['frame_ms'])<=33:continue
                    # Delayed Metal counters help attribution but do not
                    # identify a single wall frame as a GPU stall.
                    delayed=clock[i:i+7]
                    gpu=max(fb.values(delayed,'gpu_ms'))
                    present=max(fb.values(delayed,'present_wait_ms'))
                    busy=int(v['main_running_ns'])*1e-6
                    prev=clock[max(0,i-1)]
                    print(f"{folder.name} {name} #{i+1} {r['station_m']}m {r['frame_ms']} ms"
                          f" main thread CPU {busy:.2f} ms  next 7 max GPU {gpu:.2f} ms"
                          f" present {present:.2f} ms  audio changes {r['audio_events']}"
                          f" active/visible {prev['active']}/{prev['visible']} -> {r['active']}/{r['visible']}"
                          f" input+sim {r['input_sim_ms']} ms  after primary {r['after_primary_ms']} ms")
            poses[name]=np.stack([fb.values(clock,'station_m'),*[fb.values(render,k) for k in
                            ('eye_x','eye_y','eye_z','fov','time_s')]],axis=1)
            models[name]=tuple(v['actor_lods_hex'] for v in render)
            tris.extend(fb.values(render,'triangles'));passes.extend(fb.values(render,'setpass'))
            rows.extend(clock);sensor.extend(loads)
        b=fb.stats(rows,sensor)
        # The daylight sprint schedules a refresh for driver id on
        # (tick + 52 * id) % 960 == 1. Four physical ticks end at the
        # timestamp of each displayed frame. Separate these frames from
        # unrelated stalls instead of judging only mean throughput.
        refresh=[r for r in rows if any(
            (round(240*float(r['time_s']))+52*i-1)%960<4 for i in range(8))]
        b['planned_frames']=len(refresh)
        b['plan_input_med']=round(float(np.median(fb.values(refresh,'input_sim_ms'))),3) if refresh else ''
        b['plan_wall_med']=round(float(np.median(fb.values(refresh,'frame_ms'))),3) if refresh else ''
        b['plan_gt25']=int(np.sum(fb.values(refresh,'frame_ms')>25))
        b['input_sim_peak']=max(fb.values(rows,'input_sim_ms'))
        b['sim_gt3']=int(np.sum(fb.values(rows,'input_sim_ms')>3))
        for threshold in (33,50,100):
            b['gt'+str(threshold)]=int(np.sum(fb.values(rows,'frame_ms')>threshold))
        b['main_running']=round(float(np.mean(running)),3) if running else ''
        b['running_p99']=round(float(fb.quantile(running,.99)),3) if running else ''
        if (folder/'before.csv').is_file():
            b['device_before']=round(float(np.mean(fb.values(fb.read(folder/'before.csv'),'device_pct'))),2)
        else:b['device_before']=''
        b.update(tris=int(np.mean(tris)),setpass=round(float(np.mean(passes)),1))
        report[code]=b
    return hardware,next(iter(cars.values())),ref.pop()=='True',poses,models,report

def pair(a,b):
    before,roster,reference,x,lods,base=read(a)
    after,cars,optimized_off,y,other,tuned=read(b)
    assert before==after and roster==cars and x.keys()==y.keys()
    assert reference and not optimized_off,'Expected full map first, on-demand map second'
    print(before,roster)
    results=[]
    for c in base:
        p,q=base[c],tuned[c]
        assert p['frames']==q['frames']
        if any(abs(p[k]-q[k])>.05 for k in ('active','visible')):
            print(f"{c} window conditions differ. Treat overall throughput as observational.")
        deltas=[];pixels=[]
        for k in x:
            if not k.startswith(c+'-'):continue
            assert lods[k]==other[k],(k,'vehicle LOD changed')
            deltas.append(np.max(np.abs(y[k]-x[k]),axis=0))
            if (a/(k+'.png')).is_file() or (b/(k+'.png')).is_file():
                from PIL import Image
                u,v=(np.array(Image.open(d/(k+'.png')).convert('RGB'),dtype=np.float32) for d in (a,b))
                assert u.shape==v.shape==(1080,1920,3)
                pixels.append(np.mean((u-v)**2))
        diff=np.max(deltas,axis=0)
        assert np.all(diff<=.002),(c,'Travel or view changed',diff)
        gain=100*(q['fps']/p['fps']-1)
        stats=dict(route=c,frames=p['frames'],gain_pct=round(gain,2),max_pose_delta=round(float(max(diff)),4),
            image_rmse=round(float(np.sqrt(np.mean(pixels))),4) if pixels else '')
        keys=('fps','p99','low1','p50','peak','gt16_67_pct','gt25','gt33','gt50','gt100',
              'input_sim_ms_p99','input_sim_peak','sim_gt3','planned_frames','plan_input_med',
              'plan_wall_med','plan_gt25','running_p99','tris','setpass',
              'gpu_ms','main_ms','main_running','present_wait_ms','device_before','device_pct',
              'external_cpu_estimate','thermals_peak','visible','active','audio_events','gt25_at_gc')
        for key in keys:
            stats[key+'_base']=p[key];stats[key+'_final']=q[key]
        results.append(stats)
        print(f"{c}: {p['fps']:5.2f} to {q['fps']:5.2f} fps ({gain:+.1f}%)  "
              f"P99 {p['p99']:.2f} to {q['p99']:.2f} ms  "
              f"1% low {p['low1']:.2f} to {q['low1']:.2f}  "
              f"above 33/50/100 ms {p['gt33']}/{p['gt50']}/{p['gt100']} to "
              f"{q['gt33']}/{q['gt50']}/{q['gt100']}  "
              f"AI+input P99 {p['input_sim_ms_p99']:.2f} to {q['input_sim_ms_p99']:.2f}  "
              f"RMSE {stats['image_rmse']}")
    return results

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('reference',type=Path);parser.add_argument('optimized',type=Path,nargs='?')
    parser.add_argument('--csv',type=Path)
    args=parser.parse_args()
    if args.optimized:
        rows=pair(args.reference,args.optimized)
    else:
        hardware,cars,ref,_,_,d=read(args.reference)
        print(hardware,cars,'complete table' if ref else 'on demand')
        rows=[dict(route=k,**r) for k,r in d.items()]
        for r in rows:
            print("{route} {fps:.2f} fps  P99 {p99:.2f} ms  1% low {low1:.2f}  "
                  "peak {peak:.2f} ms  above 33/50/100 ms {gt33}/{gt50}/{gt100}".format(**r))
    fb.write(args.csv,rows)
