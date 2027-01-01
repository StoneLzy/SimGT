using UnityEngine;

namespace SimGT
{
    // Only the main lens moves by a fraction of a pixel. Cubemaps, planar
    // mirrors, the secondary cameras and all IMGUI controls stay unjittered.
    internal sealed class EdgeResolve
    {
        internal const int Auto=0,Off=1,Hardware=2,Spatial=3,Temporal=4;
        internal static int Mode(int select,int quality,int art){
            if(select==Auto)select=quality<2?Spatial:Temporal;
            return select==Temporal&&art!=0?Spatial:select;
        }
        internal static int Samples(int select,int quality){
            if(select==Off)return 0;
            if(quality<1)return select==Hardware?2:0;
            return quality==1?2:4;
        }

        // Opposing pairs have zero displacement after two samples. Every
        // axis covers the eight strata once. Smaller amplitude on top of
        // true multisample silhouette coverage keeps the shoulder sharp.
        static readonly Vector2[] cycle={
            new(-3,1),new(3,-1),new(1,5),new(-1,-5),
            new(7,3),new(-7,-3),new(-5,7),new(5,-7)};
        const int spatialPass=13,resolvePass=14,outputPass=15,referencePass=16;
        static readonly int previous=Shader.PropertyToID("_EdgePrevious");
        static readonly int offset=Shader.PropertyToID("_EdgeSample");
        // Local to this camera. The storm channel starts above steady
        // rain and can be zero even when the entire road is reflective.
        internal float wetCoverage;
        internal int setting;
        internal bool Active=>mode>=Spatial;
        internal bool TemporalFrame=>mode==Temporal;
        internal int Age=>age;
        internal RenderTexture History=>prior;
        internal Matrix4x4 Original{get;private set;}
        internal Matrix4x4 WorldToLast{get;private set;}
        internal Vector2 Offset{get;private set;}
        internal System.Action<Camera> matchTrialLens;
        internal bool stopped,cabin;
        internal bool guide;
        bool guidePaused;
        internal void Guide(bool visible,bool paused){
            // Do not accumulate moving silhouettes in an exact hold. Reset
            // just once on each pause/resume, never on proximity fades.
            if(guidePaused!=paused)Cut();
            guide=visible;guidePaused=paused;
        }
        internal float bodyShift=-1,centralShift=float.MaxValue;
        internal int reference=-1; // independent 4 by 4 static grid for -simSuite aaframe
        int mode,age,quality,art,held,last=-1;
        Matrix4x4 previousLens;
        internal static Matrix4x4 FacingForward(Matrix4x4 projection){
            // Reconstructed eye-space depth has positive forward Z.
            projection.SetColumn(2,-projection.GetColumn(2));
            return projection;
        }
        Quaternion pose=Quaternion.identity;
        Vector3 position;
        bool changed,transparent,exterior;
        Matrix4x4 still;
        RenderTexture prior,pending;
        float projectionY,lastLimit;

        internal void Cut(){age=held=0;}
        internal void Begin(Camera lens,bool process,bool outside,int qualityLevel,int style){
            if(changed)Restore(lens);
            int selected=process?Mode(setting,qualityLevel,style):Off;
            if(reference>=0&&process)selected=Temporal;
            if(selected!=mode||qualityLevel!=quality||art!=style||outside!=exterior)Cut();
            mode=selected;quality=qualityLevel;art=style;exterior=outside;
            Offset=Vector2.zero;
            if(!TemporalFrame){
                if(process&&prior)ReleaseTargets();
                return;
            }
            if((lens.depthTextureMode&DepthTextureMode.Depth)==0)lens.depthTextureMode|=DepthTextureMode.Depth;
            var raw=lens.projectionMatrix;
            int width=lens.pixelWidth,height=lens.pixelHeight;
            if(width<1||height<1){mode=Off;Cut();return;}
            var view=lens.transform;
            if(last!=Time.frameCount-1||!prior||prior.width!=width||prior.height!=height||
                (view.position-position).sqrMagnitude>107||Mathf.Abs(Quaternion.Dot(view.rotation,pose))<.991f||
                Mathf.Abs(raw.m11-projectionY)>.177f*Mathf.Abs(raw.m11))Cut();
            bool frozen=outside&&stopped&&age>0&&reference<0&&
                position.Equals(view.position)&&pose.Equals(view.rotation)&&raw.Equals(Original);
            held=frozen?Mathf.Min(held+1,32):0;
            Original=raw;
            // Project through the relative motion. Multiplying two
            // 4 km world translations injects visible subpixel drift.
            var back=Quaternion.Inverse(pose);
            WorldToLast=previousLens*Matrix4x4.TRS(back*(view.position-position),back*view.rotation,Vector3.one);
            pose=view.rotation;position=view.position;projectionY=raw.m11;
            previousLens=FacingForward(raw);
            if(reference>=0)Offset=new Vector2((reference&3)-1.5f,(reference>>2)-1.5f)*.25f;
            else if(age>0&&!guidePaused){
                // Orbiting a car already sweeps its highlights through
                // subpixel positions. Keep a steadier lens in those shots.
                float travel=outside?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,1.94f,bodyShift)):0;
                float radius=frozen?.0625f:Mathf.Lerp(lens.allowMSAA?.036f:.056f,.005f,travel);
                // In a long shot the nearest tracked car can be absent.
                // Alternating wide and narrow phases then pulses the leaf
                // gaps across a whole stand at one eighth of frame rate.
                // Keep all eight phases close to the 4x MSAA sample grid.
                // Paused photos and tracked cars keep their full pattern.
                if(outside&&!frozen&&!cabin&&bodyShift<0&&quality>=2&&lens.allowMSAA)
                    radius=.009f;
                // The wet-surface resolve rejects stale glints aggressively.
                // A subpixel oscillation on a camera-locked diffuser or lamp
                // would then show each rejected sample as a separate flash.
                // Let real movement sample the wet road while retaining MSAA,
                // reprojected colour and spatial coverage on the locked car.
                if(outside&&!frozen&&!cabin&&bodyShift>=0&&wetCoverage>.018f){
                    float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.52f,wetCoverage));
                    // A car overtaking at the side can be closer than the
                    // subject. It must not restart jitter on a locked lens.
                    float subject=Mathf.Min(bodyShift,centralShift);
                    float slip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,1.94f,subject));
                    // Apply the same limit to manual temporal AA without
                    // MSAA. A fixed minimum still strobes thin lettering.
                    radius=Mathf.Lerp(radius,.005f*slip,weight);
                }
                // Water on the windscreen and the road it covers do
                // not move together. Favour current-frame coverage.
                if(cabin&&!frozen)radius=Mathf.Min(radius,.007f);
                Offset=cycle[(age-1)&7]*radius;
            }
            if(Offset==Vector2.zero)return;
            // Do not let a partially rendered frame affect next frame's
            // off-centre showroom lens or the film's physical shutter.
            still=lens.nonJitteredProjectionMatrix;
            transparent=lens.useJitteredProjectionMatrixForTransparentRendering;
            lens.nonJitteredProjectionMatrix=raw;
            lens.useJitteredProjectionMatrixForTransparentRendering=true;
            var p=raw;
            p.m02+=2*Offset.x/width;p.m12+=2*Offset.y/height;
            lens.projectionMatrix=p;changed=true;
        }
        internal void Restore(Camera lens){
            if(!changed||!lens)return;
            lens.projectionMatrix=Original;
            lens.nonJitteredProjectionMatrix=still;
            lens.useJitteredProjectionMatrixForTransparentRendering=transparent;
            changed=false;
        }
        internal void Output(RenderTexture source,RenderTexture destination,Material film,float limit){
            if(!TemporalFrame){Graphics.Blit(source,destination,film,spatialPass);return;}
            if(!prior||!pending||prior.width!=source.width||prior.height!=source.height||
                !prior.IsCreated()||!pending.IsCreated()){
                ReleaseTargets();
                prior=VFX.Target(source.width,source.height,0,"Antialiasing colour and depth");
                pending=VFX.Target(source.width,source.height,0,"Reprojected colour and depth");
            }
            // The first film exposure is displayed by the same spatial
            // pass as a single-frame resolve. Seed history with the raw
            // centre sample to avoid filtering it twice when motion starts.
            if(Mathf.Abs(lastLimit-limit)>.008f)Cut();
            lastLimit=limit;
            film.SetTexture(previous,age>0?prior:source);
            film.SetFloat("_EdgeCabin",cabin?1:0);
            film.SetVector(offset,new Vector4(Offset.x,Offset.y,age,reference-held));
            // These nine taps are on the centres of the current 3 x 3.
            // Only history, the first spatial frame and final presentation
            // need fractional taps. Never change the history sampler.
            var previousFilter=source.filterMode;
            bool centres=age>0&&reference<0&&previousFilter!=FilterMode.Point;
            if(centres)source.filterMode=FilterMode.Point;
            try{Graphics.Blit(source,pending,film,reference>=0?referencePass:resolvePass);}
            finally{if(centres)source.filterMode=previousFilter;}
            (prior,pending)=(pending,prior);
            if(age==0&&reference<0)Graphics.Blit(source,destination,film,spatialPass);
            else Graphics.Blit(prior,destination,film,outputPass);
            last=Time.frameCount;age++;
        }
        internal void Photograph(RenderTexture source,RenderTexture destination,Material film,bool sameTransfer){
            if(sameTransfer&&TemporalFrame&&prior&&age>1)Graphics.Blit(prior,destination,film,outputPass);
            else Graphics.Blit(source,destination,film,spatialPass);
        }
        void ReleaseTargets(){
            VFX.Release(ref prior);VFX.Release(ref pending);Cut();
        }
        internal void Release(Camera lens){Restore(lens);ReleaseTargets();}
    }
}
