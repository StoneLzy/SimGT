using System;
using UnityEngine;

namespace SimGT
{
    // All dyes are per renderer. A player's suit must not recolour an
    // opponent, the seat upholstery or the helmet of a pit mechanic.
    public static class Racewear
    {
        static readonly int uniform=Shader.PropertyToID("_Uniform"),
            baseColour=Shader.PropertyToID("_WearBase"),trim=Shader.PropertyToID("_WearTrim"),
            accent=Shader.PropertyToID("_WearAccent"), digits=Shader.PropertyToID("_Numbers");
        public static bool Helmet(string name)=>name=="Helmet"||name=="Visor"||name=="Gasket";
        public static void Apply(MaterialPropertyBlock properties,MeshRenderer view,string key,DriverCard data){
            if(data==null)return;
            int mode=key switch{
                "Helmet"=>1,"Visor"=>2,"Gasket"=>3,"Glove" or "Gauntlets"=>4,
                "Harness"=>5,"Overalls"=>6,_=>7
            };
            properties.Clear();
            properties.SetVector(uniform,new Vector4(mode,data.decoration,data.number,0));
            Color swatch=mode==1?DriverCard.Paint(data.helmet):mode==2?data.Lens:
                DriverCard.Paint(mode==4?data.gloves:data.overall);
            properties.SetVector(baseColour,swatch.linear);
            properties.SetVector(accent,DriverCard.Paint(data.ink).linear);
            properties.SetVector(trim,DriverCard.Paint(data.seams).linear);
            if(mode==1)properties.SetTexture(digits,LightingRig.Numbers);
            view.SetPropertyBlock(properties);
        }
    }

    public sealed class DriverStudio:IDisposable
    {
        readonly Transform suit,head;
        readonly CoachPaint fabric;
        readonly MeshRenderer[] parts;
        readonly MaterialPropertyBlock paint=new MaterialPropertyBlock();
        DriverCard applied;
        float yaw=24,zoom=.56f,floor=1.316f;
        public float turn=24,scale=.56f;
        public DriverStudio(Transform parent){
            suit=VFX.Group("Race suit",parent,VFX.Own).transform;
            head=VFX.Group("Visor",suit,VFX.Own).transform;
            fabric=new CoachPaint(Setup.Factory(0),false,0);
            void Add(Part p,Transform root)=>VFX.Draw(root,p.name,p.mesh,fabric.Get(p.surface),VFX.Own,true,true);
            foreach(var p in VFX.Package("Overalls").parts)Add(p,suit);
            foreach(var p in VFX.Package("Driver").parts)if(Racewear.Helmet(p.name))Add(p,head);
            parts=suit.GetComponentsInChildren<MeshRenderer>();
        }
        public void Show(Camera camera,float dt,float clock,DriverCard data){
            if(!data.Same(applied)){
                foreach(var part in parts)Racewear.Apply(paint,part,part.name,data);
                applied=data.Copy();
            }
            float t=1-Mathf.Exp(-dt*10.6f);
            yaw=Mathf.LerpAngle(yaw,turn,t);
            zoom=Mathf.Lerp(zoom,scale,t);
            float aim=zoom<.55f?Mathf.Lerp(.698f,1.336f,zoom/.55f):Mathf.Lerp(1.336f,1.59f,(zoom-.55f)/.45f);
            floor=Mathf.Lerp(floor,aim,1-Mathf.Exp(-dt*22));
            float tall=zoom<.55f?Mathf.Lerp(2.67f,1.209f,zoom/.55f):Mathf.Lerp(1.209f,.607f,(zoom-.55f)/.45f);
            suit.localRotation=Quaternion.Euler(0,yaw,0);
            float breathe=Mathf.Sin(clock*1.69f);
            head.localPosition=new Vector3(0,1.586f+.0022f*breathe,.018f);
            head.localRotation=Quaternion.Euler(2.2f+.61f*breathe,-6.5f+Mathf.Sin(clock*.78f)*2.18f,0);
            var focus=new Vector3(0,floor,0);
            var direction=new Vector3(0,.059f,1).normalized;
            float aspect=camera.aspect;
            float depth=tall*1.99f;
            camera.transform.position=focus+depth*direction;
            camera.transform.LookAt(focus);
            camera.fieldOfView=2*Mathf.Atan2(tall*.5f,depth)*Mathf.Rad2Deg*Mathf.Max(1,1.77f/aspect);
            camera.nearClipPlane=.048f;camera.ResetProjectionMatrix();
            var proj=camera.projectionMatrix;
            proj.m02=.44f*Mathf.Min(1,1.7777778f/aspect);
            camera.projectionMatrix=proj;
        }
        public void Dispose(){VFX.Drop(suit.gameObject);fabric.Dispose();}
    }
}
