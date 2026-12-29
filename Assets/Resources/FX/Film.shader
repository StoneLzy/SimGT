Shader "SimGT/Film"
{
    Properties { _MainTex("Frame",2D)="white"{} }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        CGINCLUDE
        #include "UnityCG.cginc"
        // A half-precision varying cannot address every column of a
        // 2560-wide source. Never quantise reconstruction coordinates.
        struct FrameUV{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
        FrameUV filmVertex(appdata_img v){
            FrameUV o;
            o.pos=UnityObjectToClipPos(v.vertex);
            o.uv=v.texcoord;
            return o;
        }
        sampler2D _MainTex, _GlowTex, _Veiling, _Adaptation, _LightMeter;
        float _MeterTime,_Auto,_Outdoor,_RaceClock,_Headroom;
        float4 _Solar,_SunWhite;
        float _SolarStrength;
        sampler2D _SunTransmission;
        float3 lensFlare(float2 uv){
            if(_SolarStrength<.0001)return 0;
            float beamTransmission=tex2Dlod(_SunTransmission,float4(.5,.5,0,0)).x*_SolarStrength;
            [branch]if(beamTransmission==0.)return 0.;
            float2 v=(uv-_Solar.xy)*_Solar.zw;
            float theta=length(v);
            float fall=.00036/(.000251+theta*theta);
            float core=3.15*exp2(-theta*76.)+.281*exp2(-theta*11.2);
            float rays=pow(abs(cos(5.*atan2(v.y,v.x+.00001))),29.)*.226*exp2(-theta*31.);
            float3 energy=(fall+core+rays)*_SunWhite.rgb;
            // Two very faint, defocused internal reflections. Both move
            // across the optical axis and vanish with the solar disk.
            float2 axis=(_Solar.xy-.5)*_Solar.zw;
            float2 x=(uv-.5)*_Solar.zw;
            float ghost0=1.-smoothstep(.058,.081,length(x+axis*.413));
            float ghost1=1.-smoothstep(.018,.027,length(x+axis*.827));
            float off=saturate(length(axis)*2.);
            energy+=off*(float3(.009,.021,.013)*ghost0+float3(.019,.009,.012)*ghost1);
            return beamTransmission*energy;
        }
        static const float3 Y709=float3(.2126,.7152,.0722);
        float4 _MainTex_TexelSize, _Finish, _FilmControls, _SpeedRay;
        float _Exposure, _BloomPower, _Defocus, _RainView,_Pupil,_TrialSkipRainTag,_GuideVisible;
        // Operate on source radiance, ahead of tone mapping. The knee
        // prevents a glint crossing the threshold from switching abruptly.
        float3 wings(float3 colour){
            float peak=max(colour.r,max(colour.g,colour.b));
            float strength=smoothstep(.38,1.81,peak*_Exposure);
            return colour*(strength*rcp(1.+max(0.,peak-8.)*.036));
        }
        float4 _LensPath,_RainState;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float2 _BlurDir;
        float FilmNoise(float2 p){
            float3 p3=frac(p.xyx*.1031);
            p3+=dot(p3,p3.yzx+33.33);
            return frac((p3.x+p3.y)*p3.z);
        }
        sampler2D _Occlusion;
        sampler2D _OccluderDepth;
        float4 _OccluderDepth_TexelSize;
        float4 _Occlusion_TexelSize, _ClipTransform;
        float _OcclusionStrength;
        float eyeDepthAt(float2 uv){
            #if UNITY_UV_STARTS_AT_TOP
                if(_MainTex_TexelSize.y<0.)uv.y=1.-uv.y;
            #endif
            return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0.,0.)));
        }
        float2 pixelCentre(float2 uv){
            float2 wh=_MainTex_TexelSize.zw;
            return (floor(uv*wh+.013)+.5)/wh;
        }
        float3 vertexAtPixel(float2 uv){
            float2 q=(uv*2.-1.+_ClipTransform.zw)*_ClipTransform.xy;
            return float3(q,1.)*eyeDepthAt(uv);
        }
        float3 vertexAt(float2 uv){return vertexAtPixel(pixelCentre(uv));}
        float3 edgeVector(float3 a,float3 b){
            return abs(a.z)<abs(b.z)?a:b;
        }
        // Use the shorter depth difference on each screen axis to avoid
        // treating the edge of a car or a gantry as an inclined surface.
        float3 derivativeNormal(float2 uv,float3 c){
            float2 e=abs(_MainTex_TexelSize.xy);
            float3 dx=edgeVector(vertexAt(uv+float2(e.x,0))-c,c-vertexAt(uv-float2(e.x,0)));
            float3 dy=edgeVector(vertexAt(uv+float2(0,e.y))-c,c-vertexAt(uv-float2(0,e.y)));
            float3 n=cross(dy,dx);
            return n*rsqrt(max(1e-19,dot(n,n)));
        }
        float contactShadow(float2 uv,float3 c,float3 n){
            float r=min(1.97,.154+c.z*.032);
            float projected=clamp(r/(2.*max(.022,c.z)*_ClipTransform.y),.002,.171);
            float2 size=projected*float2(_ClipTransform.y/_ClipTransform.x,1.);
            // Group samples in sixteen directions to share memory reads
            // between neighbouring pixels. Jitter the radius separately.
            float wave=frac(52.982*frac(dot(floor(uv*_ScreenParams.xy*.5),float2(.06711056,.00583715))));
            float phi=.392699*round(wave*15.999996);
            float shift=(wave-.5)*.434;
            float2 t=float2(cos(phi),sin(phi));
            float total=0.;
            float invR2=rcp(r*r);
            float bias=min(.012,c.z*.00051);
            float2 extent=_OccluderDepth_TexelSize.zw;
            bool paired=all(2.*extent==_MainTex_TexelSize.zw)&&_OccluderDepth_TexelSize.y>0.;
            const int taps=19;
            [unroll]for(int i=0;i<taps;i++){
                float j=(i+.74+shift)/taps;
                float2 p=uv+size*t*j*(.49+.51*j);
                t=float2(t.x*-.737369-t.y*.67549,t.x*.67549-t.y*.737369);
                float2 index=floor(p*extent);
                float2 cell=(index+.5)*_OccluderDepth_TexelSize.xy;
                float z=exp2(12.*tex2Dlod(_OccluderDepth,float4(cell,0,0)).r-4.);
                // At 2:1 a depth cell covers full pixels 2i and 2i+1.
                // geometryDepth snaps its centre to the latter. Retain
                // the general mapping for odd and minimum-sized targets.
                float2 source=(2.*index+1.5)/_MainTex_TexelSize.zw;
                [branch]if(!paired)source=pixelCentre(cell);
                float2 ray=(source*2.-1.+_ClipTransform.zw)*_ClipTransform.xy;
                float3 d=float3(ray,1.)*z-c;
                float d2=dot(d,d);
                float value=dot(n,d)-bias;
                float limit=saturate(1.-d2*invR2);
                total+=max(0.,value*rsqrt(d2+.000014)-.041)*limit;
            }
            return saturate(total*(3.54/taps))*(1.-smoothstep(44.,127.,c.z));
        }
        float occlusion(float2 uv){
            if(_OcclusionStrength<.01)return 1.;
            float z=eyeDepthAt(uv);
            if(z>128.)return 1.;
            float2 stepSize=abs(_MainTex_TexelSize.xy)*2.231;
            float invDepth=rcp(max(.018,.022*z));
            float sum=0.,weight=.0001;
            [unroll]for(int j=-1;j<2;j++){
                [unroll]for(int i=-1;i<2;i++){
                    float2 touch=tex2Dlod(_Occlusion,float4(uv+float2(i,j)*stepSize,0,0)).rg;
                    float difference=abs(z-touch.y)*invDepth;
                    float w=exp2(-difference*difference*2.)*rcp(1.+.452*(i*i+j*j));
                    sum+=w*touch.x;
                    weight+=w;
                }
            }
            return 1.-min(.74,sum*_OcclusionStrength/weight);
        }
        float3 read(float2 uv){return tex2D(_MainTex,uv).rgb;}
        float3 filter5(float2 uv,float2 d){
            return read(uv)*.227027+
                (read(uv-d*1.3846)+read(uv+d*1.3846))*.316216+
                (read(uv-d*3.2307)+read(uv+d*3.2307))*.070270;
        }
        #include "FilmResponse.cginc"
        #include "ReferenceWhite.cginc"
        sampler3D _ColourVolume;
        float _UseVolume;
        float3 displayResponse(float3 x){
            float3 address=(responseIndex(x)*64.+.5)/65.;
            return tex3Dlod(_ColourVolume,float4(address,0.)).rgb;
        }
        float3 film(float3 x){
            if(_Outdoor<.5){
                float3 room=max(0,x-.003f);
                float3 color=room*(2.18*room+.116)/(room*(2.221*room+.671)+.198);
                // Preserve hue in saturated lacquer under the large ceiling
                // emitters, letting only the strongest reflections go white.
                float peak=max(room.r,max(room.g,room.b));
                float3 chroma=room*max(color.r,max(color.g,color.b))/max(.001,peak);
                color=lerp(color,chroma,.143*(1.-smoothstep(.72,2.82,peak)));
                return lerp(color,dot(color,Y709),saturate(peak*.071-.071)*.256);
            }
            [branch]if(_UseVolume>.5)return displayResponse(x);
            float grey=dot(x,Y709);
            float bright=max(x.r,max(x.g,x.b));
            float colourfulness=(bright-grey)/max(.00001,bright);
            float narrow=smoothstep(.352,.826,colourfulness);
            // The same tone ratio acts on all channels. Slight peak
            // weighting preserves colour in blue bodies and red lamps.
            float sense=lerp(grey,bright,.424*narrow*smoothstep(.16,1.12,bright));
            float gain=paper(sense)/max(1.e-7,sense);
            float light=grey*gain;
            float3 chroma=(x-grey)*gain*lerp(1.021,.892,smoothstep(.49,3.52,grey));
            float peak=max(chroma.r,max(chroma.g,chroma.b));
            float room=max(1.e-6,_Headroom-light);
            // Compress to the display boundary along constant hue.
            float knee=.786*room;
            float plus=max(0.,peak-knee);
            float ratio=min(1.,(knee+plus*(room-knee)/(room-knee+plus))/max(1.e-6,peak));
            float bottom=-min(chroma.r,min(chroma.g,chroma.b));
            ratio=min(ratio,light/max(.000001,bottom));
            float3 mapped=light+ratio*chroma;
            float white=smoothstep(2.98,13.83,grey/_Headroom);
            return lerp(mapped,paper(grey),white);
        }
        float4x4 _StaticVP,_BodyVP[8],_Box[8];
        float4 _Hull[8],_Rotation[8],_AxleHub[32],_AxleDir[32];
        float3 exposeRim(float2 uv,float3 p,float3 centre,float2 movement,float3 radial,float3 tangent,float angle){
            // For a fast wheel integrate an arc in its own plane. Linear
            // gathers would thicken the tyre and stretch the spokes.
            float3 sum=centre;
            float weights=1.;
            float start=.5+(FilmNoise(uv*_MainTex_TexelSize.zw)-.5)*.622;
            [unroll]for(int j=0;j<12;j++){
                float t=(j+start)/12.-.5;
                float cs,sn;sincos(angle*t,sn,cs);
                float3 a=p+radial*(cs-1.)-tangent*sn;
                float2 delta=(a.xy/max(.02,a.z)-p.xy/p.z)*(.5/_ClipTransform.xy);
                float2 u=uv+t*movement+delta;
                float w=saturate(1.-abs(eyeDepthAt(u)-a.z)/.41);
                sum+=tex2Dlod(_MainTex,float4(u,0,0)).rgb*w;
                weights+=w;
            }
            return sum/weights;
        }
        int _BodyCount;
        float4 _ShutterBins[32];
        uint shutterList(int at){
            return (uint)_ShutterBins[at>>2][at&3];
        }
        // Exactly one coordinate convention and tie-break for the
        // physical shutter and the temporal colour reconstruction.
        float4 previousFilmPoint(float2 uv,float3 p,out float3 radius,out float3 axle,out float turn){
            radius=0.;axle=0.;turn=0.;
            float4 q=float4(p,1.);
            float4 proj=mul(_StaticVP,q);
            uint mask=0u;
            float depthBin=p.z*_SpeedRay.w;
            if(_BodyCount>0&&depthBin<80.){
                int2 cell=(int2)clamp(floor(uv*float2(32.,16.)),0.,float2(31.,15.));
                mask=shutterList(cell.x)&shutterList(32+cell.y)&shutterList(48+(int)clamp(floor(depthBin),0.,79.));
            }
            // Lowest bit first preserves the original tie-break for overlapping bodies.
            [loop] while(mask!=0u){
                #if defined(SHADER_API_METAL) || SHADER_TARGET >= 45
                int k=firstbitlow(mask);
                #else
                int k=(int)(log2((float)(mask & (0u-mask)))+.5);
                #endif
                mask&=mask-1u;
                float3 delta=p-_Hull[k].xyz;
                if(dot(delta,delta)>_Hull[k].w)continue;
                float3 where=mul(_Box[k],q).xyz;
                if(all(abs(where)<1.)){
                    proj=mul(_BodyVP[k],q);
                    if(p.z>1.8&&where.y<.13&&abs(where.x)>.38){
                        int slot=(where.z<0.?2:0)+(where.x>0.?1:0);
                        int wheel=k*4+slot;
                        float4 spindle=_AxleHub[wheel],axis=_AxleDir[wheel];
                        float3 centreToPoint=p-spindle.xyz;
                        float width=dot(centreToPoint,axis.xyz);
                        float3 radial=centreToPoint-width*axis.xyz;
                        if(abs(width)<axis.w&&dot(radial,radial)<spindle.w){
                            radius=radial;axle=axis.xyz;turn=_Rotation[k][slot];
                        }
                    }
                    break;
                }
            }
            return proj;
        }
        float3 exposeLinear(float2 uv,float3 p,float3 centre,float2 v,float len){
            v*=min(1.,_SpeedRay.y*_MainTex_TexelSize.w/max(.001,len));
            // Symmetric, depth-guarded samples. Out-of-plane foregrounds
            // never bleed backwards into the road or over the dash edge.
            float3 sum=centre;
            float weights=1.;
            float jitter=(FilmNoise(uv*_MainTex_TexelSize.zw)-.5)*.089*saturate((len-4.)*.2);
            [unroll]for(int tap=0;tap<6;tap++){
                float shift=(tap+(tap>=3?1:0)-3.)*.155+jitter;
                float2 u=uv+shift*v;
                float weight=saturate(1.-abs(eyeDepthAt(u)-p.z)/max(.04,.193*p.z));
                weight*=1.-shift*shift;
                sum+=tex2Dlod(_MainTex,float4(u,0,0)).rgb*weight;
                weights+=weight;
            }
            return sum/weights;
        }
        float3 motionResolve(float2 uv,float3 centre){
            float2 pixel=pixelCentre(uv);
            float3 p=vertexAtPixel(pixel),radial=0.,axle=0.;
            float angle=0.;
            float4 proj=previousFilmPoint(pixel,p,radial,axle,angle);
            float swept=angle*_SpeedRay.x;
            float2 movement=(proj.xy*(.5/max(.03,proj.w))+.5-pixel)*_SpeedRay.x;
            float3 resolved=centre;
            [branch]if(abs(swept)>.024){
                resolved=exposeRim(uv,p,centre,movement,radial,cross(axle,radial),clamp(swept,-2.19,2.19));
            }else{
                float len=length(movement*_MainTex_TexelSize.zw);
                [branch]if(proj.w>=.03&&len>=.68)resolved=exposeLinear(uv,p,centre,movement,len);
            }
            return resolved;
        }
        #include "LensFocus.cginc"
        float3 sampleFrame(float2 uv,float3 c,float droplet){
            // The streak already integrates its physical shutter interval.
            // Avoid smearing it again using the velocity of the surface below.
            if(_SpeedRay.x>.001)c=lerp(motionResolve(uv,c),c,droplet*.872);
            if(_Defocus>.001){
                float z=eyeDepthAt(uv);
                float coc=saturate(abs(z-_FilmControls.w)/max(z,.01)*_Defocus);
                float2 dir=_MainTex_TexelSize.xy*5.3*coc;
                float3 blur=c;
                [branch]if(coc>.228){
                    blur=0;
                    UNITY_UNROLL for(int j=0;j<12;j++){
                        float t=j*2.399963;
                        blur+=tex2Dlod(_MainTex,float4(uv+float2(sin(t),cos(t))*dir*sqrt(j*.085+.061),0,0)).rgb;
                    }
                    blur/=12.;
                }else if(coc>.051){
                    // Close to the focus plane the disc is smaller than 1.2 px.
                    // Four bilinear footprints suffice for the blur.
                    float2 r=dir*.480;
                    blur=.25*(tex2Dlod(_MainTex,float4(uv+r,0,0)).rgb+tex2Dlod(_MainTex,float4(uv-r,0,0)).rgb+
                        tex2Dlod(_MainTex,float4(uv+float2(r.x,-r.y),0,0)).rgb+tex2Dlod(_MainTex,float4(uv+float2(-r.x,r.y),0,0)).rgb);
                }
                c=lerp(c,blur,saturate(coc*3.46)*.735);
            }
            return c;
        }
        float2 droplets(float2 uv, float scale,float slide){
            float2 st=uv*scale*float2(_ScreenParams.x/_ScreenParams.y,1.);
            st.y+=_RaceClock*slide;
            float2 cell=floor(st);
            float a=FilmNoise(cell);
            float b=FilmNoise(cell+113.);
            float2 p=frac(st)-float2(.28+.46*b,.28+.45*a);
            float r=length(p*float2(1.,.78));
            return (a>.743?p:0.)*(1.-smoothstep(.092,.134,r))*(.31+b);
        }
        float3 toRec709(float3 c,bool p3){
            if(p3){
                // The P3 red vertex just crosses the blue=0 plane of
                // BT.2020. Constrain only that sliver before conversion.
                c.b=max(c.b,.001231*c.r-.017895*c.g);
                // The native Metal HDR pass transforms signed linear
                // Rec.709 to BT.2020 and applies ST 2084. A clamp after
                // this matrix clips the perimeter back to sRGB.
                c=mul(float3x3(1.22494018,-.22494018,0.,
                    -.04205696,1.04205696,0.,
                    -.01963756,-.07863605,1.09827361),c);
            }
            return c;
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex filmVertex
            #pragma fragment bright
            half4 bright(FrameUV i):SV_Target {
                float2 d=abs(_MainTex_TexelSize.xy);
                float3 p=read(i.uv+d),q=read(i.uv-d);
                float3 r=read(i.uv+float2(d.x,-d.y)),s=read(i.uv+float2(-d.x,d.y));
                if(_Pupil>.5)return half4(.25*(wings(p)+wings(q)+wings(r)+wings(s)),1);
                float3 c=.25*(p+q+r+s);
                // A distant bulb may cover just one of four samples.
                // Meter the local peak for the threshold only. Integrate
                // its actual footprint to avoid camera-dependent flares.
                float3 peak=max(max(p,q),max(r,s));
                float3 test=lerp(c,peak,.673*_RainState.z);
                float l=max(test.r,max(test.g,test.b));
                float gate=lerp(smoothstep(.71,1.94,l),smoothstep(.516,1.48,l),_RainState.z);
                return half4(min(c,9.)*gate,1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex filmVertex
            #pragma fragment blur
            half4 blur(FrameUV i):SV_Target {return half4(filter5(i.uv,_MainTex_TexelSize.xy*_BlurDir),1);}
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment grade
            #pragma multi_compile_local __ SG_PRINT
            #ifdef SG_PRINT
            #include "Ink.cginc"
            #endif
            sampler3D _AirLoss;
            float4 _AirSun,_AirSlices;
            half4 grade(FrameUV i):SV_Target {
                float2 uv=i.uv;
                if(_RainView>.02){
                    float2 drops=droplets(uv,19.,.156)+droplets(uv+19.,41.,.024);
                    uv+=drops*.086*_RainView;
                }
                float2 p=uv-.5;
                float4 scene=tex2D(_MainTex,uv);
                float3 col=scene.rgb;
                float droplet=smoothstep(.006,.032,-scene.a)*(1.-_TrialSkipRainTag);
                // Transparent guides move independently of the depth
                // buffer. Suppress the background velocity on their actual
                // samples, including partly covered MSAA edge pixels.
                float guide=_GuideVisible*step(0.,scene.a)*(1.-smoothstep(.04,.31,scene.a));
                if(_SignedRadii.x>0.)col=receiveFocus(uv,scene);
                else{
                    col=sampleFrame(uv,col,max(droplet,guide));
                    float visibility=occlusion(uv);
                    float bright=saturate(.49*max(col.r,max(col.g,col.b)));
                    col*=lerp(visibility,1.,bright*bright);
                }
                // Remove only the absent part of direct atmospheric
                // scattering, in linear units before exposure and glare.
                // A depth edge at glass or foliage must not go negative.
                [branch]if(_AirSun.w>.5){
                    float depth=eyeDepthAt(uv);
                    float z=sqrt(saturate(depth*_AirSlices.x))-_AirSlices.y;
                    float loss=tex3Dlod(_AirLoss,float4(uv,z,0.)).r;
                    float3 blocked=_AirSun.rgb*loss*(1.-droplet);
                    col-=min(max(0.,col)*.67,blocked);
                }
                float4 bloom=tex2D(_GlowTex,uv);
                float3 exposure=1.;
                if(_Auto>.001)exposure=lerp(1.,tex2Dlod(_Adaptation,float4(.25,.5,0,0)).rgb,_Auto);
                // Remove energy from the unblurred core before adding
                // it back over a larger area of the sensor.
                if(_Pupil>.5)col+=bloom.rgb-wings(col)*bloom.a;
                else col+=_BloomPower*bloom.rgb;
                col=(max(0.,col)+lensFlare(uv))*_Exposure;
                if(_Auto>.001)col=whiteBalance(col,exposure);
                col*=1.-_Finish.a*pow(saturate(dot(p,p)*1.82),1.341);
                float3 c=film(max(0,col*_Finish.rgb));
                bool p3=_Headroom>1.&&_UseVolume>.5;
                float luma=dot(c,p3?float3(.22897456,.69173852,.07928692):Y709);
                c=lerp(luma,c,_FilmControls.x);
                float contrast=_FilmControls.y*lerp(1.,.348,_Outdoor);
                float3 base=saturate(c);
                c+=contrast*base*(1.-base)*(2.*base-1.);
                #ifdef SG_PRINT
                c=printInks(c,uv);
                #else
                float grain=lerp(1.,clamp(.077+1.613*sqrt(max(0.,luma)),.083,1.),_Outdoor);
                c+=(FilmNoise(floor(uv*_ScreenParams.xy))-.5)*_FilmControls.z*grain;
                #endif
                c=clamp(c,0.,_Headroom);
                c=toRec709(c,p3);
                // Preserve depth with this colour before an intermediate
                // target loses the native camera texture orientation.
                float depth=1.;
                // A private marker in the sign bit of linear eye depth.
                // Neither colour nor the magnitude of depth is repacked.
                [branch]if(_SpeedRay.z>.5)depth=eyeDepthAt(uv)*(max(droplet,guide)>.228?-1.:1.);
                return half4(c,depth);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment obscurance
            half4 obscurance(FrameUV i):SV_Target {
                float2 pixel=pixelCentre(i.uv);
                float3 c=vertexAtPixel(pixel);
                if(c.z>=127.)return half4(0,min(c.z,1024.),0,1);
                float3 n=derivativeNormal(pixel,c);
                return half4(contactShadow(pixel,c,n),c.z,0,1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment meterWeight
            half4 meterWeight(FrameUV i):SV_Target{
                float2 p=i.uv-float2(.5,.489);
                float2 radius=.19/64.;
                float3 color=.5*(read(i.uv-radius)+read(i.uv+radius));
                float luma=max(.0002,dot(color,Y709));
                // Centre-weighted road meter. Specular glints, lamps, sky,
                // cockpit blacks and the HUD should never set the exposure.
                float w=exp2(-dot(p*p,float2(9.63,10.87)));
                float depth=eyeDepthAt(i.uv);
                w*=lerp(.26,1.,smoothstep(.42,2.25,depth))*(1.-.683*smoothstep(.73,.94,depth/_ProjectionParams.z));
                float unit=lerp(1.,.148,_RainState.z);
                w*=.074+.926*smoothstep(.0022*unit,.069*unit,luma)*(1.-smoothstep(.71*unit,2.34*unit,luma));
                // Highly chromatic uniforms and paint are poor references
                // for white balance. Only move towards near-neutral surfaces.
                float2 neutral=meterTint(color,.153*unit);
                return half4(w*clamp(log2(luma),-9.1,1.),w,w*neutral);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment adjust
            #include "Adaptation.cginc"
            half4 adjust(FrameUV i):SV_Target{
                return adaptEye(i.uv.x);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex filmVertex
            #pragma fragment disk
            #pragma target 3.5
            half4 disk(FrameUV i):SV_Target{
                float transmitted=0.;
                [unroll]for(int k=0;k<13;k++){
                    float a=2.39996*k;
                    float2 v=float2(cos(a),sin(a))*sqrt((k+.03)/13.);
                    float2 p=_Solar.xy+v*(.00451/_Solar.zw);
                    float3 c=tex2Dlod(_MainTex,float4(p,0,0)).rgb;
                    float source=smoothstep(2.65,17.,c.r);
                    float path=smoothstep(.74,.944,eyeDepthAt(p)/_ProjectionParams.z);
                    transmitted+=source*path;
                }
                return half4(transmitted/13.,0,0,1);
            }
            ENDCG
        }
        // Keep ~0.013 percent relative precision from 6 cm to 256 m.
        // Linear half floats produce bands on distant high-gloss surfaces.
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment geometryDepth
            float4 geometryDepth(FrameUV i):SV_Target {
                float z=eyeDepthAt(pixelCentre(i.uv));
                return float4(saturate((log2(z)+4.)/12.),0,0,1);
            }
            ENDCG
        }
        // Calibration radiance through the same response as the race,
        // before grain or the manual exposure slider.
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment swatch
            float4 swatch(FrameUV i):SV_Target {
                return float4(film(read(i.uv)),1.);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment integrate
            sampler2D _Middle,_Spread,_Iris;
            half4 integrate(FrameUV i):SV_Target {
                float2 uv=i.uv;
                float adapt=_Auto>.001?tex2Dlod(_Adaptation,float4(.25,.5,0,0)).g:1.;
                float stop=lerp(10.8,4.78,_RainState.z);
                stop*=rsqrt(max(.14,adapt*_Exposure*_Headroom));
                stop=lerp(stop,1.91,saturate(_Defocus*.73));
                float row=(clamp(log2(max(1.,stop))*2.,0.,9.)+.5)*.1;
                float3 a=tex2Dlod(_Iris,float4(.125,row,0,0)).rgb;
                float3 b=tex2Dlod(_Iris,float4(.375,row,0,0)).rgb;
                float3 c=tex2Dlod(_Iris,float4(.625,row,0,0)).rgb;
                float3 d=tex2Dlod(_Iris,float4(.875,row,0,0)).rgb;
                float spread=1.-.53*_LensPath.z;
                float water=.25*_RainState.x+.72*_RainView;
                a*=.719;
                b*=1.214+.32*water;
                c*=spread*(1.683+.98*water);
                d*=spread*(2.412+1.84*water);
                float3 radiance=a*read(uv)+b*tex2D(_Middle,uv).rgb+
                    c*tex2D(_Spread,uv).rgb+d*tex2D(_Veiling,uv).rgb;
                float loss=dot(a+b+c+d,Y709);
                return half4(radiance,loss);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment exposeNegative
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment reduceFocus
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment developDisc
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment resolveSpatial
            #include "FrameEdges.cginc"
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment resolveHistory
            #include "FrameEdges.cginc"
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment presentFrame
            #include "FrameEdges.cginc"
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment integrateGrid
            #include "FrameEdges.cginc"
            ENDCG
        }
        // Pass 17. Retain the low-frequency, already integrated sky veil
        // over the surface. All local scattering, spray and tyre smoke are
        // drawn later and therefore retain their full incident radiance.
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment surfaceOnly
            float4 _Mist;
            half4 surfaceOnly(FrameUV i):SV_Target{
                float2 uv=i.uv;
                float4 scene=tex2D(_MainTex,uv);
                float visibility=occlusion(uv);
                if(visibility>.99999)return scene;
                float depth=eyeDepthAt(uv);
                float2 slope=(uv*2.-1.+_ClipTransform.zw)*_ClipTransform.xy;
                float path=max(0.,depth*sqrt(1.+dot(slope,slope))-3.);
                path-=min(path,_LensPath.x)*_LensPath.y;
                float3 air=_Mist.rgb*(1.-exp2(-max(0.,path)*_Mist.w));
                float peak=max(scene.r,max(scene.g,scene.b));
                float bright=saturate(.49*peak);
                float removal=(1.-visibility)*(1.-bright*bright);
                scene.rgb-=max(0.,scene.rgb-air)*removal;
                return scene;
            }
            ENDCG
        }
        // Pass 18. Like the physical mirrors, the optional HUD mirror
        // receives scene radiance from the rear camera. Use the main eye's
        // meter, white balance and shoulder once, with no extra readback.
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex filmVertex
            #pragma fragment rearGlass
            float _MirrorBlend;
            float4 _GlassSize;
            float3 rearSample(float2 uv){
                // A 704-wide feed can cover more than two source pixels
                // per HUD pixel. Filter the reduced image in scene light,
                // leaving a native or enlarged feed on one bilinear tap.
                float2 footprint=1./_GlassSize.xy;
                if(footprint.x<=1.04*abs(_MainTex_TexelSize.x))
                    return tex2Dlod(_MainTex,float4(uv,0.,0.)).rgb;
                float2 a=min(.25*footprint,.74*abs(_MainTex_TexelSize.xy));
                float2 b=float2(a.x,-a.y);
                return .25*(tex2Dlod(_MainTex,float4(uv+a,0.,0.)).rgb+
                            tex2Dlod(_MainTex,float4(uv-a,0.,0.)).rgb+
                            tex2Dlod(_MainTex,float4(uv+b,0.,0.)).rgb+
                            tex2Dlod(_MainTex,float4(uv-b,0.,0.)).rgb);
            }
            half4 rearGlass(FrameUV i):SV_Target{
                // Work in HUD units. The original 478 x 116 view maps 1:1
                // inside the new shell, with only its very corners rounded.
                float2 pos=(i.uv-.5)*(_GlassSize.xy+2.*_GlassSize.z)*_GlassSize.w;
                float2 halfGlass=.5*_GlassSize.xy*_GlassSize.w;
                float2 uv=saturate(float2(-.5,.5)*pos/halfGlass+.5);
                float radius=10.5;
                float2 q=abs(pos)-halfGlass+radius;
                float2 corner=max(q,0.);
                float d=length(corner)+min(0.,max(q.x,q.y))-radius;
                float aa=max(.28,.58*fwidth(d));
                float glass=1.-smoothstep(-aa,aa,d);
                // Broad graphite moulding, soft outer roll and a recessed
                // inner seal. None of these values pass through auto exposure.
                float ny=sign(pos.y)*corner.y/max(.001,length(corner));
                float side=ny*.5+.5;
                float thickness=7.3-.85*ny;
                float outside=d-thickness;
                float shell=1.-smoothstep(-aa,aa,outside);
                float shade=.006+(.006+.015*side)*smoothstep(1.,3.5,d);
                shade+=lerp(.024,.089,side)*(1.-smoothstep(.12,1.45+aa,abs(outside+1.24)));
                shade+=lerp(.059,.009,side)*(1.-smoothstep(.08,1.+aa,abs(d-1.68)));
                shade*=1.-.65*smoothstep(-1.,.2,outside);
                float3 casing=shade*float3(.87,.95,1.07);
                float shadow=.36*(1.-smoothstep(-2.,6.4,outside+ny*2.3));
                float coverage=shell+(1.-shell)*shadow;
                float2 t=uv-.5;
                float3 rgb=rearSample(uv)*float3(.789,.862,.914);
                rgb*=max(0.,_Exposure*(1.-.249*dot(t,t)));
                if(_Auto>.001)rgb=whiteBalance(rgb,lerp(1.,tex2Dlod(_Adaptation,float4(.25,.5,0,0)).rgb,_Auto));
                float3 c=film(max(0.,rgb*_Finish.rgb));
                bool p3=_Headroom>1.&&_UseVolume>.5;
                float grey=dot(c,p3?float3(.22897456,.69173852,.07928692):Y709);
                c=lerp(grey,c,_FilmControls.x);
                float3 base=saturate(c);
                c+=.348*_FilmControls.y*base*(1.-base)*(2.*base-1.);
                float3 image=toRec709(clamp(c,0.,_Headroom),p3);
                float3 result=lerp(casing,image,glass)*shell/max(coverage,.0001);
                return half4(result,coverage*_MirrorBlend);
            }
            ENDCG
        }
    }
}
