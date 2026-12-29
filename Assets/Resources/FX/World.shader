Shader "SimGT/Circuit"
{
    Properties
    {
        _SurfaceTex("Surface",2D)="white"{}
        _FineNormal("Grain",2D)="bump"{}
        _Properties("Material data",2D)="white"{}
        _SecondTex("Variation",2D)="white"{}
        _Wear("Circuit wear",2D)="gray"{}
        _Kind("Type",Float)=0
    }
    SubShader
    {
        Tags{"RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        Pass
        {
            Tags{"LightMode"="ForwardBase"}
            CGPROGRAM
            #pragma target 3.5
            #pragma multi_compile __ SG_PLANE_VIEW SG_CAPTURE_VIEW
            #pragma vertex vert
            #pragma multi_compile_local __ SGROAD SGFIELD SGLINE SGSTAFF SGCITY
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "SimLight.cginc"
            #ifdef SGROAD
            #include "Pavement.cginc"
            #endif
            #include "Beams.cginc"
            #include "Fixtures.cginc"
            #include "NearbyLight.cginc"
            #include "RaceSurface.cginc"
            #if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
            #include "TyreContact.cginc"
            #endif
            sampler2D _SurfaceTex,_SecondTex,_FineNormal,_Properties,_Mortar;
            float _Kind;
            float4 _Bore;
            float sheltered(float s){
                float2 p=float2(s-_Bore.x,_Bore.y-s)*_Bore.zw;
                return smoothstep(0.,1.,p.x)*smoothstep(0.,1.,p.y);
            }
            #ifdef SGFIELD
            #include "TerrainPalette.cginc"
            #endif
            #ifdef SGCITY
            #include "CityFacade.cginc"
            #endif
            float _MirrorsActive;
            struct app {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                float4 color:COLOR;
                float2 uv:TEXCOORD0;
            };
            struct outputV {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float3 color:TEXCOORD3;
                float4 screen:TEXCOORD4;
                SHADOW_COORDS(5)
            };
            outputV vert(app v)
            {
                outputV o;
                if(_Kind==9){
                    v.vertex.xz+=float2(.173,.124)*sin(v.vertex.y*2+_RaceClock*4.92+v.vertex.z*3.337)*v.uv.x;
                }
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                // Imported meshes may predate the thin-face repair.
                float3 localNormal=dot(v.normal,v.normal)>1.e-7?v.normal:float3(0,1,0);
                o.n=UnityObjectToWorldNormal(localNormal);
                o.uv=v.uv;
                o.color=GammaToLinearSpace(v.color.rgb);
                o.screen=ComputeScreenPos(o.pos);
                TRANSFER_SHADOW(o)
                return o;
            }
            float2 rot(float2 p){return p.x*float2(.69,.724)+p.y*float2(-.724,.69);}
            half4 frag(outputV i):SV_Target {
                wetClip(i.world);
                float3 V=_WorldSpaceCameraPos-i.world;
                float dis=length(V);
                #ifdef SGSTAFF
                float halfFrustum=max(.01,dis/abs(UNITY_MATRIX_P._m11));
                float coverage=smoothstep(.0049,.0102,.895/halfFrustum);
                float threshold=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                clip(coverage-threshold-.00001);
                #endif
                float visibleRange=lensRange(dis);
                V/=max(dis,.01);
                float3 N=i.n*rsqrt(max(1.e-8,dot(i.n,i.n)));
                if(dot(N,V)<-.002)N=-N;
                float3 baseC=i.color;
                float3 P=i.world;
                float shadow=SHADOW_ATTENUATION(i);
                float3 L=_SunDir.xyz;
                float3 H=normalize(L+V);
                float underDeck=serviceCover(P);
                float wet=_Climate.x*(1.-.942*underDeck);
                float nv=saturate(dot(N,V));
                float2 uv=P.xz;
                float gloss=.007;
                float smoothness=.33;
                float reflectivity=0;
                float3 emission=0;
                float2 waveUV=0;
                float mirrorBlur=1.93;
                float2 specSlope=0;
                float beamFilm=0;
                #if defined(SGROAD)
                    float excess=_RainState.y;
                    if(_RainState.w>.5){
                        float2 front=localWater(uv);
                        wet=front.x;excess=front.y;
                    }
                    float2 asphalt=rot(uv)*.236;
                    float3 grain=tex2D(_SurfaceTex,asphalt).rgb;
                    float3 variation=tex2D(_SecondTex,uv*.0793).rgb;
                    float3 aggregate=tex2D(_Properties,asphalt).rgb;
                    float2 pebble=stoneNormal(tex2D(_FineNormal,asphalt).rg*2.-1.);
                    float4 wear=surfaceHistory(i.uv);
                    float bandMask=i.uv.x;
                    float station=i.uv.y;
                    float enclosed=sheltered(station);
                    wet*=1.-.98*enclosed;
                    if(_PathBias>0.){
                        float2 trackUV=float2(.5+bandMask/32.,station*_TrackScale.z+_PathBias);
                        float cleared=tex2Dlod(_Displaced,float4(trackUV,0,0)).r;
                        wet*=1.-cleared;
                    }
                    float fine=dot(grain,float3(.265,.58,.155));
                    float coarse=dot(variation,float3(.27,.6,.13));
                    float repair=.576*wear.b+.424*sgFieldNoise(uv*.072);
                    float material=saturate(.47+coarse*4.+fine*2.56);
                    float value=.0226+fine*1.782+coarse*.382;
                    float3 road=value*lerp(float3(.979,.985,1.013),float3(1.061,1.007,.957),_Climate.z);
                    float4 damage=tex2D(_Mortar,uv*.18519);
                    float roughChip=saturate(wear.a*(.198+damage.r*1.639)+damage.g*.516*(.41+wear.a));
                    float directional=tex2D(_Mortar,i.uv*float2(.423,.122)).a;
                    float soot=saturate((wear.r-.011)*(.768+.722*directional))*(1.-roughChip*.113);
                    float tire=1.-smoothstep(.091,.636,abs(abs(bandMask)-.769));
                    // Fine aggregate is still visible beneath compressed tyre
                    // marks. Loose rubber breaks up the edges in the runoff.
                    road*=(.682+.631*repair)*(.664+.336*aggregate.r);
                    road*=.959+.098*directional+.13*(damage.b-.53);
                    road=pavementBinder(road);
                    road=lerp(road,road*.292+float3(.002,.0027,.0035),soot);
                    road=lerp(road,road*.211+.003,roughChip);
                    float detail=1.-smoothstep(21.,138.,visibleRange);
                    // Pooled water comes from the same half-metre drainage
                    // field and tyre displacement as Road.Puddle. The small
                    // aggregate channels break up the meniscus, not the basin.
                    float flood=excess*wet*wet;
                    float waterDepth=wear.g-(1.-wet)*.323-.024+.153*flood;
                    float furrow=(directional-.5)*.084+(damage.b-.514)*.138;
                    float dapple=furrow+(.831-aggregate.g)*.216+(.66-material)*.041+.027*(repair-.5);
                    float poolMask=smoothstep(.421,.682,waterDepth+dapple);
                    poolMask*=1.-.98*enclosed;
                    float permeated=wet*lerp(.287,.422,flood);
                    float water=lerp(permeated,wet,poolMask);
                    float exposedGrain=1.-smoothstep(.059,.986,poolMask);
                    baseC=road*lerp(1.,.496-.105*poolMask+.094*soot,wet);
                    float2 ripple=0.;
                    if(_SkyState.y>.024&&visibleRange<77.&&poolMask>.08)
                        ripple=splashRings(uv,_SkyState.y)*(1.+.376*_RainState.x);
                    float2 nudge=pebble*(.301-.247*water)+ripple*.121*water;
                    float2 undulation=float2(damage.b-.514,lerp(damage.a,directional,.39)-.5)*wet;
                    nudge+=undulation*(.017+.034*exposedGrain);
                    // Integrate the moving headlamp streak over an uneven
                    // water film. The large-scale tilt is stationary in
                    // metres. Fine ripple slopes are filtered with distance.
                    if(wet>.036&&_LightCount>.5&&_ReflectPass<.5&&_EnvPass<.5&&visibleRange<108.){
                        float2 freq=uv*2.49;
                        float2 wave=float2(sgFieldNoise(freq),sgFieldNoise(freq.yx+23.39))-.5;
                        float2 edge=float2(damage.b-.53,damage.a-.49);
                        float2 normal=pebble*lerp(.172,.068,water)+ripple*.253*water;
                        specSlope=wet*(wave*.039+edge*.023+normal)*detail;
                        beamFilm=wet*lerp(.311,.981,poolMask)*saturate(.77+damage.b*.315);
                    }
                    N=normalize(N+float3(nudge.x,0,nudge.y)*detail);
                    float rough=clamp(.371+aggregate.g*.492-.103*soot+.124*roughChip-water*.614
                        +wet*(.043*_SkyState.y+.098*furrow),.094,.927);
                    smoothness=1.-pavementRoughness(rough,water);
                    gloss=.032+wet*.012;
                    // Wet porous asphalt is dark and broadly specular. Only
                    // standing water returns a resolved image of the cars.
                    // A thin continuous sheet darkens the grain even where
                    // standing water has drained. Grazing views through rough
                    // films lose part of the return to inter-grain masking.
                    // Only pooled water resolves a continuous reflection.
                    // Let the exposed mineral tops scatter a broader image.
                    float filmStrength=.326+.059*material+.064*soot+.043*flood;
                    float broad=lerp(filmStrength,.842,1.-exposedGrain);
                    float macro=saturate(abs(dot(normalize(i.n),V)));
                    float masking=rcp(1.+(.041+.159*exposedGrain)/(.228+macro));
                    reflectivity=wet*broad*masking;
                    waveUV=(pebble*(.009+.028*exposedGrain)+ripple*.038+
                        undulation*(.004+.011*exposedGrain)+float2(fine-coarse,coarse-.063)*.013)*detail;
                    mirrorBlur=.79+exposedGrain*2.437+(1.-detail)*1.315+.324*_RainState.x;
                #elif defined(SGCITY)
                    cityFacade(i.uv,P,N,V,nv,wet,baseC,emission,gloss,smoothness);
                #elif defined(SGFIELD)
                    float2 xy=uv*(_Kind==2?.237:_Kind==3?.316:.143);
                    float3 a=tex2D(_SurfaceTex,xy).rgb;
                    float3 b=tex2D(_SurfaceTex,rot(xy)*.364).rgb;
                    float t=sgFieldNoise(uv*.13);
                    float3 blend=lerp(a,b,.192+.344*t);
                    float2 bump=tex2D(_FineNormal,xy).xy*2.-1.;
                    float3 map=tex2D(_Properties,xy).rgb;
                    float nearView=1.-smoothstep(16.,119.,visibleRange);
                    float patchy=sgFieldNoise(uv*.053);
                    blend*=(.738+.449*patchy)*(.672+.328*map.r);
                    float gain=.256;
                    if(_Kind==2){
                        baseC*=blend*meadow(P,i.uv,N,V,patchy,t,wet);
                        gain=.583;
                        gloss=.026;smoothness=.151+.138*wet;
                    }else if(_Kind==3){
                        baseC*=blend*aggregate(uv,i.uv,t,nearView,wet);
                        gain=.67;
                        gloss=.034;smoothness=.104+.128*wet;
                    }else{
                        baseC*=blend*float3(1.157,1.192,1.265);
                        gloss=.034;smoothness=1.-map.g*.84+wet*.169;reflectivity=wet*.382;
                        waveUV=bump*.028;
                    }
                    // One mipmapped sample supplies close sub-centimetre
                    // normals and cavity detail without changing the skyline.
                    #ifndef SG_PLANE_VIEW
                    if(_Kind<3.5 && _EnvPass<.5 && _LensGrade>.5){
                        float4 grain=tex2D(_SecondTex,uv*(_Kind==2?1.118:.641));
                        float weight=(1.-smoothstep(6.,47.,visibleRange))*(.92-.33*wet);
                        bump+=(grain.rg-.5)*weight*2.21;
                        baseC*=lerp(1.,(.436+1.166*grain.b)*(.164+.915*grain.a),weight);
                    }
                    #endif
                    N=normalize(N+float3(bump.x,0,bump.y)*gain*nearView);
                    baseC*=1.-.388*wet;
                #elif defined(SGLINE)
                    wet*=1.-.98*sheltered(i.uv.y);
                    bool kerb=_Kind==5;
                    float2 pt=uv*(kerb?.558:.313);
                    float grit=tex2D(_SurfaceTex,pt).g;
                    float3 props=tex2D(_Properties,pt).rgb;
                    float2 scar=tex2D(_FineNormal,pt).rg*2.-1.;
                    float4 wear=surfaceHistory(i.uv);
                    float scale=1.-smoothstep(23.,73.,visibleRange);
                    float chip=kerb?1.-smoothstep(.127,.176,grit):1.-smoothstep(.002,.008,grit);
                    float scrapes=sgFieldNoise(uv*float2(4.7,1.71));
                    float4 marks=tex2D(_Mortar,uv*(kerb?.197:.261));
                    float flakes=smoothstep(.716,.907,marks.b+.128*(scrapes-.5));
                    float erosion=saturate(wear.r*.642+wear.a*.32+chip*scale*.167+scrapes*.114
                        +marks.g*.489+flakes*.819*scale+marks.r*wear.a*.73);
                    float3 cement=kerb?float3(.108,.105,.097):float3(.026,.024,.031);
                    float fragment=kerb?.653+grit*1.54:.864+grit*2.13;
                    baseC=lerp(baseC*fragment,cement,erosion);
                    baseC*=.911-.294*wet;
                    N=normalize(N+float3(scar.x,0,scar.y)*(.153*scale));
                    gloss=.033+wet*.011;smoothness=.566-.213*props.g+wet*.356;
                    reflectivity=wet*(.167+.129*wear.g);
                    waveUV=scar*.016;
                    mirrorBlur=1.657;
                #else
                if(_Kind==15){
                    // The lower passage uses stacked retaining slabs. A
                    // per-face unit UV would stamp a 1m skirting stain
                    // across the entire height of every abutment.
                    float2 local=P.xz+float2(301.1312,159.1025);
                    bool passage=_VaultLevels.z>.5&&max(abs(local.x),abs(local.y))<44.&&P.y<33.61;
                    float2 scale=passage?float2(dot(local,float2(-.19388,.98102)),P.y-27.39):i.uv;
                    float2 fix=scale*float2(.497,.523);
                    float3 paint=tex2D(_SurfaceTex,fix).rgb;
                    float3 props=tex2D(_Properties,fix).rgb;
                    float2 pits=tex2D(_FineNormal,fix).rg*2.-1.;
                    float foot=1.-smoothstep(-.07,.424,scale.y);
                    float flap=sgFieldNoise(scale*float2(.826,.187));
                    float stain=sgFieldNoise(scale*float2(.095,2.31));
                    float scruff=sgFieldNoise(scale*float2(.432,34.18));
                    float tyres=smoothstep(.456,.788,scruff*.59+stain*.41);
                    float hit=tyres*(1.-smoothstep(.081,.296,abs(scale.y-.503)));
                    float runoff=smoothstep(.64,.928,sgFieldNoise(scale*float2(9.71,.437)))*flap;
                    float4 pit=tex2D(_Mortar,scale*float2(.095,.347));
                    hit*=smoothstep(.284,.61,pit.b)*(.32+1.15*stain);
                    float dirt=.43*foot+.52*hit+.198*runoff+.117*stain+.261*pit.g;
                    baseC*=clamp(.196+paint.g*4.71,.347,1.55)*(.733+.267*props.r);
                    baseC*=.926+.246*flap;
                    baseC=lerp(baseC,baseC*.093+.011,saturate(dirt))*(1.-wet*.195);
                    gloss=.039;
                    smoothness=.606-.426*props.g+.233*wet;
                    N=roughPlane(N,float3(pits*.328,0));
                }else if(_Kind==7||_Kind==17){ // building glass
                    baseC*=.22;
                    float3 direction=reflect(-V,N);
                    float3 skyG=skyColour(direction);
                    float3 windows=_EnvPass>.5?skyG:lerp(skyG,texCUBElod(_Environment,float4(direction,2.93)).rgb,.612);
                    emission=(.147+.413*pow(1-nv,4.))*windows;
                    if(_VenuePower>.001){
                        float zone=sgFieldNoise(floor(P.xz*.389)+floor(P.y*.293)*17.);
                        float3 office=lerp(float3(.099,.143,.197),float3(.181,.104,.049),zone);
                        if(_Kind==17){
                            float room=floor(.184*(P.x+.67*P.z));
                            float row=floor((P.y-.36)*.308);
                            float evening=sgFieldNoise(float2(room,row)*1.87);
                            emission=emission*.37+_VenuePower*float3(.115,.086,.062)*(.061+.363*evening);
                        }else emission+=_VenuePower*office*smoothstep(.27,.67,zone)*(.49+.51*(1.-wet));
                    }
                    gloss=.251;smoothness=.856;
                }else if(_Kind==8){
                    N=normalize(N+.093*float3(sgFieldNoise(uv*1.63+_RaceClock*.051)-.5,0,sgFieldNoise(uv*.741)-.5));
                    emission=skyColour(reflect(-V,N))*(.157+.63*pow(1-nv,3.));
                    gloss=.217;smoothness=.949;
                }else if(_Kind==10){
                    baseC*=.763+.191*sgFieldNoise(uv*.69);
                }else if(_Kind==11){
                    float irregular=sgFieldNoise(uv*float2(3.11,2.84));
                    float2 fibre=uv+float2(.031*irregular,.008);
                    float grain=sgFieldNoise(fibre*float2(42.6,5.51));
                    float fissure=sgFieldNoise(fibre*float2(107.6,17.1));
                    float furrow=smoothstep(.12,.47,grain*.67+.33*fissure);
                    float detail=1.-smoothstep(20.,76.,visibleRange);
                    baseC*=.66+.57*irregular+detail*(furrow*.55+.36*fissure-.547);
                    gloss=.009;smoothness=.188;
                }else if(_Kind==12){
                    emission=baseC*(1.893+1.84*_VenuePower);
                }else if(_Kind==13){
                    // Diffuser below the casting, separate from the
                    // opaque bezel. The crown of the fixture stays dark.
                    float power=_VenuePower;
                    float3 units=_Ballast.rgb;
                    float range=1.;
                    bool tube=false;
                    if(_EnclosedLamps>.5){
                        float2 address=(P.xz-_LightLayout.xy)*_LightLayout.z;
                        int bank=fixtureIDs(address).x;
                        float4 rect=_Fittings.Load(int3(bank,1,0));
                        units=poleColour(bank);
                        tube=rect.w>.54;
                        power=tube?lerp(.572,.248,_VenuePower):_VenuePower;
                        range=tube?.539:rect.z>.548?1.22:1.;
                    }
                    float face=saturate(-N.y);
                    float oblique=saturate(-V.y);
                    float2 box=abs(i.uv-.5);
                    float edge=max(box.x,box.y);
                    float2 tile=frac(i.uv*(tube?float2(13,2):float2(4,4)))-.5;
                    float fall=exp2(-12.*dot(tile,tile));
                    float detail=1.-smoothstep(.036,.198,max(fwidth(i.uv.x),fwidth(i.uv.y)));
                    float cells=lerp(.741,(.37+fall*1.87)*(1.-smoothstep(.411,.494,edge)),detail);
                    float clipAngle=.136+.864*smoothstep(.012,.29,oblique);
                    float casing=.0036+.9964*face*clipAngle;
                    emission=units*range*power*casing*cells*(_EnclosedLamps>.5?26.4:16.9);
                    baseC*=.076+.406*face;gloss=.068;smoothness=.872;
                }else if(_Kind==22){
                    // Continuous tunnel guides, amber reflectors, arrow
                    // signals and ceiling battens have different intensities.
                    float batten=step(.74,baseC.r)*step(.321,baseC.b);
                    float arrow=step(baseC.r,.056)*step(.39,baseC.g);
                    float strip=lerp(.722,.273,_VenuePower);
                    float ceiling=batten*saturate(-N.y)*lerp(4.42,1.82,_VenuePower);
                    emission=baseC*(strip+arrow*2.22+ceiling);
                    baseC*=.09;
                }else if(_Kind==23){
                    emission=baseC*(_VenuePower*.187+.018)*(.38+.62*nv);
                    smoothness=.596;gloss=.045;
                }else if(_Kind==21){
                    float heightLight=lerp(.22,1.,smoothstep(16.,85.,P.y));
                    float pulse=.74+.25*cos(P.y*.185);
                    emission=sqrt(baseC)*float3(1.88,.521,.144)*pulse*_VenuePower*heightLight;
                    gloss=.044;smoothness=.38;
                }else if(_Kind==20){
                    float glow=baseC.r;
                    float3 lettering=tex2D(_SurfaceTex,i.uv).rgb;
                    baseC=lettering*(.91-.18*wet);
                    emission=lettering*_VenuePower*(.125+.569*glow);
                    smoothness=.28;gloss=.012;
                }else if(_Kind==16){ // Yas Island LED veil, local diamond UV
                    float2 q=abs(i.uv-.5);
                    float shell=abs(.5-q.x-q.y);
                    float edge=1.-smoothstep(.003,.028+max(.002,fwidth(shell)),shell);
                    float3 curve=reflect(-V,N);
                    float3 env=skyColour(curve);
                    if(_EnvPass<.5)env=lerp(env,texCUBElod(_Environment,float4(curve,3.2)).rgb,.57);
                    float roll=.5+.5*sin(.031*P.x+.064*P.z+.042*P.y+_RaceClock*.112);
                    float3 tint=lerp(float3(.045,.179,.573),float3(.319,.027,.538),roll);
                    emission=(.14+.36*pow(1.-nv,4.))*env;
                    emission+=_VenuePower*tint*(.52+1.27*edge+.114*cos(.12*P.x-.10*P.z));
                    baseC*=.46+.28*edge;
                    gloss=.115;smoothness=.79;
                }else if(_Kind==14){ // contact shadow material on fixed wheel stacks
                    baseC*=.374;
                }
                #endif
                nv=saturate(dot(N,V));
                float nl=saturate(dot(N,L));
                OutdoorLight site=exterior(P,N,dis,shadow,_Kind>0&&_Kind<7?1.:.22);
                serviceOcclusion(site,underDeck,P);
                shadow=site.shade;
                float3 skyDiffuse=nearbyLight(site,N,visibleRange);
                float3 diffuse=baseC*(skyDiffuse+groundReturn(P,N)+nl*shadow*_SunEnergy.rgb);
                #ifdef SGROAD
                // The top facets remain bright on the racing line while
                // rough repairs and exposed aggregate mask long rays.
                float asphaltPolish=saturate(.33+.86*soot-.38*roughChip+1.19*(.831-aggregate.g)+.44*(directional-.5));
                float roadSun=pavementSun(max(.094,1.-smoothness),nv,nl,saturate(dot(N,H)),saturate(dot(V,H)),
                                          water,exposedGrain,asphaltPolish);
                float3 specular=_SunEnergy.rgb*shadow*(roadSun*lerp(1.,.238,wet)*(1.-_PavementStudy.x));
                #else
                float vhSun=saturate(dot(V,H));
                float roughSun=max(.094,1.-smoothness);
                float visibleTops=1.;
                #if defined(SGFIELD) || defined(SGLINE)
                // A distant runoff still scatters the sun when the normal
                // map has flattened. Use the measured roughness at every
                // mip and keep small-scale masking on the exposed grains.
                // Grass has its own response and white road lines keep
                // their separate thermoplastic finish.
                if(_Kind>=3. && _Kind<=5.){
                    #ifdef SGLINE
                    float dryRough=.625+.171*props.g;
                    float edgeFactor=.621,edgeCoverage=.452;
                    #else
                    float dryRough=.681+.222*map.g;
                    float edgeFactor=(_Kind==3.)?.558:.605;
                    float edgeCoverage=(_Kind==3.)?.384:.414;
                    #endif
                    float dry=1.-smoothstep(.03,.94,wet);
                    roughSun=lerp(roughSun,max(roughSun,dryRough),dry);
                    // Schlick uses (1-V.H)^5. This limits the grazing
                    // response without changing normal-incidence F0.
                    vhSun+=dry*(1.-edgeFactor)*(1.-vhSun);
                    float exposed=saturate(3.4*min(nv,nl));
                    visibleTops=lerp(1.,lerp(edgeCoverage,.875,exposed),dry);
                }
                #endif
                float3 specular=_SunEnergy.rgb*shadow*sunLobe(gloss,roughSun,nv,nl,saturate(dot(N,H)),vhSun)*visibleTops;
                #ifdef SGFIELD
                if(_Kind==2.)specular*=turfSunWeight(baseC,V,nv,nl,vhSun,wet);
                else specular*=lerp(1.,.238,wet);
                #else
                specular*=lerp(1.,.238,wet);
                #endif
                #endif
                #if defined(SGROAD) || defined(SGLINE)
                // In a tunnel, diffuse bounce should retain the mineral
                // aggregate, rubber and paint of the receiving surface.
                float bore=sheltered(i.uv.y);
                float3 indirectWall=lerp(float3(.132,.151,.172),float3(.103,.101,.098),_VenuePower);
                diffuse+=baseC*bore*indirectWall*saturate(i.n.y);
                #endif
                float3 c=diffuse+emission+specular;
                #if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
                float3 glossLight=specular;
                float groundWeight=1.;
                // A secondary view never samples itself. Keep the sun,
                // venue lights, filtered asphalt relief and tyre contact.
                #if !defined(SG_PLANE_VIEW) && !defined(SG_CAPTURE_VIEW)
                if(reflectivity>.001 && _EnvPass<.5 && _ReflectPass<.5){
                    float3 dir=reflect(-V,N);
                    float3 reflected=texCUBElod(_Environment,float4(dir,3.11)).rgb;
                    float2 mirrorUV=planeUV(P)+waveUV;
                    float3 nearImage=tex2Dlod(_FloorMirror,float4(mirrorUV,0,mirrorBlur)).rgb;
                    float2 edge=saturate(min(mirrorUV,1.-mirrorUV)*22.);
                    float footprint=saturate((81.-visibleRange)/36.)*edge.x*edge.y;
                    float3 env=lerp(reflected,nearImage,_MirrorsActive*footprint);
                    #ifdef SGROAD
                    // n_water = 1.333, Schlick with a filtered grazing angle.
                    float mu=saturate(lerp(macro,nv,.23+.53*water));
                    // A broad distribution of water-coated aggregate returns
                    // some of the sky around the sharp reflected ray. Sample
                    // the local irradiance probe, so a tunnel, a grandstand
                    // or a dark vehicle still masks the lobe. Suppress the
                    // return along the compacted centre of each tyre trace.
                    float scattered=wet*(.048+.116*exposedGrain)*(.92-.31*soot)
                        *(.67+.33*_CloudCover)*(1.-.86*enclosed);
                    float shape=(.32+.68*saturate(mu*2.93))*(1.-.48*tire*soot);
                    env=lerp(env,skyDiffuse,scattered*shape);
                    // At normal incidence small facets reflect a broad sky
                    // image, too diffuse for the planar texture alone.
                    float3 returnLight=skyDiffuse*(scattered*shape*(.071+.136*mu));
                    c+=returnLight;
                    glossLight+=returnLight;
                    float fresnel=(.02037+.97963*pow(1.-mu,4.83))*(1.-_PavementStudy.y);
                    #else
                    float fresnel=.031+.838*pow(1.-nv,4.74);
                    #endif
                    float filmWeight=reflectivity*fresnel;
                    groundWeight=1.-filmWeight;
                    c=lerp(c,env,filmWeight);
                    glossLight=lerp(glossLight,env,filmWeight);
                }
                #endif
                #endif
                #ifdef SGROAD
                float3 meniscus=normalize(lerp(normalize(i.n),N,.286+.103*water)
                    +float3(specSlope.x,0,specSlope.y)*.706);
                float3 localLamps=fixtureTransfer(P,N,V,baseC,saturate(smoothness+.22*wet),dis,1.,
                    meniscus,wet,exposedGrain);
                #else
                float3 localLamps=fixtureLight(P,N,V,baseC,saturate(smoothness+.22*wet),dis,_Kind>0&&_Kind<7?1.:0.);
                #endif
                c+=localLamps;
                // A distant headlamp illuminates an entire footprint of
                // aggregate. Orient the diffuse term by the macroscopic road
                // slope. Only puddle reflections follow individual ripples.
                // gatherLamps is identically zero in both capture cameras.
                #if !defined(SG_PLANE_VIEW) && !defined(SG_CAPTURE_VIEW)
                float3 beamNormal=N;
                #if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
                float3 slope=i.n*rsqrt(max(1.e-8,dot(i.n,i.n)));
                if(slope.y<0)slope=-slope;
                float nearDetail=1.-smoothstep(3.,26.,dis);
                float beamRelief=lerp(.066+.134*nearDetail,.38+.58*nearDetail,wet*wet);
                beamNormal=normalize(lerp(slope,N,beamRelief));
                #endif
                #if defined(SGROAD)
                float3 specN=normalize(beamNormal+float3(specSlope.x,0,specSlope.y));
                #else
                float3 specN=beamNormal;
                beamFilm=wet;
                #endif
                float3 vehicleLight=roadLamps(P,beamNormal,V,baseC,saturate(smoothness*.41+wet*.393+reflectivity*.23),dis,beamFilm,specN);
                #ifdef SGROAD
                vehicleLight*=1.-_PavementStudy.z;
                #endif
                c+=vehicleLight;
                localLamps+=vehicleLight;
                #endif
                #if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
                // Occlude skylight, wet reflections and local lighting separately.
                // Direct solar irradiance already carries the projected silhouette
                // from the moving body, wheels and wing. Keep it out of the
                // diffuse underfloor mask, except at the actual rubber patches.
                float4 transmission=groundTransmission(P,visibleRange,wet);
                c=c*transmission.x+glossLight*(transmission.y-transmission.x)
                    +localLamps*(transmission.z-transmission.x);
                float cast=(1.-smoothstep(.72,.987,dis/max(1.,_CascadeExtent)))*
                    (1.-max(_ReflectPass,_EnvPass))*(1.-saturate(_TrialRawContact));
                cast*=1.-smoothstep(.62,.976,_CloudCover);
                float3 sunlight=baseC*nl*shadow*_SunEnergy.rgb;
                c+=groundWeight*cast*(sunlight*(transmission.w-transmission.x)
                                      +specular*(transmission.w-transmission.y));
                #endif
                // In the paint capture, store inverse distance in the spare
                // alpha channel. Empty sky is at infinity (alpha one).
                return half4(fogged(c,V,dis),_EnvPass>.5?1.-rcp(max(1.,dis)):1.);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
