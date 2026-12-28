"""Generate engine, game and renderer bindings from one vehicle specification.
The first six models retain their existing save-game indices. Only append new
items to Registry.cars, since repeated purchases and replays reference them.
"""
import json,sys
from pathlib import Path
from Registry import cars
from Handling import handling
folder=Path(__file__).resolve().parent
sys.path.insert(0,str(folder.parent/'Blender'))
from fitment import fits
source=folder.parents[1]/'Assets/Scripts/Simulation/MotorPool.cs'
art=json.loads((folder/'Assembly.json').read_text())
def cs(x):
    if isinstance(x,str):return json.dumps(x,ensure_ascii=False)
    if isinstance(x,int):return str(x)
    return ('%g'%x)+'f'
def block(xs):return ','.join(cs(k) for k in xs)
def generate():
    out=['''// Generated from SourceArt/Vehicles/compile.py. Keep existing indices stable.
using System;
namespace SimGT
{
    public static class MotorPool
    {
        public const int First=6;
        internal static Model[] Include(Model[] baseModels){
            var added=new Model[]{''']
    data={}
    for name,m in cars.items():
        x=art[name];h=handling[name];cfg=fits[name]
        make,label,code,year,engine,layout,cylinder=m.identity
        mass,hp,maximum,top,peak,cut=m.power
        curve=dict(zip(m.torque[::2],m.torque[1::2]))
        curve[top]=maximum
        curve[peak]=hp*735.49875*60/(peak*6.283185307)
        assert peak!=top and len(curve)>4 and 3<=len(m.gears)<=12
        args=[name,make,label,code,year,engine]
        a,b,z,eye,radius,rake,reach=cfg.cockpit
        out.extend([f'                new Model({block(args)},Drive.{layout},{cylinder},',
            '                    '+block((mass,hp,maximum,*m.metres,x['bumper'],a,eye,b-reach+.021))+',',
            '                    '+block((*m.chassis[:6],peak,cut,m.chassis[6],*m.gears[:2]))+',',
            '                    new float[]{'+block(m.gears[2:])+'},',
            '                    new float[]{'+block([v for pair in sorted(curve.items()) for v in pair])+'}),'])
        d=dict(Paint=h.paint,Bias=h.bias,LSD=h.preload,Number=h.number,Price=m.price,Grip=h.grip,Brake=h.brakes,Class=h.category,
            BeamX=h.low[0],BeamY=h.low[1],BeamZ=h.low[2],BeamW=h.low[3],BeamH=h.low[4],
            TailX=h.tail[0],TailY=h.tail[1],TailZ=h.tail[2],BackX=h.tail[3],BackY=h.tail[4],Ring=h.twin,
            Bulb=h.lamp,Design=h.style,GripRadius=radius,Rake=rake,Reach=reach,MaxSpeed=x['speed'],MaxRPM=x['rpm'],
            Raise=cfg.lift[-1] if cfg.lift else 0,Reference=1. if name in ('Quattro','LeMans','Abarth','Uno','Fit','LMS','GT1','Hybrid') else max((m.colour>>s)&255 for s in (0,8,16))/255)
        for k,v in d.items():data.setdefault(k,[]).append(v)
    out.append('''            };
            if(baseModels.Length!=First)throw new InvalidOperationException("Model index migration");
            var result=new Model[First+added.Length];
            Array.Copy(baseModels,result,First);
            Array.Copy(added,0,result,First,added.Length);
            return result;
        }
        public static bool Retractable(int i)=>i==0||i>=First&&Raise[i-First]>0;''')
    for k,v in data.items():
        t='int' if k in ('Paint','Bias','LSD','Number','Price','Class','Bulb','Design') else 'float'
        out.append('        public static readonly '+t+'[] '+k+'={'+block(v)+'};')
    source.write_text('\n'.join(out+['    }','}','']))
if __name__=='__main__':generate()
