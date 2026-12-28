#ifndef SG_BRIGHT_METAL
#define SG_BRIGHT_METAL
// Keep the pigment (a user finish), a conductor's near-normal reflectance
// and the occlusion baked by the source artist as independent quantities.
// .x finish index, .y nominal half width, .z rear limit, .w forged wheel
float4 _BrightPart;
float metalLuma(float3 c){return dot(c,float3(.262,.678,.060));}
float wheelDetail(float profile,float fade){
    // Concentric tooling scratches. The high frequency tracks drop out
    // before they can alias in a moving or reflected view.
    float width=fwidth(profile);
    float a=1.-smoothstep(.00032,.00094,width);
    float b=1.-smoothstep(.0011,.0027,width);
    return fade*(.36*a*sin(profile*3268.)+.64*b*sin(profile*1021.));
}
struct Bright {
    float3 f;
    float3 base;
    float rough;
    float ao;
    float brush;
};
Bright resolveBright(float k,float3 p,float3 vertex,float3 tex,float3 tint,
                     float initialAO,float3 n,float3 r,float viewDistance){
    Bright a=(Bright)0;
    a.f=tint;a.base=0.;a.ao=initialAO;a.rough=.21;a.brush=0.;
    float energy=metalLuma(tint);
    float tone=metalLuma(vertex);
    float nearField=1.-smoothstep(4.,13.,viewDistance);
    if(k==9.||k==40.){
        // Plated trim has no flat diffuse wash. Preserve dark recesses and
        // gold badges. The rolled lip at the rear is exposed stainless.
        float3 chroma=clamp(tint/max(.018,energy),.07,1.48);
        float light=smoothstep(.008,.38,energy);
        float lip=k==40.?1.:(1.-smoothstep(.41,.575,p.y))*
            (1.-smoothstep(.153,.355,p.z-_BrightPart.z));
        float3 fresh=lerp(float3(.512,.534,.553),float3(.681,.704,.732),light);
        float stain=lip*(1.-smoothstep(.026,.39,energy));
        a.f=min(.934,fresh*chroma*lerp(.41,1.,smoothstep(.002,.12,energy)));
        a.f*=lerp(1.,float3(.763,.703,.623),stain);
        a.ao*=lerp(.092,1.,smoothstep(.001,.195,energy));
        a.rough=lerp(.336,.148,light)+lip*.034+stain*.088;
        a.brush=lip*.4;
    }else{
        float3 axle=normalize(mul((float3x3)unity_ObjectToWorld,float3(1.,0.,0.)));
        float front=abs(dot(n,axle)), radius=length(p.yz);
        float face=smoothstep(.34,.927,front);
        float grain=wheelDetail(radius,nearField);
        if(k==39.||k==31.){
            float active=smoothstep(.073,.112,radius);
            float outer=active*face;
            // Oxidised hubs, clean iron friction band, recessed air holes.
            float grainLine=(1.-smoothstep(.002,.005,fwidth(radius)))*
                (.037*sin(radius*557.)+.033*sin(radius*713.));
            a.f=lerp(float3(.191,.186,.183),float3(.472,.461,.443),outer)*
                (1.+outer*(.084*grain+grainLine));
            a.rough=lerp(.44,.308+.027*grain,outer);
            a.ao*=lerp(.125,.848,smoothstep(.008,.26,energy))*(.566+.434*face);
            a.brush=outer*.78;
        }else{
            float dim=max(_Alloy.r,max(_Alloy.g,_Alloy.b));
            float3 hue=_Alloy.rgb/max(.006,dim);
            float halfWidth=max(.062,_BrightPart.w>.5?.124:_BrightPart.y);
            float depth=1.-abs(p.x)/halfWidth;
            float recess=smoothstep(-.029,.873,depth);
            float side=dot(r,axle)*sign(p.x);
            float throat=(1.-smoothstep(-.596,.242,side));
            float pattern=lerp(.58,1.,smoothstep(.002,.071,metalLuma(tex)));
            float painted=_BrightPart.x==4.||_BrightPart.x==6.||_BrightPart.x==8.?1.:0.;
            float bright=_BrightPart.x==1.?.929:_BrightPart.x==2.?.356:
                _BrightPart.x==0.?.071:_BrightPart.x==5.?.338:_BrightPart.x==7.?.107:.722;
            // Cast five-spokes have visibly satin centres and a skim-cut lip.
            float satin=(_Model==36.&&_BrightPart.w<.5)?1.-smoothstep(.181,.205,radius):0.;
            bright*=1.-.318*satin;
            float3 aluminium=float3(.792,.817,.832);
            float3 f=aluminium*bright*lerp(1.,hue,.754);
            float polished=(_Model==37.&&_BrightPart.w<.5)?1.-smoothstep(.122,.154,radius):0.;
            float cut=(.77+.23*face)*smoothstep(.113,.185,radius);
            float rough=lerp(.309,.197,face)-.042*cut+recess*.067+.056*satin;
            float vignette=lerp(.319,1.,smoothstep(.004,.327,tone));
            a.ao*=vignette*pattern*(1.-.589*recess)*(1.-throat*(.51-.33*face));
            a.f=lerp(f,float3(.639,.652,.668),polished);
            a.rough=lerp(rough,.139,polished)+.014*grain*cut;
            a.brush=(1.-polished)*cut*(.823-.412*painted);
            // A coloured enamel/powder coat is a dielectric, unlike machined
            // aluminium or bronze. Its specular highlight stays neutral.
            a.base=painted*_Alloy.rgb*.683;
            a.f=lerp(a.f,.048,painted);
            a.rough=lerp(a.rough,.218+recess*.052,painted);
            // Finish applies to the rim only. Occlusion, the centre badge and
            // the independent materials of the disc, barrel hardware and tyre
            // survive a change of either wheel colour or manufacturing finish.
            float finish=_CoatTuning.w;
            if(finish>.5){
                float3 pigment=saturate(_Alloy.rgb);
                float3 metalColour=min(.894,aluminium*(.041+pigment*1.18));
                float surf=saturate(recess)*.056+(1.-face)*.042;
                if(finish<1.5){
                    a.base=.075*pigment;
                    a.f=metalColour*.83;
                    a.rough=.236+surf+.017*grain-.021*cut;
                    a.brush=.78*cut;
                }else if(finish<2.5){
                    a.base=.41*pigment;
                    a.f=.036+.285*metalColour;
                    a.rough=.386+surf+.009*grain;
                    a.brush=.21*cut;
                }else if(finish<3.5){
                    a.base=.72*pigment;
                    a.f=.032;
                    a.rough=.649+surf;
                    a.brush=0.;
                }else{
                    a.base=0.;
                    a.f=metalColour;
                    a.rough=.127+surf+.009*grain-.017*cut;
                    a.brush=.29*cut;
                }
            }
            // The G80's enamel centre is part of the supplied OEM rim,
            // separate from the alloy powder coat and its brushed lip.
            if(_Model==52.&&_BrightPart.w<.5&&radius<.033){
                float enamel=(1.-smoothstep(.029,.033,radius))*face;
                a.base=lerp(a.base,vertex*.83,enamel);
                a.f=lerp(a.f,float3(.048,.048,.048),enamel);
                a.rough=lerp(a.rough,.194,enamel);
                a.brush*=1.-enamel;
            }
        }
    }
    return a;
}
#endif
