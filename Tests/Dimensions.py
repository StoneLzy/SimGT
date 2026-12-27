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
def unpack(name):
    path=Path('Assets/Resources/Models')/(name+'.sgmesh')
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
        yield label,kind,(raw[:,:3]+np.array([x,y,z]))*1000,triangles
    assert not stream.read(1),path

def measure(name):
    skin=[];shell=[];axles={};radius={};total=0
    for label,kind,p,n in unpack(name):
        if label in ('Splitter','Blade','Spoiler','Roundel'):continue
        total+=n
        if label.startswith('OEM'):
            if kind in ('Rubber','WheelSkin'):
                a=int(label[3])
                axles[a]=(p.max(axis=0)+p.min(axis=0))*.5
                radius[a]=.5*np.ptp(p[:,1])
                assert abs(p[:,1].min())<.5, (name,a,'wheel ground contact')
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
if __name__=='__main__':
    rows=['# 游戏模型尺寸复核','',
          '直接读取 Unity 使用的 .sgmesh 文件，按未改装、未受载、方向回正的状态计算。表中数据按毫米取整，参考规格见 [实车资料](Sources.md)。','',
          '|车型|车长|车宽|车高|轴距|前轮距|后轮距|前轮半径|后轮半径|原装车三角面数|',
          '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for name,(title,*_) in references.items():
        values,triangles,error=measure(name)
        row='|'+title+'|'+'|'.join(str(round(v)) for v in values)+f'|{triangles:,}|'
        print(row,'model versus reference max error',round(error,4),'mm')
        rows.append(row)
    rows+=['','车长取未改装车身与装配件的前后极值。车宽取轮拱高度内翼子板最外缘，不计后视镜。车高取车身覆盖件顶点，458 Spider 取闭合硬顶状态，不含天线。轴距与轮距取四条原配轮胎网格包围盒中心之间的距离。轮胎半径用模拟设定值作参照。三角面数不含可选套件、车手和场景。','',
           '这些检查可以发现比例、枢轴或单位错误。模型使用艺术家作品与独立补件，细节曲面、内装、年款和轮胎造型仍有差异。未进行原厂 CAD 比对或实车扫描。','',
           '在工程根目录运行 `python3 Tests/Dimensions.py` 可重测并更新本表，依赖 NumPy。']
    Path('Docs/Dimensions.md').write_text('\n'.join(rows)+'\n')
