using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        // Every kit uses the car's original pivot and carbon material.
        // CoachPanel and the shadow caster therefore deform each end by
        // exactly the same amount as the corresponding bumper or return.
        Mesh[] lowerOptions;
        MeshFilter lowerFilter;
        Mesh lowerAssembly;
        Vector2 baseReach;
        int lowerCode=-1;

        void LoadLowerParts(){
            lowerFilter=lip.GetComponent<MeshFilter>();
            baseReach=lipReach;
            lowerOptions=new Mesh[7];
            lowerOptions[0]=lowerFilter.sharedMesh;
            var pack=Resources.Load<ModelAsset>("Models/RoadKits");
            if(!pack)return;
            string prefix=model.file+"-";
            foreach(var p in pack.parts){
                if(p.name.Length!=prefix.Length+1||!p.name.StartsWith(prefix,StringComparison.Ordinal))continue;
                int index=p.name[prefix.Length]-'0';
                if(index>=1&&index<=6)lowerOptions[index]=p.mesh;
            }
        }

        void FitLowerParts(){
            if(!lip)return;
            int code=setup.BodyOptions>>2;
            if(code==lowerCode)return;
            lowerCode=code;
            if(code==0){
                lip.gameObject.SetActive(false);
                if(lowerFilter){lowerFilter.sharedMesh=lowerOptions[0];lipReach=baseReach;}
                return;
            }
            if(lowerOptions==null)LoadLowerParts();
            var front=setup.splitter>0?lowerOptions[setup.splitter]:null;
            var side=setup.skirts>0?lowerOptions[2+setup.skirts]:null;
            var rear=setup.diffuser>0?lowerOptions[4+setup.diffuser]:null;
            // A legacy model cache has only the original combined lower
            // lip. Keep it available during an interrupted content update.
            if(!front&&setup.splitter>0)front=lowerOptions[0];
            int count=(front?1:0)+(side?1:0)+(rear?1:0);
            Mesh active=front?front:side?side:rear;
            if(count>1){
                // Combine only when changing hardware. A race or replay
                // with all three parts still submits one renderer.
                if(!lowerAssembly)lowerAssembly=new Mesh{name=model.file+" lower aero"};
                else lowerAssembly.Clear(false);
                var streams=new CombineInstance[count];
                int i=0;
                if(front)streams[i++].mesh=front;
                if(side)streams[i++].mesh=side;
                if(rear)streams[i].mesh=rear;
                lowerAssembly.CombineMeshes(streams,true,false,false);
                active=lowerAssembly;
            }
            lowerFilter.sharedMesh=active;
            lip.gameObject.SetActive(active!=null);
            if(front){
                var b=front.bounds;
                lipReach=new Vector2(Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),b.max.z);
            }else lipReach=baseReach;
        }
    }
}
