using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // A single camera-local draw. No per-tuft Transforms, shadow pass,
    // environment capture or per-frame vertex upload. Rows use the exact
    // stationing of the road mesh, so a replay always sees the same plants.
    public sealed class VergeDetail:IDisposable
    {
        struct Row{public Vector4 centre,tangent,left,right,edge;}
        const CameraEvent Pass=CameraEvent.BeforeForwardOpaque;
        readonly Road road;
        readonly ComputeBuffer rows;
        readonly Material material;
        readonly CommandBuffer draw;
        Camera active;
        const int Chunk=6;
        readonly Vector4[] visible=new Vector4[64];
        readonly Plane[] planes=new Plane[6];
        readonly Bounds[] boxes;
        readonly bool[] populated;
        public int DrawnGroups{get;private set;}
        public float Reach{get;private set;}
        public VergeDetail(Road source){
            road=source;
            if(SystemInfo.graphicsShaderLevel<45||road.code=="YM"||road.code=="TK")return;
            var points=new Row[road.length];
            for(int i=0;i<points.Length;i++){
                var a=road.nodes[i];
                points[i]=new Row{centre=road.Superspeedway?new Vector4(a.p.x,1.32f,a.p.z,0):new Vector4(a.p.x,a.height,a.p.z,a.bank),
                    tangent=new Vector4(a.t.x,a.t.z,a.width,road.Superspeedway?0:a.grade),
                    edge=new Vector4(a.left-a.width,a.right-a.width,0,0),
                    left=Span(i,-1),right=Span(i,1)};
            }
            boxes=new Bounds[(points.Length+Chunk-1)/Chunk];
            populated=new bool[boxes.Length];
            for(int block=0;block<boxes.Length;block++){
                int start=block*Chunk;
                Bounds b=new Bounds(road.nodes[start].Point3(),Vector3.zero);
                // The stones behind a paved escape can be over 20 m out.
                // Enclose each strip at both ends, including the timing line.
                for(int i=start;i<Math.Min(points.Length,start+Chunk);i++){
                    int k=(i+1)%points.Length;
                    var p=points[i];
                    bool left=p.left.y>p.left.x,right=p.right.y>p.right.x;
                    populated[block]|=left||right;
                    if(left){
                        b.Encapsulate(road.nodes[i].Point3(-p.tangent.z-p.left.y));
                        b.Encapsulate(road.nodes[k].Point3(-points[k].tangent.z-p.left.y));
                    }
                    if(right){
                        b.Encapsulate(road.nodes[i].Point3(p.tangent.z+p.right.y));
                        b.Encapsulate(road.nodes[k].Point3(points[k].tangent.z+p.right.y));
                    }
                }
                b.Expand(2.4f);
                boxes[block]=b;
            }
            rows=new ComputeBuffer(points.Length,80);rows.SetData(points);
            material=VFX.Paint("Verge");
            material.SetBuffer("_Verge",rows);
            material.SetInt("_Rows",points.Length);
            TerrainPalette.Region(road.code).Bind(material);
            material.SetVector("_Fall",road.code switch{
                "DY"=>Vector4.zero,
                "LS" or "TC"=>new Vector4(0,.012f,.294f,0),
                "SZ" or "FJ"=>new Vector4(.007f,.021f,.294f,0),
                _=>new Vector4(.007f,.018f,.27f,.002f)
            });
            material.SetTexture("_Grass",VFX.Surface(road.code=="LS"?"withered_grass":"grass_ground"));
            material.SetTexture("_Gravel",VFX.Surface("sandy_gravel"));
            draw=new CommandBuffer{name="Near shoulder • turf and stones"};
        }
        Vector4 Span(int i,int side){
            var band=road.Verge(i,side);
            return new Vector4(band.start,band.end,band.rockFrom,band.rockTo);
        }
        public void Show(Camera eye,int quality,bool reference=false){
            if(rows==null)return;
            if(quality<=0)eye=null;
            if(active!=eye){
                if(active)active.RemoveCommandBuffer(Pass,draw);
                active=eye;
                if(eye)eye.AddCommandBuffer(Pass,draw);
            }
            if(!eye)return;
            Vector3 world=eye.transform.position;
            // Select by the camera volume. Adjacent hairpins and pit
            // returns can coexist even when the nearest station changes.
            float halfTan=Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f);
            Reach=Mathf.Clamp((quality==3?52:quality==2?41:31)*.58f/Mathf.Max(.05f,halfTan),31,104);
            GeometryUtility.CalculateFrustumPlanes(eye,planes);
            int count=0;
            float padded=Reach+(reference?80f:2f);
            for(int i=0;i<boxes.Length;i++){
                if(!populated[i]||boxes[i].SqrDistance(world)>padded*padded)continue;
                if(!reference&&!GeometryUtility.TestPlanesAABB(planes,boxes[i]))continue;
                if(count<visible.Length*4)visible[count>>2][count&3]=i*Chunk;
                count++;
            }
            bool contiguous=count>visible.Length*4;
            DrawnGroups=contiguous?boxes.Length:count;
            draw.Clear();
            if(DrawnGroups==0)return;
            int n=quality==3?42:quality==2?27:16;
            material.SetInt("_Density",n);
            material.SetFloat("_Reach",Reach);
            material.SetInt("_Contiguous",contiguous?1:0);
            material.SetVectorArray("_VisibleRows",visible);
            draw.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,12,2*Chunk*n*DrawnGroups);
        }
        public void Dispose(){
            if(active)active.RemoveCommandBuffer(Pass,draw);
            active=null;draw?.Release();rows?.Release();VFX.Drop(material);
        }
    }
}
