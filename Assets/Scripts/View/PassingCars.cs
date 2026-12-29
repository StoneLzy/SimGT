using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        // 0 for ordinary traffic. Only the race presenter writes this value.
        internal float passage;
    }

    // A car is one translucent surface, not dozens of stacked panes. While
    // passing, draw its actual renderers with their current materials, LOD,
    // registration, driver and wheel pose into a shared private depth layer.
    // Its nearest visible points then depth-test against the solid scene.
    internal sealed class PassingCars:IDisposable
    {
        const int Isolated=29; // excluded from the game camera masks
        const CameraEvent Phase=CameraEvent.BeforeForwardAlpha;
        static readonly int colour=Shader.PropertyToID("_TransitColour"),
            depth=Shader.PropertyToID("_TransitDepth"),blend=Shader.PropertyToID("_TransitWeight"),
            cabin=Shader.PropertyToID("_TransitCabin");
        internal enum Lens { Primary,Rear,Water }

        sealed class Subject
        {
            internal readonly RoadCar car;
            readonly MeshRenderer[] parts;
            readonly int[] layers;
            readonly MeshRenderer[] glass;
            internal PassingEnvelope sample;
            internal PassingEnvelope.Fade fade;
            internal float request,distance;
            internal bool jump;
            internal Subject(RoadCar car){
                this.car=car;
                parts=car.root.GetComponentsInChildren<MeshRenderer>(true);
                layers=new int[parts.Length];glass=new MeshRenderer[parts.Length];
                for(int i=0;i<parts.Length;i++){
                    int layer=parts[i].gameObject.layer;
                    layers[i]=(VFX.CarMask&(1<<layer))!=0?layer:-1;
                }
            }
            internal void Measure(float delta,bool cut){
                var previous=sample;
                if(!car.root||!car.root.activeInHierarchy||car.ghost){
                    sample=default;jump=true;return;
                }
                var m=car.model;
                bool extended=car.setup.splitter>0&&car.lipReach.y>0;
                float front=extended?Mathf.Max(m.bumper,car.lipReach.y):m.bumper;
                float rear=m.bumper-m.length;
                float width=extended?Mathf.Max(car.fit.width,2*car.lipReach.x):car.fit.width;
                Vector3 centre=car.hull.TransformPoint(0,0,(front+rear)*.5f);
                var p=car.pose;
                sample=new PassingEnvelope(centre.x,centre.y,centre.z,p.yaw,width,front-rear,m.height,p.gear==0?-p.speed:p.speed);
                jump=cut||sample.Travel(previous,delta);
            }
            internal void Apply(float amount){
                bool switchLayer=(car.passage>0)!=(amount>0);
                car.passage=amount;
                if(!switchLayer)return;
                for(int i=0;i<parts.Length;i++){
                    if(layers[i]>=0&&parts[i])parts[i].gameObject.layer=amount>0?Isolated:layers[i];
                }
            }
            internal bool Visible(Camera lens,Plane[] planes){
                if(car.passage<=0||!car.root||!car.root.activeInHierarchy||
                    (lens.cullingMask&(1<<car.root.layer))==0)return false;
                var bounds=car.MotionBounds;
                var p=car.hull.TransformPoint(bounds.center);
                distance=(p-lens.transform.position).sqrMagnitude;
                return GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*bounds.size.magnitude));
            }
            internal void Draw(CommandBuffer cmd,Material resolve){
                int clear=0;
                for(int i=0;i<parts.Length;i++){
                    var part=parts[i];
                    if(layers[i]<0||!part||!part.enabled||!part.gameObject.activeInHierarchy)continue;
                    var material=part.sharedMaterial;
                    if(!material)continue;
                    if(material.renderQueue>2500)glass[clear++]=part;
                    else cmd.DrawRenderer(part,material,0,0);
                }
                for(int i=0;i<clear;i++)cmd.DrawRenderer(glass[i],glass[i].sharedMaterial,0,0);
                // Window-only pixels also need a finite depth for the final
                // composite. This pass leaves their shaded colour unchanged.
                for(int i=0;i<clear;i++)cmd.DrawRenderer(glass[i],resolve,0,1);
            }
        }

        sealed class Projection:IDisposable
        {
            Camera camera;
            CommandBuffer cmd;
            internal CommandBuffer Begin(Camera lens){
                if(cmd==null)cmd=new CommandBuffer{name="Passing traffic"};
                cmd.Clear();
                if(camera!=lens){
                    Detach();
                    camera=lens;camera.AddCommandBuffer(Phase,cmd);
                }
                return cmd;
            }
            internal void Detach(){
                if(camera)camera.RemoveCommandBuffer(Phase,cmd);
                camera=null;
            }
            public void Dispose(){Detach();cmd?.Release();cmd=null;}
        }

        readonly Subject[] fleet,visible;
        readonly Projection[] views={new(),new(),new()};
        readonly Plane[] planes=new Plane[6];
        readonly Material resolve;
        float clock;
        int watch=-1;
        bool recorded;
        internal bool Active{get;private set;}
        internal int Count{get;private set;}
        internal PassingCars(RoadCar[] cars){
            resolve=VFX.Paint("Passing");
            fleet=new Subject[cars.Length];visible=new Subject[cars.Length];
            for(int i=0;i<cars.Length;i++)fleet[i]=new Subject(cars[i]);
        }

        internal bool Step(int focus,float stamp,bool replay){
            float delta=stamp-clock;
            bool handover=focus!=watch;
            bool cut=watch<0||replay!=recorded||delta<-.00001f||delta>.21f;
            if(!cut&&!handover&&Mathf.Abs(delta)<.00001f)return Active;
            clock=stamp;watch=focus;recorded=replay;
            foreach(var s in fleet){s.Measure(delta,cut);s.request=0;}
            for(int i=0;i<fleet.Length;i++){
                var a=fleet[i];
                if(!a.sample.present)continue;
                for(int j=i+1;j<fleet.Length;j++){
                    var b=fleet[j];
                    float k=a.sample.Risk(b.sample);
                    if(k<=0)continue;
                    // The observed car always wins. For any two background
                    // cars the stable entrant ID prevents a switch mid-pass.
                    var other=j==focus?a:b;
                    other.request=Mathf.Max(other.request,k);
                    if(a.jump||b.jump)other.jump=true;
                }
            }
            Count=0;
            foreach(var s in fleet){
                s.fade.Step(s.request,delta,handover||s.jump||!s.sample.present);
                if(s.car==fleet[focus].car||!s.sample.present)s.fade=default;
                s.Apply(s.fade.amount);
                if(s.car.passage>0)Count++;
            }
            if(Active&&Count==0)foreach(var view in views)view.Detach();
            return Active=Count>0;
        }

        internal void Render(Camera lens,Lens pass){
            if(!Active)return;
            var view=views[(int)pass];
            GeometryUtility.CalculateFrustumPlanes(lens,planes);
            int n=0;
            foreach(var item in fleet){
                if(!item.Visible(lens,planes))continue;
                int at=n++;
                while(at>0&&visible[at-1].distance<item.distance){
                    visible[at]=visible[at-1];at--;
                }
                visible[at]=item;
            }
            if(n==0){view.Detach();return;}
            var cmd=view.Begin(lens);
            cmd.SetGlobalFloat(cabin,pass==Lens.Primary&&fleet[watch].car.Cockpit?1:0);
            // The temporary pair exists only on visible overlap frames and
            // is reused for every passing rival, farthest first.
            cmd.GetTemporaryRT(colour,-1,-1,0,FilterMode.Point,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            cmd.GetTemporaryRT(depth,-1,-1,24,FilterMode.Point,RenderTextureFormat.Depth,RenderTextureReadWrite.Linear);
            for(int i=0;i<n;i++){
                var item=visible[i];
                cmd.SetRenderTarget(new RenderTargetIdentifier(colour),new RenderTargetIdentifier(depth));
                cmd.ClearRenderTarget(true,true,Color.clear);
                item.Draw(cmd,resolve);
                cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                cmd.SetGlobalFloat(blend,item.car.passage);
                cmd.DrawProcedural(Matrix4x4.identity,resolve,pass==Lens.Primary?0:2,MeshTopology.Triangles,3);
            }
            cmd.ReleaseTemporaryRT(depth);cmd.ReleaseTemporaryRT(colour);
        }
        public void Dispose(){
            foreach(var item in fleet)item.Apply(0);
            foreach(var view in views)view.Dispose();
            VFX.Drop(resolve);
        }
    }
}
