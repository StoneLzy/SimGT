using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace SimGT
{
    // East is +X on every surveyed course, north is +Z. Rotate the lens
    // directions to the equatorial frame. Time and venue, never the camera
    // or the last recorded frame, determine which stars are above the track.
    internal sealed class NightVault:IDisposable
    {
        // A physical survey gets one skyglow slice, even with linked routes.
        static readonly float[] zone={9,-7,9,9,1,2,2,2,2,4,9,10,-4,2};
        // Regional skyglow outside the survey. Circuit-scale variation is
        // computed separately from the actual lamp array at two heights.
        static readonly float[] pollution={.283f,.084f,.241f,.164f,.233f,.404f,.073f,.105f,.254f,.71f,.96f,.059f,.57f,.061f};
        static int Slice(int course)=>Photometry.SiteCode(course)=="NG"?13:course;
        const int stellar=512*512*4,area=128*128*4;
        static readonly int active=Shader.PropertyToID("_SkyTown"),
            xAxis=Shader.PropertyToID("_EquinoxX"),yAxis=Shader.PropertyToID("_EquinoxY"),
            zAxis=Shader.PropertyToID("_EquinoxZ"),field=Shader.PropertyToID("_StarCells");
        int venue=-1;
        Texture2D sky,uplight;
        byte[] glow;
        Vector2 site;
        static Texture2D Table(int size,FilterMode mode,string name){
            return new Texture2D(size,size,TextureFormat.RGBA32,false,true){
                name=name,filterMode=mode,wrapMode=TextureWrapMode.Clamp};
        }
        void Load(){
            using var file=new MemoryStream(Resources.Load<TextAsset>("Radiance/NightVault").bytes,false);
            using var reader=new BinaryReader(file);
            int magic=reader.ReadInt32(),count=reader.ReadInt32();
            if(magic!=0x314b4753||count!=zone.Length||reader.ReadInt32()!=stellar+count*area)
                throw new InvalidDataException("Celestial field");
            using var zip=new DeflateStream(file,CompressionMode.Decompress);
            using var data=new BinaryReader(zip);
            var directions=data.ReadBytes(stellar);
            glow=data.ReadBytes(count*area);
            if(directions.Length!=stellar||glow.Length!=count*area)throw new InvalidDataException("Truncated celestial field");
            sky=Table(512,FilterMode.Point,"Bright stars");
            sky.SetPixelData(directions,0);sky.Apply(false,true);
            uplight=Table(128,FilterMode.Bilinear,"Upward flux");
        }
        internal void Prepare(int id,DayPart time,Material clouds){
            int slice=id>=0?Slice(id):-1;
            float p=slice>=0?pollution[slice]:0;
            Shader.SetGlobalFloat(active,p);
            clouds.SetFloat(active,p);
            if(id<0||time!=DayPart.Night&&time!=DayPart.Cycle)return;
            if(!sky)Load();
            if(venue!=slice){
                venue=slice;
                site=ClubGame.SkySite(id);
                uplight.SetPixelData(glow,0,venue*area);
                uplight.Apply(false,false);
            }
            Shader.SetGlobalTexture(field,sky);
            clouds.SetTexture("_LuminousEarth",uplight);
        }
        internal void Sidereal(Weather w){
            if(w.night<=0||venue<0||!sky)return;
            // 22 September 2025, 00:00 UTC. There is no race-date setting.
            // Recover continuous hours even when the accelerated clock wraps.
            double hours=Weather.Hour(w.period)+(double)w.clock*(w.period==DayPart.Cycle?24.0/Weather.DaySeconds:1.0/3600.0);
            double theta=(.074029887+(hours-zone[venue])*1.00273790935+site.x/15.0)*(Math.PI/12.0);
            float c=(float)Math.Cos(theta),s=(float)Math.Sin(theta);
            float a=site.y*Mathf.Deg2Rad,cl=Mathf.Cos(a),sl=Mathf.Sin(a);
            Shader.SetGlobalVector(xAxis,new Vector4(-s,cl*c,-sl*c,0));
            Shader.SetGlobalVector(yAxis,new Vector4(c,cl*s,-sl*s,0));
            Shader.SetGlobalVector(zAxis,new Vector4(0,sl,cl,0));
        }
        public void Dispose(){
            VFX.Drop(sky);VFX.Drop(uplight);glow=null;
        }
    }
}
