using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Local turntable, never added to the racing camera, reflections or audio.
        // A single object mesh serves all finishes. Freeze each view once the
        // moving key has passed and release it immediately on Skip / Back.
        sealed class PresentationCase
        {
            readonly Mesh model;
            readonly Material metal;
            readonly bool coin;
            readonly RenderTexture[] targets;
            int settled;
            public PresentationCase(bool medal,Texture2D mark){
                coin=medal;
                targets=new RenderTexture[medal?1:3];
                model=Load(medal?"Medal":"Cup");
                metal=VFX.Paint("Mint",-1,mark);
            }
            static Mesh Load(string name){
                var source=Resources.Load<TextAsset>("Insignia/Laurel"+name);
                using var input=new BinaryReader(new MemoryStream(source.bytes,false));
                if(input.ReadUInt32()!=0x4d414753)throw new InvalidDataException("Invalid presentation model "+name);
                int n=input.ReadInt32(),m=input.ReadInt32();
                var positions=new Vector3[n];var normals=new Vector3[n];var surface=new Vector2[n];var indices=new ushort[m];
                for(int i=0;i<n;i++){
                    positions[i]=new Vector3(input.ReadInt16(),input.ReadInt16(),input.ReadInt16())*(1/24576f);
                    normals[i]=new Vector3(input.ReadInt16(),input.ReadInt16(),input.ReadInt16())*(1/32767f);
                    surface[i].x=input.ReadByte();
                }
                for(int i=0;i<m;i++)indices[i]=input.ReadUInt16();
                var mesh=new Mesh{name=name,vertices=positions,normals=normals,uv=surface};
                mesh.SetIndices(indices,MeshTopology.Triangles,0);
                mesh.UploadMeshData(true);
                return mesh;
            }
            public RenderTexture View(int grade,float seconds,float span){
                int i=coin?0:grade-1;
                // A maximum of 3 x 384² colour/depth pairs, never screen-sized.
                // Mip reduction also removes aliasing on the narrow, polished rim.
                int side=Mathf.Clamp(Mathf.CeilToInt(span/8)*16,192,384);
                ref RenderTexture target=ref targets[i];
                if(!target||target.width!=side){
                    VFX.Release(ref target);
                    target=VFX.Target(side,side,16,"SimGT / "+model.name,false,true);
                    settled&=~(1<<i);
                }
                if((settled&(1<<i))!=0)return target;
                float contact=coin?.44f:.38f;
                float spin=Mathf.Clamp01(seconds/(contact+.134f)),remaining=1-spin;
                float turn=remaining*remaining*(coin?161:115);
                float u=Mathf.Clamp01((seconds-contact)/.396f);
                float ring=-Mathf.Sin(u*2*Mathf.PI)*(1-u)*5.4f;
                float final=coin?-6.1f:grade==3?0:grade==2?11:-11;
                float lean=coin?8:9.5f;
                var rotation=Quaternion.Euler(lean-13*remaining,final+turn+ring,remaining*(coin?-18:9));
                float sweep=(seconds-contact-(coin?.24f:.34f))/.253f;
                float energy=(1-Smooth01(Mathf.Abs(sweep)))*(grade==3?1.32f:.78f);
                metal.SetMatrix("_Spin",Matrix4x4.Rotate(rotation));
                metal.SetVector("_Finish",new Vector4(coin?1:0,grade,sweep*1.41f,energy));
                var previous=RenderTexture.active;
                try{
                    RenderTexture.active=target;
                    GL.Clear(true,true,Color.clear);
                    metal.SetPass(0);
                    UnityEngine.Graphics.DrawMeshNow(model,Matrix4x4.identity);
                }finally{RenderTexture.active=previous;}
                target.GenerateMips();
                if(sweep>1)settled|=1<<i;
                return target;
            }
            public void Release(){
                for(int i=0;i<targets.Length;i++)VFX.Release(ref targets[i]);
                VFX.Drop(metal);VFX.Drop(model);
            }
        }
        PresentationCase mintCase;
        void RetirePrize(){mintCase?.Release();mintCase=null;}
        void Prize(bool coin,int grade,float cx,float cy,float span,float seconds){
            if(seconds<=0||opacity<.0001f)return;
            float contact=coin?.44f:.38f;
            float t=Mathf.Clamp01(seconds/contact);
            float u=Smooth01(t);
            float settle=Mathf.Clamp01((seconds-contact)/.36f);
            float catchLight=Mathf.Sin(Mathf.PI*settle)*(1-settle);
            float diameter=span*(.68f+.32f*u+.064f*catchLight);
            float alpha=Smooth01(t*2.65f);
            cy+=span*((1-u)*.28f+.038f*catchLight);
            mintCase??=new PresentationCase(coin,Motif("SimGT"));
            var rt=mintCase.View(grade,seconds,span*unit);
            Image(pool,cx-span*.54f,cy+span*.341f,span*1.08f,span*.203f,Shade(.83f*u));
            Photo(rt,cx-diameter*.5f,cy-diameter*.5f,diameter,diameter,Snow(alpha));
        }
    }
}
