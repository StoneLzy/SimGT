using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // The terrain exported by circuits.terrain is one continuous height field
    // throughout this square. Never use a garage, billboard or alpha texture
    // as an occluder. Do not cull the terrain itself or its distant ranges.
    internal sealed class GroundSight : IDisposable
    {
        const int Side=400,Step=8,Half=Side*Step/2;
        sealed class Ground
        {
            internal readonly float[] low=new float[Side*Side],high=new float[Side*Side];
            internal bool ready,checkedCells;
            internal int count;
            internal Ground(){
                Array.Fill(low,float.PositiveInfinity);Array.Fill(high,float.NegativeInfinity);
            }
            internal void Add(in Part part){
                var mesh=part.mesh;
                if(ready||!mesh.isReadable||mesh.vertexBufferCount!=1||mesh.subMeshCount!=1||
                    mesh.GetVertexBufferStride(0)!=36||mesh.GetIndexStart(0)!=0||mesh.GetBaseVertex(0)!=0||
                    mesh.GetVertexAttributeOffset(VertexAttribute.Position)!=0)return;
                using var raw=Mesh.AcquireReadOnlyMeshData(mesh);
                var points=raw[0].GetVertexData<float>();
                bool small=mesh.indexFormat==IndexFormat.UInt16;
                var index=small?raw[0].GetIndexData<ushort>():default;
                var wide=small?default:raw[0].GetIndexData<int>();
                int n=(int)mesh.GetIndexCount(0);
                var o=part.pivot;
                for(int i=0;i<n;i+=3){
                    int a=9*(small?index[i]:wide[i]);
                    int b=9*(small?index[i+1]:wide[i+1]);
                    int c=9*(small?index[i+2]:wide[i+2]);
                    float ax=points[a],ay=points[a+1],az=points[a+2];
                    float bx=points[b],by=points[b+1],bz=points[b+2];
                    float cx=points[c],cy=points[c+1],cz=points[c+2];
                    int x0=Math.Max(0,Cell(o.x+Math.Min(ax,Math.Min(bx,cx))));
                    int x1=Math.Min(Side-1,Cell(o.x+Math.Max(ax,Math.Max(bx,cx))));
                    int z0=Math.Max(0,Cell(o.z+Math.Min(az,Math.Min(bz,cz))));
                    int z1=Math.Min(Side-1,Cell(o.z+Math.Max(az,Math.Max(bz,cz))));
                    float lo=o.y+Math.Min(ay,Math.Min(by,cy)),hi=o.y+Math.Max(ay,Math.Max(by,cy));
                    // A triangle's entire bounding rectangle is included.
                    // This overestimates uncertainty on steep banks.
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                        int j=z*Side+x;
                        if(low[j]>lo)low[j]=lo;
                        if(high[j]<hi)high[j]=hi;
                    }
                }
                count+=n/3;
            }
            internal void Seal(int expected){
                if(checkedCells||count!=expected)return;
                checkedCells=true;
                for(int i=0;i<low.Length;i++)if(low[i]>high[i])return;
                ready=true;
            }
        }
        static int Cell(float v)=>Mathf.FloorToInt((v+Half)/Step);
        // The existing importer discards CPU data after first attachment.
        // Keep only these bounds with the package for as long as it lives.
        static readonly ConditionalWeakTable<ModelAsset,Ground> fields=new();
        readonly struct Block {
            internal readonly MeshRenderer renderer;
            internal readonly Bounds bounds;
            internal readonly ShadowCastingMode mode;
            internal Block(MeshRenderer r){
                renderer=r;mode=r.shadowCastingMode;
                var box=r.localBounds;
                box.center+=r.transform.localPosition;
                box.Expand(1.0f);
                bounds=box;
            }
        }
        readonly List<Block> blocks=new(),hidden=new();
        readonly Camera eye;
        readonly Transform root;
        readonly Plane[] planes=new Plane[6];
        Ground ground;
        int expected;
        internal GroundSight(Transform parent,Camera lens){
            root=parent;eye=lens;
            Camera.onPreCull+=Cull;Camera.onPostRender+=Restore;
        }
        internal void Read(ModelAsset pack,in Part part){
            if(part.surface!="Field"||!part.name.EndsWith("Surrounding landscape",StringComparison.Ordinal))return;
            if(ground==null){
                // Verified sheets only. See Tests/GroundSight.py. Missing or
                // changed packages default to normal frustum culling.
                expected=pack.name switch{
                    "Suzuka"=>275642,"Imola"=>285841,"Fuji"=>244768,"Brands"=>278479,
                    "Laguna"=>208733,"Monza"=>292267,"Spa"=>302529,"Spielberg"=>283127,"Island"=>282457,_=>0
                };
                if(expected>0)ground=fields.GetValue(pack,_=>new Ground());
            }
            if(expected>0)ground.Add(part);
        }
        internal void Add(in Part part,MeshRenderer renderer){
            if(ground==null||part.surface=="Field")return;
            if(!ground.ready)ground.Seal(expected);
            if(!ground.ready)return;
            if(part.surface is not ("World" or "Safety" or "Wood" or "Branch" or "Uniform" or "Concrete"))return;
            if(part.name.StartsWith("Park •",StringComparison.Ordinal)||part.mesh.GetIndexCount(0)<4500)return;
            var bounds=part.mesh.bounds.size;
            if(bounds.x>=300||bounds.z>=300)return;
            blocks.Add(new Block(renderer));
        }
        static readonly float[] samples={.32f,.48f,.22f,.62f,.13f,.74f,.83f,.91f};
        bool Covered(Vector3 origin,Bounds bounds){
            Vector3 centre=bounds.center-origin,ext=bounds.extents;
            float top=centre.y+ext.y;
            var low=ground.low;
            foreach(float t in samples){
                float x=origin.x+t*centre.x,z=origin.z+t*centre.z;
                int u=Cell(x),v=Cell(z);
                float height=origin.y+.32f+t*top;
                if((uint)u>=Side||(uint)v>=Side||low[v*Side+u]<=height)continue;
                int x0=Cell(x-t*ext.x),x1=Cell(x+t*ext.x);
                int z0=Cell(z-t*ext.z),z1=Cell(z+t*ext.z);
                if(x0<0||z0<0||x1>=Side||z1>=Side)continue;
                // At this fraction of every sightline to the block, even
                // the top is below the terrain's lower bound. The eye has
                // been checked above it. Every ray must cross opaque ground.
                bool sealedOff=true;
                for(int j=z0;j<=z1&&sealedOff;j++){
                    int end=j*Side+x1;
                    for(int i=j*Side+x0;i<=end;i++)if(low[i]<=height){sealedOff=false;break;}
                }
                if(sealedOff)return true;
            }
            return false;
        }
        void Cull(Camera cam){
            if(cam==eye&&hidden.Count>0)Restore(cam);
            if(cam!=eye||ground==null||!ground.ready||!root||!root.gameObject.activeInHierarchy||
                cam.orthographic||cam.nearClipPlane>.12f||cam.farClipPlane<3200||
                (cam.cullingMask&(1<<VFX.Floor))==0||!root.localToWorldMatrix.isIdentity)return;
            var p=cam.transform.position;
            // Test the near plane as well as the eye. A free camera can
            // move below the local surface or straddle a cell boundary.
            int x0=Cell(p.x-.4f),x1=Cell(p.x+.4f),z0=Cell(p.z-.4f),z1=Cell(p.z+.4f);
            if(x0<0||z0<0||x1>=Side||z1>=Side)return;
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                if(p.y<=ground.high[z*Side+x]+.4f)return;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            foreach(var block in blocks){
                if(block.bounds.SqrDistance(p)<300*300||!GeometryUtility.TestPlanesAABB(planes,block.bounds))continue;
                if(!Covered(p,block.bounds)||block.renderer.shadowCastingMode!=block.mode)continue;
                // Keep its shadow pass. Restore immediately after the main
                // camera so all reflection and mirror views stay independent.
                hidden.Add(block);
                block.renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            }
        }
        void Restore(Camera cam){
            if(cam!=eye||hidden.Count==0)return;
            foreach(var block in hidden)block.renderer.shadowCastingMode=block.mode;
            hidden.Clear();
        }
        public void Dispose(){
            Camera.onPreCull-=Cull;Camera.onPostRender-=Restore;
            Restore(eye);
        }
    }
}
