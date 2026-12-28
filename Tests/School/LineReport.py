"""Build the portable driving-line review from two real, independently run SGG1 laps.

Input centreline data © OpenStreetMap contributors, ODbL 1.0.
See Docs/Sources.md. Run Tests/School/run legacy before generating the report.
"""
from pathlib import Path
import argparse
import json
import struct

ROOT=Path(__file__).resolve().parents[2]
RES=ROOT/'Assets/Resources'
tracks=[
    ('TC','筑波','第一弯',50,360,194),
    ('LS','拉古纳赛卡','安德雷蒂发夹弯',206,578,376),
    ('SZ','铃鹿','第一、第二弯',436,968,700),
    ('FJ','富士','一号弯',398,904,746),
    ('BH','布兰兹哈奇','首弯下坡',0,434,158),
    ('MN','蒙扎','第一减速弯',640,1078,926),
    ('SP','斯帕','红水弯与上坡组合',816,1320,1106),
    ('RB','红牛环','第一弯',158,600,436),
    ('IM','伊莫拉','开场连续弯',420,942,622),
    ('YM','亚斯码头','一号弯',74,532,394),
    ('TK','东京汐留','高架连续弯',3852,4382,4140),
    ('PI','菲利普岛','一号弯',140,748,430),
    ('DY','戴通纳','倾斜弯道',468,1774,1226),
]


def load(folder,code,id):
    data=(folder/(code+'.bytes')).read_bytes()
    magic,track,n=struct.unpack('<4sii',data[:12])
    count=1+(n+1)//2
    if magic!=b'SGG1' or track!=id or len(data)!=12+33*count:
        raise ValueError(code)
    # Last sample is the finish line, including odd-length circuits.
    values=list(struct.iter_unpack('<HhBBBf',data[-11*count:]))
    return data[:-11*count],values


def row(i,track,older):
    code,name,part,start,end,focus=track
    source,old=load(older,code,i)
    current,new=load(RES/'School',code,i)
    if source!=current:
        raise ValueError(f"Low/medium references changed for {code}")
    tape=(RES/'Courses'/(code+'.bytes')).read_bytes()
    def cross(s):
        _,_,_,_,_,_,w=struct.unpack_from('<7f',tape,32+60*s)
        return w
    def pack(a):
        return [round(a[0]*3.6/128,1),round(a[1]*100/1024),round(a[2]*100/255),round(a[3]*100/255)]
    def summary(a):
        usage=sum(abs(s[1])/(1024*cross(j*2)) for j,s in enumerate(a[:-1]))/(len(a)-1)
        ms=round(struct.unpack('f',struct.pack('f',a[-1][5]*1000))[0])
        return [ms,round(100*usage,1)]
    samples=[[round(cross(j)*100),*pack(old[j//2]),*pack(new[j//2])] for j in range(start,end+1,2)]
    return dict(code=code,name=name,part=part,start=start,focus=focus,old=summary(old),current=summary(new),samples=samples)


page=r'''<!doctype html>
<html lang="zh-Hans">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>SimGT · 高阶参考圈对照</title>
<style>
:root{color-scheme:dark;--bg:#0a131e;--ink:#f3f7fc;--sky:#6ed6ff;--fog:#acbacb;--grid:#33465b;--go:#86efb8;--stop:#ff9383}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.6 -apple-system,BlinkMacSystemFont,sans-serif;font-variant-numeric:tabular-nums}main{margin:auto;padding:40px 24px 70px;max-width:1110px}header,.row{display:flex;gap:12px;align-items:center;justify-content:space-between;flex-wrap:wrap}header{padding-bottom:16px;border-bottom:1px solid var(--grid)}h1{font-size:clamp(24px,4vw,36px);font-weight:600;line-height:1.3;margin:4px 0 0}
h2{font-size:24px;font-weight:600;margin:22px 0 6px}p{color:var(--fog);font-size:14px}small,.tag{color:var(--sky);letter-spacing:.13em;font-size:12px;font-weight:600}select{font:inherit;color:inherit;border:1px solid #4e697e;background:#163045;border-radius:14px;max-width:100%;padding:10px 16px}
figure{margin:16px 0;background:#101e2c;border:1px solid #283d52;border-radius:24px;padding:18px}
svg{display:block;width:100%;height:auto;touch-action:pan-y}svg text{font:14px -apple-system,BlinkMacSystemFont,sans-serif;fill:var(--fog)}
#chart{outline:none;cursor:crosshair}#chart:focus-visible{outline:2px solid var(--sky);border-radius:8px}
input{width:100%;accent-color:var(--sky);margin:10px 0 0}table{width:100%;border-collapse:collapse;text-align:right;font-size:15px}
td,th{padding:9px 8px;border-bottom:1px solid #2d4054;white-space:nowrap}td:first-child,th:first-child{text-align:left}th{font-size:13px;font-weight:500;color:var(--fog)}
tbody tr:last-child td{border-bottom:0}button{color:inherit;background:none;padding:3px 0;border:0;text-align:left;font:inherit;cursor:pointer}
#summary tr.selected{color:var(--sky);background:#112b3d}#summary button:hover{text-decoration:underline}.scroll{overflow:auto}
.current{color:var(--sky)}.old{color:var(--fog)}.fast{color:var(--go)}.stroke{display:inline-block;width:24px;vertical-align:middle;border-top:3px solid var(--sky);margin-right:8px}.old .stroke{border-top:2px dashed var(--fog)}
@media(max-width:630px){main{padding:22px 12px}figure{padding:9px;border-radius:15px}td,th{font-size:12px;padding:8px 4px}.row{font-size:13px}svg text{font-size:20px}}
</style>
<main>
<header><div><small>SIMGT　 /　 R34　 /　 TIME TRIAL</small><h1>高阶参考圈对照</h1></div><select id="track" aria-label="选择赛道"></select></header>
<p>同一辆原厂 R34，晴天正午、满油、运动胎。两次从相同的末弯起点实跑，以第一次跨越计时线为零点。选一站查看代表弯道，拖动游标或用方向键对照相同里程的输入。</p>
<div class="row"><h2 id="name"></h2><div><span class="old"><i class="stroke"></i>旧版</span>　　 <span class="current"><i class="stroke"></i>新版</span></div></div>
<div id="times" class="row"></div>
<figure>
<div id="chart"></div>
<input type="range" id="station" min="0" value="0" aria-label="赛道里程">
<table><thead><tr><th id="meter"></th><th>横向位置</th><th>车速</th><th>油门</th><th>刹车</th></tr></thead><tbody id="values"></tbody></table>
</figure>
<p>横向位置按车手视角，正值向右，负值向左。浅色边界对应赛道的左右边缘，零线对应中心。车速单位为 km/h。灰色虚线和实线使用相同的横轴和刻度，数据点间隔 2 米。油门与刹车取轮胎物理实际收到的控制量。</p>
<h2>全程对照</h2>
<p>点选表中赛道可切换上方图表。「平均偏移」为每个采样点车身中心偏离赛道中线的距离除以当地赛道半宽，再按距离求平均。它描述车辆的走线分布，单独看这个值无法评价快慢。</p>
<div class="scroll"><table><thead><tr><th>赛道</th><th>旧版圈速</th><th>新版圈速</th><th>缩短</th><th>旧版平均偏移</th><th>新版平均偏移</th></tr></thead><tbody id="summary"></tbody></table></div>
<p>本项目驾驶仿真实跑记录。赛道宽度数据源自 OpenStreetMap 贡献者及项目测绘，详见 <a href="../Sources.md">资料说明</a>。</p>
</main>
<script>
const laps=__DATA__
const $=id=>document.getElementById(id)
const time=n=>Math.floor(n/60000)+':'+String(Math.floor(n/1000)%60).padStart(2,'0')+'.'+String(n%1000).padStart(3,'0')
const diff=t=>((t.old[0]-t.current[0])/1000).toFixed(3)+' s'
const pct=n=>n.toFixed(1)+'%'
const elem=(tag,a)=>'<'+tag+' '+a+'/>'
const track=$('track'),range=$('station'),chart=$('chart')
let t,rows
laps.forEach((q,i)=>{
 const name=q.name+' · '+q.part
 track.add(new Option(name,i))
 const r=$('summary').insertRow()
 r.innerHTML='<td><button>'+q.name+'</button></td><td>'+time(q.old[0])+'</td><td>'+time(q.current[0])+'</td><td class="fast">'+diff(q)+'</td><td>'+pct(q.old[1])+'</td><td>'+pct(q.current[1])+'</td>'
 r.querySelector('button').onclick=()=>{show(i); track.focus();window.scrollTo({top:0,behavior:'smooth'})}
})
function show(i){
 t=laps[i]; rows=t.samples; track.value=i; range.max=rows.length-1;range.value=(t.focus-t.start)/2
 $('name').textContent=t.name+' · '+t.part
 $('times').innerHTML='<span>'+time(t.old[0])+'　→　'+time(t.current[0])+'</span><span class="fast">单圈缩短 '+diff(t)+'</span>'
 Array.from($('summary').rows).forEach((r,n)=>r.classList.toggle('selected',i===n))
 const right=982,left=92,span=right-left,x=j=>left+j*span/(rows.length-1)
 let html='<svg id="plot" viewBox="0 0 1000 510" role="img" aria-label="走线、速度、油门、制动">'
 function line(x1,y1,x2,y2,c,w=1){html+=elem('line','x1="'+x1+'" x2="'+x2+'" y1="'+y1+'" y2="'+y2+'" stroke="'+c+'" stroke-width="'+w+'"')}
 function label(x,y,s){html+='<text x="'+x+'" y="'+y+'">'+s+'</text>'}
 const width=Math.max(...rows.map(r=>r[0]))+60,max=Math.ceil(Math.max(...rows.map(r=>Math.max(r[1],r[5])))/20)*20
 function series(column,y,c,w=2.7,old=false){
  let p=rows.map((r,j)=>x(j).toFixed(1)+','+y(r[column]).toFixed(1)).join(' ')
  html+=elem('polyline','points="'+p+'" fill="none" stroke="'+c+'" stroke-width="'+w+'" stroke-linejoin="round" '+(old?'stroke-dasharray="6 5"':''))
 }
 for(let n=0;n<=5;n++){
  let j=Math.round((rows.length-1)*n/5),a=x(j)
  line(a,14,a,465,'#24374a');label(a-(n===5?43:10),496,t.start+j*2+' m')
 }
 label(8,32,'右侧');label(8,97,'走线');label(8,163,'左侧')
 line(left,92,right,92,'#405870')
 for(const sign of [1,-1])series(0,v=>92-sign*v/width*77,'#5c738c',1.5)
 label(8,209,max);label(8,255,'速度');label(8,298,0)
 label(8,369,'油门');label(8,447,'刹车')
 for(const j of [200,294,316,380,401,465])line(left,j,right,j,'#31465b')
 for(const old of [true,false]){
  const start=old?1:5,w=old?2:3,col=c=>old?'#a3b3c7':c
  series(start+1,v=>92-v/width*77,col('#6ed6ff'),w,old)
  series(start,v=>294-v/max*94,col('#6ed6ff'),w,old)
  series(start+2,v=>380-v*.64,col('#86efb8'),w,old)
  series(start+3,v=>465-v*.64,col('#ff9383'),w,old)
 }
 chart.innerHTML=html+'<line id="cursor" y1="14" y2="465" stroke="#ffd38c" stroke-width="1.8"/></svg>'
 update()
}
function update(){
 const j=Number(range.value),values=rows[j],x=92+890*j/(rows.length-1)
 $('cursor').setAttribute('x1',x);$('cursor').setAttribute('x2',x)
 $('meter').textContent=(t.start+j*2)+' m'
 const row=(n,title,c)=>'<tr class="'+c+'"><td>'+title+'</td><td>'+(values[n+1]>0?'+':'')+(values[n+1]/100).toFixed(2)+' m</td><td>'+values[n].toFixed(1)+'</td><td>'+values[n+2]+'%</td><td>'+values[n+3]+'%</td></tr>'
 $('values').innerHTML=row(1,'旧版','old')+row(5,'新版','current')
}
function move(e){
 const box=chart.getBoundingClientRect()
 range.value=Math.round(((e.clientX-box.left)/box.width*1000-92)*(rows.length-1)/890)
 update()
}
track.onchange=()=>show(Number(track.value))
range.oninput=update;chart.onpointerdown=chart.onpointermove=move
show(3)
</script>
</html>
'''


if __name__=='__main__':
    arg=argparse.ArgumentParser(description=__doc__)
    arg.add_argument('--before',type=Path,default=ROOT/'.work/SCHOOL/legacy')
    arg.add_argument('--output',type=Path,default=ROOT/'Docs/Media/ProLine.html')
    args=arg.parse_args()
    data=[row(i,t,args.before) for i,t in enumerate(tracks)]
    args.output.write_text(page.replace('__DATA__',json.dumps(data,separators=(',',':'),ensure_ascii=False)),encoding='utf-8')
    print(args.output,args.output.stat().st_size,'bytes')
