using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SimGT
{
    public static class VFX
    {
        public const int Buildings=8, Cars=9, Floor=10, Effects=11, Own=12, Glass=13, Auxiliary=14;
        // Only the paint probe limits these layers. All scenery remains in
        // the primary view, its shadows, mirror cameras and the wet road.
        public const int Fine=16,Compact=17,Bark=18;
        public const int BuildingMask=(1<<Buildings)|(1<<Fine)|(1<<Compact)|(1<<Bark);
        public const int SceneryMask=BuildingMask|(1<<Floor);
        public const int CarMask=(1<<Cars)|(1<<Own)|(1<<Glass);
        public const int AllMask=SceneryMask|CarMask|(1<<Effects)|(1<<Auxiliary);
        public static Color Hex(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        public static Color Alpha(Color c,float a){c.a*=a;return c;}
        public static Color L(int rgb)=>Hex(rgb).linear;
        public static Vector3 XYZ(this V2 q,float h=0)=>new Vector3(q.x,h,q.z);
        public static Vector3 Point3(this Sample a,float d=0,float h=0)=>a.Point(d).XYZ(a.Elevation(d)+h);
        public static Quaternion Attitude(float yaw,float pitch,float roll){
            var f=V2.Heading(yaw);
            return Quaternion.LookRotation(f.XYZ(pitch),Vector3.up-f.XYZ()*pitch-f.Right.XYZ()*roll);
        }
        public static GameObject Group(string title,Transform parent=null,int layer=Buildings){
            var obj=new GameObject(title){layer=layer};
            if(parent)obj.transform.SetParent(parent,false);
            return obj;
        }
        public static void Drop(Object obj){
            if(!obj)return;
            if(Application.isPlaying)Object.Destroy(obj);else Object.DestroyImmediate(obj);
        }
        public static Material Paint(string name,int kind=-1,Texture map=null){
            var shader=Resources.Load<Shader>("FX/"+name);
            if(!shader)throw new InvalidOperationException("Missing shader "+name);
            var m=new Material(shader){name=name+" "+kind,hideFlags=HideFlags.DontSave};
            if(kind>=0&&m.HasProperty("_Kind"))m.SetFloat("_Kind",kind);
            if(kind>=0&&m.HasProperty("_Mode"))m.SetFloat("_Mode",kind);
            if(map)m.mainTexture=map;
            return m;
        }
        public static MeshRenderer Draw(Transform parent, string label, Mesh mesh, Material material,int layer,
            bool cast=true, bool receive=true)
        {
            var obj=Group(label,parent,layer);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=obj.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=cast?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;
            r.receiveShadows=receive;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }
        public static Mesh Rectangle(){
            var m=new Mesh{name="Footprint"};
            m.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
            m.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            m.triangles=new[]{0,1,2,0,2,3};
            return m;
        }
        static void Relief(Material m,string file){
            m.SetTexture("_FineNormal",Resources.Load<Texture2D>("Radiance/"+file+"_nor_gl"));
            m.SetTexture("_Properties",Resources.Load<Texture2D>("Radiance/"+file+"_arm"));
        }
        public static void SurfaceFinish(Material m,string file)=>Relief(m,file);
        public static Texture2D Surface(string name)=>Resources.Load<Texture2D>("Surface/"+name);
        public static Road Course(int which){
            string code=Tracks.Code[which];
            var road=new Road(Resources.Load<TextAsset>("Courses/"+code).bytes,code,Resources.Load<TextAsset>("Courses/"+code+"Drain").bytes,Resources.Load<TextAsset>("Courses/"+code+"Space")?.bytes);
            road.LoadGhostPace(Resources.Load<TextAsset>("School/"+code)?.bytes);
            road.LoadProLine(Resources.Load<TextAsset>("School/ProLines")?.bytes);
            return road;
        }
        public static ModelAsset Package(string name){
            var pack=Resources.Load<ModelAsset>("Models/"+name);
            if(!pack)throw new InvalidOperationException("Model could not be loaded: "+name);
            return pack;
        }
        public static RenderTexture Target(int width,int height,int depth,string label,bool hdr=true,bool mip=false,bool cube=false){
            var desc=new RenderTextureDescriptor(width,height,hdr?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32,depth){
                useMipMap=mip,autoGenerateMips=false,msaaSamples=1,
                dimension=cube?TextureDimension.Cube:TextureDimension.Tex2D
            };
            var tex=new RenderTexture(desc){name=label,filterMode=mip?FilterMode.Trilinear:FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            tex.Create();return tex;
        }
        public static void Release(ref RenderTexture t){if(!t)return;if(RenderTexture.active==t)RenderTexture.active=null;t.Release();Drop(t);t=null;}
    }

    public sealed class Scenery:IDisposable
    {
        public readonly GameObject root;
        readonly Dictionary<string,Material> palette=new Dictionary<string,Material>();
        readonly List<Mesh> trunks=new List<Mesh>();
        public readonly int venue;
        Transform wheel;
        readonly List<(Transform part,Vector3 pivot)> gondolas=new List<(Transform,Vector3)>();
        // The cabin pivots are packed separately in Blender. Evaluate the
        // park from absolute time so scrubbing the replay is reversible.
        public void Animate(float seconds){
            if(!wheel)return;
            var turn=Quaternion.AngleAxis(-seconds*.5f,new Vector3(-.802279f,0,-.59695f));
            wheel.localRotation=turn;
            var centre=wheel.localPosition;
            foreach(var seat in gondolas)seat.part.localPosition=centre+turn*(seat.pivot-centre);
        }
        internal const int TunerBay=-3;
        public bool Studio=>venue<0;
        internal static string Setting(int course){
            return course<0?null:Tracks.Eifel(course)?"EifelSurrounds":Tracks.Code[course]+"Surrounds";
        }
        internal readonly GroundSight ground;
        public Scenery(Transform parent,int course,bool stream=false,Camera lens=null)
        {
            venue=course;
            if(!Studio)Shader.SetGlobalTexture("_Mortar",Resources.Load<Texture2D>("Radiance/Mortar"));
            string title=venue==TunerBay?"TunerBay":venue==-2?"Pavilion":Studio?"Atelier":Tracks.Asset[venue];
            root=VFX.Group(title,parent);
            if(lens&&!Studio)ground=new GroundSight(root.transform,lens);
            if(!stream){
                Attach(VFX.Package(title),0,double.PositiveInfinity);
                if(Setting(venue) is string additional)Attach(VFX.Package(additional),0,double.PositiveInfinity);
            }
        }
        // Stream visible chunks in bounded batches on the Unity thread.
        // The editor and the compact studio can still request a synchronous build.
        internal int Attach(ModelAsset pack,int first,double deadline){
            for(int i=first;i<pack.parts.Length;i++){
                var p=pack.parts[i];
                if(Tracks.Eifel(venue)&&p.name.Length>2&&p.name[0]=='@'&&
                    ((p.name[1]-'0')&(1<<(venue-13)))==0)continue;
                string surface=p.surface;
                if(surface=="Grove"){
                    if(p.name.StartsWith("Mountain forest",StringComparison.Ordinal))surface="Alpine";
                    if(p.name.StartsWith("Poplar avenue",StringComparison.Ordinal))surface="Poplar";
                    if(p.name.StartsWith("Shrub edge",StringComparison.Ordinal))surface="Scrub";
                }
                if(surface=="Field"&&!Studio&&Tracks.Code[venue]!="DY"&&
                    p.name.EndsWith("Runoff turf",StringComparison.Ordinal))surface="Turf";
                if(!Studio&&Tracks.Code[venue]=="TK"&&surface=="Light"){
                    // Blender retains named lens and marker groups. The
                    // bank visors and the tiny reflectors behave differently.
                    if(p.name.EndsWith("Guide markers",StringComparison.Ordinal))surface="LampGlass";
                    else if(p.name.EndsWith("light guides",StringComparison.Ordinal))surface="Batten";
                    else if(p.name.EndsWith("Edge studs",StringComparison.Ordinal)||
                        p.name.Contains("Ramp delineators"))surface="Reflector";
                }
                Material mat=Get(surface);
                bool cast=true;
                int layer=VFX.Buildings;
                switch(p.surface){
                    case "Floor":case "Asphalt":case "Paddock":case "Field":case "SafetySurface":case "Mark":case "Strait":case "Water":case "Gravel":case "Kerb":
                        layer=VFX.Floor;cast=false;break;
                    case "Ranges":case "CanopyAO":case "Mesh":case "Light":case "Crowd":case "StudioLight":case "SoftBox":case "Panorama":case "Tube":cast=false;break;
                }
                if(!Studio&&layer==VFX.Buildings){
                    if(surface=="Wood")layer=VFX.Bark;
                    else if(surface is "Uniform" or "Mesh" or "Light" or "LampGlass"||
                        p.name.EndsWith("Paddock cars",StringComparison.Ordinal)||
                        p.name.EndsWith("Race parking",StringComparison.Ordinal)||
                        p.name.EndsWith("Tyre service",StringComparison.Ordinal)||
                        p.name.EndsWith("Solar field • supports",StringComparison.Ordinal))layer=VFX.Fine;
                    else if(surface is "Safety" or "Flag" or "Crowd"||
                        p.name.EndsWith("Service bays",StringComparison.Ordinal)||
                        p.name.EndsWith("Marshal posts",StringComparison.Ordinal))layer=VFX.Compact;
                }
                ground?.Read(pack,p);
                var mesh=p.mesh;
                if(p.surface=="Grove"){
                    var crowns=Canopy.Orient(mesh,Tracks.Eifel(venue));
                    if(crowns){mesh=crowns;trunks.Add(crowns);}
                }else if(surface=="Paddock"&&p.name.EndsWith("Access roads",StringComparison.Ordinal)){
                    var fitted=AccessRoads.Fit(mesh);
                    if(fitted){mesh=fitted;trunks.Add(fitted);}
                }
                // Keep the original full-precision layout through the build.
                // A second visit can reuse an already resident GPU buffer.
                if(!Application.isEditor&&p.releaseAfterLoad&&mesh==p.mesh&&mesh.isReadable)
                    mesh.UploadMeshData(true);
                var r=VFX.Draw(root.transform,p.name,mesh,mat,layer,cast);
                r.transform.localPosition=p.pivot;
                ground?.Add(p,r);
                if(p.name=="Park • rotating wheel")wheel=r.transform;
                if(p.name.StartsWith("Park • cabin ",StringComparison.Ordinal))gondolas.Add((r.transform,p.pivot));
                if(p.surface=="Uniform"){
                    // Bound the small garage details by the apparent height
                    // of a person instead of by the length of the building.
                    var lod=r.gameObject.AddComponent<LODGroup>();
                    // The uniform pass fades each person by their own
                    // apparent size before the group is culled as a unit.
                    lod.SetLODs(new[]{new LOD(.0028f,new Renderer[]{r})});
                    lod.size=1.79f;
                    lod.localReferencePoint=p.mesh.bounds.center;
                }
                if((i&7)==7&&Time.realtimeSinceStartupAsDouble>=deadline)return i+1;
            }
            return pack.parts.Length;
        }
        Material Get(string key){
            if(palette.TryGetValue(key,out Material m))return m;
            if(venue==-2){
                int type=key switch{
                    "Floor"=>1,"Ash"=>2,"Alloy"=>3,"StudioLight"=>4,
                    "Tube"=>5,"Terrace"=>6,"Panorama"=>7,"SoftBox"=>8,_=>0};
                m=VFX.Paint("Pavilion",type);
                if(type==1){m.SetTexture("_SurfaceTex",VFX.Surface("concrete_floor_02"));VFX.SurfaceFinish(m,"concrete_floor_02");}
                if(type==7)m.SetTexture("_Marina",Resources.Load<Texture2D>("Radiance/Marina"));
            }else if(Studio){
                int type=key switch{
                    "Floor"=>1,"StudioGlass"=>2,"Brushed"=>3,"StudioLight"=>4,
                    "Tube"=>5,"Display"=>6,_=>0};
                m=VFX.Paint("Studio",type);
                if(type==1){m.SetTexture("_SurfaceTex",VFX.Surface("concrete_floor_02"));VFX.SurfaceFinish(m,"concrete_floor_02");}
            }else if(key=="Strait"){
                m=VFX.Paint("OpenSea");
            }else if(key=="Ranges"){
                m=VFX.Paint("Ranges",venue);
                if(venue==3)m.SetTexture("_Relief",Resources.Load<Texture2D>("Radiance/FujiRelief"));
                m.SetTexture("_SlopeField",Resources.Load<Texture2D>("Radiance/"+Tracks.Code[venue]+"Slope"));
            }else if(key is "Grove" or "Alpine" or "Poplar" or "Scrub" or "Branch" or "Crowd"){
                m=VFX.Paint("Leaves",key=="Crowd"?2:key=="Branch"?1:0,VFX.Surface(key switch {
                    "Crowd"=>"Spectators","Branch"=>"CanopyGroveTips",_=>"CanopyGrove"}));
                m.SetFloat("_Cutoff",key=="Crowd"?.41f:key=="Branch"?.457f:.453f);
                if(key!="Crowd")Canopy.Plant(m,venue,key);
            }else if(key=="Mesh"||key=="CanopyAO"){
                m=VFX.Paint("Veil",key=="Mesh"?1:0);
                m.SetFloat("_Strength",key=="Mesh"?1:.382f);
                m.renderQueue=key=="Mesh"?2980:2480;
            }else{
                int type=key switch{
                    "Asphalt"=>1,"Field" or "Turf"=>2,"Gravel" or "Escarpment"=>3,"Paddock"=>4,"Kerb"=>5,
                    "Mark"=>6,"Window"=>7,"Water"=>8,"Flag"=>9,"Safety"=>10,
                    "Batten"=>22,"Reflector"=>23,
                    "Wood"=>11,"Light"=>12,"LampGlass"=>13,"Concrete"=>15,"Lattice"=>16,"SuiteGlass"=>17,
                    "CurtainWall"=>18,"CityWall"=>19,"MetroPanel"=>20,"Landmark"=>21,_=>0};
                m=VFX.Paint("World",type);
                if(key=="Uniform")m.EnableKeyword("SGSTAFF");
                if(type==18||type==19)m.EnableKeyword("SGCITY");
                if(type==20)m.SetTexture("_SurfaceTex",VFX.Surface("CityLetters"));
                if(type==1)m.EnableKeyword("SGROAD");
                if(type>=2&&type<=4)m.EnableKeyword("SGFIELD");
                if(type==5||type==6)m.EnableKeyword("SGLINE");
                string map=type switch{
                    1 or 6=>"asphalt_track",5=>"chipped_concrete",15=>"concrete_wall_004",2=>Tracks.Temperate(venue)?"grass_ground":"withered_grass",
                    3=>"sandy_gravel",4=>"asphalt_pit_lane",_=>null};
                if(map!=null)m.SetTexture("_SurfaceTex",VFX.Surface(map));
                if(type==1)m.SetTexture("_SecondTex",VFX.Surface("asphalt_pit_lane"));
                if(type==2||type==3){
                    m.SetTexture("_SecondTex",VFX.Surface(type==2?"GrainTurf":"GrainRock"));
                    string code=Tracks.Code[venue];
                    var region=key=="Escarpment"?TerrainPalette.CutFace:TerrainPalette.Region(code);
                    region.Bind(m,key=="Turf"||key=="Gravel"&&code!="YM");
                }
                if(map!=null)VFX.SurfaceFinish(m,map);
                if(type==1||type==5||type==6){
                    if(Tracks.Code[venue]=="TK")m.SetVector("_Bore",new Vector4(Road.ParkEntry,Road.ParkExit,1f/52,1f/27));
                    string code=Tracks.Code[venue];
                    m.SetTexture("_Wear",Resources.Load<Texture2D>("Radiance/"+code+"Wear"));
                    int columns=venue==0?4:8;
                    m.SetVector("_TrackScale",new Vector4(columns,1f/columns,1f/Tracks.Metres[venue],0));
                }
            }
            palette[key]=m;
            return m;
        }
        public void Dispose(){
            ground?.Dispose();
            root.SetActive(false);VFX.Drop(root);
            foreach(var m in palette.Values)VFX.Drop(m);
            palette.Clear();
            foreach(var group in trunks)VFX.Drop(group);
            trunks.Clear();
        }
    }
}
