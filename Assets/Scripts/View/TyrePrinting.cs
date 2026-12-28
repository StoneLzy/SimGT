using System;
using UnityEngine;

namespace SimGT
{
    // Local wheel space is common to the studio model and its three race
    // meshes. Use the measured rubber, never the bounds of the rim or hub.
    internal sealed class TyrePrinting
    {
        static readonly Texture2D[] stamps=new Texture2D[Compound.All.Length];
        static readonly int sizeID=Shader.PropertyToID("_TyreFit");
        static readonly int treadID=Shader.PropertyToID("_TreadType");
        static readonly int inkID=Shader.PropertyToID("_TyreInk");
        static readonly int textureID=Shader.PropertyToID("_FinishMap");
        static MaterialPropertyBlock block;
        internal readonly MeshRenderer renderer;
        readonly Vector4 fit;
        internal int compound{get;private set;}=-1;
        internal TyrePrinting(MeshRenderer r,Bounds b,float hand){
            renderer=r;
            fit=new Vector4(Mathf.Max(b.extents.y,b.extents.z),b.extents.x,b.center.x,hand);
        }
        internal TyrePrinting(MeshRenderer r,TyrePrinting installed){
            renderer=r;fit=installed.fit;
        }
        internal void Set(int index){
            if(compound==index||index<0||index>=stamps.Length)return;
            compound=index;
            var c=Compound.All[index];
            var colour=(Tyre)index switch{
                Tyre.Soft or Tyre.ComfortSoft or Tyre.SportSoft=>0xe43729,
                Tyre.RaceMedium or Tyre.Sport or Tyre.Touring=>0xf2bd35,
                Tyre.Intermediate=>0x48b88a,Tyre.Rain=>0x499bed,
                Tyre.Drift=>0xf67b32,_=>0xeee9db
            };
            if(!stamps[index])stamps[index]=PlateStamp.RubberLabel(c.code);
            block??=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetVector(sizeID,fit);
            block.SetVector(treadID,new Vector4(c.family,c.channels,c.intermediate?1:0,c.grip));
            block.SetVector(inkID,VFX.Hex(colour).linear);
            block.SetTexture(textureID,stamps[index]);
            renderer.SetPropertyBlock(block);
        }
    }

    public sealed partial class RoadCar
    {
        readonly TyrePrinting[] tyres=new TyrePrinting[8];
        int mountedCompound=-1;
        internal TyrePrinting TyreAt(int i)=>tyres[i+(setup.rims==0?0:4)];
        void RegisterTyre(Transform tr,Part p,int wheel,bool forged){
            if(ghost||!(p.surface=="Rubber"||p.surface.StartsWith("Rubber@",StringComparison.Ordinal)))return;
            tyres[wheel+(forged?4:0)]=new TyrePrinting(tr.GetComponent<MeshRenderer>(),p.mesh.bounds,
                wheel%2==0?1:-1);
        }
        void DressTyres(int compound){
            if(ghost||mountedCompound==compound)return;
            mountedCompound=compound;
            for(int i=0;i<4;i++)TyreAt(i)?.Set(compound);
        }
    }
}
