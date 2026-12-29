Shader "SimGT/Atlas" {
    Properties { _MainTex ("Relief",2D)="white"{} _Detail ("Regional studies",2D)="black"{} _Eifel ("Eifel course contours",2D)="black"{} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment charts
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex,_Detail,_Eifel;
            float _Layout;
            float4 _Chart;      // longitude, latitude, scale in reference px per degree
            float4 _Print;      // width, height, detail fade and animation clock
            float4 _Sheet;      // detail centre, size and tile index
            float4 _Beacon;     // focus pixel position and strength, entrance
            float hash21(float2 p){
                float3 p3=frac(float3(p.xyx)*.1031);
                p3+=dot(p3,p3.yzx+33.33);
                return frac((p3.x+p3.y)*p3.z);
            }
            float grid(float2 pos,float2 scale,float pitch,float weight){
                float2 g=abs(frac(pos/pitch+.5)-.5)*pitch*scale;
                return 1-smoothstep(.0,weight,min(g.x,g.y));
            }
            half4 charts(v2f_img i):SV_Target{
                float2 screen=(float2(i.uv.x,1-i.uv.y)-.5)*_Print.xy;
                float2 locationPx=screen+float2(960,540);
                float2 p=_Chart.xy+screen*float2(1,-1)/_Chart.zw;
                float2 coords=p/float2(360,180)+.5;
                float4 geo=tex2D(_MainTex,coords);
                float2 tile=(p-_Sheet.xy)/_Sheet.z;
                float sharp=(1-smoothstep(.395,.49,max(abs(tile.x),abs(tile.y))))*_Print.z;
                float2 region=clamp(tile+.5,.003,.997)*float2(.5,1)+float2(_Sheet.w*.5,0);
                geo=lerp(geo,tex2D(_Detail,region),sharp*step(_Sheet.w,1.5));
                float edge=min(180-abs(p.x),88-abs(p.y));
                float land=smoothstep(.15,.88,geo.r);
                float relief=(geo.g-.494)*lerp(1.40,1.03,_Print.z);
                float shore=pow(max(.0,geo.b),1.5);
                float2 v=(locationPx-_Beacon.xy)/float2(347,292);
                float beam=exp2(-dot(v,v)*1.27)*_Beacon.z;
                float2 light=(locationPx-float2(964,290))/float2(1460,718);
                float sky=saturate(1.21-dot(light,light));
                float cloud=sin(p.x*.097+p.y*.063+.064*_Print.w)*.028+sin(p.y*.31-p.x*.14)*.019;
                // Ink and cool metallic relief under grazing light. The
                // amber flecks use populated places, no network tile service.
                float3 sea=lerp(float3(.018,.044,.091),float3(.061,.152,.236),sky+cloud);
                float3 rock=float3(.154,.267,.348)+float3(.066,.102,.136)*sky;
                rock+=relief*float3(.225,.262,.295);
                rock+=float3(.068,.122,.128)*beam;
                float3 colour=lerp(sea,rock,land);
                colour+=float3(.116,.246,.285)*shore*(.64+beam*.72);
                colour+=float3(.18,.232,.243)*4*land*(1-land);
                colour+=float3(.014,.041,.061)*beam;
                float night=geo.a*(.92+.08*sin(p.x*7+p.y*4+_Print.w*1.68));
                colour+=float3(1,.654,.238)*night*(.87+.19*beam);
                float major=lerp(grid(p,_Chart.zw,20,.91),grid(p,_Chart.zw,2,.89),_Print.z);
                float minor=lerp(grid(p,_Chart.zw,5,.65),grid(p,_Chart.zw,.5,.64),_Print.z);
                colour+=float3(.65,.86,1)*(.038*major+.013*minor)*(1-land*.5);
                if(_Sheet.w>1.5){
                    // Printed light on the local DGM hillshade, over a
                    // quiet 1-km grid. Highlight just the timed layout.
                    float2 e=tile*float2(.6363636,1);
                    float4 map=tex2D(_Eifel,saturate(e+.5));
                    float k=smoothstep(340,4420,_Chart.z);
                    float frame=1-smoothstep(.406,.5,max(abs(e.x),abs(e.y)));
                    float3 reliefColour=float3(.125,.213,.285)+sky*.029+.051*beam;
                    reliefColour+=float3(.118,.205,.216)*(map.a-.49)*frame;
                    reliefColour+=.041*grid(e,float2(772,772),.1,.9);
                    float all=max(max(map.r,map.g),map.b);
                    float active=_Layout<.5?map.r:_Layout<1.5?map.g:map.b;
                    float road=smoothstep(.53,.79,active);
                    reliefColour=lerp(reliefColour,float3(.49,.61,.69),.7*smoothstep(.56,.85,all));
                    reliefColour=lerp(reliefColour,float3(.063,.1,.153),.66*smoothstep(.29,.58,active));
                    reliefColour=lerp(reliefColour,float3(.99,.945,.801),road);
                    colour=lerp(colour,reliefColour,k);
                }
                // Soft vignette and fine dither keep dark screens smooth.
                float fade=smoothstep(0,12,edge);
                float2 q=screen/float2(1260,827);
                colour=lerp(sea*.25,colour,fade)*(1-.245*saturate(dot(q,q)));
                colour*=1-.47*smoothstep(323,546,abs(screen.y));
                colour+=.009*(hash21(floor(i.uv*_ScreenParams.xy))-.5);
                return half4(GammaToLinearSpace(saturate(colour))*_Beacon.w,1);
            }
            ENDCG
        }
    }
}
