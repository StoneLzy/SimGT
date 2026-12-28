using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        MeshRenderer emblems,retainer;
        MeshFilter fixedDish;
        Mesh originalDish,formedDish;

        void MountEmblems(MeshFilter fixedLens){
            // Separate small parts let existing cars keep their stock meshes
            // and UVs, including the reduced meshes used behind the camera.
            var kit=Resources.Load<ModelAsset>("Models/Emblems");
            if(!kit)return; // Old asset packs still contain the original markings.
            string key=model.file,raised=key+" lift",lens=key+" glass";
            foreach(var part in kit.parts){
                if(part.name==lens&&fixedLens&&fixedLens.transform.localPosition==part.pivot){
                    // Keep the optical surface and light controls on the
                    // original renderer. The shaped cap replaces the quad
                    // even in mirrors, without another draw or light source.
                    fixedDish=fixedLens;
                    originalDish=fixedLens.sharedMesh;
                    formedDish=fixedLens.sharedMesh=part.mesh;
                    continue;
                }
                bool lift=part.name==raised;
                if(!lift&&part.name!=key)continue;
                // Parent to the physical bucket. This also follows variable
                // travel, reversed animation and frame-by-frame replay.
                if(lift&&(lamps.Count==0||(lamps[0].localPosition-part.pivot).sqrMagnitude>1e-8f))continue;
                var mount=lift?lamps[0]:hull;
                var r=VFX.Draw(mount,"Fittings "+part.name,part.mesh,materials.Get(part.surface),layer,false);
                r.transform.localPosition=lift?part.pivot-mount.localPosition:part.pivot;
                if(lift)retainer=r;
                else emblems=r;
            }
        }

        // The factory mark and lens are always present. Drop the machined
        // bevels with the outer trim LOD, when less than one pixel remains.
        void ShowEmblems(bool visible){
            if(emblems)emblems.enabled=visible;
            if(retainer)retainer.enabled=visible&&lampTravel>.02f;
        }
    }
}
