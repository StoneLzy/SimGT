using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SimGT
{
    // One secondary ray per reflective fragment across selected cars. Each
    // instance is a rigid change of coordinates into an immutable hierarchy.
    // Baked, simplified geometry is shared by all instances of the same car.
    public sealed class RayScene:IDisposable
    {
        readonly Matrix4x4[] local=new Matrix4x4[8];
        readonly Vector4[] colour=new Vector4[8],shape=new Vector4[8],stripe=new Vector4[8];
        readonly Vector4[] lamps=new Vector4[8];
        readonly int[] root=new int[Model.All.Length];
        ComputeBuffer nodes,triangles;
        readonly MetalReflections rt;
        public bool Hardware=>rt!=null&&rt.Ready;
        RoadCar last;
        readonly RoadCar[] instances=new RoadCar[8],active=new RoadCar[8];
        int count;
        public int ReceiverCount{get;private set;}
        public int TraceLines{get;private set;}
        void Select(int mask){
            for(int j=0;j<ReceiverCount;j++){
                var old=active[j];
                bool keep=false;
                for(int i=0;i<count;i++)if((mask&(1<<i))!=0&&old==instances[i]){keep=true;break;}
                if(!keep&&old.root)old.Rays(false);
                active[j]=null;
            }
            ReceiverCount=0;
            for(int i=0;i<count;i++)if((mask&(1<<i))!=0){
                var car=instances[i];
                car.Rays(true,Hardware);
                active[ReceiverCount++]=car;
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Node {public Vector3 min;public int skip;public Vector3 max;public int start;}
        [StructLayout(LayoutKind.Sequential)]
        struct Triangle {public Vector4 a,b,c;}
        public RayScene(){
            if(SystemInfo.graphicsShaderLevel<45||!SystemInfo.supportsComputeShaders)return;
            var asset=Resources.Load<TextAsset>("Radiance/VehicleRays");
            if(!asset)return;
            byte[] blob=asset.bytes;
            using var r=new BinaryReader(new MemoryStream(blob));
            if(r.ReadUInt32()!=0x32524753u||r.ReadInt32()!=root.Length)throw new InvalidDataException("Vehicle reflection catalogue");
            for(int i=0;i<root.Length;i++)root[i]=r.ReadInt32();
            int n=r.ReadInt32(),m=r.ReadInt32();
            int offset=(int)r.BaseStream.Position;
            if(n<=0||m<=0||offset+32L*n+48L*m!=blob.Length)throw new InvalidDataException("Secondary meshes");
            var boxes=MemoryMarshal.Cast<byte,Node>(new ReadOnlySpan<byte>(blob,offset,32*n));
            var geometry=MemoryMarshal.Cast<byte,Triangle>(new ReadOnlySpan<byte>(blob,offset+n*32,48*m));
            rt=new MetalReflections(blob);
            nodes=new ComputeBuffer(n,32);triangles=new ComputeBuffer(m,48);
            nodes.SetData(boxes.ToArray());triangles.SetData(geometry.ToArray());
            Shader.SetGlobalBuffer("_RayNodes",nodes);Shader.SetGlobalBuffer("_RayFacets",triangles);
        }
        void Instance(RoadCar car){
            if(count>=8||car==null||!car.root||!car.root.activeInHierarchy||car.passage>.38f)return;
            var s=car.setup;
            Matrix4x4 matrix=car.hull.worldToLocalMatrix;
            if(!rt.Ready&&count>0&&(car.pose.center-last.pose.center).sqrMagnitude>29*29)return;
            instances[count]=car;
            Color c=Finishes.Get(s.paint).linear;
            Color accent=Finishes.Get(s.accent).linear;
            local[count]=matrix;
            colour[count]=new Vector4(c.r,c.g,c.b,root[s.car]);
            stripe[count]=new Vector4(accent.r,accent.g,accent.b,s.stripes);
            shape[count]=new Vector4(s.wing,s.BodyOptions,car.pose.stopLight,s.Hardtop?1:0);
            lamps[count]=new Vector4(car.Beam,car.pose.gear==0&&car.model.HasReversingLamp?1:0,s.car,car.pose.stopLight);
            if(rt.Ready)rt.Car(count,car);
            count++;
        }
        public void Focus(RoadCar subject,RoadCar[] field,int grade){
            if(nodes==null)return;
            last=grade>=2?subject:null;
            count=0;
            if(last!=null&&last.root&&last.root.activeInHierarchy){
                Instance(subject);
                if(field!=null)foreach(var other in field)if(subject!=other)Instance(other);
                Shader.SetGlobalMatrixArray("_RayLocal",local);
                Shader.SetGlobalVectorArray("_RayBase",colour);
                Shader.SetGlobalVectorArray("_RayDecal",stripe);
                Shader.SetGlobalVectorArray("_RayOptions",shape);
                Shader.SetGlobalVectorArray("_RayLamps",lamps);
            }
            Shader.SetGlobalInt("_RayCount",count);
        }
        public void Draw(Camera camera,bool studio,int grade){
            bool scene=count>0&&last!=null&&last.root;
            bool self=grade==3||studio;
            // In the cockpit the driver's own mirrors have camera feeds.
            // Traffic remains eligible for the shared Metal visibility pass.
            bool focal=scene&&!last.Cockpit&&(self||count>1)&&(camera.cullingMask&(1<<last.root.layer))!=0;
            bool hw=(focal||scene&&grade==3&&count>1)&&rt.Ready&&rt.Draw(camera,last,count,self,grade);
            Select(hw?rt.Receivers:!Hardware&&focal?1:0);
            TraceLines=hw?rt.Lines:0;
            Shader.SetGlobalInt("_RayCount",ReceiverCount>0?count:0);
            Shader.SetGlobalFloat("_NativeTrace",hw?1:0);
        }
        public void Dispose(){
            Select(0);
            Shader.SetGlobalFloat("_NativeTrace",0);rt?.Dispose();
            Shader.SetGlobalInt("_RayCount",0);nodes?.Release();triangles?.Release();
            nodes=null;triangles=null;
        }
    }
}
