"""Uncapped matched replays, live runs, and isolated pass-cost diagnostics.

Each measured frame remains in the wall-clock distribution, including stalls.
'low1' is 1000 / mean(slowest ceil(N/100) frame times). Device timestamps
can span more than one displayed frame. Never add them to CPU or wall time.
Only compare full-pipeline captures, not interventions in passbudget/wetbudget.
"""
import argparse
import csv
from pathlib import Path
import re
import numpy as np

VIEW_SEGMENTS=('poses_ms','scene_ms','camera_ms','sky_ms','lamps_ms','probe_ms',
               'rear_ms','floor_ms','rays_ms','effects_ms')
CAMERA_SEGMENTS=('primary_ms','after_primary_ms')
TRIALS={'skinsplit':('Shell','Tuned'),'beamsplit':('Facing','Both'),
        'capturesplit':('Probe','Both')}
ISOLATES={'passbudget':30,'wetbudget':42}


def read(path):
    with path.open() as f:
        return list(csv.DictReader(f))


def write(path,rows):
    if not path:return
    with path.open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=rows[0])
        w.writeheader();w.writerows(rows)


def values(data,name):
    return np.array([float(q[name]) for q in data if q.get(name)])


def quantile(a,q):
    return np.sort(a)[min(len(a)-1,int(q*len(a)))]


def stats(samples,sensors):
    wall=values(samples,'frame_ms')
    assert len(wall)>0 and np.isfinite(wall).all() and wall.min()>0
    k=(len(wall)+99)//100
    completed=list({v['timing_id']:v for v in samples if v.get('timing_id','0')!='0'}.values())
    over=wall>25.
    node=0;longest=0;gcs=0;atgc=0;previous=None
    for r,slow in zip(samples,over):
        if previous and r['section']==previous['section']:
            delta=int(r['gc_count'])-int(previous['gc_count'])
            gcs+=max(0,delta)
            atgc+=int(slow and delta>0)
        else:node=0
        previous=r
        node=node+1 if slow else 0;longest=max(longest,node)
    data=dict(frames=len(wall),fps=1000/wall.mean(),low1=1000/np.mean(np.sort(wall)[-k:]),
              mean=wall.mean(),p50=quantile(wall,.50),p95=quantile(wall,.95),
              p99=quantile(wall,.99),peak=wall.max(),
              gt16_67_pct=100*(wall>1000/60).mean(),gt18_33_pct=100*(wall>1100/60).mean(),
              gt25_pct=100*over.mean(),gt33_33_pct=100*(wall>1000/30).mean(),
              gt25=int(over.sum()),longest_gt25=longest,gc=gcs,gt25_at_gc=atgc)
    for src,fields in [(samples,('input_sim_ms','view_ms','pacing_ms','before_update_ms','after_update_ms','focus','active','visible')),
                        (completed,('main_ms','render_ms','present_wait_ms','gpu_ms')),
                        (sensors,('device_pct','renderer_pct','tiler_pct','player_cpu_pct',
                                  'external_cpu_estimate','thermals','low_power','asleep'))]:
        for name in fields:
            a=values(src,name)
            if name in ('gpu_ms','device_pct','renderer_pct','tiler_pct'):a=a[a>=0]
            data[name]=np.mean(a) if a.size else ''
            if name.endswith('_ms') or name=='external_cpu_estimate':
                data[name+'_p99']=quantile(a,.99) if a.size else ''
            if name in ('thermals','asleep','low_power'):data[name+'_peak']=max(a,default='')
    for name in ('audio_events','device_changed','clip_rebuilt'):
        a=values(samples,name)
        data[name]=int(a.sum()) if a.size else ''
    for name in ('drive_reopen_ms','music_restore_ms'):
        a=values(samples,name)
        data[name+'_peak']=a.max() if a.size else ''
    data.update(device_sample_count=len(completed),sensor_sample_count=len(sensors))
    return {k:round(float(x),4) if isinstance(x,(float,np.floating)) else x for k,x in data.items()}


def source(path,check):
    output=(path/'player.log').read_text()
    suite,width,height=re.search(r'^CHECK (\w+) (\d+)x(\d+)',output,re.M).groups()
    kind=suite.removeprefix('hdr-')
    if kind=='native':
        # This suite enters full screen after logging the launch window.
        # Its measured camera dimensions must match the *new* surface.
        display=re.search(r'^DISPLAY (\d+)x(\d+) full=True',output,re.M)
        assert display,'No verified full-screen surface'
        width,height=display.groups()
        panel=re.search(r'^MONITOR (\d+)x(\d+)',output,re.M)
        if check:assert panel and panel.groups()==(width,height),'Output differs from native panel'
    if check:
        assert 'CHECK DRAINED 0' in output and 'CHECK FAIL' not in output,path
        if kind in ('matched','matchfast','track60'):
            assert 'quality 3' in output and 'maximum 8 cars' in output
    load=read(path/'load.csv') if (path/'load.csv').exists() else []
    sections={}
    for key,w,h,n in re.findall(r'^RATE (\S+) (\d+)x(\d+) (\d+) frames ',output,re.M):
        assert key not in sections and (w,h)==(width,height)
        rows=read(path/(key+'.csv'))
        assert len(rows)==int(n)
        for i,r in enumerate(rows,1):
            r['section']=key
            r['local_index']=i
        if check and kind in ('matched','matchfast',*ISOLATES,*TRIALS):
            assert len(rows)==dict(matched=360,matchfast=192).get(kind,108)
            assert np.max(np.abs(np.diff(values(rows,'time_s'))-1/60))<.0002,(path,key)
        t=values(rows,'unix_ms')
        # Each host reading covers approximately the previous half second.
        # Use its midpoint to avoid including most of a subsequent load.
        period=[r for r in load if t[0]<=float(r['unix'])*1000-250<=t[-1]]
        sections[key]=(rows,period)
    if check and kind in ('matched','track60','matchfast',*ISOLATES,*TRIALS):
        assert len(sections)==dict(matched=15,track60=10,matchfast=3,**ISOLATES).get(kind,21)
    assert sections,path
    return suite,width+'x'+height,sections


def process(path,check):
    suite,pixels,sections=source(path,check)
    result=[]
    if not suite.endswith((*ISOLATES,*TRIALS)):
        sections=dict(sections,Total=([r for a,_ in sections.values() for r in a],
                                      [r for _,b in sections.values() for r in b]))
    for name,(frames,sensors) in sections.items():
        row=dict(run=path.parent.name,suite=suite,resolution=pixels,section=name,**stats(frames,sensors))
        result.append(row)
    return result


def targets(path,check):
    """Keep every displayed frame. A 60-frame rolling rate distinguishes
    sustained load from a single missed deadline. Never join camera cuts."""
    suite,pixels,sections=source(path,check)
    kind=suite.removeprefix('hdr-')
    assert kind in ('matched','matchfast','track60','native','limit','rates')
    groups={
        'All':lambda k:True,
        'Studio':lambda k:k=='Studio',
        'Drive':lambda k:k!='Studio' and not groups['Trackside'](k),
        'Chase':lambda k:k.endswith(('-Chase','-drive','-chase')),
        'Cockpit':lambda k:k.endswith(('-Cockpit','-driver','-cabin')),
        'Close':lambda k:k.endswith('-close'),
        'Trackside':lambda k:k.endswith(('-Trackside','-replay')),
        'Dry':lambda k:k!='Studio' and not groups['Wet'](k),
        'Wet':lambda k:'-rain-' in k or '-wet-' in k or k.startswith('Rain-'),
        'WetDrive':lambda k:groups['Wet'](k) and groups['Drive'](k),
        'DryDrive':lambda k:groups['Dry'](k) and groups['Drive'](k),
    }
    for group,include in groups.items():
        chosen={key:q for key,q in sections.items() if include(key)}
        if not chosen:continue
        joined=[q for rows,_ in chosen.values() for q in rows]
        data=stats(joined,[r for _,batch in chosen.values() for r in batch])
        windows={}
        for key,(samples,_) in chosen.items():
            t=np.r_[0.,np.cumsum(values(samples,'frame_ms'))]
            assert len(t)>60
            windows[key]=60000/(t[60:]-t[:-60])
        worst=min(windows,key=lambda k:windows[k].min())
        rolling=np.concatenate(list(windows.values()))
        wall=values(joined,'frame_ms')
        pacing=values(joined,'pacing_ms')
        assert len(pacing)==len(wall)
        keys=('frames','fps','low1','p95','p99','peak','gt18_33_pct','gt25','longest_gt25',
              'visible','active','external_cpu_estimate','device_pct','thermals_peak')
        yield dict(run=path.parent.name,suite=suite,pixels=pixels,group=group,**{k:data[k] for k in keys},
                   mean_pacer_ms=round(float(pacing.mean()),4),
                   p95_excluding_pacer_ms=round(float(quantile(wall-pacing,.95)),3),
                   windows=len(rolling),below55_pct=round(100*(rolling<55.).mean(),3),
                   slowest60_fps=round(float(rolling.min()),3),section=worst,
                   start_frame=int(np.argmin(windows[worst]))+1)


def align(a,b):
    assert len(a)==len(b)
    for k,eps in [('time_s',.0002),('station_m',.05)]:
        error=np.max(abs(values(a,k)-values(b,k)))
        assert error<=eps,(k,error,a[0]['section'],b[0]['section'])


def isolates(path,check):
    suite,pixels,data=source(path,check)
    assert suite.endswith(tuple(ISOLATES))
    wet=suite.endswith('wetbudget')
    if wet:
        audit={r[0]:[int(v) for v in r[1:]] for r in re.findall(
            r'^WETCULL (\S+) (\d+) (\d+) (\d+) (\d+) (\d+) (\d+)',(path/'player.log').read_text(),re.M)}
        if check:assert audit.keys()==data.keys()
        cameras=('primary','probe','floor','rear','left','right')
        muted={'FreezeProbe':(1,),'FreezeFloor':(2,),'FreezeRear':(3,4,5),'FreezeSide':(4,5)}
    for label,(samples,sensor) in data.items():
        key,index,mode=label.split('-')
        if mode=='Full':continue
        idx=int(index);start=idx-idx%4
        left=data[f'{key}-{start:02d}-Full'][0]
        right=data[f'{key}-{start+4:02d}-Full'][0]
        if check:align(left,samples);align(right,samples)
        a,x,b=[values(q,'frame_ms') for q in (left,samples,right)]
        base=a+(b-a)*(idx-start)/4.
        row=dict(track=key,excluded=mode,samples=len(x),full_ms=round(base.mean(),3),
                 bypass_ms=round(x.mean(),3),estimate_ms=round((base-x).mean(),3),
                 baseline_drift_ms=round(b.mean()-a.mean(),3),
                 frame_median_delta=round(np.median(base-x),3))
        if wet:
            bins=(base-x).reshape(-1,12).mean(axis=1)
            n=audit[label]
            counts=audit[f'{key}-{start:02d}-Full']
            if check:
                assert abs(n[0]-len(samples))<=1,(label,n)
                assert all(n[i]==0 for i in muted.get(mode,())),(label,n)
            row.update(wins12=int((bins>0).sum()),bins12=len(bins),median12_ms=round(float(np.median(bins)),3),
                       peak_full_ms=round(float(max(a.max(),b.max())),3),peak_test_ms=round(float(x.max()),3))
            for j,cam in enumerate(cameras):
                row['full_'+cam+'_culls']=counts[j]
                row['test_'+cam+'_culls']=n[j]
            # C# duration includes render-thread back pressure and wait time.
            # These figures do not estimate exclusive GPU execution time.
            for stage in ('view_ms','probe_ms','rear_ms','floor_ms','rays_ms','effects_ms','visible','active'):
                m,o,r=[values(rows,stage).mean() for rows in (left,samples,right)]
                row['delta_'+stage]=round(float((m-o)+(r-m)*(idx-start)/4.),4)
        yield row


def repeated_load(path,manifest,check):
    """The second visit must be able to reuse the first upload, including
    any original CPU-readable dependencies such as leaf anchors."""
    output=(path/'player.log').read_text()
    if check:
        assert 'CHECK DRAINED 0' in output and 'CHECK FAIL' not in output
    entries={}
    pattern=r'^CHECK PASS SCENECACHE (\w+) visit (\d+) groups (\d+) faces (\d+) cpu (\d+)'
    for track,visit,groups,faces,cpu in re.findall(pattern,output,re.M):
        sequence=entries.setdefault(track,[])
        assert int(visit)==len(sequence)+1
        sequence.append(dict(groups=int(groups),faces=int(faces),readable_groups=int(cpu)))
    model={r['track']:r for r in read(manifest)} if manifest else {}
    if model:assert model.keys()==entries.keys()
    if check:assert len(entries)==13
    for name,runs in entries.items():
        assert len(runs)==2 and runs[0]==runs[1],name
        if model:
            assert int(model[name]['triangles'])==runs[0]['faces'],name
            assert int(model[name]['parts_after'])==runs[0]['groups'],name
        yield dict(track=name,visits=len(runs),**runs[0])


def ledger(path,prior,manifest,check):
    def parse(folder):
        output=(folder/'player.log').read_text()
        _,_,sections=source(folder,check)
        resident={key:int(mib) for key,mib in re.findall(r'^SCREEN (\S+) .*graphics (\d+) MiB',output,re.M)}
        fields='groups narrow faces vertices bytes readable groups_in_view faces_in_view'.split()
        result={}
        for row in output.splitlines():
            if not row.startswith('LEDGER '):continue
            _,name,track,*numbers=row.split()
            assert len(numbers)==len(fields) and name not in result
            result[name]=dict(track=track,**dict(zip(fields,map(int,numbers))),unity_allocated_mib=resident.get(name,0))
        assert set(result)==set(sections),folder
        return result
    old=parse(prior) if prior else None
    packs={a['track']:a for a in read(manifest)} if manifest else {}
    for name,row in parse(path).items():
        if packs:
            entry=packs[row['track']]
            for key,column in dict(groups='parts_after',narrow='short_index_parts',faces='triangles',
                                   vertices='new_vertices',bytes='new_bytes',readable='cpu_retained_bytes').items():
                assert row[key]==int(entry[column]),(name,key,row[key],entry[column])
        if old:
            previous=old[name]
            assert previous['track']==row['track'] and previous['faces']==row['faces'],name
            for key in ('groups_in_view','faces_in_view','bytes','readable','unity_allocated_mib'):
                row['old_'+key]=previous[key]
                row[key+'_pct_change']=round(100*(row[key]/previous[key]-1),3) if previous[key] else ''
        yield dict(section=name,**row)


def cadence(path,check):
    """Diagnostic for recurring stalls. A 1.13 s sweep at 60 Hz reaches
    the final strip at frame 67, then waits 21 frames before the next sweep.
    This is phase-agnostic. GPU completions can arrive several frames late."""
    suite,pixels,sections=source(path,check)
    assert suite.endswith('matched')
    for name,(samples,sensors) in sections.items():
        wall=values(samples,'frame_ms')
        adjacent=wall[:len(wall)//88*88].reshape(-1,88)
        block=adjacent.reshape(len(adjacent),11,8).mean(axis=2)
        # Remove scene changes slower than one sweep for this diagnostic,
        # leaving the reported percentiles and observed spikes untouched.
        residual=block-block.mean(axis=1,keepdims=True)
        phase=residual.mean(axis=0)
        phase_corr=np.corrcoef(residual)
        repeated=np.mean(phase_corr[np.triu_indices(len(residual),1)])
        peak=phase.argmax()
        cpu=values(samples,'view_ms')+values(samples,'input_sim_ms')
        stalled=wall>25.
        yield dict(section=name,frames=len(wall),gt25=int(stalled.sum()),
                   slow_and_logic_over8=int((stalled&(cpu>8)).sum()),
                   present_p99=round(quantile(values(samples,'present_wait_ms'),.99),3),
                   odd_even_delta=round(wall[::2].mean()-wall[1::2].mean(),3),
                   phase_gap=round(np.ptp(phase),3),peak_start=int(8*peak),
                   peak_above_mean=round(phase[peak],3),phase_corr=round(repeated,3))


def segments(path,check):
    """Summarize CPU callback boundaries, including time waiting on Metal.
    The primary camera submitted the previous frame. Both of its intervals
    fall inside before_update_ms and should never be added to the wall time."""
    _,_,sections=source(path,check)
    complete=[]
    for frames,_ in sections.values():
        complete.extend(frames)
    for section,(frames,_) in (*sections.items(),('Total',(complete,[]))):
        assert VIEW_SEGMENTS[0] in frames[0],'This player predates the per-pass CPU trace'
        if check:
            error=values(frames,'view_ms')-sum(values(frames,k) for k in VIEW_SEGMENTS)
            assert np.max(abs(error))<.006,(section,'view_ms',np.max(abs(error)))
            outside=('before_update_ms','input_sim_ms','view_ms','after_update_ms')
            error=values(frames,'frame_ms')-sum(values(frames,k) for k in outside)
            assert np.max(abs(error))<.003,(section,'frame_ms',np.max(abs(error)))
            primary,post=(values(frames,k) for k in CAMERA_SEGMENTS)
            assert np.array_equal(primary<0,post<0)
            assert np.max(primary+post-values(frames,'before_update_ms'))<.002
        for stage in ('before_update_ms',*CAMERA_SEGMENTS,'input_sim_ms','view_ms',*VIEW_SEGMENTS,'after_update_ms'):
            data=values(frames,stage)
            valid=np.flatnonzero(data>=0)
            if not len(valid):continue
            peak=int(valid[np.argmax(data[valid])])
            values_ms=data[valid]
            yield dict(section=section,stage=stage,samples=len(valid),mean=round(values_ms.mean(),4),
                       p95=quantile(values_ms,.95),p99=quantile(values_ms,.99),peak=data[peak],
                       peak_section=frames[peak]['section'],peak_frame=frames[peak]['local_index'])


def events(path,check,threshold):
    """Join a wall-clock spike with the most likely delayed Unity timing.
    The lag is estimated per section and is approximate, especially if the
    frame timing manager dropped a completion. Raw times remain untouched."""
    _,_,sections=source(path,check)
    loads=read(path/'load.csv') if (path/'load.csv').exists() else []
    intervals=[]
    for sensor in loads:
        end=float(sensor['unix'])
        start=max(end-1.,intervals[-1][1]) if intervals else end-.5
        intervals.append((start,end,sensor))
    for name,(samples,_) in sections.items():
        wall=values(samples,'frame_ms')
        unity=values(samples,'unity_cpu_ms')
        if len(unity)!=len(wall):continue
        errors=[np.median(abs(wall[:len(wall)-q]-unity[q:])) for q in range(min(12,len(wall)//3))]
        lag=int(np.argmin(errors))
        median=np.median(wall)
        for i,row in enumerate(samples):
            if wall[i]<=threshold and not int(row.get('audio_events',0)) and not float(row.get('music_restore_ms',0)):
                continue
            # A missed presentation can shift the timing queue for one frame.
            # Refine only a gross mismatch on an isolated stall. Verify the
            # neighbouring CPU duration against two consecutive Metal frame
            # timestamps (ns). A normal section still uses its median lag.
            fitted=lag
            if (wall[i]>max(35.,median*1.8) and i+lag<len(samples)
                    and abs(wall[i]-unity[i+lag])>.4*wall[i]):
                for delta in (-1,1):
                    j=i+lag+delta
                    if lag+delta<0 or j+1>=len(samples):continue
                    step=(int(samples[j+1]['timing_id'])-int(samples[j]['timing_id']))*1.e-6
                    if (abs(step-unity[j])<.05 and abs(wall[i]-unity[j])<.2*wall[i]
                            and abs(wall[i]-unity[j])<abs(wall[i]-unity[i+fitted])):
                        fitted=lag+delta
            delayed=samples[i+fitted] if i+fitted<len(samples) else {}
            delta=abs(wall[i]-unity[i+fitted]) if delayed else None
            item=dict(section=name,frame=i+1,station_m=row['station_m'],frame_ms=wall[i],
                      lag=lag,lag_fit_ms=round(errors[lag],3),fitted_lag=fitted,
                      lag_error_ms=round(delta,3) if delayed else '',
                      timing_aligned=int(delta is not None and delta<=.2*wall[i]),
                      previous_visible=samples[i-1].get('visible','') if i else '')
            item['gc_delta']=int(row['gc_count'])-int(samples[i-1]['gc_count']) if i else ''
            # Surrounding half-second system counters provide context only.
            # They are not measurements of this individual frame.
            hi=float(row['unix_ms'])*.001
            lo=hi-wall[i]*.001
            host=[(min(b,hi)-max(a,lo),r) for a,b,r in intervals if a<hi and b>lo]
            item['host_samples']=len(host)
            for key in ('external_cpu_estimate','player_cpu_pct','device_pct','thermals','low_power','asleep'):
                valid=[(dt,float(r[key])) for dt,r in host if r.get(key) and float(r[key])>=0]
                total=sum(dt for dt,_ in valid)
                if key in ('thermals','low_power','asleep'):
                    item['host_'+key]=max((x for _,x in valid),default='')
                else:item['host_'+key]=round(sum(dt*x for dt,x in valid)/total,3) if total>0 else ''
            for key in ('unity_cpu_ms','main_ms','render_ms','present_wait_ms','gpu_ms'):
                item[key]=delayed.get(key,'')
            for key in ('focus','active','visible','pacing_ms','before_update_ms','input_sim_ms','view_ms','after_update_ms',
                        *CAMERA_SEGMENTS,*VIEW_SEGMENTS,
                        'gc_count','audio_events','device_changed','output_hz','clip_rebuilt',
                        'audio_offset_ms','drive_reopen_ms','music_restore_ms'):
                item[key]=row.get(key,'')
            yield item


def difference(first,second,pixels):
    from PIL import Image
    def rgb(file):
        with Image.open(file) as f:
            assert '%dx%d'%f.size==pixels
            return np.asarray(f.convert('RGB'),dtype=np.int16)
    diff=abs(rgb(first)-rgb(second));peak=diff.max(axis=2)
    return dict(mae=round(float(diff.mean()),5),p99_channel=np.percentile(peak,99),
                max_channel=peak.max(),over4_pct=round(100*(peak>4).mean(),5),
                over16_pct=round(100*(peak>16).mean(),5))


def movement(path,old,new):
    from PIL import Image
    def movie(key):
        layers=[]
        for i in range(4):
            with Image.open(path/(key+f'-move{i}.png')) as image:
                q=np.asarray(image.convert('RGB'),dtype='f')
                layers.append(q[:,:,0]*.2126+q[:,:,1]*.7152+q[:,:,2]*.0722)
        return np.stack(layers)
    a,b=movie(old),movie(new)
    delta=b-a
    shadows=a<38
    return dict(move_luma=round(float(delta.mean()),5),
                move_mae=round(float(abs(delta).mean()),5),
                dark_mae=round(float(abs(delta[shadows]).mean()),5) if np.any(shadows) else '',
                temporal_mae=round(float(abs(np.diff(delta,axis=0)).mean()),5),
                old_t_rms=round(float(np.sqrt((np.diff(a,axis=0)**2).mean())),5),
                new_t_rms=round(float(np.sqrt((np.diff(b,axis=0)**2).mean())),5))


def surfaces(path,check,images):
    suite,pixels,data=source(path,check)
    candidate_a,candidate_b=TRIALS[suite.removeprefix('hdr-')]
    recipe=('Legacy',candidate_a,candidate_b,'Legacy',candidate_b,candidate_a,'Legacy')
    for venue in ('TK','SP','FJ'):
        names=[f'{venue}-{i:02d}-{mode}' for i,mode in enumerate(recipe)]
        samples=[data[key][0] for key in names]
        if check:
            for other in samples[1:]:align(samples[0],other)
        frames=np.array([values(q,'frame_ms') for q in samples])
        for mode,i,j in [(candidate_a,1,5),(candidate_b,2,4),('Repeat',6,6)]:
            def baseline(index,series):
                a=0 if index<3 else 3
                if index==6:return series[0]
                return series[a]+(series[a+3]-series[a])*((index-a)/3)
            reference=np.stack((baseline(i,frames),baseline(j,frames)))
            candidate=frames[[i,j]]
            normal=reference.mean();test=candidate.mean()
            # Twelve-frame windows retain all samples and both alternating
            # probe phases. This is a consistency diagnostic, not an
            # independence assumption or a statistical confidence interval.
            saved=reference-candidate
            windows=saved.reshape(2,-1,12).mean(axis=-1)
            item=dict(venue=venue,mode=mode,reference_ms=round(normal,4),observed_ms=round(test,4),
                      saved_ms=round(normal-test,4),fps_change_pct=round(100*(normal/test-1),3),
                      forward_ms=round(saved[0].mean(),4),reverse_ms=round(saved[1].mean(),4),
                      faster_pct=round(100*(windows>0).mean(),2),median_saved_ms=round(np.median(windows),4),
                      max_observed_ms=round(float(candidate.max()),3),
                      visible_pct=round(50*sum(values(samples[k],'visible').mean() for k in (i,j)),2),
                      active_pct=round(50*sum(values(samples[k],'active').mean() for k in (i,j)),2),
                      control_audio_events=sum(int(r.get('audio_events',0)) for k in (0,3,6) for r in samples[k]),
                      tested_audio_events=sum(int(r.get('audio_events',0)) for k in {i,j} for r in samples[k]))
            for src in ('external_cpu_estimate','device_pct','thermals'):
                load=values([r for k in {i,j} for r in data[names[k]][1]],src)
                item[src]=round(float(load.mean()),3) if len(load) else ''
            for field in ('probe_ms','rear_ms','view_ms','main_ms','render_ms','present_wait_ms'):
                if field not in samples[0][0]:continue
                costs=np.array([values(rows,field).mean() for rows in samples])
                reference=.5*(baseline(i,costs)+baseline(j,costs))
                actual=.5*(costs[i]+costs[j])
                item['delta_'+field]=round(actual-reference,5)
            if images:
                item.update(difference(path/(names[0]+'.png'),path/(names[i]+'.png'),pixels))
                item.update(movement(path,names[0],names[i]))
            yield item


def resolutions(a,b,check):
    """Compare two pixel counts on the same replay, independently of build deltas."""
    sa,pa,low=source(a,check);sb,pb,high=source(b,check)
    assert sa==sb and sa.removeprefix('hdr-')=='matched'
    assert (pa,pb)==('1920x1080','2560x1440'),(pa,pb)
    assert tuple(low)==tuple(high) and len(low)==15
    def setup(folder):
        output=(folder/'player.log').read_text()
        host=re.search(r'^CHECK \w+ \d+x\d+ (.*)$',output,re.M)[1]
        controls=tuple(re.findall(r'^(?:PACING panel|READY Sprint) .*$',output,re.M))
        inventory={row.split()[1]:row.split()[2:9] for row in output.splitlines() if row.startswith('LEDGER ')}
        assert len(controls)==6 and 'requested -1 quality 3' in controls[0]
        assert inventory.keys()==low.keys()
        return host,controls,inventory
    if check:assert setup(a)==setup(b),'host, run settings or scene geometry changed'
    for name in low:align(low[name][0],high[name][0])
    for data in (low,high):
        data['Total']=([r for rows,_ in data.values() for r in rows],[r for _,batch in data.values() for r in batch])
    for name in low:
        c,d=stats(*low[name]),stats(*high[name])
        row=dict(section=name,frames=c['frames'],added_ms=round(d['mean']-c['mean'],4))
        for key in ('fps','low1','p95','p99','peak','gt18_33_pct','gt25','longest_gt25',
                    'visible','active','device_pct','external_cpu_estimate','thermals_peak','audio_events'):
            row['p1080_'+key]=c[key];row['p1440_'+key]=d[key]
        yield row


def compare(a,b,check,images):
    sa,pa,old=source(a,check);sb,pb,new=source(b,check)
    assert sa==sb and pa==pb and set(old)==set(new) and sa.removeprefix('hdr-') in ('matched','matchfast')
    first=process(a,check);second=process(b,check)
    for p,q in zip(first,second):
        name=p['section']
        assert name==q['section']
        row=dict(section=name,resolution=pa,first=p['run'],second=q['run'],
                 fps_change_pct=round(100*(q['fps']/p['fps']-1),3),ms_saved=round(p['mean']-q['mean'],4))
        for field in ('fps','low1','p95','p99','peak','gt25_pct','device_pct','external_cpu_estimate',
                      'thermals_peak','main_ms','render_ms','present_wait_ms','visible','active'):
            row['old_'+field]=p[field];row['new_'+field]=q[field]
        if name!='Total':align(old[name][0],new[name][0])
        if images:
            if name=='Total':row.update(mae='',p99_channel='',max_channel='',over4_pct='',over16_pct='')
            else:row.update(difference(a/(name+'.png'),b/(name+'.png'),pa))
        yield row


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('folder',type=Path)
    cli.add_argument('--prior',type=Path)
    cli.add_argument('--images',action='store_true')
    cli.add_argument('--isolate',action='store_true')
    cli.add_argument('--cadence',action='store_true',help='Check stalls against alternating probes and 88-step sky sweeps')
    cli.add_argument('--targets',action='store_true',help='Group by lens and weather and check the slowest 60-frame intervals')
    cli.add_argument('--events',type=float,help='Report stalls over this many milliseconds, plus every audio reconfiguration')
    cli.add_argument('--segments',action='store_true',help='Describe main projection and each CPU view segment')
    cli.add_argument('--surfaces',action='store_true',help='Compare crossover trials of material, beam or capture paths')
    cli.add_argument('--ledger',action='store_true',help='Inspect static track candidates from the main frustum')
    cli.add_argument('--cache',action='store_true',help='Validate repeated track loads against the offline geometry inventory')
    cli.add_argument('--manifest',type=Path,help='Compare the imported track with the exact geometry verifier')
    cli.add_argument('--resolution-pair',type=Path,help='Path to 1080p matched run when checking a 1440p run')
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--out',type=Path)
    a=cli.parse_args()
    if a.resolution_pair:
        rows=list(resolutions(a.resolution_pair,a.folder,a.check))
        keys='section p1080_fps p1440_fps added_ms p1080_low1 p1440_low1 p1080_gt25 p1440_gt25'
    elif a.events is not None:
        rows=list(events(a.folder,a.check,a.events))
        if not rows:print('No matching frames.');raise SystemExit(0)
        keys=' '.join(rows[0])
    elif a.targets:
        rows=list(targets(a.folder,a.check))
        keys='group frames fps low1 p95 p99 peak gt25 slowest60_fps below55_pct section start_frame mean_pacer_ms'
    elif a.segments:
        rows=list(segments(a.folder,a.check));keys=' '.join(rows[0])
    elif a.surfaces:
        rows=list(surfaces(a.folder,a.check,a.images));keys=' '.join(rows[0])
    elif a.cadence:
        rows=list(cadence(a.folder,a.check));keys=' '.join(rows[0])
    elif a.cache:
        rows=list(repeated_load(a.folder,a.manifest,a.check));keys=' '.join(rows[0])
    elif a.ledger:
        rows=list(ledger(a.folder,a.prior,a.manifest,a.check))
        keys='section groups narrow faces vertices bytes readable groups_in_view faces_in_view unity_allocated_mib'
        if a.prior:keys+=' groups_in_view_pct_change faces_in_view_pct_change'
    elif a.prior:
        rows=list(compare(a.prior,a.folder,a.check,a.images))
        keys='section old_fps new_fps fps_change_pct old_low1 new_low1 old_p99 new_p99 old_gt25_pct new_gt25_pct'
        if a.images:keys+=' mae p99_channel over4_pct'
    elif a.isolate:
        rows=list(isolates(a.folder,a.check));keys='track excluded estimate_ms baseline_drift_ms frame_median_delta'
    else:
        rows=process(a.folder,a.check)
        keys='section fps low1 p95 p99 peak gt25_pct gt25 main_ms present_wait_ms device_pct external_cpu_estimate thermals_peak'
    write(a.out,rows)
    print(keys)
    for r in rows:print(*(r[k] for k in keys.split()))
