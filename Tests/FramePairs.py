"""Same-machine ABBA analysis of two complete standalone builds.

Run in the order A1, B1, B2, A2. Keep all original frame times. Additional
60-frame windows are diagnostics about conditions, not independent trials.
GPU figures are whole-system observations. No subtraction or process-level
GPU attribution is possible from the recorded counters.
"""
import argparse
from pathlib import Path
import re
import numpy as np
import FrameBudget as frame

LABELS=('A1','B1','B2','A2')
LAYERS={'ABBA':(0,1,2,3),'Forward':(0,1),'Reverse':(3,2)}
LENGTH=60
FAMILIES=('All','Stable','Front','Back','Covered','CPU10','CPU5','Strict',
          'Balanced','Balanced5','AudioSensitivity')
SENSORS=('external_cpu_estimate','device_pct','thermals','low_power','asleep')


def rounded(value,digits=4):
    return round(float(value),digits) if np.isfinite(value) else ''


def load_context(folder,filename):
    samples=frame.read(folder.parent/filename)
    assert samples,folder
    t=frame.values(samples,'unix')
    gpu=frame.values(samples,'device_pct')
    gpu=gpu[gpu>=0]
    assert len(t)>1 and min(np.diff(t))>0
    summary=dict(samples=len(t),gpu_pct=np.nan,gpu_low=np.nan,gpu_high=np.nan,
                 cpu_pct=frame.values(samples,'cpu_pct').mean(),
                 thermal_peak=frame.values(samples,'thermals').max(),
                 low_power=frame.values(samples,'low_power').max(),
                 asleep=frame.values(samples,'asleep').max())
    if len(gpu):
        summary.update(gpu_pct=gpu.mean(),gpu_low=gpu.min(),gpu_high=gpu.max())
    return t,summary


def presentation(rows):
    states={(int(q['active']),int(q['visible'])) for q in rows}
    if len(states)!=1:return 'Transition'
    active,visible=next(iter(states))
    if min(active,visible)<0:return 'Unknown'
    if not visible:return 'CoveredActive' if active else 'Covered'
    return 'Front' if active else 'Back'


def stats(ms,prefix=''):
    wall=ms.ravel()
    slow=(len(wall)+99)//100
    data=dict(frames=wall.size,fps=1000/wall.mean(),mean_ms=wall.mean(),
              low1=1000/np.sort(wall)[-slow:].mean(),p95=frame.quantile(wall,.95),
              p99=frame.quantile(wall,.99),peak=wall.max(),gt25=int((wall>25).sum()),
              gt25_pct=100*(wall>25).mean())
    return {prefix+k:rounded(v) if isinstance(v,(float,np.floating)) else int(v) for k,v in data.items()}


class Run:
    def __init__(self,folder,label):
        self.label=label
        self.folder=folder
        manifest=folder.parent/'bundle.txt'
        self.version=''
        if manifest.is_file():
            run,self.version,_=manifest.read_text().strip().split(maxsplit=2)
            assert run.startswith(label[0]),(folder,run,label)
        suite,self.pixels,self.sections=frame.source(folder,True)
        assert suite=='matched'
        output=(folder/'player.log').read_text()
        self.configuration=tuple(re.findall(r'^(?:PACING panel|CHECK matched|READY Sprint) .*$',output,re.M))
        assert len(self.configuration)==7 and 'requested -1 quality 3' in self.configuration[1]
        self.assets={}
        for row in output.splitlines():
            if row.startswith('LEDGER '):
                _,key,*data=row.split()
                self.assets[key]=tuple(data[:7])
        assert self.assets.keys()==self.sections.keys()
        self.base,self.before=load_context(folder,'before.csv')
        self.finish,self.after=load_context(folder,'gap.csv')
        load=frame.read(folder/'load.csv')
        # load.csv covers the interval ending at each timestamp. Integrate
        # overlap instead of selecting a possibly unrelated instantaneous
        # sample. Long gaps are left unobserved, never back-filled.
        end=self.end=frame.values(load,'unix')
        assert len(end)>1 and min(np.diff(end))>0
        self.begin=np.maximum(np.r_[end[0]-.5,end[:-1]],end-1.)
        self.metrics={k:np.asarray([float(r[k]) if r.get(k) else np.nan for r in load]) for k in SENSORS}
        self.rows=[q for section,_ in self.sections.values() for q in section]
        self.wall=frame.values(self.rows,'frame_ms')
        self.t=frame.values(self.rows,'unix_ms')*.001
        assert self.wall.size==5400 and min(np.diff(self.t))>0
        assert self.base[-1]<self.t[0] and self.t[-1]<self.finish[0]
        self.windows=[]
        for key,(samples,_) in self.sections.items():
            for start in range(0,len(samples),LENGTH):
                interval=self.measure(key,start,samples[start:start+LENGTH])
                # A one-second presentation wait can occur on the frame
                # following a visibility toggle. Preserve all frames but
                # flag four neighbours on either side for the load filters.
                surround=samples[max(0,start-4):start+LENGTH+4]
                interval['settled']=presentation(surround)==interval['state']
                self.windows.append(interval)

    def measure(self,key,start,rows):
        ms=frame.values(rows,'frame_ms')
        assert len(rows)==LENGTH
        lo=(float(rows[0]['unix_ms'])-ms[0])*.001
        hi=float(rows[-1]['unix_ms'])*.001
        w=np.maximum(0.,np.minimum(self.end,hi)-np.maximum(self.begin,lo))
        cover=float(w.sum()/(hi-lo))
        result=dict(section=key,start=start+1,state=presentation(rows),wall=ms,mid=(lo+hi)*.5,
                    audio_events=sum(int(q.get('audio_events',0)) for q in rows),
                    coverage=cover,mean_ms=ms.mean(),gt25=int((ms>25).sum()))
        for k,data in self.metrics.items():
            valid=(w>0)&np.isfinite(data)&(data>=0)
            if w[valid].sum()<.90*(hi-lo):
                result[k]=np.nan
            elif k in ('thermals','low_power','asleep'):
                result[k]=data[valid].max()
            else:
                result[k]=np.average(data[valid],weights=w[valid])
            if k=='thermals':result['thermal_min']=data[valid].min() if np.any(valid) else np.nan
        return result

    def report(self):
        result=dict(label=self.label,run=self.folder.parent.name,version=self.version,pixels=self.pixels,**stats(self.wall))
        # The raw row uses exactly the same sample policy as FrameBudget.
        # Interval-level context is weighted by overlap in measure().
        raw=frame.stats(self.rows,[r for _,load in self.sections.values() for r in load])
        for k in ('active','visible','focus','main_ms','render_ms','present_wait_ms','gpu_ms',
                  *SENSORS,'thermals_peak','low_power_peak','asleep_peak','audio_events','device_changed','gc'):
            result[k]=raw[k]
        for label,context in [('before_',self.before),('gap_',self.after)]:
            result.update({label+k:rounded(v) for k,v in context.items()})
        for state in ('Front','Back','Covered','CoveredActive','Transition','Unknown'):
            result['windows_'+state]=sum(w['state']==state for w in self.windows)
        return result


def matched(runs):
    first=runs[0]
    for q in runs[1:]:
        assert first.configuration==q.configuration
        assert tuple(first.sections)==tuple(q.sections)
        for key in first.sections:
            frame.align(first.sections[key][0],q.sections[key][0])
            assert first.assets[key][0]==q.assets[key][0] and first.assets[key][3]==q.assets[key][3]
    assert runs[0].assets==runs[3].assets and runs[1].assets==runs[2].assets
    assert runs[0].version==runs[3].version and runs[1].version==runs[2].version
    assert all(a.t[-1]<b.t[0] for a,b in zip(runs,runs[1:]))


def comparison(runs):
    # All comparisons internally use [A,B] or [A,B,B,A] ordering,
    # regardless of chronology. Only ABBA interpolates elapsed-time drift.
    span=lambda x:np.ptp(np.asarray(x,float))
    gpu_before=span([q.before['gpu_pct'] for q in runs])
    gpu_after=span([q.after['gpu_pct'] for q in runs])
    for windows in zip(*(q.windows for q in runs)):
        state=windows[0]['state']
        stable=state not in ('Transition','Unknown') and all(q['state']==state for q in windows)
        # A1/B1 might both be visible and B2/A2 both hidden. The diagnostic
        # below also permits this balanced mix, while 'Stable' requires
        # one single state across all four observations.
        states=[q['state'] for q in windows]
        balanced=not set(states).intersection(('Transition','Unknown')) and sorted(states[::3])==sorted(states[1:3])
        cpu=span([q['external_cpu_estimate'] for q in windows])
        thermal=span([q[k] for q in windows for k in ('thermals','thermal_min')])
        settled=all(q['settled'] for q in windows)
        powered=all(q['low_power']==0 and q['asleep']==0 for q in windows)
        comparable=stable and settled and powered and thermal==0
        groups={'All':True,'Stable':stable,'Front':stable and state=='Front',
                'Back':stable and state=='Back','Covered':stable and state.startswith('Covered'),
                'CPU10':comparable and cpu<=10,'CPU5':comparable and cpu<=5,
                'Strict':comparable and cpu<=5 and gpu_before<=10 and gpu_after<=10,
                'Balanced':balanced,'Balanced5':balanced and settled and powered and thermal==0 and cpu<=5,
                # Post-hoc sensitivity only. The primary comparison and
                # every load/visibility filter still retain route changes.
                'AudioSensitivity':not any(q['audio_events'] for q in windows)}
        entry=dict(section=windows[0]['section'],start_frame=windows[0]['start'],
                   state=state if stable else 'Mixed',settled=settled,cpu_spread=rounded(cpu),thermal_spread=rounded(thermal),
                   before_gpu_spread=rounded(gpu_before),gap_gpu_spread=rounded(gpu_after),**groups)
        for run,q in zip(runs,windows):
            for k in ('state','mean_ms','gt25','audio_events','coverage',*SENSORS):
                v=q[k]
                entry[run.label+'_'+k]=v if k in ('state','gt25') else rounded(v)
        yield entry


def summarize(runs,mask):
    selected=[np.stack([q['wall'] for q in run.windows])[mask] for run in runs]
    before=np.stack(selected[::3])
    after=np.stack(selected[1:3])
    delta=before.mean(axis=(0,2))-after.mean(axis=(0,2))
    result=dict(**stats(before,'a_'),**stats(after,'b_'),
                save_ms=rounded(before.mean()-after.mean()),fps_pct=rounded(100*(before.mean()/after.mean()-1)),
                window_win_pct=rounded(100*(delta>0).mean()),window_median_ms=rounded(np.median(delta)),
                interpolated_pct='',baseline_drift_pct='',both_windows_win_pct='')
    if len(runs)==4:
        # Sensitivity to unequal delays between runs. No adjustment to the
        # primary wall-clock rates, and no assumption of linear GPU load.
        t=np.asarray([[q['mid'] for q in run.windows] for run in runs])[:,mask]
        alpha=((t[1:3]-t[0])/(t[3]-t[0])).mean(axis=0)
        a,b=before.mean(axis=2)
        estimate=np.mean(a+(b-a)*alpha)
        result.update(interpolated_pct=rounded(100*(estimate/after.mean()-1)),
                      baseline_drift_pct=rounded(100*(a.mean()/b.mean()-1)),
                      both_windows_win_pct=rounded(100*np.all(before.mean(axis=2)>after.mean(axis=2),axis=0).mean()))
    return result


def analyze(runs):
    matched(runs)
    windows=[];summary=[]
    for name,ids in LAYERS.items():
        group=[runs[i] for i in ids]
        report=list(comparison(group))
        for row in report:
            # All CSVs share the same schema. Blank cells represent the
            # other two runs, which do not participate in adjacent pairs.
            window=dict(pair=name,**row)
            for tag in LABELS:
                for k in ('state','mean_ms','gt25','audio_events','coverage',*SENSORS):
                    window.setdefault(tag+'_'+k,'')
            windows.append(window)
        # Each group covers complete camera intervals. Track rows combine
        # both Tokyo weather runs. Lens and weather groups are diagnostics
        # and are never combined to compute the overall rate.
        keys=list(runs[0].sections)
        buckets={'Total':set(keys)}
        for key in keys:
            track,sky,lens=key.split('-')
            for bucket in ('Track/'+track,'Lens/'+lens,
                           'Weather/'+('Wet' if sky in ('rain','wet') else 'Dry'),
                           'View/'+('Replay' if lens=='Trackside' else 'Driver')):
                buckets.setdefault(bucket,set()).add(key)
            buckets[key]={key}
        for key,members in buckets.items():
            for family in FAMILIES:
                mask=np.array([r[family] and r['section'] in members for r in report])
                if not mask.any():continue
                summary.append(dict(pair=name,section=key,filter=family,windows=int(mask.sum()),
                                    **summarize(group,mask)))
    return windows,summary


def coverage(windows):
    """Show empty filters explicitly, to avoid overstating comparability."""
    for pair,ids in LAYERS.items():
        records=[r for r in windows if r['pair']==pair]
        for family in FAMILIES:
            kept=[r for r in records if r[family]]
            yield dict(pair=pair,filter=family,windows=len(kept),possible=len(records),
                       frames_per_build=len(kept)*LENGTH*len(ids)//2,
                       sections=len({r['section'] for r in kept}),possible_sections=len({r['section'] for r in records}),
                       proportion_pct=rounded(100.*len(kept)/len(records)),
                       before_gpu_spread=records[0]['before_gpu_spread'],gap_gpu_spread=records[0]['gap_gpu_spread'])


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('folders',nargs='*',type=Path,help='Matched folders, in chronological A1 B1 B2 A2 order')
    cli.add_argument('--out',type=Path,help='Save separate Raw, Windows and Summary CSV files at this prefix')
    cfg=cli.parse_args()
    directories=cfg.folders or [Path('.work/PerfPair'+label+'/matched1920') for label in LABELS]
    assert len(directories)==4
    runs=[Run(folder,label) for folder,label in zip(directories,LABELS)]
    trials=[r.report() for r in runs]
    windows,summary=analyze(runs)
    counts=list(coverage(windows))
    if cfg.out:
        for suffix,data in [('Raw',trials),('Windows',windows),('Summary',summary),('Coverage',counts)]:
            frame.write(Path(str(cfg.out)+suffix+'.csv'),data)
    def show(rows,columns):
        print(columns)
        for row in rows:print(*(row[k] for k in columns.split()))
    show(trials,'label version fps low1 p99 peak gt25 active visible external_cpu_estimate before_gpu_pct gap_gpu_pct thermals')
    show((q for q in summary if q['section']=='Total'),
         'pair filter windows a_fps b_fps fps_pct save_ms window_win_pct interpolated_pct')
    for row in counts:
        if row['windows']==0:print(row['pair'],row['filter'],'0 comparable windows')
