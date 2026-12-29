Shader "SimGT/Onboard monitor"
{
    SubShader {
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True"}
        Cull Off
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Data,_Data2;
            sampler2D _Numbers;
            struct v2f {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            v2f vert(float4 p:POSITION,float2 uv:TEXCOORD0){
                v2f o;o.p=UnityObjectToClipPos(p);o.uv=uv;return o;
            }
            float band(float v,float a,float b){
                float w=max(.00001,fwidth(v)*.534);
                return smoothstep(a-w,a+w,v)-smoothstep(b-w,b+w,v);
            }
            float digits(float2 p,float value){
                float key=min(2.,max(0.,floor(p.x)));
                float count=floor(value+.5);
                float d=key==0?100.:key==1?10.:1.;
                float id=fmod(floor(count/d),10.);
                float2 coords=float2((p.x-key+id)*.1,p.y);
                return tex2Dgrad(_Numbers,coords,ddx(p)*float2(.1,1.),ddy(p)*float2(.1,1.)).a*
                    band(p.x,0.,3.)*band(p.y,0.,1.)*step(d-.99,count+step(d,1.));
            }
            float3 scale(float2 uv,float level,float y,float3 active){
                float x=(uv.x-.298)*1.517;
                float base=band(uv.y,y-.059,y+.059)*band(x,0.,1.);
                float marks=band(frac(x*24.),.082,.958);
                marks=lerp(marks,.9,smoothstep(.014,.039,fwidth(x)));
                float amount=1.-smoothstep(level-.009,level+.009,x);
                return base*marks*lerp(float3(.023,.041,.058),active,amount);
            }
            half4 frag(v2f i):SV_Target{
                float2 p=i.uv;
                float3 col=float3(.004,.009,.023)+p.y*float3(.004,.012,.018);
                if(_Data2.w==66.){
                    // Only the open speed window is live on this dashboard.
                    // Preserve the printed icons on either side of the recess.
                    float2 window=(p-float2(.424,.602))/float2(.441,.354);
                    float2 speed=(window-float2(.042,.072))*float2(3.275,1.168);
                    speed.x+=.5*(2.-step(9.5,_Data.w)-step(99.5,_Data.w));
                    float glow=digits(speed,_Data.w)*lerp(.014,1.,_Data2.x);
                    return half4(float3(.003,.006,.008)+glow*float3(.481,1.08,.908),1.);
                }
                bool prototype=(_Data2.w>=60.&&_Data2.w<=62.);
                if((_Data2.w>=30.&&_Data2.w<=34.)||prototype){
                    float2 a=abs(p-.5);
                    float mask=band(a.x,-.1,.472)*band(a.y,-.1,.443);
                    float2 led=float2(frac((p.x-.066)*12.6728)-.5,(p.y-.832)*5.9);
                    float bar=band(p.x,.066,.934)*(1.-smoothstep(.285,.48,length(led)));
                    float slot=floor((p.x-.066)*12.6728);
                    float3 shade=slot<4?float3(.071,.962,.548):slot<8?float3(1.,.343,.018):float3(1.3,.026,.009);
                    shade=lerp(shade,float3(.27,.719,1.263),step(.958,_Data.z));
                    col+=lerp(float3(.026,.032,.043),shade,step(.54+.039*slot,_Data.z))*bar;
                    float2 g=(p-float2(.075,.192))*float2(4.31,1.907);
                    float gear=digits(g+float2(2.,0.),_Data2.y);
                    if(prototype&&_Data2.y==0.){
                        float stem=band(g.x,.13,.26)*band(g.y,.09,.92);
                        float loop=band(g.x,.22,.79)*(band(g.y,.81,.92)+band(g.y,.45,.56))+
                            band(g.x,.7,.83)*band(g.y,.5,.85);
                        float leg=band(g.x+g.y,.849,1.011)*band(g.y,.087,.48);
                        gear=saturate(stem+loop+leg);
                    }
                    col+=float3(1.04,.766,.102)*gear;
                    col+=float3(.103,.191,.223)*band(p.x,.349,.362)*band(p.y,.165,.695);
                    float2 s=(p-float2(.406,.259))*float2(5.8,2.52);
                    col+=float3(.861,.976,1.12)*digits(s,_Data.w);
                    col+=band(p.y,.119,.174)*band(p.x,.409,.921)*
                        lerp(float3(.039,.057,.075),_Data2.w==60.?float3(1.,.596,.091):float3(.043,.787,1.013),step(p.x,.409+.512*_Data.x));
                    return half4(lerp(float3(.012,.013,.017),col*lerp(.038,1.,_Data2.x),mask),1.);
                }
                if(_Data2.w==23.){
                    float3 cool=float3(.496,.857,1.012),ecru=float3(.914,.992,1.04);
                    float charge=saturate(_Data2.z);
                    float cyan=band(p.y,.938,.965)*band(p.x,.035,.965);
                    col+=cool*cyan;
                    float2 tach=(p-float2(.044,.272))*float2(4.629,1.86);
                    tach.x+=.5*(2.-step(9.5,_Data.w)-step(99.5,_Data.w));
                    col+=digits(tach,_Data.w)*ecru*1.24;
                    col+=digits((p-float2(.647,.437))*float2(12.36,3.86),charge*100)*cool;
                    float2 pct=(p-float2(.928,.555))*float2(2.12,1.);
                    float stroke=band(pct.y-1.92*pct.x,-.02,.02)*band(pct.y,-.079,.079);
                    float2 dotPos=float2(.031,-.052);
                    col+=cool*max(stroke,1.-smoothstep(.016,.031,min(length(pct-dotPos),length(pct+dotPos))));
                    float chargeBar=band(p.y,.064,.123)*band(p.x,.047,.947);
                    col+=chargeBar*lerp(float3(.02,.08,.085),float3(.18,.937,.643),step(p.x,.047+.9*charge));
                    float met=band(p.x,.049,.953)*band(p.y,.17,.217);
                    float e=clamp(_Data.x,-1.,1.);
                    float t=.317+.306*min(e,0.)+.632*max(e,0.);
                    col+=met*lerp(float3(.036,.043,.059),e>=0.?cool:float3(.218,.911,.572),
                        band(p.x,min(.317,t),max(.317,t)));
                    return half4(col*lerp(.105,1.,_Data2.x),1.);
                }
                if(_Data2.w==5){
                    float s=p.x<.5?-1.:1.;
                    float2 t=(p-float2(.5+.282*s,.593))*float2(1.774,1.);
                    float a=atan2(t.x,t.y+1e-7);
                    float r=length(t);
                    float active=s<0?_Data.y:_Data.x;
                    float sweep=(a+2.294)*.21795;
                    float arc=band(sweep,0.,1.);
                    float segment=band(r,.231,.278)*arc;
                    float sub=band(r,.19,.218)*arc*(.64+.36*cos(sweep*125.664));
                    col+=lerp(float3(.092,.116,.128),float3(.397,.74,.835),step(sweep,active))*segment;
                    col+=sub*.367;
                    col+=band(r,.271,.288)*band(sweep,.87,1.)*float3(1.,.036,.024);
                    float pointer=1.-smoothstep(.018,.11,abs(a+2.294-active*4.588));
                    col+=band(r,.025,.247)*pointer*float3(1.72,.047,.026);
                    col+=float3(.68,.739,.848)*(1.-smoothstep(.022,.048,r));
                    col+=digits((p-float2(.374,.608))*float2(12.,4.2),_Data.w)*float3(.86,.929,.993);
                    col+=scale(float2(p.x*.87+.125,p.y),_Data.z,.14,float3(.922,.937,.803));
                }else if(_Data2.w==3){
                    if(p.x<1.){
                        p.x=p.x*.76+.248;
                        col+=scale(p,_Data2.z,.686,float3(.815,.929,.978));
                        col+=scale(p,_Data.y,.212,float3(.998,.702,.109));
                        col+=float3(.176,.185,.184)*band(p.y,.47,.48);
                    }else{
                        p.x-=1.;
                        col+=digits((p-float2(.102,.425))*float2(3.74,2.18),_Data.w)*float3(1.,.98,.882);
                        col+=digits((p-float2(.206,.052))*float2(5.44,4.71),_Data2.y)*float3(1.,.657,.081);
                        col+=float3(.726,.073,.023)*band(p.y,.287,.299);
                    }
                }else{
                col+=float3(.015,.058,.118)*band(p.y,.606,.959)*band(p.x,.027,.973);
                col+=digits((p-float2(.452,.635))*float2(7.81,3.486),_Data.w)*float3(.756,.968,1.06);
                col+=scale(p,_Data.x,.465,float3(.073,.648,.952));
                col+=scale(p,_Data.y,.296,float3(.209,.92,.494));
                col+=scale(p,_Data.z,.129,lerp(float3(.847,.552,.145),float3(1.,.071,.013),step(.82,_Data.z)));
                col+=float3(1.29,.046,.019)*band(p.x,.893,.928)*band(p.y,.087,.171);
                }
                if(_Data2.x<.5)col*=.034;
                return half4(col,1.);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
