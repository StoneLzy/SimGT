using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Reconstruct whole, independently rendered panoramas for each
        // schedule. Compare linear half-float colours before fog and film.
        Texture2D DeckPixels(bool prior,int quality,Weather weather){
            var field=rig.skyField;
            field.latitudeCheck=prior;
            field.simpleClouds=true;
            field.Reset();
            var origin=new Vector3(145.2f,22.8f,293.5f);
            float initial=weather.clock;
            for(int i=0;i<=64;i++){
                weather.clock=initial+i*(quality>1?.018f:.0265f);
                field.Draw(origin,weather,quality);
            }
            var image=Shader.GetGlobalTexture("_CloudHigh") as RenderTexture;
            Verify(image&&image!=Shader.GetGlobalTexture("_CloudLow"),"complete sky sweep");
            var raw=new Texture2D(image.width,image.height,TextureFormat.RGBAFloat,false,true);
            var old=RenderTexture.active;
            try{
                RenderTexture.active=image;
                raw.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
            }finally{RenderTexture.active=old;}
            return raw;
        }
        IEnumerator CloudStrideChecks(){
            FramePacer.Set(-1);
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"stride.csv"));
            log.WriteLine("venue,sky,quality,width,height,mae,rms,max,above_002,above_02,old_mean,new_mean");
            try{
                foreach(var (venue,sky,time,q) in new[]{
                    (6,Sky.Day,DayPart.Noon,3),(10,Sky.Storm,DayPart.Night,3),
                    (3,Sky.Rain,DayPart.Morning,3),(12,Sky.Day,DayPart.Dusk,3),
                    (6,Sky.Cloudy,DayPart.Noon,2),(3,Sky.Rain,DayPart.Morning,1),
                    (10,Sky.Storm,DayPart.Night,0)}){
                    rig.Conditions(venue,sky,time);
                    var weather=Weather.At(sky,31,Tracks.Temperate(venue),time);
                    rig.AdvanceSky(weather,weather.water);
                    var a=DeckPixels(true,q,rig.climate);
                    var b=DeckPixels(false,q,rig.climate);
                    var x=a.GetRawTextureData<float>();var y=b.GetRawTextureData<float>();
                    double l1=0,l2=0,worst=0,old=0,now=0;int small=0,large=0;
                    for(int i=0;i<x.Length;i++){
                        double value=Math.Abs(x[i]-y[i]);
                        l1+=value;l2+=value*value;worst=Math.Max(worst,value);
                        old+=x[i];now+=y[i];
                        if(value>.002)small++;
                        if(value>.02)large++;
                    }
                    double n=x.Length;
                    log.WriteLine(FormattableString.Invariant($"{Tracks.Code[venue]},{sky},{q},{a.width},{a.height},{l1/n:G8},{Math.Sqrt(l2/n):G8},{worst:G8},{small/n:G8},{large/n:G8},{old/n:G8},{now/n:G8}"));
                    log.Flush();
                    Verify(old>0&&l1/n<.00035&&large/n<.001,Tracks.Code[venue]+" cloud distribution "+q);
                    VFX.Drop(a);VFX.Drop(b);
                    yield return null;
                }
            }finally{
                rig.skyField.latitudeCheck=rig.skyField.simpleClouds=false;
                rig.Conditions(-1,Sky.Day);
            }
        }
    }
}
