Shader "SimGT/Overture" {
    Properties { _Stamp ("Projected shadow", 2D)="black" {} }
    SubShader {
        Cull Off Blend Off
        CGINCLUDE
        #include "UnityCG.cginc"
        // Positions are in the source stage's frame, metres, Z up. The arm
        // and light cards use the same right-handed frame as the Blender rig.
        float4x4 _Motion[9];
        float4 _ArmX,_ArmY,_ArmZ,_Eye,_Curve,_Beam;
        sampler2D _Stamp;
        struct StageVertex {
            float4 p:POSITION;
            float3 n:NORMAL;
            float4 beacon:COLOR;
            float2 what:TEXCOORD0;
        };
        struct Pixel {
            float4 p:SV_POSITION;
            float3 relative:TEXCOORD0;
            float4 direction:TEXCOORD1;
            float4 access:TEXCOORD2;
        };
        struct MaskPixel { float4 p:SV_POSITION; };
        struct RoadPixel { float4 p:SV_POSITION; float2 q:TEXCOORD0; };

        float4 projectStage(float3 p) {
            float3 q=p-_Eye.xyz;
            float2 uv=float2(dot(q,_ArmX.xyz),dot(q,_ArmY.xyz))*float2(5.83333333,10.37037037);
            float w=-dot(q,_ArmZ.xyz);
            #if UNITY_UV_STARTS_AT_TOP
                uv.y=-uv.y;
            #endif
            #if defined(UNITY_REVERSED_Z)
                return float4(uv,.35,w);
            #else
                return float4(uv,w-.35,w);
            #endif
        }
        float2 inRoom(float2 a){
            return a*_Curve.x+float2(-a.y,a.x)*_Curve.y;
        }
        float2 onFloor(float3 pos) {
            float2 flat=pos.xy-pos.z*_Beam.xy/_Beam.z;
            return (flat-float2(.581,-.427))*float2(.1875,.1351)+.5;
        }
        MaskPixel foot(StageVertex v) {
            MaskPixel o;
            int part=(int)round(v.what.y*16);
            float3 q=mul(_Motion[part],v.p).xyz;
            float2 t=onFloor(q)*2.-1.;
            #if UNITY_UV_STARTS_AT_TOP
                t.y=-t.y;
            #endif
            o.p=float4(t,0,1);
            return o;
        }
        half4 silhouette(MaskPixel v):SV_Target { return half4(1,1,1,1); }
        RoadPixel apron(StageVertex v) {
            RoadPixel o;
            o.q=v.p.xz*42;
            o.p=projectStage(float3(o.q,-.003));
            return o;
        }
        float hashGrain(float2 p){
            float3 q=frac(p.xyx*float3(.1171,.1438,.1927));
            q+=dot(q,q.yzx+21.77);
            return frac((q.x+q.y)*q.z);
        }
        float brushed(float2 p){
            float2 cell=floor(p),f=frac(p);
            f=f*f*(3.-2.*f);
            return lerp(lerp(hashGrain(cell),hashGrain(cell+float2(1,0)),f.x),
                lerp(hashGrain(cell+float2(0,1)),hashGrain(cell+1.),f.x),f.y)-.5;
        }
        half4 paving(RoadPixel i):SV_Target {
            float2 w=inRoom(i.q)+_Curve.zw;
            float kerb=w.x+1.32+.103*w.y*w.y;
            float footprint=max(fwidth(kerb),.00065);
            float edge=smoothstep(-footprint*.59,footprint*.59,kerb);
            float stripe=1.-smoothstep(.027-footprint*.64,.027+footprint*.64,abs(kerb-.162));
            float2 field=w-float2(1.62,1.77);
            float falloff=exp2(-dot(field,field)*.079);
            float hot=exp2(-dot(field,field)*.34);
            float2 fibre=w*float2(59,3.7);
            float grain=.65*brushed(fibre)+.35*brushed(fibre*2.15);
            float3 blue=lerp(float3(.00163,.01234,.0963),float3(.0147,.047,.326),falloff)+hot*float3(.002,.003,.009);
            float3 navy=lerp(float3(.0017,.00265,.0146),float3(.0068,.0129,.041),falloff);
            float3 rgb=lerp(navy,blue,edge);
            rgb=lerp(rgb,lerp(float3(.056,.133,.545),float3(.199,.344,.928),falloff),stripe);
            rgb*=1.+grain*lerp(.049,.146,edge);
            // Actual projected silhouette plus the soft contact field below the floorpan.
            float2 tex=onFloor(float3(i.q,0));
            float shade=tex2Dlod(_Stamp,float4(tex,0,2.61)).r;
            float2 d=max(abs(i.q+float2(0,.01))-float2(.749,1.896),0.);
            float ao=exp2(-dot(d,d)*8.4);
            rgb*=lerp(1.,float3(.377,.418,.534),shade)*(1.-ao*.72);
            return half4(rgb,1);
        }
        Pixel vehicle(StageVertex v){
            Pixel o;
            int part=(int)round(v.what.y*16);
            float4x4 pose=_Motion[part];
            o.relative=mul(pose,v.p).xyz;
            o.p=projectStage(o.relative);
            o.direction=float4(mul((float3x3)pose,v.n),round(v.what.x*16));
            o.access=v.beacon;
            return o;
        }
        float form(float2 p,float2 halfSize,float soft){
            float2 a=1.-smoothstep(max(halfSize-.26*soft,0.),halfSize+soft,abs(p));
            return a.x*a.y;
        }
        float reflectedCard(float3 source,float3 ray,float3 centre,float2 dim,float softness){
            float distance=(centre.z-source.z)/max(.022,ray.z);
            float2 arm=source.xy+ray.xy*distance-centre.xy;
            float2 q=float2(.89100652*arm.x-.4539905*arm.y,.4539905*arm.x+.89100652*arm.y);
            // Blurring a narrow strip spreads the same energy over more area.
            // Keep a reflection on a broad panel without hard white facets.
            return form(q,dim*.5,softness)*dim.x/(dim.x+.93*softness);
        }
        float3 displayCurve(float3 c){
            c=max(.0,c*.7371);
            float nearBlack=min(c.r,min(c.g,c.b));
            c-=nearBlack<.08?nearBlack-6.25*nearBlack*nearBlack:.04;
            float peak=max(c.r,max(c.g,c.b));
            float white=1.-.0576/max(.24,peak-.52);
            float3 roll=c*(white/max(peak,.0001));
            return lerp(c,lerp(roll,white.xxx,1.-1./(1.+.19*max(0.,peak-white))),step(.76,peak));
        }
        half4 finish(Pixel i):SV_Target {
            float kind=round(i.direction.w);
            float3 n=normalize(i.direction.xyz);
            float3 v=normalize(_Eye.xyz-i.relative);
            n=dot(n,v)<0.?-n:n;
            float3 r=reflect(-v,n);
            float3 q=float3(inRoom(i.relative.xy)+_Curve.zw,i.relative.z);
            float3 ray=float3(inRoom(r.xy),r.z);
            float3 nn=float3(inRoom(n.xy),n.z);
            float incidence=saturate(dot(n,v));
            float fres=pow(1.-incidence,4.5);
            float ao=saturate(i.access.r);
            float key=lerp(lerp(i.access.g,i.access.b,saturate(_Beam.w*2.)),
                           i.access.a,saturate(2.*_Beam.w-1.));
            float rough=kind==1.? .301:kind==4.||kind==5.? .143:kind==9.? .493:.263;
            float blur=.063+rough*rough*3.06+min(.84,length(fwidth(ray))*.774);
            float3 cards=float3(.141,.235,.478)*(.38+.62*max(0.,ray.z));
            float a=reflectedCard(q,ray,float3(-2,1,5.5),float2(1.05,10),blur);
            float b=reflectedCard(q,ray,float3(-.8,4,5.9),float2(.158,7),blur*.52);
            float c=reflectedCard(q,ray,float3(2.7,-.4,4.3),float2(.13,9),blur*.49);
            float d=reflectedCard(q,ray,float3(3.6,3,4.3),float2(.3,9),blur);
            float cut=reflectedCard(q,ray,float3(.9,1.4,5.3),float2(.7,8),blur);
            cards=lerp(cards,float3(.99,1.15,1.4),a);
            cards+=b*float3(2.18,2.76,3.94)+c*float3(1.57,2.03,3.62)+d*float3(.169,.376,.872);
            cards*=1.-cut*.94;
            float seam=reflectedCard(q,ray,float3(1.4,1.8,4),float2(.48,9),blur*1.72);
            float ylight=reflectedCard(q,ray,float3(.25,3,1.9),float2(4.1,.36),blur*1.35);
            cards+=seam*float3(.211,.713,2.78)+ylight*float3(1.53,1.87,2.28);
            cards=lerp(float3(.016,.041,.127),cards,smoothstep(-.19,.09,ray.z));
            float3 L=normalize(float3(-5,3,3.3));
            float hit=saturate(dot(nn,L))*key;
            float3 fill=normalize(float3(3.,1.3,3.6)-q);
            float3 light=float3(.119,.149,.231)*(.47+.53*saturate(n.z))+
                        float3(1.17,1.051,.964)*hit+float3(.102,.183,.385)*saturate(dot(nn,fill));
            light+=float3(.229,.261,.325)*saturate(dot(nn,normalize(float3(-3.3,3.4,6.)-q)));
            float sparkle=pow(saturate(dot(ray,L)),min(304.,4.18/(rough*rough)))*key;
            float3 pigment=kind==1.?float3(.726,.777,.881):
                           kind==2.?float3(.947,.024,.011):
                           kind==3.?float3(.011,.014,.023):
                           kind==4.?float3(.002,.005,.013):
                           kind==5.?float3(.01,.02,.039):
                           kind==7.?float3(.487,.003,.015):
                           kind==8.?float3(.143,.161,.164):float3(.016,.02,.029);
            float3 rgb=(light*pigment+cards*(.014+.49*pigment))*(.34+.66*ao);
            float coat=kind==1.? .159:kind==2.||kind==3.? .073:kind==4.||kind==5.? .141:kind==9.? .008:.021;
            rgb+=cards*(coat+fres*(kind==9.? .045:.703))*ao;
            rgb+=float3(4.4,3.97,3.59)*sparkle*ao;
            if(kind==6.)rgb+=float3(.561,.69,.958);
            if(kind==9.)rgb*=.54;
            if(kind==5.)rgb+=float3(.001,.003,.01);
            return half4(displayCurve(rgb),1);
        }
        ENDCG
        Pass {
            ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex foot
            #pragma fragment silhouette
            ENDCG
        }
        Pass {
            ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex apron
            #pragma fragment paving
            ENDCG
        }
        Pass {
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vehicle
            #pragma fragment finish
            ENDCG
        }
    }
}
