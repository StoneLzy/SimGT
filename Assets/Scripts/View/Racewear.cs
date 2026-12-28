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
                "Harness"=>5,"Overalls" or "Jacket"=>6,_=>7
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
        readonly Transform suit,jacket,head;
        readonly Vector3 eyes;
        readonly CoachPaint fabric;
        readonly MeshRenderer[] parts;
        readonly MaterialPropertyBlock paint=new MaterialPropertyBlock();
        DriverCard applied;
        float yaw=24,zoom=.56f,floor=1.382f;
        public float turn=24,scale=.56f;
        public DriverStudio(Transform parent){
            suit=VFX.Group("Race suit",parent,VFX.Own).transform;
            jacket=VFX.Group("Shoulders",suit,VFX.Own).transform;
            head=VFX.Group("Visor",jacket,VFX.Own).transform;
            fabric=new CoachPaint(Setup.Factory(0),false,0);
            // The inspection helmet uses the same shell master as the
            // racing driver, sampled more densely for the portrait lens.
            foreach(var p in VFX.Package("Overalls").parts){
                bool helmet=Racewear.Helmet(p.name);
                if(helmet)eyes=p.pivot;
                var root=helmet?head:p.name=="Overalls"?suit:jacket;
                VFX.Draw(root,p.name,p.mesh,fabric.Get(p.surface),VFX.Own,true,true);
            }
            parts=suit.GetComponentsInChildren<MeshRenderer>();
        }
        internal void Visible(bool on)=>suit.gameObject.SetActive(on);
        public void Show(Camera camera,float dt,float clock,DriverCard data){
            if(!data.Same(applied)){
                foreach(var part in parts)Racewear.Apply(paint,part,part.name,data);
                applied=data.Copy();
            }
            float t=1-Mathf.Exp(-dt*10.6f);
            yaw=Mathf.LerpAngle(yaw,turn,t);
            zoom=Mathf.Lerp(zoom,scale,t);
            float aim=zoom<.55f?Mathf.Lerp(.744f,1.382f,zoom/.55f):Mathf.Lerp(1.382f,eyes.y+.014f,(zoom-.55f)/.45f);
            floor=Mathf.Lerp(floor,aim,1-Mathf.Exp(-dt*22));
            float tall=zoom<.55f?Mathf.Lerp(2.76f,1.203f,zoom/.55f):Mathf.Lerp(1.203f,.60f,(zoom-.55f)/.45f);
            suit.localRotation=Quaternion.Euler(0,yaw,0);
            float breathe=Mathf.Sin(clock*1.69f);
            // Articulate the upper body about the belt. Feet stay planted.
            float settle=Mathf.Sin(clock*.628f);
            var waist=Vector3.up*1.024f;
            jacket.localScale=new Vector3(1,1+.004f*breathe,1+.006f*breathe);
            jacket.localRotation=Quaternion.Euler(.54f-.25f*breathe,1.14f*settle,-.61f+.32f*settle);
            jacket.localPosition=waist-jacket.localRotation*Vector3.Scale(waist,jacket.localScale);
            head.localPosition=eyes;
            head.localRotation=Quaternion.Euler(1.7f+.47f*breathe,-6.5f+Mathf.Sin(clock*.78f)*2.18f,.44f*settle);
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
