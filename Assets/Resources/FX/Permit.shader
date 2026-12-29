Shader "SimGT/Permit" {
    Properties{
        _MainTex("Source", 2D)="white"{}
        _Plate("Letterpress", 2D)="black"{}
        _Mark("Marque", 2D)="black"{}
        _Wreath("Wreath", 2D)="black"{}
    }
    SubShader{
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_Plate,_Mark,_Wreath;
        float4 _Ink,_Cue,_Hero,_Studio,_Foil,_Stand;
        float4 _Medals0,_Medals1,_Medals2;
        float4x4 _Spin;
        float hash21(float2 p){
            float3 p3=frac(float3(p.xyx)*float3(.1031,.103,.0973));
            p3+=dot(p3,p3.yzx+33.33);
            return frac((p3.x+p3.y)*p3.z);
        }
        float bell(float d,float width){return exp2(-d*d/(width*width));}
        float band(float d,float width,float aa){return 1-smoothstep(width-aa,width+aa,abs(d));}
        float3 spectrum(float phase){
            return .58+.42*cos(6.2832*(float3(.005,.33,.675)+phase));
        }
        float box(float2 d,float2 size,float r){
            float2 k=abs(d)-size+r;
            return min(max(k.x,k.y),0)+length(max(k,0))-r;
        }
        ENDCG

        // Fold all personalised type, once, into a linear multi-ink plate.
        Pass{
            ZTest Always ZWrite Off Blend One One
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vs
            #pragma fragment fs
            struct inkV {float4 pos:POSITION;float2 uv:TEXCOORD0;};
            struct inkF {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            inkF vs(inkV v){
                inkF o;
                o.pos=float4(v.pos.xy*2-1,0.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                o.uv=v.uv;
                return o;
            }
            half4 fs(inkF f):SV_Target {return _Ink*tex2D(_MainTex,f.uv).a;}
            ENDCG
        }

        // Studio. A lit air column, a dark sweep below the card, and a small
        // number of out-of-focus metal flecks at different focal distances.
        Pass{
            ZTest Always ZWrite Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment backdrop
            half4 backdrop(v2f_img f):SV_Target{
                float2 p=(f.uv-.5)*float2(1.77778,1)/_Stand.yz;
                float time=_Cue.x;
                float key=-.54+sin(.31*time)*.17;
                float radius=length(p*float2(.82,1.24));
                float2 a=p-float2(key,.74);
                float angle=atan2(a.x,-a.y);
                float rays=.32+.093*cos(22*angle+time*.4)+.053*sin(79*angle-time*.3)+.045*cos(47*angle);
                float halo=bell(radius,.51)*.032+rays*bell(angle-.24,.31)*bell(p.y-.5,.51)*.19;
                float3 tint=_Studio.rgb;
                float3 color=float3(.0017,.0027,.0055)+tint*(.004+halo);
                color+=lerp(tint,1.,.3)*bell(p.y-.17,.26)*bell(p.x+.31,.30)*.053;
                color+=_Foil.rgb*bell(p.y+.08,.25)*bell(p.x-.35,.35)*.041;
                float floorY=p.y+.296;
                float haze=bell(floorY,.062)*bell(p.x,.53);
                float sweep=p.x-.45*sin(.68*time)-.11*floorY;
                // Thin light trails curl behind the blank, on separate arcs.
                // The tail has almost faded when the holder's name appears.
                float swing=saturate((time-.47)/1.31);
                float head=-1.42+2.97*swing;
                float orbit=smoothstep(.02,.286,swing)*(1.-smoothstep(.609,1.,swing));
                float travel=head-p.x;
                float trail=orbit*bell(travel,.56)*smoothstep(-.066,.027,travel);
                float path=p.y+.32*sin(2.5*p.x-.16+.24*head)*cos(1.56*p.x)-.033;
                float3 light=lerp(tint,_Foil.rgb,smoothstep(-.81,.5,p.x));
                color+=light*trail*(.268*bell(path,.0016)+.166*bell(path,.0068)+.102*bell(path,.042));
                color+=_Foil.rgb*trail*.108*bell(path-.012-.009*travel,.0016);
                color+=light*orbit*1.2*bell(travel,.044)*bell(path,.008);
                color+=(.08*tint+.027*_Foil.rgb)*haze;
                color+=lerp(tint,_Foil.rgb,.53)*bell(sweep,.35)*bell(floorY,.014)*.068;
                float floorX=p.x-_Hero.x*.886;
                float depth=.312*_Hero.z;
                float shade=p.y+depth*.94-_Hero.y*.42;
                color*=1-.88*bell(shade,.046)*bell(floorX,.387);
                color+=light*.05*bell(shade+.034,.0056)*bell(floorX+.12,.29);
                color+=_Foil.rgb*.029*bell(shade+.047,.014)*bell(floorX-.265,.114);
                float stripe=p.x-.61*p.y;
                color+=.029*tint*bell(stripe+.63,.087)+.013*_Foil.rgb*bell(stripe-.68,.03);
                [unroll]for(int i=0;i<3;i++){
                    float z=i*.5;
                    float2 k=p*(7.+i*6.)+float2(13.*i+time*(.019+.008*z),7*i-time*(.089+.048*z));
                    float2 c=floor(k);
                    float seed=hash21(c+4.71);
                    float2 d=frac(k)-.17-.66*float2(hash21(c),hash21(c+1.4));
                    float s=length(d);
                    float r=(.011+.024*z)*(.5+.66*seed);
                    float speck=bell(s,r)+.18*z*bell(s-r*1.53,r*.36);
                    float glint=pow(.5+.5*cos(seed*85+time*(1.1+seed)),3);
                    color+=lerp(tint,_Foil.rgb,seed)*speck*glint*step(.74,seed)*(.49-.3*z);
                }
                float unlock=_Cue.w;
                float lineY=p.y-.01;
                color+=_Foil.rgb*unlock*bell(lineY,.0018)*bell(p.x,.6)*.38;
                color+=tint*unlock*bell(lineY,.055)*bell(p.x,.74)*.15;
                color*=1-.72*smoothstep(.40,1.02,radius);
                color+=(hash21(f.uv*float2(1721,925))-.5)*.0011;
                return half4(color,1);
            }
            ENDCG
        }

        // Embossed metal blank. Front, back and polished edge belong to
        // one closed mesh. All text and fine-line engraving are in UV space.
        Pass{
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex card
            #pragma fragment finish
            struct Facet{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
            struct Surface{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 eye:TEXCOORD1;float2 uv:TEXCOORD2;float grade:TEXCOORD3;};
            Surface card(Facet v){
                Surface o;
                float3 q=mul((float3x3)_Spin,v.p.xyz);
                float w=1.-q.z*.218;
                o.n=mul((float3x3)_Spin,v.n);
                o.eye=float3(-q.xy,4.59-q.z);
                o.uv=v.uv;o.grade=v.n.z;
                float2 xy=(q.xy*float2(.512,.9102)*_Hero.z+_Hero.xy*w)*_Stand.yz;
                #if UNITY_UV_STARTS_AT_TOP
                    xy.y=-xy.y;
                #endif
                float depth=.5+.28*q.z;
                #if !defined(UNITY_REVERSED_Z)
                    depth=1.-depth;
                #endif
                o.pos=float4(xy,depth*w,w);
                return o;
            }
            float rankAt(float index){
                // A dot with a one-hot mask avoids out-of-range dynamic reads
                // when Metal evaluates both branches at a foil-cell boundary.
                float4 row=index<4?_Medals0:(index<8?_Medals1:_Medals2);
                float4 mask=1.-saturate(abs(fmod(index,4.)-float4(0,1,2,3)));
                return dot(row,mask);
            }
            half4 finish(Surface s):SV_Target{
                float2 uv=s.uv;
                float2 p=(uv-.5)*float2(1.,.625);
                float3 n=normalize(s.n);
                float3 v=normalize(s.eye);
                float3 r=reflect(-v,n);
                float fres=pow(1-saturate(dot(n,v)),4);
                float t=_Cue.x;
                float2 px=max(fwidth(p),.00012);
                float aa=max(px.x,px.y);
                float strip=r.x*.89-r.y*.48;
                float reflection=bell(strip-.48,.096)+.51*bell(strip+.54,.19)+.23*bell(r.y,.39);
                float edge=1-smoothstep(.80,.995,abs(s.grade));
                float3 foil=_Foil.rgb;
                float3 alloy=foil*(.205+.60*reflection+fres*.37+.19*bell(r.y-.34,.073));
                alloy+=.58*bell(r.x-.53,.089)+.64*bell(r.y+.51,.056);
                if(edge>.995)return half4(alloy,1);
                float grain=hash21(floor(uv*float2(387,1224)))+.40*hash21(floor(uv*741))-.70;
                float a=p.x+.526*p.y;
                float diagonal=a-.294;
                float spin=strip*.6;
                float scan=_Cue.y;
                float shine=bell(a-scan,.090);
                float key=bell(a+spin-.24,.178)+.32*bell(a+spin+.352,.084);
                float3 stain=_Studio.rgb;
                float3 white=lerp(float3(.71,.82,.91),float3(.99,.97,.94),_Studio.a);
                float3 metal=foil*(.61+.27*key+.19*reflection+.061*grain);
                float rim=box(p,float2(.485,.2975),.029);
                float3 ink=0;
                if(s.grade<0){
                    // Silk-screened reverse, with a mirrored UV for legibility.
                    float2 logo=float2(-p.x,p.y)*float2(1.96,7.76)+.5;
                    float alpha=tex2D(_Mark,float2(logo.x,1-logo.y)).a*(1-step(.499,max(abs(logo.x-.5),abs(logo.y-.5))));
                    float2 grid=p*float2(38,38);
                    float flag=frac(.5*(floor(grid.x+grid.y*.51)+floor(grid.y)))*2;
                    ink=lerp(.013*stain,.15*stain,flag*.21+key*.64);
                    ink+=.35*metal*band(rim,.0007,aa);
                    ink+=.27*metal*(band(a-.275,.004,aa)+band(a-.288,.0012,aa));
                    ink=lerp(ink,metal*(.46+.79*key),alpha);
                }else{
                    float3 mask=tex2D(_Plate,uv).rgb;
                    float curtain=smoothstep(1.13,1.63,t);
                    float appear=smoothstep(1.39,1.97,t-p.x*.40);
                    float2 emblem=(p-float2(.268,.009));
                    float radius=length(emblem);
                    float sweep=atan2(emblem.y,emblem.x);
                    float gradient=saturate(.56-.37*p.y+p.x*.69);
                    float flag=frac(.5*(floor((p.x+.48*p.y)*41)+floor(p.y*41)))*2;
                    float3 brushed=stain*(.031+.186*gradient+.016*grain+.022*flag*smoothstep(.09,.24,a));
                    ink=float3(.006,.009,.017)+brushed;
                    // Two intersecting lathe patterns. Band-limit lines at
                    // oblique angles instead of letting them shimmer.
                    float wave=p.y*1.34-.096*cos(7*p.x+1.3)-p.x*.42;
                    float filigree=pow(.5+.5*cos(wave*475.),4.)*(1-smoothstep(.003,.008,aa));
                    ink+=stain*filigree*.133*bell(wave-.185,.142);
                    float rings=pow(.5+.5*cos((radius-.002*sin(43*sweep))*908.),4.)*(1-smoothstep(.0015,.004,aa));
                    ink+=stain*.124*rings*bell(radius-.196,.061);
                    ink+=stain*(.17*band(diagonal,.015,aa)+.083*band(diagonal-.039,.007,aa)
                        +.26*band(diagonal-.058,.0023,aa));
                    ink+=metal*band(rim,.00048,aa)*.56;
                    ink+=metal*.25*band(p.y+.189,.00048,aa)*(1-smoothstep(.428,.43,abs(p.x)));
                    ink+=metal*.22*band(p.y-.177,.00052,aa)*(1-smoothstep(.428,.43,abs(p.x)));
                    float2 logo=(p-float2(-.336,-.232))*float2(5.58,22.1)+.5;
                    float4 mark=tex2D(_Mark,float2(logo.x,1-logo.y));
                    ink=lerp(ink,lerp(mark.rgb,white,.38),mark.a*step(max(abs(logo.x-.5),abs(logo.y-.5)),.499));
                    float tag=step(uv.x,.586)*step(.216,uv.y)*step(uv.y,.767);
                    float raised=mask.b;
                    float2 wr=emblem/.342+.5;
                    float4 wreath=tex2D(_Wreath,float2(wr.x,1-wr.y));
                    float laurel=wreath.a*step(max(abs(wr.x-.5),abs(wr.y-.5)),.497);
                    float radial=bell(sin(sweep+t*.34),.225);
                    // Chase the two laurel branches from the stem to the
                    // tips as the seal strikes. The foil remains legible
                    // after the short highlight has passed.
                    float branch=saturate(.49-2.96*emblem.y);
                    float burnish=1.23*smoothstep(1.45,2.27,t);
                    float etched=1.-smoothstep(burnish-.146,burnish+.016,branch);
                    float trail=bell(branch-burnish+.029,.093)*smoothstep(1.47,1.6,t);
                    float3 leaves=foil*(.40+.5*radial+.4*wreath.r+shine+trail*.86);
                    ink=lerp(ink,leaves,laurel*etched);
                    ink+=foil*trail*bell(radius-.132,.021)*.20;
                    float3 diffraction=spectrum(.45*spin+.75*diagonal+.39+.08*sin(12*sweep));
                    float relief=clamp(4*(ddy(raised)-ddx(raised)),-.31,.37);
                    float3 letter=metal+.052*grain+relief+(.076+.38*shine)*diffraction;
                    float edgeFlash=bell(a-scan+.031,.006);
                    float2 hot=emblem-float2(.116,-.126);
                    float glint=bell(scan-.315,.079)*smoothstep(2.3,2.7,t);
                    float rays=bell(hot.x+.4*hot.y,.0021)*bell(hot.y,.069)
                        +bell(hot.y-.4*hot.x,.0016)*bell(hot.x,.103);
                    letter+=foil*(.62*edgeFlash+.12*shine)*(.55+.45*cos(143*a));
                    ink+=foil*(rays+.16*bell(length(hot),.056))*glint;
                    letter*=.83+.24*cos(18*a+4*spin)+.24*shine;
                    ink=lerp(ink,letter,raised*curtain);
                    float3 foilType=lerp(white,metal,mask.g*.61);
                    float printed=saturate(mask.r+mask.g);
                    ink=lerp(ink,foilType,printed*lerp(1,appear,tag));
                    // Ten individually inlaid medal indicators match the
                    // candidate's actual results in chronological order.
                    float2 rail=float2((uv.x-.072)*20.,p.y-.111);
                    float idx=clamp(floor(rail.x),0.,9.);
                    float2 sub=float2((rail.x-idx-.5)*.05,rail.y);

                    float med=rankAt(idx);
                    float stamp=smoothstep(1.61+idx*.051,1.81+idx*.051,t);
                    float3 bronze=float3(.698,.287,.123);
                    float3 silver=float3(.63,.79,.94);
                    float3 gold=float3(.999,.661,.211);
                    float3 die=med>=3?gold:med>=2?silver:bronze;
                    float sd=box(sub+float2(sub.y*.36,0),float2(.0188,.0107),.0021);
                    float chamfer=band(sd,.0008,aa);
                    ink=lerp(ink,die*(.67+.36*bell(sub.y+.007,.005)+.6*shine)*stamp+.014,
                        smoothstep(-aa,aa,-sd));
                    ink+=.182*chamfer*metal;
                    float punch=bell(t-1.774-idx*.051,.067);
                    ink+=stamp*die*(.085*bell(length(sub),.038)*bell(t-1.89-idx*.05,.22)
                        +.85*bell(sd,.0027)*punch);
                    float bars=floor((p.x-.294)*38);
                    if(bars>=0&&bars<5){
                        float x=frac((p.x-.294)*38);
                        float frame=band(x-.5,.379,aa*34)*band(p.y+.231,.010,aa);
                        ink=lerp(ink,metal,bars<_Stand.x+1?frame:.245*frame);
                    }
                }
                ink+=stain*(.148*key+.047*reflection)+.012*key;
                ink+=foil*(.12*shine+.04*bell(a-scan-.042,.009));
                ink+=.83*metal*band(rim,.0018,aa)*bell(a-scan,.034);
                ink+=foil*.33*bell(rim,.0095)*bell(a-scan,.026);
                ink+=.54*fres*alloy;
                return half4(lerp(ink,alloy,edge),1);
            }
            ENDCG
        }
    }
}
