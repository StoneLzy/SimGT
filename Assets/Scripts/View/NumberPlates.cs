using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        // Dimensions in millimetres in the sprung body's coordinate system.
        // A positive Z indicates the front. The slope follows the local panel,
        // not the floor. Compact competition ID strips clear centre exhausts.
        internal readonly struct Mount
        {
            internal readonly Vector3 centre,up,right,normal;
            internal readonly float w,h,depth;
            internal readonly Vector2 hangers;
            public Mount(int height,int width,int face,int z,float slope,int lateral,
                int ledge=0,int outerLedge=0,int depth=18,float yaw=0f){
                float sign=z>0?1:-1;
                centre=new Vector3(lateral,height,z)*.001f;
                // Keep a side-mounted plate parallel to its angled plinth.
                var turn=Quaternion.AngleAxis(yaw,Vector3.up);
                right=turn*(Vector3.left*sign);
                up=turn*new Vector3(0,1,sign*slope).normalized;
                normal=turn*new Vector3(0,-slope,sign).normalized;
                w=width*.001f;h=face*.001f/up.y;
                this.depth=depth*.001f;
                hangers=new Vector2(ledge,outerLedge==0?ledge:outerLedge)*.001f;
            }
        }
        internal readonly struct Sites
        {
            public readonly Mount tail,nose;
            public Sites(Mount tail,Mount nose=default){this.tail=tail;this.nose=nose;}
        }
        internal static Sites PlateSites(string file)=>file switch{
            "FD"=>new Sites(new Mount(435,312,147,-2209,0.130f,0,depth:48),new Mount(466,348,146,2069,0.000f,0)),
            "Civic"=>new Sites(new Mount(768,408,93,-1884,-0.230f,1),new Mount(409,408,90,2183,0.000f,1)),
            "R34"=>new Sites(new Mount(480,324,153,-2318,.069f,0,depth:53)),
            "Ferrari"=>new Sites(new Mount(598,412,90,-2074,-0.359f,0,depth:27)),
            "Turbo"=>new Sites(new Mount(428,424,118,-2154,0.000f,0),new Mount(265,424,114,1969,0.300f,0)),
            "R35"=>new Sites(new Mount(660,373,144,-2359,-0.135f,0,depth:26)),
            "Trueno"=>new Sites(new Mount(682,277,130,-2053,-0.150f,0),new Mount(296,295,96,1973,-0.210f,0,depth:30)),
            "Roadster"=>new Sites(new Mount(683,322,127,-1893,-0.080f,0)),
            "NSX"=>new Sites(new Mount(405,305,154,-2220,-0.110f,0,depth:33),new Mount(413,305,125,2178,-.174f,0,depth:22)),
            "E36"=>new Sites(new Mount(750,270,138,-2218,-0.208f,5,depth:22),new Mount(327,274,148,2006,-0.103f,-538,depth:36,yaw:-16f)),
            "Kenmeri"=>new Sites(new Mount(402,347,155,-2284,.135f,0,depth:36)),
            "Stingray"=>new Sites(new Mount(508,276,130,-2182,-0.120f,0)),
            "Cooper"=>new Sites(new Mount(495,418,109,-1481,-0.020f,0)),
            "Corolla"=>new Sites(new Mount(666,311,138,-2037,0.030f,0),new Mount(443,301,142,1843,0.030f,0)),
            "Quattro"=>new Sites(new Mount(826,384,92,-2085,-0.043f,0)),
            "Elise"=>new Sites(new Mount(669,570,92,-1828,0.000f,0),new Mount(179,460,79,1857,0.000f,0)),
            "FordGT"=>new Sites(new Mount(677,352,83,-1907,0.560f,0)),
            "LeMans"=>new Sites(new Mount(850,196,40,-2184,0.550f,0,depth:30)),
            "Fit"=>new Sites(new Mount(871,367,166,-1710,-0.147f,-4),new Mount(362,556,137,1966,0.000f,0,depth:61)),
            "Golf"=>new Sites(new Mount(701,413,98,-1865,0.000f,0)),
            "Uno"=>new Sites(new Mount(677,427,104,-1703,-0.020f,0),new Mount(609,498,106,1860,0.010f,0)),
            "Swift"=>new Sites(new Mount(485,316,109,-1782,-0.180f,0),new Mount(491,316,111,2021,0.000f,0)),
            "Abarth"=>new Sites(new Mount(794,427,91,-1579,-0.654f,0),new Mount(470,355,77,1920,-0.180f,0)),
            "City"=>new Sites(new Mount(444,490,100,-1898,-0.070f,0),new Mount(431,459,91,1939,0.030f,0)),
            "Hako"=>new Sites(new Mount(483,245,100,-2282,-0.070f,0),new Mount(288,459,67,1957,0.018f,0)),
            "MR2"=>new Sites(new Mount(431,293,139,-2084,.105f,0,ledge:519)),
            "E30"=>new Sites(new Mount(630,297,122,-2201,-0.310f,0),new Mount(454,439,70,2059,0.026f,0,depth:21)),
            "Mustang"=>new Sites(new Mount(513,235,113,-2340,0.000f,0)),
            "R8"=>new Sites(new Mount(609,514,113,-2004,-0.174f,0),new Mount(440,514,113,2316,-0.174f,0)),
            "SVJ"=>new Sites(new Mount(694,333,73,-2227,-.14f,0,ledge:754)),
            "LMP"=>new Sites(new Mount(318,253,61,-2389,0.000f,0)),
            "GT1"=>new Sites(new Mount(535,155,43,-2298,.105f,0,depth:86)),
            "LMS"=>new Sites(new Mount(561,184,46,-1966,-0.260f,0)),
            "Hybrid"=>new Sites(new Mount(259,194,39,-2197,-.010f,365,ledge:296,outerLedge:311)),
            "EcoGT"=>new Sites(new Mount(493,213,44,-2250,-0.400f,0)),
            "Carrera"=>new Sites(new Mount(597,378,137,-2278,0.000f,0),new Mount(369,559,126,2183,0,0,ledge:456)),
            "Savanna"=>new Sites(new Mount(697,310,137,-2056,-0.020f,0)),
            "Bug"=>new Sites(new Mount(653,313,120,-1838,-0.490f,0),new Mount(400,319,65,1868,-0.150f,0)),
            "Yaris"=>new Sites(new Mount(818,501,112,-2185,-0.345f,0),new Mount(476,502,113,2159,0.000f,0)),
            "Supra"=>new Sites(new Mount(587,324,145,-2240,0.000f,0)),
            "Altezza"=>new Sites(new Mount(756,327,146,-2229,0,0,depth:49)),
            "AMGGT"=>new Sites(new Mount(463,304,150,-2275,-.067f,0)),
            "LC500"=>new Sites(new Mount(489,329,145,-2337,-0.158f,0)),
            "MustangGT3"=>new Sites(new Mount(440,310,68,-2410,-.268f,0)),
            "M4GT3"=>new Sites(new Mount(665,368,81,-2405,-.25f,0)),
            "MaseratiGT3"=>new Sites(new Mount(755,360,75,-2186,.235f,0)),
            "AMGGT3"=>new Sites(new Mount(475,370,81,-2292,.062f,0)),
            "SupraGT300"=>new Sites(new Mount(745,370,81,-2102,.046f,0)),
            "CorvetteGT3"=>new Sites(new Mount(405,370,81,-2230,.117f,0)),
            "FerrariGT3"=>new Sites(new Mount(411,370,81,-2054,-.19f,0)),
            "GT3RS"=>new Sites(new Mount(500,370,78,-2255,-.188f,0),new Mount(280,379,85,2232,.04f,0,ledge:337)),
            "SLS"=>new Sites(new Mount(434,444,107,-2309,0f,0),new Mount(268,478,100,2278,0f,0,depth:42)),
            "Evo3"=>new Sites(new Mount(793,317,147,-2118,-.277f,0,depth:21)),
            "Evo9"=>new Sites(new Mount(447,299,136,-2225,-.217f,0,depth:21)),
            "EvoX"=>new Sites(new Mount(409,307,141,-2172,.017f,0,depth:24)),
            "Evo9Wide"=>new Sites(new Mount(709,302,138,-2168,-.016f,0,depth:20)),
            "GRSupra"=>new Sites(new Mount(560,338,138,-2091,-.23f,0,depth:15),new Mount(466,330,120,2189,.018f,0,depth:33)),
            "AMGGT16"=>new Sites(new Mount(446,327,127,-2289,.166f,0,depth:32),new Mount(300,328,108,2191,0,0,ledge:368)),
            "M3Comp"=>new Sites(new Mount(790,370,78,-2224,-.219f,0),new Mount(440,310,64,2157,.096f,0,depth:27)),
            "GRYaris"=>new Sites(new Mount(828,438,98,-1738,-.3054f,0,depth:26),new Mount(450,451,96,2112,-.0401f,0,depth:24)),
            "Z432"=>new Sites(new Mount(615,302,132,-1994,-.132f,0,depth:22),new Mount(344,296,127,1945,.502f,0,depth:21)),
            "Z240"=>new Sites(new Mount(559,286,139,-1999,-.222f,0,depth:24),new Mount(329,284,145,2035,-.021f,-349,depth:26,yaw:-10.15f)),
            "AZ1"=>new Sites(new Mount(293,310,138,-1601,.062f,0,depth:27),new Mount(321,310,138,1694,.056f,0,depth:27)),
            "Prius"=>new Sites(new Mount(787,304,152,-2091,-.27f,0,depth:22),new Mount(485,304,152,2271,-.134f,0,depth:25)),
            // Sports prototypes retain their original race numbers.
            "Mazda787B" or "Ferrari499P" or "Porsche963"=>default,
            _=>default
        };

        // Some authors supply a separate stamped tag, others pack it with
        // a badge or paint mesh. plate_faces.py splits only the measured tag
        // islands. Keep every other part, including wheels bearing decals.
        static bool ImportedTag(string car,Part p){
            if(p.name is "Plate" or "Front registration" or "Original plate")return true;
            if(p.name=="Shell Decals")return car is "Supra" or "Altezza" or "LC500" or "GRYaris" or "AMGGT16";
            return p.surface is "Trim@Turbo_4" or "Decals@Trueno_20" or "Decals@NSX_3" or
                "Decals@Stingray_18" or "Decals@Elise_1" or "Decals@Swift_0" or "Decals@City_7" or
                "Decals@E30_7" or "Decals@R8_2" or "Decals@Yaris_18";
        }
        readonly List<GameObject> importedTags=new List<GameObject>(2);
        void ShowOriginalTags(bool visible){
            foreach(var part in importedTags)part.SetActive(visible);
        }
        internal bool CorrectTags(bool factory){
            foreach(var part in importedTags)if(part.activeSelf!=factory)return false;
            return (plateRenderer&&plateRenderer.enabled)!=factory;
        }

        internal Registration registration;
        internal MeshRenderer plateRenderer;
        Mesh panelMesh;
        Texture2D imprint;

        internal void Register(Registration tag){
            if(ghost)return;
            if(tag.style==Registration.Factory){
                registration=tag;
                if(plateRenderer)plateRenderer.enabled=false;
                ShowOriginalTags(true);
                return;
            }
            if(plateRenderer&&registration.Equals(tag)&&plateRenderer.enabled)return;
            var points=PlateSites(model.file);
            if(points.tail.w<=0)return;
            registration=tag;
            float rear=points.tail.w/points.tail.h;
            float front=points.nose.h>0?points.nose.w/points.nose.h:0;
            bool separate=front>0&&(Mathf.Abs(front-rear)>.22f||(front<2.86f)!=(rear<2.86f));
            PlateStamp.Print(ref imprint,tag,rear,separate?front:0);
            if(!plateRenderer){
                panelMesh=BuildPanel(points,separate);
                var mat=materials.Get("Registration");
                mat.mainTexture=imprint;
                plateRenderer=VFX.Draw(hull,"Registration",panelMesh,mat,layer,false,true);
            }
            ShowOriginalTags(false);
            plateRenderer.enabled=true;
        }

        static Mesh BuildPanel(Sites pair,bool separate){
            const int n=16;
            var vertices=new List<Vector3>(300);
            var normals=new List<Vector3>(300);
            var colours=new List<Color32>(300);
            var uv=new List<Vector2>(300);
            var faces=new List<int>(640);
            // The narrow plastic backing enters the mounting pocket. Only the
            // raised print sits in front of it. Two faces share a single draw.
            void Add(Mount site){
                if(site.w<=0)return;
                var white=new Color32(255,255,255,255);
                var trim=new Color32(48,51,56,255);
                var edge=new Color32(98,100,100,255);
                float w=site.w*.5f,h=site.h*.5f,r=Mathf.Min(.008f,h*.125f);
                int Put(Vector3 p,Vector3 normal,Color32 color,Vector2 st){
                    // Guard pixels between two prints in one shared draw.
                    if(separate)st.y=(Mathf.Lerp(.0053f,.9947f,st.y)+(site.centre.z>0?1:0))*.5f;
                    int id=vertices.Count;vertices.Add(p);normals.Add(normal);colours.Add(color);uv.Add(st);
                    return id;
                }
                void Tri(int a,int b,int c){faces.Add(a);faces.Add(b);faces.Add(c);}
                int start=Put(site.centre,site.normal,white,new Vector2(.5f,.5f));
                float flange=Mathf.Min(.0039f,h*.102f);
                const float bevel=.0026f,lip=.007f;
                float inset=Mathf.Min(.008f,site.h*.075f);
                var black=new Vector2(.016f,.016f);
                // The folded lip is a constant thickness. A deep recess
                // gets a narrower mount behind it instead of a thick slab.
                const int stride=6;
                for(int j=0;j<n;j++){
                    int sector=j/4;
                    float t=(sector+(j%4)/3f)*.5f*Mathf.PI;
                    float dx=Mathf.Cos(t),dy=Mathf.Sin(t);
                    float sx=sector==0||sector==3?1:-1,sy=sector<2?1:-1;
                    float x=sx*(w-r)+dx*r,y=sy*(h-r)+dy*r;
                    var p=site.centre+site.right*x+site.up*y;
                    var st=new Vector2(.5f+.5f*x/w,.5f+.5f*y/h);
                    var outward=site.right*dx+site.up*dy;
                    int id=Put(p,site.normal,white,st);
                    var inside=p+outward*flange-site.normal*bevel;
                    var mount=p-(site.right*sx+site.up*sy)*inset-site.normal*bevel;
                    Put(p,site.normal,edge,black);
                    Put(inside,(outward+site.normal).normalized,trim,black);
                    Put(inside-site.normal*lip,outward,trim,black);
                    Put(mount-site.normal*lip,(outward-site.normal).normalized,trim,black);
                    Put(mount-site.normal*site.depth,outward,trim,black);
                    int next=start+1+stride*((j+1)%n);
                    Tri(start,next,id);
                    for(int k=1;k<stride-1;k++){
                        Tri(id+k,next+k,id+k+1);Tri(id+k+1,next+k,next+k+1);
                    }
                }
                // The back is visible from below through an open grille.
                int back=Put(site.centre-site.normal*(site.depth+bevel),-site.normal,trim,black);
                for(int j=0;j<n;j++){
                    int rim=Put(vertices[start+stride*(j+1)],-site.normal,trim,black);
                    Tri(back,rim,back+1+(j+1)%n);
                }
                if(site.hangers.x<=0)return;
                // In a deep intake, hang the carrier from two measured
                // points on the lip and leave the duct open behind it.
                for(int j=0;j<2;j++){
                    float half=Mathf.Clamp(w*.080f,.007f,.014f);
                    var bottom=site.centre+Vector3.right*(j==0?-w*.56f:w*.56f)+site.up*(h-.010f)-site.normal*.010f;
                    var top=bottom;top.y=site.hangers[j];
                    void Face(Vector3 normal,float width,float offset){
                        var across=Vector3.Cross(Vector3.up,normal)*width;
                        int id=Put(bottom+normal*offset-across,normal,trim,black);
                        Put(bottom+normal*offset+across,normal,trim,black);
                        Put(top+normal*offset+across,normal,trim,black);
                        Put(top+normal*offset-across,normal,trim,black);
                        Tri(id,id+1,id+2);Tri(id,id+2,id+3);
                    }
                    Face(Vector3.forward,half,.003f);Face(Vector3.back,half,.003f);
                    Face(Vector3.left,.003f,half);Face(Vector3.right,.003f,half);
                }
            }
            Add(pair.tail);Add(pair.nose);
            var mesh=new Mesh{name="Plate carrier"};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colours);
            mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
