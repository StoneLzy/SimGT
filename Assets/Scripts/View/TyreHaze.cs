using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // Integrate small volumes along recorded contact trajectories. Every eye
    // and playback rate sees the same plume. No particles are born per frame.
    public sealed class TyreHaze:IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 world;
            public Vector4 center,axis,scale;
        }
        static readonly int[] box={
            0,2,3,3,1,0,4,5,7,7,6,4,
            0,4,6,6,2,0,1,3,7,7,5,1,
            0,1,5,5,4,0,2,6,7,7,3,2
        };
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        const int span=60;
        readonly Vertex[] corners;
        readonly Material material;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Session session;
        int used;
        internal int Volumes=>used;
        public TyreHaze(Transform parent,Session race){
            session=race;
            int limit=span*4*race.field.Length;
            corners=new Vertex[limit*8];
            var indices=new ushort[limit*36];
            for(int j=0;j<limit;j++)for(int i=0;i<36;i++)indices[j*36+i]=(ushort)(j*8+box[i]);
            mesh=new Mesh{name="Contact trajectories"};mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4));
            mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices,0,0,indices.Length,flags);
            mesh.subMeshCount=1;
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*5200);
            material=VFX.Paint("TyreHaze");material.renderQueue=3088;
            renderer=VFX.Draw(parent,"Tyre haze and verge dust",mesh,material,VFX.Effects,false,false);
            renderer.enabled=false;
        }
        static Vector3 Patch(in CarPose p,Spec spec,int j){
            var m=spec.model;
            float side=(j%2==0?-.5f:.5f)*(j<2?spec.fit.trackF:spec.fit.trackR);
            var point=p.center+p.Heading*new Vector3(side,0,(j<2?.5f:-.5f)*m.wheelbase);
            point.y=p.heights[j]-(j<2?m.radiusF:m.radiusR)+.018f;
            return point;
        }
        public void Draw(Replay tape,float time,Camera lens){
            used=0;
            int high=Mathf.Min(tape.written-1,Mathf.FloorToInt(time*Replay.frames));
            int low=Mathf.Max(high-span+1,Mathf.Max(0,tape.written-Replay.capacity)+1);
            Vector3 eye=lens.transform.position,facing=lens.transform.forward;
            for(int k=low;k<=high;k++){
                int slot=k%Replay.capacity*tape.cars;
                int before=(k-1)%Replay.capacity*tape.cars;
                float age=time-k/(float)Replay.frames;
                for(int i=0;i<tape.cars;i++){
                    ref readonly var p=ref tape.samples[slot+i].pose;
                    if(p.residue.sqrMagnitude<.000016f)continue;
                    var ray=p.center-eye;
                    if(ray.sqrMagnitude>37636||Vector3.Dot(facing,ray)<-9)continue;
                    var model=session.field[i].car.spec;
                    for(int j=0;j<4;j++){
                        float amount=p.residue[j];
                        if(Mathf.Abs(amount)<.004f)continue;
                        bool dust=amount<0;
                        float burning=SMath.Smooth((amount-1f)*.56f);
                        float life=dust?.971f:1.473f;
                        if(age>=life)continue;
                        var end=Patch(p,model,j);
                        var travel=end-Patch(tape.samples[before+i].pose,model,j);
                        float dist=travel.magnitude;
                        if(dist>3.6f)continue;
                        var axis=dist>.004f?travel/dist:p.Forward;
                        float t=age/life;
                        // Start at contact. Rolling wakes entrain a fraction
                        // of the forward velocity, then disperse with wind.
                        Vector3 at=end+travel*(-.52f+1.44f*(1-Mathf.Exp(-6.8f*age)));
                        float gust=age*age;
                        at.x+=.421f*gust;at.z-=.236f*gust;
                        float swirl=Mathf.PerlinNoise(.149f*end.x+2.1f,.149f*end.z+age*.144f)-.5f;
                        float updraft=Mathf.PerlinNoise(.217f*end.x+age*.28f,13.14f+.217f*end.z);
                        float wake=SMath.Sat(dist*1.88f)*(1-Mathf.Exp(-6.17f*age));
                        float spread=wake*(.71f+.74f*updraft);
                        // The shear layer behind the tyre opens quickly into
                        // a pair of eddies, then mixes with the wider wake.
                        at+=Vector3.Cross(Vector3.up,axis)*(spread*(.81f*swirl+(j%2==0?1:-1)*(.39f*age-.078f)));
                        at.y+=.053f+age*(dust?.285f:.319f)+spread*(.38f*updraft+.05f);
                        // The hot rubber plume folds into the wheel wake and
                        // widens as the two trails mix behind a sliding car.
                        float billow=burning*(1-Mathf.Exp(-5f*age));
                        at.y+=billow*(.064f+age*.18f+.135f*updraft);
                        float radius=.135f+age*(dust?.617f:.577f)+.434f*spread+billow*.25f;
                        float height=.096f+age*(dust?.451f:.535f)+.414f*spread+billow*.21f;
                        float reach=Mathf.Max(.214f,dist*1.106f)+age*.413f+.233f*spread;
                        float weight=Mathf.SmoothStep(0,1,age*23)*(1-SMath.Smooth(t))/
                            ((1+age*1.65f)*(1+age*1.12f));
                        // Stationary spinning wheels overlap much more than
                        // a moving car, so normalise by the swept distance.
                        float density=amount*weight*Mathf.Lerp(.734f,1,SMath.Sat(dist*3.61f));
                        if(Mathf.Abs(density)<.0011f)continue;
                        Add(at,axis,density,age,radius,height,reach);
                    }
                }
            }
            renderer.enabled=used>0;
            if(used==0)return;
            lens.depthTextureMode|=DepthTextureMode.Depth;
            mesh.SetVertexBufferData(corners,0,0,used*8,0,flags);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,used*36),flags);
        }
        void Add(Vector3 at,Vector3 z,float density,float age,float radius,float height,float length){
            var x=Vector3.Cross(Vector3.up,z).normalized;
            var y=Vector3.Cross(z,x);
            var v=new Vertex{
                center=new Vector4(at.x,at.y,at.z,age),axis=new Vector4(z.x,z.y,z.z,density),
                scale=new Vector4(1/radius,1/height,1/length,0)
            };
            for(int i=0;i<8;i++){
                v.world=at+z*((i&4)==0?-length:length)+x*((i&1)==0?-radius:radius)+y*((i&2)==0?-height:height);
                corners[8*used+i]=v;
            }
            used++;
        }
        public void Dispose(){
            VFX.Drop(material);VFX.Drop(mesh);
        }
    }
}
