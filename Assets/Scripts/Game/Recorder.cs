using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public readonly struct Motion
    {
        public readonly CarPose pose;
        public readonly float station, pit;
        public readonly bool serviceLane,feeding;
        public Motion(Entrant e)
        {
            pose=CarPose.Get(e);station=e.car.s;pit=e.TyreWork?e.boxTime:-1;serviceLane=e.Guided;
            feeding=e.Fuelling&&e.boxTime>=e.WheelService+.37f&&e.delivered<e.requested;
        }
        public Motion(CarPose p,float s,float pit=-1,bool serviceLane=false,bool feeding=false){
            pose=p;station=s;this.pit=pit;this.serviceLane=serviceLane;this.feeding=feeding;
        }
        public static Motion Interpolate(Motion a,Motion b,float f,float period=SMath.Step)=>new Motion(
            CarPose.Interpolate(a.pose,b.pose,f,period),Mathf.Lerp(a.station,b.station,f),
            a.pit>=0&&b.pit>=0?Mathf.Lerp(a.pit,b.pit,f):f>.5f?b.pit:a.pit,
            f>.5f?b.serviceLane:a.serviceLane,f>.5f?b.feeding:a.feeding);
    }

    // A fixed-length ring of all entrants. Playback can move backwards, pause
    // and change cameras without stepping or mutating the race simulation.
    public sealed class Replay
    {
        internal const int frames=40,capacity=frames*240;
        public readonly Motion[] samples;
        // Two displacements per second span the full replay window plus
        // the fractional first/last sample of the wrapping ring.
        readonly byte[][] displaced;
        const int layers=482;
        public byte[] PathAt(float time){
            int age=Mathf.FloorToInt(Mathf.Clamp(time,Start,End)*2);
            return displaced?[age%layers];
        }
        public readonly int cars;
        public int written{get;private set;}
        public float Start=>Mathf.Max(0,written-capacity)/(float)frames;
        public float End=>Mathf.Max(0,written-1)/(float)frames;
        public Replay(Session s){
            cars=s.field.Length;samples=new Motion[cars*capacity];
            if(s.paths!=null)displaced=new byte[layers][];
            Record(s);
        }
        // Very long gaps can outlast the rolling four-minute buffer.
        // Keep the player's finish accessible without altering the live feed.
        Replay(Replay source){
            cars=source.cars;written=source.written;
            samples=(Motion[])source.samples.Clone();
            if(source.displaced==null)return;
            displaced=new byte[layers][];
            for(int i=0;i<layers;i++){
                var row=source.displaced[i];
                if(row!=null)displaced[i]=(byte[])row.Clone();
            }
        }
        public Replay Protect()=>new Replay(this);
        public void RecordInitial(Session s){
            if(s.ticks!=0)return;
            written=0;Record(s);
        }
        public void Finish(Session s){
            if(s.ticks%(240/frames)==0)return;
            int k=written%capacity*cars;
            for(int i=0;i<cars;i++)samples[k+i]=new Motion(s.field[i]);
            written++;
        }
        public void Record(Session s){
            if(s.ticks%(240/frames)!=0)return;
            if(displaced!=null&&s.ticks%120==0){
                int index=(s.ticks/120)%layers;
                var src=s.paths.mask;
                var dst=displaced[index]??=new byte[src.Length];
                Buffer.BlockCopy(src,0,dst,0,src.Length);
            }
            int k=written%capacity*cars;
            for(int i=0;i<cars;i++)samples[k+i]=new Motion(s.field[i]);
            written++;
        }
        public Motion At(float time,int i){
            float pos=Mathf.Clamp(time,Start,End)*frames;
            int k=Mathf.Clamp(Mathf.FloorToInt(pos),Mathf.Max(0,written-capacity),written-1);
            int j=Math.Min(k+1,written-1);
            return Motion.Interpolate(samples[k%capacity*cars+i],samples[j%capacity*cars+i],pos-k,1f/frames);
        }
    }
    public sealed class BestLap
    {
        // No colliders, slipstream or sim state are created for the ghost.
        public readonly int car,course;
        public readonly Sky sky;
        public readonly DayPart period;
        public float time;
        const int fps=30;
        readonly List<Motion> sample=new List<Motion>(fps*162);
        readonly float[] at;
        public BestLap(int model,int course,Sky sky,int length,DayPart period=DayPart.Noon){
            this.period=period;sky=Weather.Canonical(sky,period);
            car=model;this.course=course;this.sky=sky;
            at=new float[length+1];
        }
        Motion lastSample;
        float lastSampleAt;
        public void Add(Entrant e){
            if(sample.Count>=fps*540||!e.started)return;
            // The start line is usually between ticks. Rounding elapsed
            // ticks could skip frame zero and shift an entire ghost by 33ms.
            float now=e.lapTime,target=sample.Count/(float)fps;
            if(now<target)return;
            var raw=new Motion(CarPose.Get(e),e.car.s-e.completed*e.car.road.length);
            if(sample.Count==0)sample.Add(new Motion(raw.pose,0));
            else sample.Add(Motion.Interpolate(lastSample,raw,Mathf.InverseLerp(lastSampleAt,now,target),now-lastSampleAt));
            lastSample=raw;lastSampleAt=now;
        }
        public void Finish(float elapsed){
            time=elapsed;
            int k=0;
            for(int i=0;i<sample.Count;i++){
                while(k<at.Length&&sample[i].station>=k){
                    float d=sample[i].station-(i==0?0:sample[i-1].station);
                    float dt=d>0?Mathf.Clamp01((sample[i].station-k)/d):0;
                    at[k++]=Mathf.Max(0,(i-dt)/fps);
                }
            }
            while(k<at.Length)at[k++]=elapsed;
        }
        public float Delta(float station,float elapsed){
            float u=SMath.Wrap(station,at.Length-1);
            int j=Mathf.Clamp((int)u,0,at.Length-2);
            return elapsed-Mathf.Lerp(at[j],at[j+1],u-j);
        }
        public bool Read(float t,out Motion p){
            p=default;
            if(t<0||t>=time||sample.Count<2)return false;
            float frame=t*fps;
            int j=Mathf.Min((int)frame,sample.Count-2);
            p=Motion.Interpolate(sample[j],sample[j+1],frame-j,1f/fps);
            return true;
        }
        public void Store(){
            if(Pilot.Trial||time>538||sample.Count<fps*20)return;
            try{
                string file=Pilot.GhostName(car,course,sky,period),tmp=file+".pending";
                using(var w=new BinaryWriter(File.Create(tmp))){
                    w.Write(0x53474c34);w.Write(car);w.Write(course);w.Write((int)sky);w.Write(time);w.Write(sample.Count);
                    foreach(var m in sample){
                        var p=m.pose;
                        w.Write(m.station);w.Write(p.center.x);w.Write(p.center.y);w.Write(p.center.z);
                        w.Write(p.yaw);w.Write(p.pitch);w.Write(p.roll);w.Write(p.stopLight);w.Write(p.steer);
                        for(int i=0;i<4;i++){w.Write(p.heights[i]);w.Write(p.wheelTurn[i]);w.Write(p.wheelSpin[i]);}
                    }
                }
                Pilot.Commit(tmp,file);
            }catch(Exception e){Debug.LogWarning("Lap save: "+e.Message);}
        }
        public static BestLap Load(int car,int course,Sky sky,int length,DayPart period=DayPart.Noon){
            sky=Weather.Canonical(sky,period);
            var path=Pilot.GhostName(car,course,sky,period);
            if(Pilot.Trial||!File.Exists(path))return null;
            try{
                using var r=new BinaryReader(File.OpenRead(path));
                if(r.ReadInt32()!=0x53474c34||r.ReadInt32()!=car||r.ReadInt32()!=course||r.ReadInt32()!=(int)sky)return null;
                var lap=new BestLap(car,course,sky,length,period);
                float total=r.ReadSingle();
                int count=r.ReadInt32();
                if(count<600||count>fps*540||Math.Abs(total*fps-count)>4)return null;
                for(int j=0;j<count;j++){
                    float s=r.ReadSingle();
                    var p=new CarPose{center=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                        yaw=r.ReadSingle(),pitch=r.ReadSingle(),roll=r.ReadSingle(),brake=r.ReadSingle(),steer=r.ReadSingle()};
                    p.stopLight=p.brake;
                    for(int i=0;i<4;i++){p.heights[i]=r.ReadSingle();p.wheelTurn[i]=r.ReadSingle();p.wheelSpin[i]=r.ReadSingle();}
                    lap.sample.Add(new Motion(p,s));
                }
                lap.Finish(total);
                return lap;
            }catch(Exception e){Debug.LogWarning("Lap read: "+e.Message);return null;}
        }
    }
}
