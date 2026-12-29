using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace SimGT
{
    // Fixed emitters are authored in Blender. The road receives baked,
    // occlusion-tested irradiance, while specular light is evaluated against
    // the current view and normal for softly overlapping groups of nearby light banks.
    sealed class NightRig:IDisposable
    {
        Texture2D pools,lookup,fittings,blends;
        readonly FloodShadows shade=new FloodShadows();
        readonly Vector4[] heads=new Vector4[384],axes=new Vector4[384];
        Texture2D diffraction;
        int headCount;
        float lampPower;
        public float Power=>lampPower;
        bool underpass;
        Mesh mesh;
        Material lamp;
        MeshRenderer halo;
        int course=-1;
        public void Prepare(Transform holder,int venue,Sky sky,DayPart part){
            bool run=venue>=0&&(Tracks.Code[venue]=="TK"||Tracks.Code[venue]=="YM"||part!=DayPart.Noon&&part!=DayPart.Morning||sky==Sky.Storm||sky==Sky.Sunset||sky==Sky.Dynamic);
            Shader.SetGlobalFloat("_VenuePower",0);
            if(!run||course!=venue)Dispose();
            if(!run||course==venue)return;
            var data=Resources.Load<TextAsset>("Courses/"+Photometry.SiteCode(venue)+"Night");
            if(!data)return;
            using var s=new MemoryStream(data.bytes,false);
            using var reader=new BinaryReader(s);
            int format=reader.ReadInt32();
            bool spectral=format==0x344e4753,aimed=format==0x354e4753;
            underpass=format==0x334e4753||spectral;
            if(!underpass&&!aimed&&format!=0x324e4753)throw new InvalidDataException("Invalid circuit light map");
            int n=reader.ReadInt32(),k=reader.ReadInt32(),m=reader.ReadInt32();
            if(aimed&&Tracks.Code[venue]=="YM"&&n!=1536)throw new InvalidDataException("Invalid lower deck tiles");
            var corner=new Vector4(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),k);
            headCount=m;
            if(m<1||m>heads.Length||n<1||n>4096||k<1||k>512)throw new InvalidDataException("Invalid fixture count");
            for(int j=0;j<m;j++)heads[j]=new Vector4(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            Vector4 Next()=>new Vector4(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int j=0;j<m;j++)axes[j]=Next();
            // Three rows per light. Keep position in full precision, even at
            // the far end of the circuit. The LUT is immutable for the race.
            var lightTable=new Vector4[3*m];
            Array.Copy(heads,lightTable,m);
            Array.Copy(axes,0,lightTable,m,m);
            var tone=Tracks.Code[venue] switch {
                "TK"=>new Vector4(.856f,.959f,1.041f,1f),
                "YM"=>new Vector4(.928f,.969f,1.026f,.789f),
                "DY"=>new Vector4(.981f,.958f,.891f,.813f),
                "FJ" or "SZ"=>new Vector4(.84f,.939f,1.092f,.693f),
                "NG" or "NN" or "NE"=>new Vector4(.942f,.964f,1.01f,.748f),
                _=>new Vector4(.976f,.927f,.881f,.69f)};
            for(int j=0;j<m;j++)lightTable[2*m+j]=spectral?Next():tone;
            fittings=new Texture2D(m,3,TextureFormat.RGBAFloat,false,true){
                name="Circuit lamp optics",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            fittings.SetPixelData(lightTable,0);fittings.Apply(false,true);
            var sheds=new Vector4[96];
            int bays=reader.ReadInt32();
            if(bays<0||bays>=48)throw new InvalidDataException("Invalid garage lighting");
            for(int j=2;j<2+2*bays;j++)sheds[j]=Next();
            lookup=ReadMap(reader,k,false);
            using(var unzip=new DeflateStream(s,CompressionMode.Decompress))
            using(var stream=new BinaryReader(unzip))pools=ReadMap(stream,n,true,underpass||aimed);
            Shader.SetGlobalFloat("_BankProfile",aimed?(Tracks.Code[venue]=="YM"?2:1):0);
            Shader.SetGlobalFloat("_EnclosedLamps",underpass?1:0);
            Shader.SetGlobalTexture("_VenueFlux",pools);
            Shader.SetGlobalTexture("_MastIndices",lookup);
            Shader.SetGlobalTexture("_MastBlends",blends?blends:lookup);
            Shader.SetGlobalFloat("_ContinuousMasts",blends?1:0);
            Shader.SetGlobalTexture("_Fittings",fittings);
            Shader.SetGlobalVector("_Ballast",tone);
            Shader.SetGlobalVectorArray("_ServiceBars",sheds);
            Shader.SetGlobalVector("_LightLayout",corner);
            course=venue;
            var dimensions=new Vector4[m*4];
            var vertices=new Vector3[m*4];var corners=new Vector2[m*4];var glow=new Color[m*4];var triangles=new int[m*6];
            for(int j=0;j<m;j++){
                int a=j*4,b=j*6;
                for(int o=0;o<4;o++){
                    vertices[a+o]=heads[j];
                    dimensions[a+o]=axes[j];
                    var beam=lightTable[2*m+j];
                    glow[a+o]=new Color(beam.x,beam.y,beam.z,Mathf.Min(1,Mathf.Sqrt(heads[j].w/81f)));
                    corners[a+o]=new Vector2(o%2==0?-1:1,o<2?-1:1);
                }
                triangles[b]=a;triangles[b+1]=a+2;triangles[b+2]=a+1;
                triangles[b+3]=a+2;triangles[b+4]=a+3;triangles[b+5]=a+1;
            }
            mesh=new Mesh{name="Track light banks",vertices=vertices,uv=corners,colors=glow,triangles=triangles};
            mesh.SetUVs(1,dimensions);
            mesh.UploadMeshData(true);lamp=VFX.Paint("Mast");
            diffraction=new Texture2D(160,160,TextureFormat.RGBA32,true,true){
                name="Iris diffraction spikes",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            diffraction.SetPixelData(Resources.Load<TextAsset>("Radiance/IrisStar").bytes,0);
            diffraction.Apply(true,true);
            lamp.SetTexture("_Star",diffraction);
            halo=VFX.Draw(holder,"Floodlight glass",mesh,lamp,VFX.Effects,false,false);
            halo.enabled=false;
        }
        // A receiver visits four neighbouring grid centres. A cell contains
        // two sources, so their union needs at most eight entries. Encode
        // source IDs and a mask of the corners that saw each one, once per
        // course. The shader shades shared lights once, even on a diagonal.
        static Texture2D BlendMap(byte[] grid,int size){
            int cells=size*size;
            var entries=new ushort[cells*8];
            var local=new int[8];
            var mask=new int[8];
            for(int z=0;z<size;z++)for(int x=0;x<size;x++){
                int slot=4*(x+size*z);
                int count=0;
                for(int i=0;i<4;i++){
                    int dx=Math.Min(size-1,x+(i&1)),dz=Math.Min(size-1,z+(i>>1));
                    int a=(dx+dz*size)*4;
                    for(int b=0;b<2;b++){
                        int id=grid[a+b]|((grid[a+b+2]&128)<<1);
                        int j=0;while(j<count&&local[j]!=id)j++;
                        if(j==count){local[j]=id;mask[j]=0;count++;}
                        mask[j]|=1<<i;
                    }
                }
                // Bits 0..8 index the bank, bits 9..12 record its four
                // corners, 13..15 in the first word give the inclusive end.
                for(int i=0;i<count;i++){
                    int index=slot+(i&3)+(i<4?0:4*cells);
                    entries[index]=(ushort)(local[i]|(mask[i]<<9)|(i==0?(count-1)<<13:0));
                }
            }
            var map=new Texture2D(size,size*2,TextureFormat.RGBA64,false,true){
                name="Continuous lamp footprints",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            map.SetPixelData(entries,0);map.Apply(false,true);
            return map;
        }
        Texture2D ReadMap(BinaryReader s,int size,bool flux,bool profile=false){
            int bytes=(flux&&!profile?2:4)*size*size;
            var pixels=s.ReadBytes(bytes);
            if(pixels.Length!=bytes)throw new EndOfStreamException("Track lamp field");
            if(!flux&&SystemInfo.SupportsTextureFormat(TextureFormat.RGBA64))blends=BlendMap(pixels,size);
            var map=new Texture2D(size,size,flux&&!profile?TextureFormat.RG16:TextureFormat.RGBA32,false,true){
                name=flux?"Floodlight transfer":"Nearest floodlights",
                filterMode=flux?FilterMode.Bilinear:FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            map.LoadRawTextureData(pixels);map.Apply(false,true);return map;
        }
        public void Dim(Weather w){
            float power=0;
            if(course>=0){
                power=Mathf.Max(w.night,Mathf.Max(.83f*w.heavy,.416f*Mathf.InverseLerp(8.5f,3.6f,w.altitude)));
                halo.enabled=power>.007f||underpass;
            }
            lampPower=power;
            Shader.SetGlobalFloat("_VenuePower",power);
        }
        public void Quality(int quality){
            if(quality>=2&&course>=0)shade.Prepare();
        }
        public void Shadows(RoadCar[] cars,Vector3 eye,int quality){
            bool inTube=underpass&&eye.y<32&&eye.x> -940&&eye.x< -480&&eye.z> -248&&eye.z<621;
            if(quality<2||lampPower<.006f&&!inTube){FloodShadows.Clear();return;}
            shade.Draw(cars,eye,quality,headCount,heads,axes,underpass,lampPower);
        }
        public void Dispose(){
            lampPower=0;headCount=0;underpass=false;
            Shader.SetGlobalFloat("_ContinuousMasts",0);
            VFX.Drop(blends);blends=null;
            Shader.SetGlobalFloat("_EnclosedLamps",0);
            Shader.SetGlobalFloat("_BankProfile",0);
            shade.Dispose();
            if(halo){halo.enabled=false;VFX.Drop(halo.gameObject);halo=null;}
            VFX.Drop(diffraction);diffraction=null;
            VFX.Drop(lamp);VFX.Drop(mesh);VFX.Drop(lookup);VFX.Drop(pools);VFX.Drop(fittings);fittings=null;
            lamp=null;mesh=null;lookup=null;pools=null;course=-1;
        }
    }
}
