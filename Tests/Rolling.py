"""Compare two Unity axle captures and check a continuously driven replay.

Usage: .work/py Tests/Rolling.py BEFORE/axle1280 AFTER/axle1280 \
  AFTER/wheelroll1920 --out Docs/Tests --clip Docs/Media/WheelRoll.mp4

Angles in roll.csv are in radians unless the column ends with _deg. The movie
contains the original 180-frame FD and E36 fast takes at the recorded 60 Hz.
"""
import argparse
import csv
import json
import re
from pathlib import Path
import subprocess
import numpy as np

GAUGE=("tire_radial_mm","tire_side_mm","tire_oval_mm","rim_radial_mm","rim_side_mm","rim_oval_mm")
INTEGRITY=("hub_shift_mm","axis_error_deg","bottom_error")


def fleet():
    """The six launch identifiers followed by the append-only MotorPool."""
    root=Path(__file__).resolve().parents[1]/'Assets/Scripts/Simulation'
    result=[name for file in ('Garage.cs','MotorPool.cs')
            for name in re.findall(r'new Model\("([^"]+)"',(root/file).read_text())]
    assert result[:6]==['FD','Civic','R34','Ferrari','Turbo','R35']
    assert len(result)>=38 and len(result)==len(set(result))
    return result


def records(folder,filename):
    assert 'CHECK DRAINED 0' in (folder/'player.log').read_text(errors='replace'),folder
    with (folder/filename).open() as source:return list(csv.DictReader(source))


def write(path,rows):
    if not path:return
    path.parent.mkdir(exist_ok=True,parents=True)
    with path.open('w',newline='') as target:
        out=csv.DictWriter(target,fieldnames=list(rows[0]))
        out.writeheader();out.writerows(rows)


def summary(before,after):
    old=records(before,'gauge.csv');new=records(after,'gauge.csv')
    names=list(dict.fromkeys(row['car'] for row in new))
    assert set(names)==set(fleet())
    for data in (old,new):
        # Old stock measurements predate the new models. Only legitimate
        # earlier catalogue prefixes can serve as a baseline.
        count=len({r['car'] for r in data})
        assert count>=38
        keys={(name,fit,slot) for name in fleet()[:count] for fit in range(5) for slot in range(4)}
        assert len(data)==len(keys)
        assert {(r['car'],int(r['fit']),int(r['index'])) for r in data}==keys
        for r in data:
            assert int(r['rim_n'])>=32
            # The first Unity capture only recognised "Tyre" as an
            # exact name and missed all four "OEMn Tyre" objects on R34.
            assert int(r['tire_n'])>=32 or (data is old and r['car']=='R34' and r['fit']=='0')
        assert all(np.isfinite(float(r[k])) for r in data for k in GAUGE+INTEGRITY)
    for name in names:
        row={'model':name}
        for k in GAUGE:
            for label,data in [('before',old),('after',new)]:
                valid=[r for r in data if r['car']==name and r['fit']=='0' and int(r[k.split('_')[0]+'_n'])>=32]
                row[label+'_'+k]=max((float(r[k]) for r in valid),default='')
            assert row['after_'+k]<(1.3 if k.startswith('rim') else 1.0),(name,k,row)
        alt=[r for r in new if r['car']==name and r['fit']!='0']
        row['aftermarket_max_mm']=max(float(r[k]) for r in alt for k in GAUGE)
        for k in INTEGRITY:
            row[k]=max(float(r[k]) for r in new if r['car']==name)
        assert row['aftermarket_max_mm']<.05
        yield row


def replay(folder):
    rows=records(folder,'roll.csv')
    for model in ('FD','E36','E30'):
        for phase in ('Launch','Fast','Turn'):
            part=[r for r in rows if r['model']==model and r['phase']==phase]
            count=len(part)//4
            assert count in (96,180)
            assert [(int(r['tick']),int(r['wheel'])) for r in part]==[(i,j) for i in range(count) for j in range(4)]
            def value(k):return np.array([float(r[k]) for r in part]).reshape(-1,4)
            clock=value('clock_s')
            assert abs(np.diff(clock,axis=0)-1/60).max()<.00005
            # Check the recorded 40 Hz wheel-angle unwrapping against the
            # measured angular speed, including arcs longer than pi/frame.
            theta=value('spin_rad');rpm=value('rate_rad')
            predicted=(rpm[:-1]+rpm[1:])*.5*np.diff(clock,axis=0)
            error=np.abs(np.rad2deg(np.angle(np.exp(1j*(np.diff(theta,axis=0)-predicted)))))
            assert error.max()<.7
            v=value('speed_kmh')
            result=dict(model=model,course=part[0]['course'],phase=phase,frames=count,
                        speed_min_kmh=v.min(),speed_max_kmh=v.max(),steer_deg=np.abs(value('steer_deg')).max(),
                        bank_deg=np.abs(value('bank_deg')).max(),travel_mm=np.abs(value('travel_mm')).max(),
                        spin_rate_rad_s=np.abs(rpm).max(),angle_step_error_deg=round(float(error.max()),5))
            for k in ('hub_mm','tire_mm','rim_mm','axis_deg','caliper_deg','disc_deg'):
                result[k]=float(np.abs(value(k)).max())
            assert max(result[k] for k in ('axis_deg','caliper_deg','disc_deg'))<.002
            assert result['hub_mm']<.02 and result['tire_mm']<.45 and result['rim_mm']<.26
            yield result


def movie(folder,out):
    command=['ffmpeg','-v','error','-nostdin','-y']
    for model in ('FD','E36'):
        frames=sorted(folder.glob(model+'-Fast-*.jpg'))
        assert [p.stem for p in frames]==[f'{model}-Fast-{i:03d}' for i in range(180)]
        command+=['-framerate','60','-start_number','0','-i',str(folder/(model+'-Fast-%03d.jpg'))]
    graph=('[0:v][1:v]concat=n=2:v=1:a=0,'
           'scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p[wheel]')
    out.parent.mkdir(exist_ok=True,parents=True)
    subprocess.run(command+['-filter_complex',graph,'-map','[wheel]','-fps_mode','passthrough','-an',
                            '-c:v','libx264','-crf','17','-preset','medium','-threads','4','-g','60',
                            '-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709',
                            '-movflags','+faststart',str(out)],check=True)
    detail=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-of','json',str(out)]))
    stream,=detail['streams']
    assert stream['nb_frames']=='360' and stream['avg_frame_rate']=='60/1' and float(stream['duration'])==6
    print(out,stream['width'],stream['height'],stream['nb_frames'],stream['avg_frame_rate'])


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('before',type=Path)
    ap.add_argument('after',type=Path)
    ap.add_argument('wheelroll',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--clip',type=Path)
    args=ap.parse_args()
    static=list(summary(args.before,args.after))
    moving=list(replay(args.wheelroll))
    for key in GAUGE:
        print(key,max(r['before_'+key] for r in static if r['before_'+key]!=''),'->',max(r['after_'+key] for r in static))
    print('Replay',sum(r['frames'] for r in moving),'frames',
          max(r['speed_max_kmh'] for r in moving),'km/h; max step error',
          max(r['angle_step_error_deg'] for r in moving),'deg')
    if args.out:
        write(args.out/'Axles.csv',static)
        write(args.out/'WheelReplay.csv',moving)
    if args.clip:movie(args.wheelroll,args.clip)


if __name__=='__main__':main()
