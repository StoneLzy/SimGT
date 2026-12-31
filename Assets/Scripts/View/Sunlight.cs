#if SIMGT_DRIVE
using Vector3=System.Numerics.Vector3;
using Mathf=SimGT.NxScalar;
#else
using UnityEngine;
#endif

namespace SimGT
{
    // Same calibrated sky table and sunlight on desktop and handheld.
    // The caller supplies the two haze bands loaded from Radiance/Air.
    internal static class Sunlight
    {
#if SIMGT_DRIVE
        static Vector3 Scale(Vector3 a,Vector3 b)=>a*b;
#else
        static Vector3 Scale(Vector3 a,Vector3 b)=>Vector3.Scale(a,b);
#endif
        static float SatSun(Weather w)=>Mathf.Clamp01((.52f-w.cloud)*3.13f)*(1-w.overcast)*(1-w.evening)*(1-w.night);
        internal static Vector3 Direction(Weather w,float east,float north){
            float angle=w.altitude*Mathf.Deg2Rad;
            float theta=Mathf.Atan2(north,east)+w.azimuth+Mathf.Min(w.clock,380)*.00012f;
            return new Vector3(Mathf.Cos(theta)*Mathf.Cos(angle),Mathf.Sin(angle),Mathf.Sin(theta)*Mathf.Cos(angle));
        }
        // Radiance below a cloud deck follows solar elevation, even when
        // the sun itself is invisible. Match the overcast horizon, clouds,
        // aerial perspective and secondary transport in scene-linear units.
        internal static Vector3 CoveredDome(Weather w){
            if(w.overcast<=0||w.night>=1)return new Vector3(1,1,1);
            float altitude=Mathf.Clamp01(Mathf.Sin(w.altitude*Mathf.Deg2Rad)/.689f);
            float open=Mathf.Lerp(.41f,1f,Mathf.Pow(altitude,.71f));
            float twilight=w.evening*(1-altitude)*(1-.48f*w.heavy);
            Vector3 tint=Vector3.Lerp(new Vector3(1.157f,.973f,.848f),new Vector3(.887f,.982f,1.066f),w.blueHour);
            var daylight=Vector3.Lerp(new Vector3(1,1,1),tint,twilight)*open;
            // Match the overcast sky behind the clouds to the skylight that
            // reaches cars and ground. The camera meters this change once.
            float transmittance=(1-(.293f+.098f*w.shower)*w.deckShade)*(1-.052f*w.airMass);
            Vector3 tintShift=new Vector3(1+.103f*w.skyWarmth,1+.008f*w.skyWarmth,1-.129f*w.skyWarmth);
            daylight=Scale(daylight,tintShift)*transmittance;
            return Vector3.Lerp(daylight,new Vector3(1,1,1),w.night*w.night);
        }

        internal static float HeightIndex(float altitude,int count)=>
            Mathf.Pow(Mathf.Clamp01((altitude-1.5f)/62f),1/1.73f)*(count-1);
        internal static void Evaluate(Weather w,Vector3[] direct,Vector3[] up,
                                      out Vector3 irradiance,out Vector3 diffuse,out int i,out float frac,out float skyGain){
            int k=direct.Length/2;
            float index=HeightIndex(w.altitude,k);
            i=Mathf.Min(k-2,(int)index);
            frac=index-i;
            int j=i;
            float mix=frac;
            Vector3 Read(Vector3[] values)=>Vector3.Lerp(Vector3.Lerp(values[j],values[j+1],mix),Vector3.Lerp(values[k+j],values[k+j+1],mix),w.haze);
            skyGain=Mathf.Lerp(1.72f,2.16f,w.evening);
            irradiance=Read(direct)*Mathf.Lerp(.928f,1.36f,w.evening)*(1-.958f*w.overcast);
            diffuse=Read(up)*skyGain;
            Vector3 veil=Vector3.Lerp(new Vector3(.208f,.21f,.223f),new Vector3(.134f,.107f,.108f),w.evening);
            diffuse+=veil*Mathf.Clamp01((w.cloud-.18f)*2.11f);
            diffuse=Vector3.Lerp(diffuse,Scale(new Vector3(.482f,.536f,.637f),CoveredDome(w)),w.overcast);
            // Daylight supply, in linear space, before the camera meters.
            // Lower the diffuse dome together with the cloud base. Keeping
            // a bright old irradiance field would flatten the wet asphalt.
            float sunlight=SatSun(w);
            irradiance*=1f+.061f*sunlight;
            diffuse+=new Vector3(.094f,.103f,.107f)*sunlight;
            float heavy=w.heavy;
            float dawn=w.blueHour*(1-.7f*w.overcast);
            irradiance=Scale(irradiance,new Vector3(1-.747f*heavy,1-.689f*heavy,1-.618f*heavy));
            diffuse=Scale(diffuse,new Vector3(1-.571f*heavy,1-.539f*heavy,1-.492f*heavy));
            if(dawn>0){
                irradiance=Scale(irradiance,Vector3.Lerp(new Vector3(1,1,1),new Vector3(.908f,.85f,.894f),dawn));
                diffuse=Scale(diffuse,Vector3.Lerp(new Vector3(1,1,1),new Vector3(.695f,.824f,.996f),dawn));
            }
            float warm=w.skyWarmth*(1-w.overcast);
            irradiance=Scale(irradiance,new Vector3(1+.044f*warm,1,1-.066f*warm));
            diffuse=Scale(diffuse,new Vector3(1+.038f*warm,1,1-.058f*warm));
            if(w.night>0){
                irradiance=Vector3.Lerp(irradiance,new Vector3(.0041f,.0061f,.0113f)*Mathf.Lerp(1,.094f,w.overcast),w.night);
                diffuse=Vector3.Lerp(diffuse,Vector3.Lerp(new Vector3(.00513f,.00766f,.0132f),new Vector3(.0098f,.0123f,.0171f),w.overcast)*(1-.257f*w.heavy)*(1-.227f*w.deckShade),w.night);
            }
        }
    }
}
