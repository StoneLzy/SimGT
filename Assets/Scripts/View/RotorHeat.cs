using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        // Per-renderer parameters keep the wheels, calipers and other cars
        // isolated even when they share the same metal finish.
        struct Ring {
            public MeshRenderer mesh;
            public float scale;
            public int temperature;
        }
        readonly Ring[] rotorFace=new Ring[8];
        readonly Transform[] hubRotation=new Transform[4];
        public bool DiscSeated(int i){
            var tr=rotorFace[i+(setup.rims!=0?4:0)].mesh;
            return tr&&tr.transform.IsChildOf(hubs[i])&&!tr.transform.IsChildOf(rollers[i])&&
                   (hubRotation[i].position-hubs[i].position).sqrMagnitude<1e-6f;
        }
        static readonly int hotFace=Shader.PropertyToID("_RotorHeat");
        MaterialPropertyBlock discState;
        bool IsDisc(Part p){
            if(p.mesh.bounds.extents.y<.086f)return false;
            return p.name.EndsWith(" Rotor",StringComparison.Ordinal)||
                p.surface=="Rotor"||p.surface=="Disc"||p.surface.StartsWith("Disc@",StringComparison.Ordinal)||
                setup.car==3&&p.surface=="Metal"&&p.mesh.bounds.extents.y>.15f;
        }
        void RegisterRotor(Transform disc,int index,bool aftermarket){
            // The rotating disc stays on the hub while a mechanic removes
            // the tyre. Keep imported local scale, mirror and orientation.
            if(!hubRotation[index])hubRotation[index]=VFX.Group("Brake assembly",hubs[index],layer).transform;
            disc.SetParent(hubRotation[index],false);
            var bounds=disc.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            float r=Mathf.Max(bounds.y,bounds.z);
            rotorFace[index+(aftermarket?4:0)]=new Ring{mesh=disc.GetComponent<MeshRenderer>(),scale=1/Mathf.Max(.01f,r)};
        }
        void CompleteHubs(){
            // A number of the source vehicles have an open wheel barrel with
            // no separate disc. Fit the existing Blender wheel package within
            // that barrel, leaving all source spokes and calipers in place.
            for(int i=0;i<4;i++){
                if(rotorFace[i].mesh)continue;
                foreach(var part in VFX.Package("Wheel").parts){
                    if(part.name!="Rotor")continue;
                    var tr=VFX.Draw(rollers[i],"Ventilated rotor",part.mesh,materials.Get("Rotor"),layer,false).transform;
                    float radius=i<2?model.radiusF:model.radiusR;
                    float scale=radius*(model.Competition?.539f:setup.car>=18&&setup.car<=23?.421f:.47f)
                        *(i>=2?.94f:1)/.178f;
                    tr.localScale=new Vector3((i%2==1?1:-1)*(i<2?model.widthF:model.widthR)/.248f,scale,scale);
                    RegisterRotor(tr,i,false);
                    fromWorks.Add(tr.gameObject);
                    break;
                }
            }
        }
        void RotorColour(int i,float temp){
            ref Ring disc=ref rotorFace[i+(setup.rims!=0?4:0)];
            // No property block binding or CPU updates during normal driving.
            int bin=temp<439||(model.DrumBrakes&&setup.brakes==0)?0:Mathf.RoundToInt(Mathf.Min(1100,temp)/2);
            if(bin==disc.temperature||!disc.mesh)return;
            disc.temperature=bin;
            if(bin==0){disc.mesh.SetPropertyBlock(null);return;}
            float t=Mathf.Clamp01((temp-438)/610);
            float red=4.45f*t*t;
            float green=red*(.009f+.315f*t*t);
            float blue=red*(.0007f+.048f*t*t*t*t);
            discState??=new MaterialPropertyBlock();
            discState.SetVector(hotFace,new Vector4(red,green,blue,disc.scale));
            disc.mesh.SetPropertyBlock(discState);
        }
    }
}

