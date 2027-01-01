Shader "SimGT/Multi-layer enamel"
{
    Properties
    {
        _MainTex("Map",2D)="white"{}
        _CarPaint("Body finish",Color)=(.7,.04,.02,1)
        _Accent("Stripe",Color)=(1,1,1,1)
        _Bonnet("Bonnet",Color)=(0,0,0,0)
        _Canopy("Roof",Color)=(0,0,0,0)
        _CaliperInk("Caliper",Color)=(0,0,0,0)
        _Transfers("Transfers",2D)="black"{}
        _CoatTuning("Roughness, flake override, livery, wheel finish",Vector)=(0,0,0,0)
        _Alloy("Rim",Color)=(.8,.8,.8,1)
        _Mat("Family, metal, roughness, emission",Vector)=(0,.2,.3,0)
        _Kit("Finish, graphics, width, height",Vector)=(0,0,1.76,1.3)
        _Reference("Paint normalization",Float)=1
        _Brake("Stop lamps",Float)=0
        [PerRendererData] _RotorHeat("Disc incandescence",Vector)=(0,0,0,0)
        [PerRendererData] _TyreFit("Radius, half width, offset, hand",Vector)=(0,0,0,0)
        [PerRendererData] _TreadType("Compound",Vector)=(0,0,0,0)
        [PerRendererData] _TyreInk("Compound ink",Vector)=(0,0,0,0)
        _Head("Headlight",Float)=0
        _Reverse("Reversing lamps",Float)=0
        _CabinView("Optical mirrors",Float)=0
        _Alpha("Layer opacity",Float)=1
        _MaskClip("Screen cutout",Float)=.391
        _Aluminium("Metal particles",Float)=0
        _Model("Model",Float)=0
        _BrightPart("Wheel finish and rear section",Vector)=(1,.12,-2,0)
        _CarLength("Length",Float)=4.3
        _Number("Competition number",Float)=0
        _Src("Blend source",Float)=1
        _Dst("Blend dest",Float)=0
        _Depth("ZWrite",Float)=1
        _Cull("Sides",Float)=0
    }
    SubShader
    {
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True"}
        Pass
        {
            Tags{"LightMode"="ForwardBase"}
            Blend [_Src] [_Dst]
            ZWrite [_Depth] Cull [_Cull]
            CGPROGRAM
            #pragma target 3.5
            #if defined(SHADER_API_METAL)
            #pragma multi_compile_local __ SGTRACE SG_HIT_MAP
            #pragma target 4.5 SG_HIT_MAP
            #else
            #pragma multi_compile_local __ SGTRACE
            #endif
            #pragma multi_compile_local __ SG_NOCUT SG_ENAMEL SG_WINDOW SG_CABIN
            #if !defined(SG_NOCUT) && !defined(SG_ENAMEL) && !defined(SG_WINDOW) && !defined(SG_CABIN)
            #define SG_LIGHTS_AND_BADGES
            #endif
            #pragma target 4.5 SGTRACE
            #pragma multi_compile __ SG_PLANE_VIEW
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "SimLight.cginc"
            #include "CoachPanel.cginc"
            #define AUTO_SURFACE 1
            #include "Beams.cginc"
            #include "Fixtures.cginc"
            #include "NearbyLight.cginc"
            #include "VehicleRays.cginc"
            #include "Wiper.cginc"
            #include "Finish.cginc"
            #if defined(SG_NOCUT) && !defined(SG_PLANE_VIEW)
            #define SG_RUBBER
            #include "Tread.cginc"
            #endif
            #include "Lacquer.cginc"
            #include "NightPaint.cginc"
            #include "LowerAero.cginc"
            #if !defined(SG_PLANE_VIEW) && (defined(SG_WINDOW) || defined(SG_NOCUT))
            #define SG_WAKE_GLASS
            #include "WakeSampling.cginc"
            #endif
            sampler2D _MainTex,_Numbers;
            // All three mirror cameras have identical edge and filtering modes.
            Texture2D<float4> _RearImage,_LeftImage,_RightImage;
            float4 _CarPaint, _Accent, _Alloy, _Mat, _Kit, _RotorHeat;
            float _Brake, _Head, _Reverse, _Alpha, _Reference,_CarLength,_Number,_CabinView,_Model;
            float _MaskClip;
            #include "PaintZones.cginc"
            struct app {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                float4 color:COLOR;
                float2 uv:TEXCOORD0;
            };
            struct data {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float3 local:TEXCOORD3;
                float4 color:TEXCOORD4;
                SHADOW_COORDS(5)
            };
            // Centreline of the measured top blade of the R18's rear unit.
            float r18Height(float x){
                float t=saturate((x-.81)/.17);
                return .627-t*(.006+.026*t);
            }
            // A sparse rear LED can fit between all MSAA samples. Widen
            // only the projected footprint of that emitter and distribute
            // its original energy over the support. The sampled positions
            // for lighting and shadows stay on the measured part.
            float tailCoverage(float3 p,inout float4 proj){
                if(_Model!=23.&&_Model!=33.&&_Model!=17.&&_Model!=30.)return 1.;
                bool ring=_Model==23.;
                bool blade=_Model==17.;
                float width=ring?.00596:blade?.0114:.00947;
                float pitch=2.*proj.w/max(.5,abs(UNITY_MATRIX_P._m11)*_ScreenParams.y);
                if(_Model==30.){
                    // The LMP's outer stop lens is a round bore through
                    // a raked deck. Preserve the deck slope when filtering
                    // the projected disk, leaving the inner reverse lens.
                    if(abs(p.x)<.80||pitch<.043)return 1.;
                    float view=-normalize(ObjSpaceViewDir(float4(p,1.))).z;
                    float scale=max(0.,min(.082,pitch*1.22)/.05265-1.)*smoothstep(.33,.81,view);
                    float2 d=(p.xy-float2(sign(p.x)*.832326,.54124))*scale;
                    proj=UnityObjectToClipPos(float4(p+float3(d,2.016*d.y-.0018*scale),1.));
                    return rcp((1.+scale)*(1.+scale));
                }
                float edge=pitch*(ring?.72:blade?.87:1.06);
                if(edge<=width)return 1.;
                float3 eye=normalize(ObjSpaceViewDir(float4(p,1.)));
                float extra=min(ring?.048:blade?.046:.083,edge-width)*smoothstep(.18,.69,-eye.z);
                float3 delta=0.;
                if(blade){
                    float travel=p.y-r18Height(abs(p.x));
                    // The R18 also carries a white insert and unlit
                    // inboard baffles on this mesh. Leave those in place.
                    extra*=smoothstep(2.01,2.06,-p.z)*(1.-smoothstep(.014,.032,abs(travel)));
                    delta.y=clamp(travel/width,-.5,.5)*extra;
                }else if(ring){
                    // Honda e. The illuminated annulus sits inside the
                    // bezel, behind the clear exterior lens.
                    float2 d=float2((abs(p.x)-.564277)*.982,p.y-.81724);
                    float r=max(.0001,length(d));
                    float band=clamp((r-.06155)/width,-.5,.5);
                    delta.xy=(d/r)*float2(sign(p.x)/.982,1.)*band*extra;
                    delta.z=-min(.0056,.21*extra);
                }else{
                    // 919. Only filter across the width of the vertical
                    // strips. Do not change the height or the wing.
                    delta.x=sign(p.x)*(abs(p.x)-.914155)*extra/width;
                }
                proj=UnityObjectToClipPos(float4(p+delta,1.));
                return width/(width+extra);
            }
            data vert(app v){
                data o;
                float3 reference=v.vertex.xyz;
                sgWings(v.vertex,v.normal);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.local=reference;
                o.uv=v.uv;
                o.color=v.color;
                #ifdef SG_LIGHTS_AND_BADGES
                if(_Mat.x==34.)o.color.a=tailCoverage(v.vertex.xyz,o.pos);
                if(_Mat.x==7.&&_Model==3.){
                    // 458 projector and marker LEDs share the same shader
                    // family. Identify the cap by its vertices so an MSAA
                    // pixel centre outside the triangle cannot switch it.
                    o.color.a=v.vertex.z>1.98?
                        2.*o.pos.w/max(.5,abs(UNITY_MATRIX_P._m11)*_ScreenParams.y):0.;
                }
                #endif
                TRANSFER_SHADOW(o)
                return o;
            }
            float rangeMask(float x,float a,float b){
                float w=max(.001,fwidth(x)*.66);
                return smoothstep(a-w,a+w,x)*(1.-smoothstep(b-w,b+w,x));
            }
            #include "Optics.cginc"
            #include "FleetOptics.cginc"
            #include "Racewear.cginc"
            #include "BrightMetal.cginc"
            float3 graphics(float3 loc, float3 base){
                float x=loc.x/_Kit.z;
                float h=loc.y/_Kit.w;
                float z=loc.z/_CarLength;
                float mode=_Kit.y;
                float mask=0;
                float3 alt=_Accent.rgb;
                if(mode==0.&&(_Blades.y==24.||_Blades.y==28.)){
                    // Factory team graphics are an original SimGT paint mask.
                    // Selecting another stripe design removes the entire mask.
                    bool gt=_Blades.y==28.;
                    float3 chalk=float3(.911,.93,.936);
                    float3 red=float3(.571,.009,.019);
                    float3 ink=float3(.012,.019,.027);
                    float rib=abs(x);
                    if(gt){
                        float split=loc.y-loc.z*.235;
                        base=lerp(base,red,smoothstep(.654,.658,split));
                        base=lerp(base,chalk,rangeMask(split,.59,.64));
                        base=lerp(base,chalk,rangeMask(rib,.013,.054));
                        base=lerp(base,ink,1.-smoothstep(.099,.113,h));
                    }else{
                        float edge=h+z*.353+.046*cos(19.*z);
                        base=lerp(base,ink,1.-smoothstep(.162,.166,edge));
                        base=lerp(base,red,rangeMask(edge,.189,.239)*smoothstep(.21,.226,rib));
                        base=lerp(base,ink,rangeMask(edge,.259,.267)*smoothstep(.21,.226,rib));
                        base=lerp(base,red,rangeMask(rib,.111,.126)*smoothstep(.15,.16,z));
                    }
                    float2 card=float2((loc.z*sign(x)+.213)/.452,1.-(loc.y-(gt?.233:.14))/.335);
                    if(rib<.267)card=float2(.5-loc.x/.44,.5+(loc.z-(gt?1.606:1.403))/.523);
                    float patch=rangeMask(card.x,.007,.993)*rangeMask(card.y,.012,.988);
                    float2 uv=float2((card.x-.087)*2.42,1.245-1.286*card.y);
                    float digit=card.x<.5?floor(_Number*.1):fmod(_Number,10);
                    float number=tex2Dgrad(_Numbers,float2((digit+frac(uv.x))*.1,uv.y),ddx(uv)*float2(.1,1),ddy(uv)*float2(.1,1)).a;
                    number*=rangeMask(card.x,.087,.914)*rangeMask(card.y,.235,.976);
                    float3 sticker=lerp(chalk,ink,number);
                    sticker=lerp(sticker,red,rangeMask(card.y,.055,.194));
                    base=lerp(base,sticker,patch);
                }
                if(mode==1){
                    mask=rangeMask(abs(x),.008,.074)+rangeMask(abs(x),.082,.091);
                }else if(mode==2){
                    mask=rangeMask(abs(x),.347,.359)+rangeMask(abs(x),.371,.415);
                    mask=max(mask,rangeMask(h-.082*z,.227,.313)*smoothstep(.35,.412,abs(x)));
                }else if(mode==3){
                    mask=rangeMask(x+.213,.024,.174)+rangeMask(x+.213,.189,.203);
                }else if(mode==4){
                    float sweep=h-z*.588-abs(x)*.234;
                    float cuts=rangeMask(sweep,.194,.297)+rangeMask(sweep,.317,.343);
                    mask=max(cuts,rangeMask(abs(x),.016,.119)*(1-smoothstep(.236,.453,z)));
                    base=lerp(base,base*.133,rangeMask(sweep,-2.,.152));
                }else if(mode==5){
                    float q=abs(x)*1.366+z+max(0,.61-h)*1.163;
                    mask=rangeMask(q,.403,.47)+rangeMask(q,.477,.487)+rangeMask(q,.495,.511);
                    base=lerp(base,base*.157,smoothstep(.619,.625,q));
                }else if(mode==6){
                    mask=rangeMask(abs(z)+.132*h,.301,.406);
                    base=lerp(base,float3(.023,.025,.028),smoothstep(.121,.124,abs(z))*(1-smoothstep(.3,.327,h)));
                }
                float3 rgb=lerp(base,alt,saturate(mask));
                if(mode>=4 && abs(x)>.32){
                    float2 st=float2((loc.z*sign(x)+.18)/.434,1.-(loc.y-.344)/.409);
                    float cut=rangeMask(st.x,0,1)*rangeMask(st.y,0,1);
                    float2 digitUV=float2(frac((st.x-.047)*2.211),1.22-st.y*1.13);
                    float number=st.x<.5?floor(_Number*.1):fmod(_Number,10);
                    float2 duv=float2((number+digitUV.x)*.1,digitUV.y);
                    float glyph=tex2D(_Numbers,duv).a*rangeMask(st.x,.047,.951)*rangeMask(st.y,.21,.93);
                    float3 patch=lerp(float3(.899,.891,.845),float3(.006,.012,.019),saturate(glyph));
                    patch=lerp(patch,alt,rangeMask(st.y,.008,.147));
                    rgb=lerp(rgb,patch,cut);
                }
                return rgb;
            }
            float3 studioSpec(float3 n,float3 v,float3 axis,float softness){
                float3 h=normalize(axis+v);
                float d=saturate(dot(n,h));
                return ggx(d,softness)*saturate(dot(n,axis));
            }
            half4 frag(data i):SV_Target {
                wetClip(i.world);
                float3 V=_WorldSpaceCameraPos-i.world;
                float dis=max(.001,length(V));
                V/=dis;
                float3 N=normalize(i.n);
                if(dot(N,V)<0.)N=-N;
                // The geometry, shader inputs and lighting model are shared.
                // Fix the family for common surfaces to keep the lamp and
                // textile paths out of the clear-coat fragment program.
                #if defined(SG_ENAMEL)
                const float k=1.;
                #elif defined(SG_WINDOW)
                const float k=3.;
                #elif defined(SG_CABIN)
                const float k=12.;
                #else
                float k=_Mat.x;
                #endif
                float metal=_Mat.y,rough=_Mat.z,opacity=_Alpha;
                float3 L=_SunDir.xyz;
                float3 H=normalize(L+V);
                float fibre=1.,sheen=0.,coverage=0.,edgeWater=0.;
                float3 panel=N;
                if(_ReflectPass<.5&&_EnvPass<.5){
                    if((k==12||k==4)&&dis<5.3){
                        float fade=1.-smoothstep(1.52,5.3,dis);
                        float freq=k==4?13.89:_Textile>.5?24.4:2.89;
                        SurfaceRelief layer=relief(i.local,N,freq,H);
                        float variance=layer.coverage-.5;
                        if(k==4){
                            // 2x2 twill under polished epoxy, alternating tows
                            // catch the key light at different headings.
                            fibre+=fade*(.39*variance+1.58*layer.anisotropy);
                            rough=lerp(rough,layer.rough-.11*layer.anisotropy,fade);
                            N=normalize(N+layer.tilt*(.203*fade));
                        }else if(_Textile>.5){
                            fibre+=fade*(.245*variance+.52*layer.anisotropy);
                            sheen=fade*.105;
                            rough=lerp(rough,layer.rough,fade);
                            N=normalize(N+layer.tilt*(.494*fade));
                        }else{
                            fibre+=fade*variance*.573;
                            rough=lerp(rough,.368+.548*layer.rough,fade);
                            sheen=fade*.029;
                            N=normalize(N+layer.tilt*(.546*fade));
                        }
                    }
                    if(_InStudio<.5&&_BodyFilm.x>.001&&
                       (k==1||k==2||k==3||k==8||k==19)&&(_CabinView<.5||k!=3)){
                        coverage=wetCoat(i.local,panel,H,V,dis,N);
                        if(k==3&&coverage>.0001&&abs(_SplineB.z)>.5){
                            float3 pane=localGlass(i.local);
                            if(abs(pane.z)<.034&&pane.y>-.075&&pane.y<1.082){
                                float a,b,left,right;
                                float age=min(wiped(pane.xy,_ArmA,_Throw.xy,a,left),
                                              wiped(pane.xy,_ArmB,_Throw.zw,b,right));
                                float growth=saturate(.012+age*(.83+.36*saturate(_WipeFeed.y*.589)));
                                float residual=max(a,b);
                                edgeWater=(.082*residual+.227*max(left,right))*_WipeState.z;
                                N=normalize(lerp(panel,N,growth));
                                coverage*=growth;
                            }
                        }
                    }
                }
                bool alloy=k==14.;
                if(alloy&&dis<12.){
                    // The turned lip follows the wheel axis as the hub
                    // steers and spins. Fade the crown before subpixel size.
                    float2 local=i.local.yz;
                    float rad=max(.001,length(local));
                    float3 ax=normalize(mul((float3x3)unity_ObjectToWorld,float3(1.,0.,0.)));
                    float3 outDir=mul((float3x3)unity_ObjectToWorld,float3(0.,local/rad));
                    float crown=(.034+.068*smoothstep(.155,.225,rad))*
                          smoothstep(.55,.96,abs(dot(ax,N)))*smoothstep(.036,.09,rad)*
                          (1.-smoothstep(.24,.282,rad));
                    N=normalize(N+outDir*crown*(1.-smoothstep(4.7,12.,dis)));
                }
                #ifdef SG_RUBBER
                float3 tread=0.;
                if(k==13. && _TyreFit.x>0. && dis<13. && _EnvPass<.5)
                    tread=tyreMould(i.local,dis,N);
                #endif
                float nv=saturate(dot(N,V));
                float3 R=reflect(-V,N);
                float coatWidth=k==1||k==2?filmRoughness(_Kit.x,coverage):
                    k==3||k==8?.083:k==11||k==30?.042:.186;
                float footprint=max(length(ddx(R)),length(ddy(R)));
                // The plane pass always has _ReflectPass=1. Compile out
                // the trace structures and lamp loops which return zero.
                #if defined(SG_PLANE_VIEW)
                float4 nearby=0.;
                #else
                float4 nearby=traceFleet(i.world,N,R,coatWidth);
                if((k==1||k==2||k==3||k==8||k==9)&&_LensGrade>=1.5&&lensRange(dis)<162.)
                    R=panelRay(i.world,R);
                #endif
                float minLOD=clamp(log2(max(.001,footprint*_ProbeWidth*.368)),.034,6.21);
                float light=saturate(dot(N,L));
                OutdoorLight site=exterior(i.world,N,dis,SHADOW_ATTENUATION(i),.67);
                serviceOcclusion(site,serviceCover(i.world),i.world);
                float shadow=site.shade;
                float4 tex=tex2D(_MainTex,i.uv);
                float3 vertex=GammaToLinearSpace(i.color.rgb);
                float3 c=tex.rgb*vertex;
                if(_Uniform.x>.5)c=racewear(i.color.rgb,i.local,c);
                if(k==32)return half4(fogged(c*(.12+(.21+.25*shadow)*light*_SunEnergy.rgb),V,dis),opacity);
                float3 emit=c*_Mat.w;
                float coat=0;
                float shellSpec=1.;
                float ao=1;
                float finish=_Kit.x;
                float3 p=i.local;
                float pixel=max(length(ddx(p)),length(ddy(p)));
                bool paint=k==1||k==2;
                bool glazed=k==3||k==8||k==19;
                float finishLight=paint?(finish==2?.47:.91):glazed?.97:1.-rough;
                BeamSample lamps=(BeamSample)0;
                #ifndef SG_PLANE_VIEW
                if(_LightCount>.5&&k!=12&&k!=31&&k!=26)
                    lamps=gatherLamps(i.world,N,V,finishLight,dis,0.,N);
                #endif
                // Keep this as one predicate. Updating a boolean across two
                // nested branches breaks one of the Metal plane-view variants
                // on HLSLcc, which then tries to bitcast a bool to float.
                bool liner=p.z<.74&&p.y>.314&&abs(p.x)<.794&&abs(p.x)>.436;
                bool canopy=_Blades.y==11.&&p.y>.446&&p.z<1.22&&abs(p.x)<.5;
                bool fascia=(_Blades.y==7.||_Blades.y==8.)&&p.z<.802&&p.z>0&&p.y<.942;
                bool doorLining=paint&&_CabinView>.5&&_ReflectPass<.5&&_EnvPass<.5&&(liner||canopy||fascia);
                if(doorLining){
                    paint=false;
                    c=float3(.018,.019,.021);
                    metal=.006;rough=.714;
                    nearby=0.;
                }else if(paint){
                    ao=pow(saturate(max(i.color.r,max(i.color.g,i.color.b))/_Reference),2.13);
                    float3 paintC=graphics(p,sgPanels(p,panel,_CarPaint.rgb));
                    // Two-tone pigment lives below the colourless clear film.
                    if(_Mat.x==2){
                        float mask=smoothstep(.64,.9,min(tex.r,min(tex.g,tex.b)));
                        if(_Blades.y==12.){
                            float cobalt=tex.b-1.79*max(tex.g,tex.r);
                            mask=smoothstep(.032,.112,cobalt);
                            ao*=lerp(1.,clamp(.38+2.11*tex.b,.47,1.1),mask);
                        }else if(_Blades.y==14.){
                            mask=smoothstep(.32,.59,min(tex.r,min(tex.g,tex.b)));
                        }else if(_Blades.y==16.){
                            mask=smoothstep(.17,.376,min(tex.r,min(tex.g,tex.b)))*(1.-smoothstep(.02,.19,tex.b-tex.r));
                        }
                        if(_CoatTuning.z>1.5){
                            // The private grids have no separate base coat
                            // atlas. Keep vinyl, carbon and painted edges
                            // on their original coordinates when tinting.
                            float blue=tex.b-max(tex.r,tex.g);
                            float baseTone=smoothstep(.005,.022,blue)*(1.-smoothstep(.18,.43,tex.b));
                            float donor=lerp(.145,.95,saturate(tex.b*9.));
                            if(_Blades.y==41.){
                                baseTone=smoothstep(.048,.236,blue);
                                donor=saturate(.49+tex.b*.67);
                            }else if(_Blades.y==42.){
                                baseTone=smoothstep(.42,.69,min(tex.r,min(tex.g,tex.b)));
                                donor=saturate(.24+.89*tex.b);
                            }else if(_Blades.y==43.){
                                baseTone=smoothstep(.032,.16,min(tex.r,tex.g)-tex.b)*smoothstep(.22,.51,tex.r);
                                donor=saturate(.155+.91*tex.g+.294*tex.r);
                            }else if(_Blades.y==44.&&_CoatTuning.z>2.5){
                                // #69 uses a navy base. Preserve the red
                                // lattice, number plates and white sponsors.
                                baseTone=smoothstep(.004,.017,blue)*(1.-smoothstep(.20,.46,tex.b));
                                donor=saturate(.23+tex.b*5.7);
                            }else if(_Blades.y==44.){
                                float grey=min(tex.r,min(tex.g,tex.b));
                                float red=max(tex.r,max(tex.g,tex.b))-grey;
                                baseTone=smoothstep(.136,.263,grey)*(1.-smoothstep(.62,.797,grey))*(1.-smoothstep(.07,.144,red));
                                donor=saturate(.34+grey*1.42);
                            }else if(_Blades.y==54.){
                                // Orange lacquer under the green diamonds, cream
                                // stitch marks and blue lettering of number 55.
                                float orange=tex.g/max(.013,tex.r);
                                baseTone=smoothstep(.045,.18,tex.r)*rangeMask(orange,.056,.28)
                                    *(1.-smoothstep(.024,.084,tex.b));
                                donor=saturate(.097+.93*tex.r);
                            }else if(_Blades.y==55.||_Blades.y==56.){
                                // Keep the printed number panels, dark burgundy
                                // boards and secondary yellow/white layers intact.
                                float primary=tex.r-max(tex.g,tex.b);
                                baseTone=smoothstep(_Blades.y==55.?.095:.49,_Blades.y==55.?.365:.68,primary)
                                    *(1.-smoothstep(.041,.153,max(tex.g,tex.b)));
                                if(_Blades.y==55.)baseTone*=1.-rangeMask(i.uv.x,.741,.917)*rangeMask(i.uv.y,.517,.702);
                                donor=saturate(.16+1.079*tex.r);
                            }
                            mask=baseTone;
                            paintC*=donor;
                        }else if(_CoatTuning.z>.5)mask=0.;
                        paintC=lerp(tex.rgb,paintC,mask);
                    }
                    c=sgTransfers(p,panel,paintC);
                }else if(k==3||k==8||k==19){ // Laminated glass, headlight lenses
                    bool body=k==3&&!(p.z>1.4&&p.y<.819&&_Blades.y!=56.);
                    float3 env=simReflect(i.world,R,max(.697,minLOD));
                    env=lerp(env,nearby.rgb,nearby.a);
                    // A neutral solar-control windscreen transmits the
                    // dashboard and driver. Lens covers use much less tint.
                    float n=saturate(nv);
                    float f=.0417+.905*pow(1.-n,5.);
                    float absorption=body?.414+.1*(1.-n):k==19?.27:.057;
                    if(body&&_Model==5)absorption+=.069;
                    float3 tint=body?float3(.008,.017,.022):k==19?float3(.326,.002,.001):float3(.039,.082,.124);
                    tint*=lerp(1.,body?.324:.163,_RainState.z);
                    float3 glare=min(env,_InStudio>.5?5.8:12.)*f*(body?.812:.853);
                    float3 spec=sunLobe(.043,.086,n,saturate(dot(N,L)),saturate(dot(N,H)),saturate(dot(V,H)));
                    glare+=spec*_SunEnergy.rgb*shadow;
                    if(_CabinView<.5){
                        glare+=illuminatedFinish(i.world,N,V,0.,0.,.084,footprint,dis,1.,1.);
                        if(body)absorption=lerp(absorption,.525+.092*(1.-n),_RainState.z);
                        if(_LightCount>.5)glare+=reflectLamps(lamps,0.,0.,dis,0.)*.641;
                    }
                    float glassA=saturate(absorption+f*(1.-absorption));
                    float3 result=(absorption*tint+glare)/max(.01,glassA);
                    // Only the R35 has stop emitters in the pane itself.
                    // The later assemblies have live bulbs behind red resin.
                    if(k==19&&_Model==5.){
                        glassA=lerp(.753,.974,f);
                        result=gtrRing(p,mul((float3x3)unity_WorldToObject,V),result)+.436*glare;
                    }
                    if(k==8&&p.z>1.48){
                        float3 view=mul((float3x3)unity_WorldToObject,V);
                        result+=coverScatter(p,view)/max(.05,glassA);
                    }
                    result=lerp(result,result*.918+_SkyEnergy.rgb*.042,coverage*.692);
                    result=lerp(result,.347*result+.147*min(env,1.)+.08*_SkyEnergy.rgb,edgeWater);
                    result=fogged(result,V,dis);
                    #ifdef SG_WAKE_GLASS
                    result=veilAtGlass(result,i.pos.xy,dis);
                    #endif
                    return half4(result,opacity*glassA);
                }else if(k==4){
                    c*=fibre*.966;
                    coat=.803;
                    lowAero(p,N,R,L,_Kit.z,_CarLength,_BrightPart.z,_Model,
                        rough,metal,coat,ao,shadow,shellSpec);
                }else if(k==12){
                    c*=fibre;
                    ao=saturate(.56+.44*fibre);
                #ifdef SG_LIGHTS_AND_BADGES
                }else if(k>=34&&k<=38){
                    float3 eye=mul((float3x3)unity_WorldToObject,V);
                    fleetOptic(k,p,eye,tex,c,emit);
                    if(k==34.)emit*=i.color.a;
                    coat=.78;
                }else if(k==5||k==16){
                    c*=float3(.628,.48,.445);
                    coat=.883;
                    float ax=abs(p.x);
                    float cell=reflector(float2(ax+.64*p.z,p.y)*float2(121.,147.));
                    c*=cell;
                    float3 red=float3(1.,.0052,.0016);
                    if(ax<.3){
                        // A central stop bar is dark with the pedal up.
                        float bar=clamp(.288+.712*(.5+.5*mould(p.x*114.)),.24,1.);
                        float strip=p.y>.8?1.:0.;
                        emit=red*cell*strip*_Brake*bar*2.34;
                        c*=.35;
                    }else if(_Model==1){
                        bool top=p.y>.797;
                        float2 r=(float2(ax,p.y)-(top?float2(.645,.868):float2(.648,.686)))/
                            (top?float2(.103,.082):float2(.116,.047));
                        float3 view=mul((float3x3)unity_WorldToObject,V);
                        float2 q=r-.27*view.xy*float2(sign(p.x),1.);
                        float distance=dot(q,q);
                        float contour=1.-smoothstep(.41,1.18,dot(r*r,r*r));
                        float ribs=.79+.19*mould(p.y*98.)+.191*mould(ax*119.);
                        float border=rangeMask(abs(r.y),.74,.858);
                        float2 bulb=q*float2(.91,1.137);
                        float filament=exp2(-18.3*dot(bulb,bulb));
                        float centre=exp2(-2.69*distance);
                        float shine=(.063+.417*centre+.719*filament+.105*border)*ribs*cell;
                        float power=top?.324*_Head+3.58*_Brake:.105*_Head+.19*_Brake;
                        emit=red*power*shine*(.176+.824*contour);
                        emit+=float3(.841,.087,.013)*power*filament*.249*cell;
                        c*=.44+.42*contour+.139*ribs;
                    }else if(_Model==3){
                        float2 uv=(float2(ax,p.y)-float2(.769,.854))/float2(.084,.079);
                        float radius=length(uv);
                        float annulus=rangeMask(radius,.533,.93);
                        float diode=.56+.44*mould(atan2(uv.x,uv.y+.00001)*3.81972);
                        float band=exp2(-182.*(radius-.73)*(radius-.73));
                        float channel=annulus*(.175+band*(.356+diode*.853));
                        float light=.201*_Head+2.61*_Brake;
                        if(p.y<.61)light=.016*_Head*_RainState.x;
                        emit=red*light*cell*(channel+(p.y<.61?.71:.018));
                        if(p.z< -1.8&&p.y<.53){
                            float2 q=(float2(ax,p.y)-float2(.599,.441))/float2(.044,.033);
                            float lens=exp2(-2.21*dot(q,q));
                            c=lerp(c,float3(.131,.144,.155),lens);
                            emit+=_Reverse*float3(1.,.942,.813)*cell*(.074+4.43*lens);
                        }
                        c*=.628;
                    }else if(_Model==5){
                        float radius=length(gtrAperture(p));
                        float zone=rangeMask(radius,.529,.932);
                        emit=red*zone*cell*(.119*_Head+.916*_Brake);
                    }else{
                        emit=red*cell*(.003+.119*_Head+(k==5?1.759*_Brake:.112*_Brake));
                    }
                }else if(k==6){
                    float red=smoothstep(.03,.124,tex.r-tex.g*1.19)*smoothstep(.97,1.389,-p.z);
                    float lamp=smoothstep(.614,1.263,p.z);
                    float facets=reflector(float2(abs(p.x)+.49*p.z,p.y)*float2(127.,173.));
                    float fd=1.-step(4.288,_CarLength);
                    float liveStop=lerp(1.,step(.588,p.y)*step(abs(p.x),.615),fd);
                    float zone=1.-fd*step(.611,abs(p.x))*step(.54,p.y);
                    float active=step(.33,abs(p.x))*step(abs(p.x),.71);
                    float center=1.-step(.28,abs(p.x));
                    float ripple=.921+.118*mould(p.y*91.)+.104*mould(abs(p.x)*118.);
                    float spot=_Model==4?exp2(-662.*(p.y-.551)*(p.y-.551)):exp2(-437.*(p.y-.724)*(p.y-.724));
                    if(_Model==4&&p.z< -1.72){
                        // The 930 combines smoked red, clear and amber
                        // cells in one atlas. A coarse texture mip alone
                        // loses the dim red lens and admits the amber one.
                        float cell=rangeMask(abs(p.x),.344,.503)*rangeMask(p.y,.515,.588);
                        red=cell*(.333+.448*saturate(26.*(tex.r-tex.g)));
                    }
                    float bar=center*step(.741,p.y);
                    float energy=red*(.001+_Head*.197*zone*(1.-center)+_Brake*2.15*liveStop*zone)*
                        (.145+.934*spot+bar*.852)*ripple;
                    float2 lensXY=float2(abs(p.x),p.y);
                    if(_Model==0&&p.z< -1.759&&p.y>.628&&abs(p.x)>.372){
                        float2 cup=(lensXY-(abs(p.x)<.532?float2(.489,.728):float2(.573,.717)))/.034;
                        float radius=length(cup);
                        float hot=exp2(-8.*radius*radius);
                        float band=exp2(-136.*(radius-.624)*(radius-.624));
                        float lens=.16+.964*hot+.813*band+.289*rangeMask(radius,.21,.86);
                        // The two FD lamp cups are already cut into the
                        // mesh. At one pixel per cup use the area mean of
                        // its filament and annulus instead of a point hit.
                        float2 pitch=fwidth(lensXY);
                        float span=max(pitch.x,pitch.y);
                        float mean=lerp(.663,.504,smoothstep(.041,.069,span));
                        energy*=lerp(lens,mean,smoothstep(.036,.062,span));
                    }
                    c=tex.rgb*1.13*facets;
                    coat=.84;
                    emit=facets*lerp(float3(1,.013,.003)*energy,tex.rgb*_Head*(.068+.109*active),lamp);
                    if(p.z< -1.624&&p.y<.631&&abs(p.x)>.399){
                        // Use the clear lens in the artist's light atlas.
                        float low=min(tex.r,min(tex.g,tex.b));
                        float chroma=max(tex.r,max(tex.g,tex.b))-low;
                        float neutral=smoothstep(.019,.109,low)*(1.-smoothstep(.029,.134,chroma));
                        if(_Model==4){
                            // The 930's small clear insert is surrounded by
                            // very dark smoked glass in the combined atlas.
                            neutral=rangeMask(abs(p.x),.5035,.543)*rangeMask(p.y,.519,.585);
                            c=lerp(c,float3(.109,.112,.12)*facets,neutral*.816);
                        }
                        float2 q=(lensXY-(_Model==4?float2(.522,.552):float2(.507,.487)))/
                            (_Model==4?float2(.021,.033):float2(.054,.032));
                        float filament=exp2(-4.*dot(q,q));
                        emit+=float3(1.,.899,.714)*facets*neutral*(.486+3.771*filament)*_Reverse;
                    }
                }else if(k==7){
                    coat=.836;
                    float3 view=mul((float3x3)unity_WorldToObject,V)*float3(sign(p.x),1.,1.);
                    float2 q=float2(abs(p.x),p.y);
                    float output=0.;
                    if(_Model==5){
                        float2 a=(q-float2(.682,.679))/float2(.043,.04);
                        float marker=exp2(-1068.*dot(q-float2(.773,.801),q-float2(.773,.801)));
                        output=dippedCup(a,view,_Head)*.784+_Head*(.012+.367*marker);
                    }else if(_Model==3.?i.color.a>0.:abs(p.x)<.718){
                        float2 centre=float2(p.x<0.?.67320:.67645,.59645);
                        float source=dippedCup((q-centre)/.034,view,_Head);
                        // At one pixel the physical cap still covers MSAA
                        // samples even when the pixel centre misses. Use
                        // the phase-averaged cup output on the covered
                        // samples. The cap itself determines coverage.
                        float pitch=_Model==3.?i.color.a:0.;
                        float gain=lerp(.756,.467,smoothstep(.036,.070,pitch));
                        float mean=_Head*(.018+gain*onAxis(view));
                        output=1.258*lerp(source,mean,smoothstep(.040,.062,pitch));
                    }else if(p.z>1.56){
                        float drl=onAxis(view);
                        output=_Head*(1.18+3.936*drl);
                    }
                    emit=float3(.923,1.,1.113)*output;
                #endif
                }else if(k==9){
                    c=tex.rgb*vertex;
                // Alpha rejection belongs only to the badge cutout.
                // Keeping discard out of other families permits hidden
                // surface removal before expensive fragment lighting.
                #ifdef SG_LIGHTS_AND_BADGES
                }else if(k==10){
                    clip(tex.a-_MaskClip);
                #endif
                }else if(k==11||k==30){
                    float3 env=simReflect(i.world,R,max(minLOD,.754));
                    env=lerp(env,nearby.rgb,nearby.a);
                    if(_CabinView>.5&&_ReflectPass<.5){
                        float2 uv=float2(1.-i.uv.x,i.uv.y);
                        float2 t=uv-.5;
                        float2 lens=.5+t*(.91+.18*dot(t,t));
                        // The three feeds have one level. Avoid implicit
                        // derivatives across the mirror rim or material ID.
                        float3 mirror=k==11?_RearImage.SampleLevel(sampler_LinearClamp,lens,0).rgb:
                            p.x<0.?_LeftImage.SampleLevel(sampler_LinearClamp,lens,0).rgb:_RightImage.SampleLevel(sampler_LinearClamp,lens,0).rgb;
                        env=mirror*(1.-dot(t,t)*.249);
                    }
                    return half4(fogged(env*float3(.789,.862,.914),V,dis),opacity);
                }else if(k==13){
                    c=clamp(c,.006,.061);
                    if(tex.r>.52 && vertex.r>.18)c=tex.rgb*vertex;
                    #ifdef SG_RUBBER
                    if(_TyreFit.x>0.){
                        c=clamp(c,.009,.032);
                        c=lerp(c,_TyreInk.rgb,max(tread.y,tread.z));
                        ao*=1.-.79*tread.x;
                        rough=lerp(_TreadType.x==2.?.57:.664,.87,tread.x);
                    }
                    #endif
                #ifdef SG_LIGHTS_AND_BADGES
                }else if(k==15){
                    float2 q=(float2(abs(p.x),p.y)-(p.y>.45?float2(.5976,.6604):float2(.4465,.2692)))/(p.y>.45?.097:.067);
                    float2 view=mul((float3x3)unity_WorldToObject,V).xy*float2(sign(p.x),1.);
                    float dist=length(q-.209*view);
                    float profile=reflector(q*float2(5.,3.))*max(.13,.95+.21*mould(q.x*18.)+.1*mould(dist*19.));
                    float glint=pow(saturate(1.-dist),5.);
                    c=pow(max(.0001,tex.rgb),.334)*profile*(.57-.22*q.y+.72*glint+.21*rangeMask(dist,.73,.84));
                    float3 eye=mul((float3x3)unity_WorldToObject,V)*float3(sign(p.x),1.,1.);
                    float power=_Head*(p.y>.45?1.:.649*_RainState.x);
                    emit=float3(1.237,1.,.633)*profile*dippedCup(q,eye,power);
                    coat=.88;
                }else if(k==23&&_Model==5){
                    gtrCentre(p,mul((float3x3)unity_WorldToObject,V),mul((float3x3)unity_WorldToObject,H),c,emit);
                    metal=.409;rough=.325;coat=1.;
                }else if(k>=20&&k<=25){
                    float3 view=mul((float3x3)unity_WorldToObject,V);
                    float3 bright=mul((float3x3)unity_WorldToObject,H);
                    vehicleLens(k,p,i.uv,view,nv,bright,c,emit,coat);
                    if(k==24&&_Model==6.){
                        float2 parking=float2(abs(p.x),p.y);
                        float prism=reflector(parking*float2(117.,73.));
                        float side=step(.551,p.y);
                        float amber=lerp(smoothstep(.54,.547,parking.x),1.-smoothstep(1.81,1.84,p.z),side);
                        c=lerp(float3(.313,.347,.366),float3(.567,.163,.019),amber)*
                            (.52+.17*prism+.08*mould(249.*parking.x));
                        // The AE86 corner and bumper units are pilot lamps.
                        // Limit their night radiance to the small lit pocket
                        // in each fluted lens, leaving the headlamp optics
                        // and all light projected onto the road unchanged.
                        float2 centre=lerp(float2(.479,.499),float2(.672,.620),side);
                        float2 size=lerp(float2(.031,.021),float2(.015,.014),side);
                        float2 bulb=(parking-centre)/size;
                        float2 pitch=fwidth(bulb);
                        float2 kernel=1.+.2*pitch*pitch;
                        float glint=exp2(-dot(bulb/kernel,bulb))*rsqrt(kernel.x*kernel.y);
                        float pilot=lerp(.024+.075*glint,.016,amber);
                        float power=lerp(lerp(.367,.056,amber),pilot,_RainState.z);
                        emit=_Head*lerp(float3(1.08,.849,.507),float3(1.09,.33,.036),amber)*prism*
                             power*(.75+.216*side);
                    }
                    if(k==24&&p.z<0&&_Model==5){
                        c*=float3(.71,.031,.014);emit*=float3(.511,.027,.01);
                    }
                #endif
                }else if(k==26){
                    coat=1;
                }else if(k==28||k==29){
                    coat=1;
                    if(k==29)c=lerp(c,float3(.064,.139,.193),pow(1.-nv,1.47));
                }else if(k==31){
                    float radius=length(p.yz);
                    float radial=(radius-.114)/.0149;
                    float sector=atan2(p.z,p.y)*3.819719+.136*floor(radial+.5);
                    float2 drill=frac(float2(sector,radial)+.5)-.5;
                    float hole=length(drill*float2(2.71,1.));
                    float aa=clamp(fwidth(radius)*38.,.023,.35);
                    float dark=(1.-smoothstep(.148-aa,.148+aa,hole))*rangeMask(radius,.109,.182);
                    float scores=.096*mould(radius*618.)+.073*mould(radius*233.);
                    float hub=rangeMask(radius,.096,.118);
                    float fixing=rangeMask(radius,.102,.112)*pow(.5+.5*mould(sector*.5),7.);
                    c=float3(.319,.297,.268)*(.89-.36*hub+.7*fixing+scores);
                    ao=.739*(1.-.855*dark);
                    // Steel only returns incident light.
                    emit=0.;
                }
                // A coloured base and an independently filtered dielectric
                // clear coat share energy at the air/resin interface.
                float3 ambient=nearbyLight(site,paint?panel:N,lensRange(dis));
                if(_InStudio<.5)ambient+=groundReturn(i.world,paint?panel:N);
                if(_InStudio>.5){
                    float height=saturate(i.world.y*2.88+.132);
                    ambient+=atelierIrradiance(i.world,N)*(.624+.376*shadow);
                    // Floor bounce is visible on the rocker panels from both
                    // the eye and its mirror. It falls away under the car.
                    ambient*=.585+.415*height;
                }
                float3 key=_SunEnergy.rgb*shadow;
                float nl=saturate(dot(N,L));
                float nh=saturate(dot(N,H));
                float vh=saturate(dot(V,H));
                float fins=0.;
                if(paint||k==4.||k==0.||k==10.)
                    fins=diffuserCoverage(p,N,_Kit.z,_CarLength,_BrightPart.z);
                if(paint){
                    float3 colour;
                    if(finish==4.)colour=plated(c,i.world,R,nearby,key,nv,nl,nh,vh,ao,minLOD);
                    else colour=lacquer(c,_Accent.rgb,i.world,p,panel,N,V,R,nearby,ambient,key,
                        saturate(dot(panel,L)),nv,saturate(dot(panel,H)),vh,ao,coverage,minLOD,finish,pixel);
                    float flakes=finish==1.?1.:finish==2.?.025:finish==3.?.846:finish==4.?1.:_Aluminium;
                    float3 shine=illuminatedFinish(i.world,N,V,c,flakes,coatWidth,footprint,dis,ao,0.);
                    colour+=shine;
                    colour+=reflectLamps(lamps,c*.709,flakes,dis,0.)*ao;
                    colour=diffuserFinish(colour,fins,i.world,N,R,ambient,key,nl,nv,tex.rgb*vertex,lamps.diffuse);
                    return half4(fogged(colour,V,dis),opacity);
                }
                bool hardware=alloy||k==9.||k==31.||k==39.||k==40.;
                float3 metalDiffuse=0.;
                float machining=0.;
                if(hardware){
                    Bright detail=resolveBright(k,p,vertex,tex.rgb,c,ao,N,R,dis);
                    c=detail.f;metal=1.;rough=detail.rough;ao=detail.ao;
                    metalDiffuse=detail.base;machining=detail.brush;
                }else if(k==41.){
                    c=lerp(c,_CaliperInk.rgb*clamp(.6+dot(vertex,float3(.092,.218,.021)),.6,1.),_CaliperInk.a);
                    coat=.79;ao=.752;
                }
                float dielectric=k==13?.023:k==12?.017:.037;
                float3 f0=lerp(dielectric,c,metal);
                float alpha=rough*rough;
                float3 reflectD=normalize(lerp(R,N,alpha*.514));
                // Approximate the angular GGX lobe with the actual capture's
                // texel footprint, so a larger probe does not shrink the lobe.
                float lobe=max(1.,_ProbeWidth*(alpha*.874+.001));
                float lod=max(minLOD,log2(lobe));
                float3 illum=simReflect(i.world,reflectD,lod);
                illum=lerp(illum,nearby.rgb,nearby.a*saturate(1.-rough*1.61));
                // Integrate two ends of the elongated reflection only in
                // close views. The far lobe uses the existing filtered probe.
                if(machining>.075&&dis<6.8&&_ReflectPass<.5&&_EnvPass<.5){
                    float3 grain=k==40.||k==9.?float3(0.,0.,1.):float3(0.,p.yz/max(.001,length(p.yz)));
                    grain=mul((float3x3)unity_ObjectToWorld,grain);
                    grain=(grain-N*dot(grain,N))*(alpha*1.19*machining);
                    float3 brushed=.5*(simReflect(i.world,reflectD+grain,lod)+simReflect(i.world,reflectD-grain,lod));
                    illum=lerp(illum,brushed,.612*(1.-smoothstep(2.9,6.8,dis)));
                }
                float3 baseSpec=directionalAlbedo(f0,nv,rough)*illum*shellSpec;
                float3 directSpec=sunLobe(f0,rough,nv,nl,nh,vh)*key;
                float3 albedo=hardware?metalDiffuse:c*(1.-metal*.85);
                float3 diff=albedo*(ambient+nl*key);
                if(k==13){
                    // Tiny circumferential striations are lost with distance.
                    float n=sin(1457.*length(p.yz))*.05*saturate(1.-dis*.14);
                    diff*=.92+n;
                }
                float layerAO=lerp(ao*ao,ao,saturate(nv));
                float3 finalC=diff*ao+baseSpec*layerAO+directSpec*ao;
                if(coat>.001){
                    float surf=.127;
                    float coatLod=log2(max(1.,_ProbeWidth*(surf*surf*.782+.0006)));
                    float3 clear=simReflect(i.world,R,max(coatLod,minLOD));
                    clear=lerp(clear,nearby.rgb,nearby.a*min(1.,1.42-2.34*surf));
                    // Dielectric air / water interface at the bead mantle.
                    float f0=lerp(.042,.0204,coverage);
                    float3 F=directionalAlbedo(f0,nv,surf);
                    float3 specular=sunLobe(.042,surf,nv,nl,nh,vh)*key;
                    float3 through=1.-coat*F;
                    finalC=finalC*through*(1.-coat*.041)+coat*(clear*F*layerAO*shellSpec+specular*ao);
                }
                if(k==12)finalC+=sheen*sqrt(max(c,.004))*(ambient+nl*key)*pow(1.-nv,3.);
                if(_RotorHeat.w>0.){
                    // Only the annulus swept by the pads radiates. Keep
                    // the bell, rim, tyre sidewall and caliper dark.
                    float r=length(p.yz)*_RotorHeat.w;
                    float band=smoothstep(.465,.624,r)*(1.-smoothstep(.95,1.017,r));
                    float hot=1.-.38*abs(r-.81)*3.;
                    float groove=(.955+.045*cos(148.*r))*smoothstep(.017,.088,dot(vertex,float3(.27,.62,.11)));
                    emit+=_RotorHeat.rgb*(band*hot*groove);
                }
                finalC+=emit;
                finalC+=fixtureLight(i.world,N,V,albedo,1.-rough,dis,0.);
                // Outside beams are blocked by the body below the belt
                // line. They do not directly illuminate the seat fabric.
                if(k!=12&&k!=31&&k!=26)finalC+=reflectLamps(lamps,albedo,0.,dis,0.);
                if(k==13||k==14||k==31||k==39||k==41){
                    // Resolve local shielding in hub space. A spinning
                    // wheel's local Y is not the vertical axis.
                    float height=i.world.y-unity_ObjectToWorld._m13;
                    float side=abs(mul((float3x3)unity_WorldToObject,N).x);
                    float upper=smoothstep(.051,.291,height);
                    float lower=1.-smoothstep(-.32,-.19,height);
                    float blocked=upper*(.946-.544*side)+.814*lower;
                    finalC*=1.-.865*saturate(blocked)*_RainState.z;
                }
                finalC=diffuserFinish(finalC,fins,i.world,N,R,ambient,key,nl,nv,tex.rgb*vertex,lamps.diffuse);
                return half4(fogged(finalC,V,dis),opacity);
            }
            ENDCG
        }
        Pass
        {
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual Cull Back
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex sgShadow
            #pragma fragment sgDepth
            #pragma multi_compile_shadowcaster
            #include "CoachShadow.cginc"
            ENDCG
        }
    }
}
