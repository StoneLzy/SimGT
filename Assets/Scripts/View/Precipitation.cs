using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // Fine, ballistic drops are deliberately separate from the diffuse wake:
    // their lifetime and exposure are too short for a half-size fog integral.
    public sealed class Precipitation:IDisposable
    {
        const int shafts=14848;
        const int jets=32*128;
        readonly Material scatter;
        readonly Mesh mesh;
        readonly MeshRenderer draw;
        readonly Vector4[] forward=new Vector4[8],right=new Vector4[8];
        readonly Vector4[] hubs=new Vector4[32];
        readonly Session race;
        internal bool enabled=true;
        public Precipitation(Transform parent,Session session){
            race=session;
            scatter=VFX.Paint("Rain");
            mesh=new Mesh{name="Fine wheel spray and falling rain",indexFormat=IndexFormat.UInt32};
            int n=shafts+jets+((race==null||race.sky==Sky.Dynamic||race.sky==Sky.Storm)?10752:0);
            var p=new Vector3[4*n];
            var indices=new int[6*n];
            for(int i=0;i<n;i++){
                int j=i*4,k=i*6;
                // Negative IDs refer to wheel fans, positive to the weather.
                float id=i<jets?-i-1:i-jets;
                p[j]=new Vector3(-1,-1,id);p[j+1]=new Vector3(1,-1,id);
                p[j+2]=new Vector3(1,1,id);p[j+3]=new Vector3(-1,1,id);
                indices[k]=j;indices[k+1]=j+1;indices[k+2]=j+2;
                indices[k+3]=j+2;indices[k+4]=j+3;indices[k+5]=j;
            }
            mesh.vertices=p;mesh.triangles=indices;
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*6000);
            mesh.UploadMeshData(true);
            draw=VFX.Draw(parent,"Precipitation",mesh,scatter,VFX.Effects,false,false);
            draw.enabled=false;
        }
        // Empty track photographs have rain shafts but no vehicles or spray.
        public void Trackside(Weather weather){
            draw.enabled=weather.shower>.012f;
            scatter.SetInt("_Hubs",0);scatter.SetVector("_Flow",Vector4.zero);
        }
        public void Draw(Motion[] frames,int subject,Viewpoint view,Weather climate,bool fixedCamera){
            draw.enabled=enabled&&(climate.shower>.012f||climate.water>.164f);
            if(!draw.enabled)return;
            int active=0;
            for(int i=0;i<frames.Length;i++){
                CarPose p=frames[i].pose;
                if(p.speed<4)continue;
                var model=race.field[i].car.spec.model;
                var fit=race.field[i].car.spec.fit;
                var f=p.Forward;
                var r=p.Right;
                forward[active]=new Vector4(f.x,0,f.z,p.speed);
                right[active]=new Vector4(r.x,0,r.z,fit.width);
                for(int j=0;j<4;j++){
                    bool front=j<2;
                    float lateral=(front?fit.trackF:fit.trackR)*((j&1)==0?-.5f:.5f);
                    Vector3 pos=p.center+r*lateral+f*(model.wheelbase*(front?.5f:-.5f)-.162f);
                    pos.y=p.heights[j]-(front?model.radiusF:model.radiusR)+.016f;
                    float weight=Mathf.Clamp01((p.speed-4)*.039f)*p.film[j]*(.69f+.81f*p.water[j]);
                    hubs[active*4+j]=new Vector4(pos.x,pos.y,pos.z,weight);
                }
                active++;
            }
            scatter.SetVectorArray("_Hub",hubs);
            scatter.SetVectorArray("_Ahead",forward);
            scatter.SetVectorArray("_Side",right);
            scatter.SetInt("_Hubs",active*4);
            var followed=frames[subject].pose;
            bool fixedEye=fixedCamera||view==Viewpoint.Trackside;
            Vector3 flow=fixedEye?Vector3.zero:followed.Forward*followed.speed;
            scatter.SetVector("_Flow",new Vector4(flow.x,flow.y,flow.z,view.InCar()?1:0));
        }
        public void Dispose(){VFX.Drop(scatter);VFX.Drop(mesh);}
    }
}
