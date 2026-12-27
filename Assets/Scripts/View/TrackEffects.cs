using System;
using UnityEngine;

namespace SimGT
{
    // The same contact patches that produce slip forces leave paired marks.
    // Capture them in simulation time so they survive camera cuts and rewinds.
    public sealed class TrackEffects : IDisposable
    {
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
            public Strip(Transform root,string title,int kind,int size,int queue){
                shader=VFX.Paint("Veil",kind);shader.renderQueue=queue;
                m=new Mesh{name=title};m.MarkDynamic();
                vertices=new Vector3[size*4];uv=new Vector2[size*4];colours=new Color32[size*4];indices=new int[6*size];
                for(int i=0;i<size;i++){
                    int a=i*4,k=i*6;
                    indices[k]=a;indices[k+1]=a+1;indices[k+2]=a+2;
                    indices[k+3]=a+2;indices[k+4]=a+3;indices[k+5]=a;
                }
                renderer=VFX.Draw(root,title,m,shader,VFX.Effects,false,false);
                renderer.enabled=false;
                m.bounds=new Bounds(Vector3.zero,Vector3.one*5200);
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
                m.bounds=new Bounds(Vector3.zero,Vector3.one*5200);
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
        readonly Strip rubber,line;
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
            rubber=new Strip(root.transform,"Rubber deposits",3,maxRubber,2460);
            line=new Strip(root.transform,"Braking guide",4,152,2463);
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
        public void Run(bool guide,bool replay,float time){
            if(guide)Guide();
            else line.renderer.enabled=false;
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
        void Guide(){
            var who=race.player;
            var v=who.car;
            var road=race.road;
            var pace=who.ai.pace;
            float origin=Mathf.Floor(v.s);
            Vector3 a=default,b=default;
            Color prev=default;
            for(int i=0;i<140;i++){
                float s=origin+i+1;
                var hit=road.nodes[road.Index((int)s)];
                float target=pace.At(s+v.Speed*.135f);
                float delta=target-v.Speed;
                Color colour=delta>0?Color.Lerp(VFX.Hex(0xffd348),VFX.Hex(0x36efbd),Mathf.Clamp01(delta/5)):
                    Color.Lerp(VFX.Hex(0xffd348),VFX.Hex(0xff3d21),Mathf.Clamp01(-delta/3.5f));
                colour.a=SMath.Smooth((s-v.s-2)*.186f)*Mathf.Clamp01((138-i)/56f)*.765f;
                float radius=.48f+.0018f*i;
                var x=hit.Point3(hit.line-radius,.069f);
                var y=hit.Point3(hit.line+radius,.069f);
                if(i>0)line.Add(a,b,y,x,prev,colour,(s-1)*.265f,s*.265f);
                a=x;b=y;prev=colour;
            }
            line.Flush();
        }
        public void Dispose(){
            Shader.SetGlobalFloat("_PathBias",0);VFX.Drop(drainage);
            root.SetActive(false);rain?.Dispose();spray.Dispose();rubber.Dispose();line.Dispose();haze.Dispose();verge.Dispose();VFX.Drop(root);
        }
    }
}
