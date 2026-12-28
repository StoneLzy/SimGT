using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // The projection axes below are also used by the interactive camera.
    // Front, rear and upper are viewed from outside, with the nose up
    // in plan view. Perpendicular drag always follows the pointer.
    internal readonly struct PlanarView
    {
        public readonly Vector3 normal,right,up,centre;
        public readonly Vector2 size;
        public readonly Rect tile;
        public PlanarView(Model m,int side){
            bool broad=side<2,plan=side==2;
            normal=side switch{
                0=>Vector3.left,1=>Vector3.right,2=>Vector3.up,3=>Vector3.forward,_=>Vector3.back
            };
            up=plan?Vector3.forward:Vector3.up;
            right=Vector3.Cross(up,-normal);
            size=new Vector2(broad?m.length:m.width,plan?m.length:m.height);
            centre=new Vector3(0,.5f*m.height,m.BumperBias);
            tile=broad?new Rect(0,side*.25f,1,.25f):plan?new Rect(0,.5f,.5f,.5f):
                new Rect(.5f,.5f+(side-3)*.25f,.5f,.25f);
        }
    }

    // Baked premultiplied sRGB atlas. One submission per edit irrespective of
    // layer count. No RenderTexture, mesh or draw calls for a stock design.
    internal sealed class VinylPress : IDisposable
    {
        readonly List<Vector3> points=new List<Vector3>(256);
        readonly List<Color> inks=new List<Color>(256);
        readonly List<Vector4> symbols=new List<Vector4>(256);
        readonly List<Vector2> clips=new List<Vector2>(256);
        readonly List<int> triangles=new List<int>(384);
        readonly Mesh mesh;
        readonly Material press;
        readonly RenderTexture atlas;
        readonly CommandBuffer buffer;
        Setup baked;
        internal Texture Map=>atlas;
        internal VinylPress(bool large){
            int size=large?2048:1024;
            atlas=new RenderTexture(size,size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                name="Panel transfers",useMipMap=true,autoGenerateMips=false,filterMode=FilterMode.Trilinear,
                anisoLevel=4,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave
            };
            mesh=new Mesh{name="Transfer shapes",hideFlags=HideFlags.DontSave};
            mesh.MarkDynamic();
            press=VFX.Paint("Vinyl",-1,Resources.Load<Texture2D>("FX/Letterforms"));
            buffer=new CommandBuffer{name="Bake livery"};
        }
        public void Bake(Setup a){
            if(baked!=null&&baked.SameMarks(a)&&atlas.IsCreated())return;
            if(!atlas.IsCreated())atlas.Create();
            baked=a.Copy();
            points.Clear();inks.Clear();symbols.Clear();clips.Clear();triangles.Clear();
            var m=Model.All[a.car];
            foreach(var d in a.marks){
                if(d.hidden||d.alpha<=0)continue;
                Draw(m,d,false);
                if(d.pair&&d.side<2)Draw(m,d,true);
            }
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetColors(inks);
            mesh.SetUVs(0,symbols);mesh.SetUVs(1,clips);mesh.SetTriangles(triangles,0,false);
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*16);
            buffer.Clear();
            buffer.SetRenderTarget(atlas);buffer.ClearRenderTarget(false,true,Color.clear);
            if(points.Count>0)buffer.DrawMesh(mesh,Matrix4x4.identity,press,0,0);
            buffer.GenerateMips(atlas);
            Graphics.ExecuteCommandBuffer(buffer);
        }
        void Draw(Model m,Mark d,bool paired){
            var projection=new PlanarView(m,paired?1-d.side:d.side);
            var size=projection.size;
            var tile=projection.tile;
            float theta=(paired?-1:1)*d.angle*Mathf.Deg2Rad,cs=Mathf.Cos(theta),sn=Mathf.Sin(theta);
            float sx=paired?-1:1;
            var offset=new Vector2(.5f+d.x*sx*.001f,.5f+d.y*.001f);
            var ink=VFX.Hex(d.rgb).linear;
            ink.a=d.alpha*.01f;
            // Opposite-side numbers read left-to-right. Asymmetric motifs
            // can be mirrored separately without mirroring the lettering.
            bool mirror=d.reverse^(paired&&!d.Lettering);
            void Quad(float x,float y,float w,float h,int shape,int id,Color colour){
                int n=points.Count;
                for(int k=0;k<4;k++){
                    float a=k==1||k==2?1:-1,b=k>=2?1:-1;
                    float u=(a*w+x)*(mirror?-1:1)*.0005f*d.w*size.x;
                    float v=(b*h+y)*.0005f*d.h*size.y;
                    var clip=offset+new Vector2((cs*u-sn*v)/size.x,(sn*u+cs*v)/size.y);
                    points.Add(new Vector3(tile.x+clip.x*tile.width,tile.y+clip.y*tile.height,0));
                    clips.Add(clip);
                    inks.Add(colour);
                    symbols.Add(new Vector4(a,b,shape,id));
                }
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
                triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
            }
            if(!d.Lettering){Quad(0,0,1,1,d.shape,0,ink);return;}
            bool plate=d.shape==(int)Stencil.Plate;
            if(plate)Quad(0,0,1,1,(int)Stencil.Ellipse,0,ink);
            var label=d.text;
            if(string.IsNullOrWhiteSpace(label))return;
            if(plate){
                bool light=ink.r*.2126f+ink.g*.7152f+ink.b*.0722f>.265f;
                ink=light?new Color(.012f,.016f,.02f,ink.a):new Color(.97f,.97f,.97f,ink.a);
            }
            float span=plate?.773f:1;
            float advance=2*span/label.Length;
            for(int j=0;j<label.Length;j++){
                int id=Mark.Alphabet.IndexOf(label[j]);
                if(id<0||label[j]==' ')continue;
                Quad(advance*(j+.5f)-span,0,advance*.652f,plate?.83f:1,(int)Stencil.Type,id,ink);
            }
        }
        public void Dispose(){
            buffer.Release();atlas.Release();VFX.Drop(atlas);VFX.Drop(mesh);VFX.Drop(press);
        }
    }
}
