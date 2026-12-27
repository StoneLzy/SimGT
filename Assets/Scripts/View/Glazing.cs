using UnityEngine;
using System.IO;

namespace SimGT
{
    // Values exported by Blender's wetkit.py. Both visual geometry and
    // water removal consume the same radius, axis and polynomial fit.
    public sealed class Glazing:System.IDisposable
    {
        static readonly string[] keys={"_Pane","_SplineA","_SplineB","_ArmA","_ArmB","_Throw"};
        readonly Vector4[] fit=new Vector4[6];
        public readonly Material left,right;
        Material screen,original,clear;
        readonly System.Collections.Generic.List<MeshRenderer> panes=new System.Collections.Generic.List<MeshRenderer>(2);
        int state;
        static readonly int waterId=Shader.PropertyToID("_WipeState"),flowId=Shader.PropertyToID("_WipeFeed");
        Vector4 path,feed;
        public void Water(Vector4 state,float frequency,float rainfall,float speed){
            if(path==state&&state.z<=0&&feed.y==rainfall)return;
            path=state;
            feed=new Vector4(frequency,rainfall,Mathf.Clamp01(speed/62),0);
            left.SetVector(waterId,path);right.SetVector(waterId,path);
            if(screen){screen.SetVector(waterId,path);screen.SetVector(flowId,feed);}
            if(original){original.SetVector(waterId,path);original.SetVector(flowId,feed);}
        }
        public Glazing(int index){
            var bytes=Resources.Load<TextAsset>("Radiance/Glass").bytes;
            using var b=new BinaryReader(new MemoryStream(bytes));
            b.BaseStream.Position=index*96;
            for(int i=0;i<fit.Length;i++)fit[i]=new Vector4(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            left=Create("Sweep",0);right=Create("Sweep",1);
        }
        Material Create(string shader,int mode){
            var m=VFX.Paint(shader,mode);
            for(int i=0;i<fit.Length;i++)m.SetVector(keys[i],fit[i]);
            return m;
        }
        public void Bind(MeshRenderer renderer){
            panes.Add(renderer);original=renderer.sharedMaterial;
            for(int i=0;i<fit.Length;i++)original.SetVector(keys[i],fit[i]);
            original.SetVector(waterId,path);original.SetVector(flowId,feed);
        }
        public void Cabin(bool active,bool wet){
            int mode=active?wet?1:2:0;
            if(panes.Count==0||state==mode)return;
            state=mode;
            if(mode==1&&!screen){
                screen=Create("Glass",-1);
                screen.SetVector(waterId,path);screen.SetVector(flowId,feed);
            }
            if(mode==2&&!clear)clear=VFX.Paint("ClearPane");
            foreach(var pane in panes)pane.sharedMaterial=mode==1?screen:mode==2?clear:original;
        }
        public void Dispose(){VFX.Drop(left);VFX.Drop(right);VFX.Drop(screen);VFX.Drop(clear);}
    }
}
