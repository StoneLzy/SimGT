"""Independent measurements of the exact packages consumed by Unity.
Run from the project root with numpy. All dimensions use millimetres.
"""
from pathlib import Path
import io
import struct
import numpy as np

# L, W, H, wheelbase, front track, rear track, unloaded radius per axle
references={
    'FD':('FD3S',4285,1760,1230,2425,1460,1460,313,316),
    'Civic':('EK9',4180,1695,1360,2620,1480,1480,298,298),
    'R34':('BNR34',4600,1780,1360,2665,1480,1490,326,326),
    'Ferrari':('458 Spider',4527,1937,1211,2650,1672,1606,336,357),
    'Turbo':('930',4291,1775,1320,2272,1431,1501,312,317),
    'R35':('R35',4655,1895,1370,2780,1590,1600,356,354)}
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'SourceArt/Vehicles'))
from Registry import cars
references.update({name:(spec.identity[2],*spec.size[:8]) for name,spec in cars.items()})
def unpack(name,pivots=False,models=None):
    path=Path('Assets/Resources/Models')/(name+'.sgmesh')
    if models and (models/path.name).is_file():path=models/path.name
    stream=io.BytesIO(path.read_bytes())
    def read(fmt):return struct.unpack('<'+fmt,stream.read(struct.calcsize('<'+fmt)))
    def string():return stream.read(read('H')[0]).decode()
    assert stream.read(4)==b'SGM3',path
    for _ in range(read('i')[0]):
        label,kind=string(),string().split('@')[0]
        x,y,z,count,triangles=read('fffii')
        raw=np.frombuffer(stream.read(count*36),'<f4').reshape(-1,9)
        assert np.isfinite(raw[:,:6]).all() and np.isfinite(raw[:,7:]).all()
        indices=np.frombuffer(stream.read(triangles*12),'<u4')
        assert len(indices)==triangles*3 and indices.max()<count
        pivot=np.array([x,y,z])*1000
        row=(label,kind,raw[:,:3].astype(float)*1000+pivot,triangles)
        yield (*row,pivot) if pivots else row
    assert not stream.read(1),path

def circumference(points,pivot):
    # A parked tread may have a vertex or the middle of a polygon at six
    # o'clock. Measure the whole turn about the actual OEM axle instead.
    q=points[:,1:]-pivot[1:]
    r=np.linalg.norm(q,axis=1)
    sector=np.floor(np.arctan2(q[:,1],q[:,0])*(6/np.pi)).astype(int)%12
    peaks=np.zeros(12)
    np.maximum.at(peaks,sector,r)
    assert peaks.min()>0, 'incomplete tyre'
    # A local mould seam must not set the radius for the whole wheel.
    # Also report its absolute maximum and the old stationary estimates.
    return np.percentile(peaks,90),r.max(),peaks.min()


def wheels(name,models=None):
    for label,kind,p,n,pivot in unpack(name,True,models):
        if not label.startswith('OEM') or kind not in ('Rubber','WheelSkin'):continue
        index=int(label[3])
        radius,peak,low=circumference(p,pivot)
        nominal=references[name][7+index//2]
        yield (name,index,nominal,pivot[1],p[:,1].min(),np.ptp(p[:,1])*.5,
               radius,peak,low,pivot[1]-radius,pivot[1]-peak)


def wheel_report():
    import argparse,csv
    cli=argparse.ArgumentParser(description='Compare stationary tyre vertices with the rolling envelope.')
    cli.add_argument('--wheels',action='store_true')
    cli.add_argument('--models',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('cars',nargs='*')
    args=cli.parse_args()
    if args.models and not args.models.is_dir():cli.error('invalid models folder')
    result=[]
    for name in args.cars or references:
        rows=sorted(wheels(name,args.models))
        assert [r[1] for r in rows]==[0,1,2,3],name
        result.extend(rows)
    if args.out:
        with args.out.open('w',newline='') as f:
            writer=csv.writer(f,lineterminator='\n')
            writer.writerow(('model','index','reference_mm','pivot_y_mm','parked_ground_mm',
                           'parked_radius_mm','sector_p90_mm','peak_mm','lowest_sector_mm',
                           'rolling_ground_mm','peak_ground_mm'))
            for row in result:writer.writerow([*row[:3],*(round(float(v),5) for v in row[3:])])
    failed=[]
    for name,i,target,axis,gap,parked,radius,peak,low,ground,tip in result:
        if abs(gap)>=.5:print('parked contact',name,i,round(gap,4),'mm')
        if abs(tip)>=.5:print('local peak',name,i,round(tip,4),'mm')
        if max(abs(target-radius),abs(target-axis),abs(ground))>=.5 or abs(tip)>=1.:
            failed.append((name,i,target,radius,axis,peak))
    print(len(result),'original wheels checked,',len(failed),'failures')
    if failed:raise AssertionError(failed)


def measure(name):
    skin=[];shell=[];axles={};radius={};total=0
    for label,kind,p,n,pivot in unpack(name,True):
        if label in ('Splitter','Blade','Spoiler','Roundel'):continue
        total+=n
        if label.startswith('OEM'):
            if kind in ('Rubber','WheelSkin'):
                a=int(label[3])
                axles[a]=pivot
                radius[a],peak,_=circumference(p,pivot)
                assert abs(radius[a]-pivot[1])<.5, (name,a,'rolling radius')
                assert abs(peak-pivot[1])<1., (name,a,'local tread peak')
            continue
        shell.append(p)
        if label.startswith(('Shell','Hardtop')) and kind in ('Paint','Wrap','Roof','DarkRoof','Signal'):skin.append(p)
    skin=np.vstack(skin);shell=np.vstack(shell)
    shoulder=skin[(skin[:,1]>293)&(skin[:,1]<750)]
    left=shoulder[:,0].min();right=shoulder[:,0].max()
    assert abs(left+right)<1., (name,'body not centered',left,right)
    assert len(axles)==4
    for a in (0,2):
        assert abs(axles[a][2]-axles[a+1][2])<.1
        assert abs(axles[a][0]+axles[a+1][0])<.1
        assert abs(radius[a]-radius[a+1])<.1
    vals=[np.ptp(shell[:,2]),right-left,skin[:,1].max(),axles[0][2]-axles[2][2],
          axles[1][0]-axles[0][0],axles[3][0]-axles[2][0],radius[0],radius[2]]
    target=np.asarray(references[name][1:])
    error=np.max(np.abs(target-vals))
    assert error<.5,(name,target,vals)
    return vals,total,error
if __name__=='__main__' and '--wheels' in sys.argv:
    wheel_report()
elif __name__=='__main__':
    rows=['# 游戏模型尺寸复核','',
          '直接读取 Unity 使用的 .sgmesh 文件，按未改装、未受载、方向回正的状态计算。表中数据按毫米取整，参考规格见 [实车资料](Sources.md)。','',
          '|车型|车长|车宽|车高|轴距|前轮距|后轮距|前轮半径|后轮半径|原装车三角面数|',
          '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for name,(title,*_) in references.items():
        values,triangles,error=measure(name)
        row='|'+title+'|'+'|'.join(str(round(v)) for v in values)+f'|{triangles:,}|'
        print(row,'model versus reference max error',round(error,4),'mm')
        rows.append(row)
    rows+=['','车长取未改装车身与装配件的前后极值。车宽取轮拱高度内翼子板最外缘，不计后视镜。车高取车身覆盖件顶点，458 Spider 取闭合硬顶状态，不含天线。轴距与轮距取四个原厂轮轴的间距。轮胎按真实轮轴分 12 区测外缘，以第 90 百分位半径核对标称值，另报整圈最高点与静止落差。三角面数不含可选套件、车手和场景。','',
           '这些检查可以发现比例、枢轴或单位错误。模型使用艺术家作品与独立补件，细节曲面、内装、年款和轮胎造型仍有差异。未进行原厂 CAD 比对或实车扫描。','',
           '在工程根目录运行 `python3 Tests/Dimensions.py` 可重测并更新本表，依赖 NumPy。仅测原厂轮胎可用 `python3 Tests/Dimensions.py --wheels --out /tmp/SimGT-wheels.csv`。']
    Path('Docs/Dimensions.md').write_text('\n'.join(rows)+'\n')
