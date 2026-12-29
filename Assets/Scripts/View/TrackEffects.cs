using System;
using UnityEngine;

namespace SimGT
{
    // The same contact patches that produce slip forces leave paired marks.
    // Capture them in simulation time so they survive camera cuts and rewinds.
    public sealed partial class TrackEffects : IDisposable
    {
        // The shaders place some vertices in world space. Keep the same
        // sort centre across all views and include the Nordschleife's
        // northern edge (z = 4971 m) plus room for trackside cameras.
        internal static readonly Bounds DynamicBounds=new Bounds(Vector3.zero,new Vector3(12288,6000,12288));
        sealed class Strip : IDisposable
        {
            public Mesh m;
            public Material shader;
            public MeshRenderer renderer;
            public Vector3[] vertices;
            public Vector2[] uv;
            public Color32[] colours;
            int[] indices;
            public int count;
            public Strip(Transform root,string title,int kind,int size,int queue,string program="Veil"){
                shader=VFX.Paint(program,kind);shader.renderQueue=queue;
                m=new Mesh{name=title};m.MarkDynamic();
                vertices=new Vector3[size*4];uv=new Vector2[size*4];colours=new Color32[size*4];indices=new int[6*size];
                for(int i=0;i<size;i++){
                    int a=i*4,k=i*6;
                    indices[k]=a;indices[k+1]=a+1;indices[k+2]=a+2;
                    indices[k+3]=a+2;indices[k+4]=a+3;indices[k+5]=a;
                }
                renderer=VFX.Draw(root,title,m,shader,VFX.Effects,false,false);
                renderer.enabled=false;
                m.bounds=TrackEffects.DynamicBounds;
            }
            public void Add(Vector3 x,Vector3 y,Vector3 z,Vector3 w,Color a,Color b,float v=0,float u=1){
                int j=count*4;
                vertices[j]=x;vertices[j+1]=y;vertices[j+2]=z;vertices[j+3]=w;
                uv[j]=new Vector2(0,v);uv[j+1]=new Vector2(1,v);
                uv[j+2]=new Vector2(1,u);uv[j+3]=new Vector2(0,u);
                colours[j]=colours[j+1]=a;colours[j+2]=colours[j+3]=b;
                count++;
            }
            public void Flush(){
                renderer.enabled=count>0;
                if(count==0)return;
                // Remove the previous index range before reducing vertex count.
                if(m.vertexCount>count*4)m.Clear(true);
                m.SetVertices(vertices,0,count*4);
                m.SetUVs(0,uv,0,count*4);
                m.SetColors(colours,0,count*4);
                m.SetIndices(indices,0,count*6,MeshTopology.Triangles,0,false);
                m.bounds=TrackEffects.DynamicBounds;
                count=0;
            }
            public void Dispose(){VFX.Drop(m);VFX.Drop(shader);}
        }
        struct Edge {public Vector3 a,b;public float alpha;}
        struct Print {public float time;public Edge u,v;public bool wet;}
        const int maxRubber=4096;
        readonly GameObject root;
        readonly Session race;
        readonly Texture2D drainage;
        int previousRevision=-1;
        byte[] previousMap;
        public void ShowSurface(Replay history,bool replay,float clock){
            if(!drainage)return;
            var src=replay?history.PathAt(clock):race.paths.mask;
            if(src==null)return;
            if(previousMap==src&&(replay||previousRevision==race.paths.revision))return;
            previousMap=src;previousRevision=race.paths.revision;
            drainage.SetPixelData(src,0);
            drainage.Apply(false,false);
        }
        readonly Strip rubber,line,brakeStrips;
        readonly PitLimitMarkers pitLimits;
        public readonly WheelSpray spray;
        public readonly TyreHaze haze;
        public readonly VergeDetail verge;
        public readonly Precipitation rain;
        readonly Edge[] edges;
        readonly Print[] marks=new Print[maxRubber];
        int last;
        internal int Emitted{get;private set;}
        internal int Dust{get;private set;}
        bool dirty,wasReplay;
        float decayAt=float.PositiveInfinity;
        public TrackEffects(Transform parent,Session session){
            race=session;
            if(race.paths!=null){
                drainage=new Texture2D(WaterPaths.Width,race.paths.rows,TextureFormat.R8,false,true){
                    name="Displaced surface water",filterMode=FilterMode.Bilinear,
                    wrapModeU=TextureWrapMode.Clamp,wrapModeV=TextureWrapMode.Repeat};
                Shader.SetGlobalTexture("_Displaced",drainage);
                Shader.SetGlobalFloat("_PathBias",.5f/race.paths.rows);
            }else Shader.SetGlobalFloat("_PathBias",0f);
            root=VFX.Group("Trackside effects",parent,VFX.Effects);
            pitLimits=new PitLimitMarkers(root.transform,session);
            rubber=new Strip(root.transform,"Rubber deposits",3,maxRubber,2460);
            line=new Strip(root.transform,"Driving line",4,152,2463);
            braking=new BrakePreview(race);
            references=CornerMap.Build(session.road);
            pins=new Strip(root.transform,"Corner references",-1,4,2985,"CornerCue");
            brakeStrips=new Strip(root.transform,"Braking area",-1,248,2462,"BrakeGuide");
            edges=new Edge[4*race.field.Length];
            haze=new TyreHaze(root.transform,session);
            verge=new VergeDetail(race.road);
            spray=new WheelSpray(root.transform,session);
            if(Weather.WetWeekend(race.sky))rain=new Precipitation(root.transform,session);
        }
        public void Record(){
            for(int i=0;i<race.field.Length;i++){
                var e=race.field[i];var v=e.car;
                for(int j=0;j<4;j++){
                    var w=v.wheels[j];int k=i*4+j;
                    if(!e.Guided&&!e.done){
                        if(w.tread.smoke>.004f)Emitted++;
                        if(w.tread.dust>.004f)Dust++;
                    }
                    float slide=e.Guided||e.done||v.Speed<1.1f?0:w.tread.print;
                    var old=edges[k];
                    bool contact=w.contact.type==Surface.Road&&w.load>335;
                    if(!contact||slide<.018f&&old.alpha<=0){edges[k]=default;continue;}
                    var h=(v.position+v.Right*w.x+v.Forward*w.z).XYZ(w.contact.h+.012f);
                    var r=Quaternion.Euler(0,w.steer*Mathf.Rad2Deg,0)*v.Right.XYZ(0)*(w.width*.505f);
                    r.y=w.contact.slope.x*r.x+w.contact.slope.z*r.z;
                    var q=new Edge{a=h-r,b=h+r,alpha=slide*.586f};
                    float d=(q.a-old.a).sqrMagnitude;
                    if(old.alpha>0&&d<11.61f&&d>.014f){
                        marks[last%maxRubber]=new Print{time=race.time,u=old,v=q,wet=w.contact.film>.12f};
                        last++;dirty=true;
                    }
                    if(slide<.018f)edges[k]=default;
                    else if(old.alpha<=0||d>.014f)edges[k]=q;
                }
            }
        }
        public void Run(bool guide,bool replay,float time,bool brakingOnly=false,bool area=false,int style=0,bool gold=false){
            if((guide||area)&&!replay&&!race.Forming&&!race.Ended&&race.ticks>0){
                braking.Update();
                float launch=race.GreenClock;
                float speed=race.player.car.Speed;
                float rolling=SMath.Smooth((launch-.8f)/1.43f);
                // Never delay the safety cue on a flying start at a hairpin.
                float brakeFade=braking.Visibility;
                if(launch<2.3f&&(speed<21||braking.Start-race.player.car.s>speed*2.2f))
                    brakeFade*=rolling;
                LineOpacity=Mathf.Max(brakeFade,rolling*BendVisibility());
                if(guide)Guide(brakingOnly,style,gold,LineOpacity);else line.renderer.enabled=false;
                if(area)BrakingMarks(brakeFade);else brakeStrips.renderer.enabled=false;
            }else{
                brakeStrips.renderer.enabled=line.renderer.enabled=false;
                LineOpacity=bendAlpha=0;bendTick=-1;
            }
            if(dirty||time>=decayAt||wasReplay||replay&&last>0){
                int n=Math.Min(last,maxRubber);
                decayAt=float.PositiveInfinity;
                for(int k=0;k<n;k++){
                    ref var m=ref marks[k];
                    float age=time-m.time;
                    if(age<0||age>=178)continue;
                    Color c=VFX.Hex(m.wet?0x1c2630:0x10121a);
                    float f=Mathf.Clamp01((178-age)/27);
                    rubber.Add(m.u.a,m.u.b,m.v.b,m.v.a,VFX.Alpha(c,m.u.alpha*f),VFX.Alpha(c,m.v.alpha*f));
                    decayAt=Mathf.Min(decayAt,Mathf.Max(time+.5f,m.time+151));
                }
                rubber.Flush();dirty=false;
            }
            wasReplay=replay&&last>0;
        }
        // A slow car in a tight bend can still use a line even if no
        // reduction in speed is required. Conversely a 300 km/h approach
        // needs the line well before the bend enters the field of view.
        float BendVisibility(){
            int tick=race.ticks;
            if(bendTick==tick)return bendAlpha;
            float dt=bendTick<0?1/60f:Mathf.Clamp((tick-bendTick)*SMath.Step,0,.12f);
            bendTick=tick;
            var v=race.player.car;
            if(race.Forming||v.GroundSpeed<1.2f||race.player.wrongWay||race.player.cooldown>0){
                bendAlpha=0;return 0;
            }
            float speed=v.Speed;
            float look=Mathf.Clamp(39+speed*3.25f,56,283);
            float peak=0;
            for(int k=-7;k<look;k+=6){
                ref var q=ref race.road.nodes[race.road.Index((int)Mathf.Floor(v.s+k))];
                float curvature=Mathf.Max(Mathf.Abs(q.lineK),Mathf.Abs(q.k)*.85f);
                float weight=SMath.Smooth((curvature-.00128f)/.0041f);
                float distance=1-SMath.Smooth((k/ look-.41f)/.59f);
                peak=Mathf.Max(peak,weight*distance);
            }
            float shape=peak*SMath.Smooth((speed-1.4f)/6f);
            bendAlpha=Mathf.MoveTowards(bendAlpha,shape,dt*(bendAlpha<shape?2.34f:1.48f));
            return bendAlpha;
        }
        internal float LineOpacity{get;private set;}
        internal bool Marking=>brakeStrips.renderer.enabled&&brakeStrips.uv[2].y>brakeStrips.uv[0].y+.01f;
        internal bool DrawingLine=>line.renderer.enabled&&line.uv[2].y>line.uv[0].y+.01f;
        internal BrakePreview Preview=>braking;
        readonly BrakePreview braking;
        float bendAlpha;
        int bendTick=-1;
        void BrakingMarks(float visibility){
            if(visibility<.006f||float.IsInfinity(braking.Start)){
                brakeStrips.renderer.enabled=false;
                return;
            }
            var v=race.player.car;
            var road=race.road;
            float repeat=Mathf.Max(1,Mathf.RoundToInt(road.length/5.6f))/(float)road.length;
            // Keep a fixed phase in road coordinates, including the lap seam.
            int first=Mathf.FloorToInt(v.s)+1;
            float phase=Mathf.Repeat(first*repeat,1);
            int stop=Mathf.Min(first+245,Mathf.CeilToInt(braking.End));
            Vector3 a=default,b=default;
            Color previous=default;
            for(int j=first;j<=stop;j++){
                float ahead=j-v.s;
                var hit=road.nodes[road.Index(j)];
                float fade=SMath.Smooth((ahead-1)/6)*SMath.Smooth((244-ahead)/103);
                float radius=Mathf.Max(1,hit.width-.42f);
                var l=hit.Point3(-radius,.037f);
                var r=hit.Point3(radius,.037f);
                float strength=braking.Zone(j);
                Color tint=new Color(1,1,1,visibility*fade*strength*.69f);
                if(j>first&&(tint.a>.002f||previous.a>.002f)){
                    float p=phase+(j-first-1)*repeat;
                    brakeStrips.Add(a,b,r,l,previous,tint,p,p+repeat);
                }
                a=l;b=r;previous=tint;
            }
            brakeStrips.Flush();
        }
        // Phase is locked to the circuit, including the start seam. Density
        // never follows vehicle speed, camera scale or the 1 m mesh updates.
        static readonly int guideProfile=Shader.PropertyToID("_GuideProfile");
        void Guide(bool brakingOnly,int style,bool gold,float visibility){
            if(visibility<=.002f){line.renderer.enabled=false;return;}
            var v=race.player.car;
            var road=race.road;
            float origin=Mathf.Floor(v.s);
            style=Mathf.Clamp(style,0,2);
            line.shader.SetFloat(guideProfile,style);
            float pitch=style==0?3.81f:style==1?4.26f:3.774f;
            // Both the lap length and number of marks are integers. Keep the
            // quotient fractional and wrap once, never at individual vertices.
            float repeat=Mathf.Max(1,Mathf.RoundToInt(road.length/pitch))/(float)road.length;
            float startPhase=Mathf.Repeat((origin+1f)*repeat,1f);
            Vector3 a=default,b=default;
            Color prev=default;
            for(int i=0;i<140;i++){
                float s=origin+i+1;
                var hit=road.nodes[road.Index((int)s)];
                float need=Mathf.Clamp01(braking.Zone(s));
                Color colour=GuidePaint.At(need,gold);
                float near=SMath.Smooth((s-v.s-2)*.186f);
                float far=SMath.Smooth((139-i)/58f);
                colour.a=visibility*near*far*(style==2?.678f:.831f);
                if(brakingOnly)colour.a*=SMath.Smooth((need-.027f)/.205f);
                float radius=style==0?.168f+.00073f*i:style==1?.508f+.00156f*i:.469f+.00156f*i;
                var x=hit.Point3(hit.line-radius,.052f);
                var y=hit.Point3(hit.line+radius,.052f);
                if(i>0&&(prev.a>.001f||colour.a>.001f)){
                    line.Add(a,b,y,x,prev,colour,startPhase+(i-1)*repeat,startPhase+i*repeat);
                }
                a=x;b=y;prev=colour;
            }
            line.Flush();
        }
        public void Dispose(){
            Shader.SetGlobalFloat("_PathBias",0);VFX.Drop(drainage);
            root.SetActive(false);pitLimits.Dispose();rain?.Dispose();spray.Dispose();rubber.Dispose();line.Dispose();brakeStrips.Dispose();pins.Dispose();haze.Dispose();verge.Dispose();VFX.Drop(root);
        }
    }
}
