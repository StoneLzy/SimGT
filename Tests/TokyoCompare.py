"""Validate paired tkward runs and build an offline, no-copy wipe viewer.

The output HTML uses relative links to the two original QA directories.
Keep all three paths together, or rerun the command after moving the data.
"""
import argparse
import csv
from pathlib import Path
import json
import os
import struct
from urllib.parse import quote

regions={367:'竹芝高架',702:'竹芝码头',1119:'滨离宫 · 园侧',1490:'滨离宫 · 水岸',
         1784:'汐留 · 写字楼',2344:'银座入口',2728:'银座商业街',3105:'新桥铁路',
         3446:'新桥街口',3900:'爱宕高架',4288:'虎之门方向',4777:'芝公园隧道',
         5310:'增上寺方向',5716:'芝公园西侧',6198:'麻布街区',6549:'回到起点'}


def dimensions(png):
    with png.open('rb') as f:
        assert f.read(8)==bytes.fromhex('89504E470D0A1A0A'),png
        f.read(8)
        return struct.unpack('>II',f.read(8))


def shots(directory):
    with (directory/'sightlines.csv').open() as stream:
        frames=list(csv.DictReader(stream))
    assert 0<len(frames)<=2*len(regions) and len(frames)%2==0
    mapping={r['label']:r for r in frames}
    assert len(mapping)==len(frames),directory
    return mapping


def pair(before,after,out,stations=None):
    a,b=shots(before),shots(after)
    if not stations:
        assert a.keys()==b.keys()
        stations=sorted({int(row['station']) for row in a.values()})
        assert all(s in regions for s in stations)
        assert len(a)==2*len(stations)
    frames=[]
    for s,title in regions.items():
        if stations and s not in stations:continue
        for name,zh in [('Noon','正午'),('Night','夜间')]:
            label=f'TK-{name}-{s:04}'
            for key in ('site','station','x','y','z','lens','yaw'):
                assert a[label][key]==b[label][key],(label,key)
            png=[p/(label+'.png') for p in (before,after)]
            wh=dimensions(png[0])
            assert wh==dimensions(png[1]) and wh[0]*9==wh[1]*16,label
            frames.append({'title':title,'s':s,'time':zh,'lens':float(a[label]['lens']),
                          'yaw':int(a[label]['yaw']),'wh':' × '.join(map(str,wh)),
                          'exposures':[t[label]['exposure'] for t in (a,b)],
                          'paths':[quote(os.path.relpath(p,out.parent)) for p in png]})
    return frames


page="""<!doctype html><html lang="zh-Hans">
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>东京高速路 · 日夜机位对照</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#10151a;color:#e5ebef;font:15px/1.5 -apple-system,"PingFang SC",sans-serif}
main{margin:0 auto;width:min(96vw,1600px,calc((100dvh - 188px)*1.78));min-width:min(94vw,690px);padding:16px 0}
header,nav,footer{display:flex;align-items:center;justify-content:space-between;gap:9px;flex-wrap:wrap}
h1{font-size:19px;font-weight:540;margin:0 0 0 4px}
button,select{border-radius:7px;border:1px solid #41505f;background:#202a34;color:inherit;font:inherit;cursor:pointer;padding:6px 12px}
button:hover,select:hover{background:#374a5e}button[aria-pressed=true]{background:#e1eff8;color:#172634}
figure{position:relative;margin:14px 0;aspect-ratio:16/9;overflow:hidden;background:#06090b;--cut:50%}
figure img{position:absolute;width:100%;height:100%;pointer-events:none}
#old{clip-path:inset(0 calc(100% - var(--cut)) 0 0)}
i{position:absolute;left:var(--cut);height:100%;width:1px;background:white;box-shadow:0 0 3px #000}
i:after{content:'◀ ▶';font:12px/32px -apple-system;text-align:center;position:absolute;top:50%;left:50%;transform:translate(-50%,-50%);background:#101920be;border:1px solid #fffb;border-radius:28px;width:42px}
input{position:absolute;inset:0;margin:0;opacity:0;width:100%;height:100%;cursor:ew-resize}
figure:focus-within{outline:2px solid #bad5e5}
footer{color:#9fb1c2;font-size:13px;margin:13px 0 6px; font-variant-numeric:tabular-nums}
#meter{font:500 14px ui-monospace,monospace;color:#e0b878}
#err{color:#ffbe9e}
</style>
<main><header><h1>东京高速路　<span id="meter"></span></h1>
<nav><button id="back" aria-label="上一机位">‹</button><select id="place" aria-label="机位"></select><button id="next" aria-label="下一机位">›</button></nav>
<nav><button id="day">正午</button><button id="night">夜间</button></nav></header>
<figure id="scene"><img id="new" alt="调整后"><img id="old" alt="调整前"><i></i>
<input id="wipe" type="range" min="0" max="1000" value="500" aria-label="调整前影像占比"></figure>
<nav><button id="first">左 · 调整前</button><button id="split">对半比较</button><button id="second">右 · 调整后</button></nav>
<footer><span id="info"></span><span>拖动分割线查看两侧原始截图</span></footer><div id="err" role="alert"></div>
</main>
<script>
const rows=DATA_HERE, el=id=>document.getElementById(id), select=el('place');
let index=rows.length===32?1:0,time=0;
rows.filter((_,i)=>i%2===0).forEach((row,i)=>select.add(new Option(row.title,i)));
function cut(x){
 el('wipe').value=x;
 el('scene').style.setProperty('--cut',(x/10)+'%');
}
function show(){
 const row=rows[index*2+time];
 select.value=index;
 ['day','night'].forEach((id,j)=>el(id).setAttribute('aria-pressed',j===time));
 el('meter').textContent=row.s+' m';
 el('err').textContent='';
 for(let i=0;i<2;i++){
  const img=el(['old','new'][i]);
  img.onerror=()=>el('err').textContent='原截图目录已移动，请从两组机位文件重新生成对照页。';
  img.src=row.paths[i];
 }
 el('info').textContent=row.wh+'　视场 '+row.lens+'°　偏航 '+row.yaw+'°　曝光 '+row.exposures.join(' / ');
}
el('wipe').oninput=e=>cut(e.target.value);
el('first').onclick=()=>cut(1000);el('second').onclick=()=>cut(0);el('split').onclick=()=>cut(500);
el('back').onclick=()=>{index=(index+select.length-1)%select.length;show()};
el('next').onclick=()=>{index=(index+1)%select.length;show()};
select.onchange=()=>{index=Number(select.value);show()};
el('day').onclick=()=>{time=0;show()};el('night').onclick=()=>{time=1;show()};
show();
</script></html>"""


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('before',type=Path)
    parser.add_argument('after',type=Path)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--stations',type=int,nargs='+',choices=regions)
    opts=parser.parse_args()
    rows=pair(opts.before,opts.after,opts.out,opts.stations)
    assert opts.out.suffix=='.html'
    opts.out.write_text(page.replace('DATA_HERE',json.dumps(rows,ensure_ascii=False)),encoding='utf-8')
    print(len(rows),'paired views',opts.out)
