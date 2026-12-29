Shader "SimGT/Cutouts"
{
    Properties
    {
        _MainTex("Atlas",2D)="white"{}
        _Kind("Atlas layout",Float)=0
        _Cutoff("Clip",Float)=.446
    }
    SubShader
    {
        Tags{"Queue"="AlphaTest" "RenderType"="TransparentCutout" "DisableBatching"="True"}
        Cull Off
        AlphaToMask On
        CGINCLUDE
        #include "SimLight.cginc"
        #include "Fixtures.cginc"
        #include "Canopy.cginc"
        sampler2D _MainTex;
        float _Kind,_Cutoff;
        struct app {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float4 color:COLOR;};
        float4 wave(app v){
            float4 q=v.vertex;
            if(_Kind<2){
                float w=sin(q.x*.411+q.z*.329+_RaceClock*1.394)*cos(q.y*.17+_RaceClock*.739);
                float extent=_Kind==0?2.07*max(0,v.uv.y-.53):max(0.,v.color.a-.06);
                float flutter=sin(_RaceClock*4.21+dot(q.xyz,float3(.93,1.27,.419)));
                q.xz+=float2(.974,-.287)*(w*extent*.102+flutter*extent*extent*.028);
            }
            return q;
        }
        void orientCrown(inout app v){
            float4 pivot=v.vertex;
            v.vertex=wave(v);
            if(_Kind>=.5||v.normal.y>=-1.)return;
            float2 axis=v.normal.xz;
            float size=-v.normal.y;
            // The main camera's ortho flag can survive into directional
            // shadow passes. The active clip matrix is unambiguous.
            float3 ray=abs(UNITY_MATRIX_P[3][3])>.5?UNITY_MATRIX_V[2].xyz:
                         _WorldSpaceCameraPos-mul(unity_ObjectToWorld,pivot).xyz;
            // No angular bins or thresholds. A replay, the planar pass
            // and a sun caster use the same stem with their own projection.
            float2 toward=normalize(ray.xz+axis*.000001);
            float2 side=float2(-toward.y,toward.x);
            float lean=dot(axis,side);
            float x=step(.5,frac(4.*v.uv.x))-.5,h=step(.751,v.uv.y);
            float relief=0.,tilt=0.,stem=0.,up=1.;
            if(v.color.a<.9){
                // At road level the base stays planted. Lift the crown
                // normal as the observer rises, keeping its roof visible
                // even when the line of sight crosses the tree from above.
                float elevation=saturate(ray.y*rsqrt(max(.00001,dot(ray,ray))));
                tilt=.702*smoothstep(.06,.987,elevation);
                up=sqrt(1.-tilt*tilt);
                stem=.40*smoothstep(.34,.94,elevation);
                if(v.color.a<.2){
                    // The two interior vertices are ahead of the rim.
                    // Project the original axis into the eye to retain
                    // asymmetry and parallax when orbiting the trunk.
                    x=(frac(4.*v.uv.x)-.5)/.9968;
                    h=(v.uv.y-.502)/.497;
                    float sigma=dot(axis,toward);
                    relief=.162+.067*sigma*sigma+.25*lean*x;
                    x+=relief*.213*lean*sigma;
                }
            }
            float depth=relief*up-tilt*(h-stem);
            v.vertex.xz+=size*(side*(x*(.91+.101*lean*lean))+axis*(.028*h)+toward*depth);
            v.vertex.y+=size*(h*up+relief*tilt-.5);
            v.normal=float3(toward.x*up,tilt,toward.y*up);
        }
        ENDCG
        Pass
        {
            Tags{"LightMode"="ForwardBase"}
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            struct vf {
                float4 pos:SV_POSITION;
                float3 color:TEXCOORD0;
                float3 world:TEXCOORD1;
                float2 uv:TEXCOORD2;
                SHADOW_COORDS(3)
                float4 cluster:TEXCOORD4;
            };
            vf vert(app v){
                vf o;
                orientCrown(v);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.color=GammaToLinearSpace(v.color.rgb);
                o.uv=v.uv;
                o.cluster=float4(UnityObjectToWorldNormal(v.normal),v.color.a);
                if(_Kind<2.){
                    o.color=(o.color*.806+.116)*_LeafTints.rgb;
                    if(_Kind<.5){
                        float3 crown=canopyAddress(v.uv,v.color.rgb);
                        o.uv=crown.xy;
                        o.cluster.w=crown.z;
                    }else{
                        o.uv=twigAddress(v.uv,v.color.a);
                        o.color*=_LeafTints.w;
                    }
                }
                TRANSFER_SHADOW(o)
                return o;
            }
            half4 frag(vf i):SV_Target{
                float3 v=_WorldSpaceCameraPos-i.world;
                float dis=length(v);v/=max(.001,dis);
                float4 tex=tex2D(_MainTex,i.uv);
                float3 normal=normalize(i.cluster.xyz);
                float alpha;
                if(_Kind<2.){
                    // BC7 + colour dilation causes the smallest mips to pick
                    // up more energy from bright outer leaves than the near
                    // crop. Calibrated with the on-device canopy meter.
                    float ratio=512.*fwidth(i.uv.y);
                    float lost=_Kind<.5?saturate((ratio-1.)/(ratio+4.)):0.;
                    alpha=leafCoverage(tex.a,tex.g,i.uv,abs(dot(normal,v)),_Cutoff-.057*lost,0.);
                    tex.rgb*=1.-.145*lost;
                }
                else{
                    alpha=saturate((tex.a-_Cutoff)/max(.087,fwidth(tex.a))+.56);
                    clip(alpha-.07);
                }
                float shadow=SHADOW_ATTENUATION(i);
                float3 albedo=tex.rgb*i.color;
                OutdoorLight site=exterior(i.world,float3(0,1,0),dis,shadow,.17);
                float3 c=_Kind<2.?canopyLight(tex.rgb,i.color,normal,v,i.uv,i.cluster.w,_Kind,site)
                    :albedo*(.66*_SkyEnergy.rgb*site.indirect+_SunEnergy.rgb*(.111+.601*site.shade))*1.058;
                if(_VenuePower>.001&&dis<123.)c+=albedo*.267*circuitFlux(i.world).x*_VenuePower;
                return half4(fogged(c,v,dis),_EnvPass>.5?1.-rcp(max(1.,dis)):alpha);
            }
            ENDCG
        }
        Pass
        {
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On
            AlphaToMask Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            struct outV { V2F_SHADOW_CASTER;float2 uv:TEXCOORD1;float3 normal:TEXCOORD2;float3 view:TEXCOORD3;};
            outV vertShadow(app v) {
                outV o;orientCrown(v);
                o.uv=_Kind<.5?canopyAddress(v.uv,v.color.rgb).xy:_Kind<1.5?twigAddress(v.uv,v.color.a):v.uv;
                o.view=WorldSpaceViewDir(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 fragShadow(outV i):SV_Target {
                float3 view=abs(UNITY_MATRIX_P[3][3])>.5?UNITY_MATRIX_V[2].xyz:normalize(i.view);
                float4 tex=tex2D(_MainTex,i.uv);
                if(_Kind<2.){
                    float ratio=512.*fwidth(i.uv.y);
                    float lost=_Kind<.5?saturate((ratio-1.)/(ratio+4.)):0.;
                    leafCoverage(tex.a,tex.g,i.uv,abs(dot(view,normalize(i.normal))),_Cutoff-.057*lost,1.);
                }
                else clip(tex.a-_Cutoff);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
