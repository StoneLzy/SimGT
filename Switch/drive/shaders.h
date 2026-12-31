#pragma once
namespace shader {
static const char *screen = R"glsl(
out vec2 uv;
void main(){
    vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    uv=p;
    gl_Position=vec4(p*2.-1.,1.,1.);
})glsl";

static const char *common = R"glsl(
uniform sampler2D skyMap;
uniform vec3 eye;
uniform vec3 sun;
vec3 environment(vec3 dir, float lod){
    vec2 t=vec2(atan(dir.x,dir.z)*.15915494+.5,acos(clamp(dir.y,-1.,1.))*.31830989);
    vec4 data=textureLod(skyMap,t,lod);
    return data.rgb*(data.a*12.);
}
vec3 film(vec3 c){
    c=max(c,vec3(0.));
    vec3 color=(c*(2.51*c+.03))/(c*(2.43*c+.59)+.14);
    return sqrt(clamp(color,0.,1.));
}
)glsl";

static const char *sky = R"glsl(
uniform mat4 invVP;
in vec2 uv;
out vec4 color;
void main(){
    vec4 p=invVP*vec4(uv*2.-1.,1.,1.);
    vec3 dir=normalize(p.xyz/p.w-eye);
#ifdef WEATHER_VIEW
    color=vec4(film(skyAt(dir)),1.);
#else
    float h=clamp(dir.y,0.,1.);
    vec3 sky=environment(dir,0.)*mix(vec3(1.07,1.05,1.),vec3(.61,.85,1.18),sqrt(h));
    float d=max(0.,dot(dir,sun));
    sky+=vec3(1.,.77,.54)*(.3*pow(d,10.)+3.4*pow(d,450.));
    color=vec4(film(mix(vec3(.65,.71,.75),sky,smoothstep(-.06,.16,h))),1.);
#endif
})glsl";

static const char *geometry = R"glsl(
layout(location=0) in vec3 pos;
layout(location=1) in vec3 normal;
layout(location=2) in vec4 tint;
layout(location=3) in vec2 uv;
layout(location=4) in float id;
uniform mat4 VP,model,sunVP;
uniform vec3 eye;
out vec3 world,N,vcolor,localP,panelNormal;
out vec2 tex;
out vec3 projected;
flat out int material;
#ifdef NX_COACH_PANEL
// Exact CoachPanel.cginc displacement + Jacobian normals. Wheel-space
// vertices and stock bodies bypass this calculation entirely.
uniform vec4 fender,tub;uniform int coach;
vec2 coachShift(vec3 p){
    bool front=p.z>=0.;float radius=front?tub.x:tub.y;
    float dz=(abs(p.z)-fender.z)/radius,dy=(p.y-radius)/radius;
    float flank=smoothstep(.56,.945,abs(p.x)/fender.w);
    float cut=smoothstep(-.98,-.5,dy)*(1.-smoothstep(1.07,1.96,dy));
    float d=sqrt(dz*dz+max(0.,dy)*max(0.,dy));
    float skirt=smoothstep(-.96,-.51,dy)*(1.-smoothstep(-.41,.09,dy))*(1.-smoothstep(1.31,1.82,dz));
    float crown=1.-smoothstep(1.08,1.89,d),shoulder=1.-smoothstep(1.61,2.19,abs(dz)),fold=1.-smoothstep(1.075,1.245,d);
    float amount=front?fender.x:fender.y;
    float body=mix(.805*crown+.195*shoulder,.508*crown+.37*shoulder+.122*fold,clamp(amount*20.,0.,1.));
    float outer=amount*flank*max(cut*body,skirt*.34);
    float lip=front?tub.z:tub.w;
    float clearance=lip*flank*max(0.,min(1.,1.5*dy))*(1.-smoothstep(1.09,1.78,d));
    return vec2(sign(p.x)*outer,clearance);
}
#endif
void main(){
#ifdef STATIC_TRACK
    vec4 p=vec4(pos,1.);
    N=normal;
#else
    vec3 vertex=pos,nn=normal;
#ifdef NX_COACH_PANEL
    if(coach!=0&&fender.x+tub.z+tub.w>0.&&abs(pos.x)>.55*fender.w){
        vec2 shift=coachShift(pos),dx=(coachShift(pos+vec3(.001,0,0))-shift)*1000.,dy=(coachShift(pos+vec3(0,.001,0))-shift)*1000.,dz=(coachShift(pos+vec3(0,0,.001))-shift)*1000.;
        vec3 x=vec3(1.+dx.x,dx.y,0),y=vec3(dy.x,1.+dy.y,0),z=vec3(dz,1.);
        nn=normalize(cross(y,z)*normal.x+cross(z,x)*normal.y+cross(x,y)*normal.z);vertex.xy+=shift;
    }
#endif
    vec4 p=model*vec4(vertex,1.);N=mat3(model)*nn;
#endif
    world=p.xyz;localP=pos;panelNormal=normal;
    tex=uv;
    material=int(id+.5);
    vcolor=tint.rgb*tint.rgb;
    projected=(sunVP*p).xyz*.5+.5;
    gl_Position=VP*p;
})glsl";

static const char *depth = R"glsl(
layout(location=0) in vec3 pos;
uniform mat4 sunVP;
void main(){ gl_Position=sunVP*vec4(pos,1.); }
)glsl";
static const char *depthFrag = R"glsl(void main(){})glsl";

static const char *varyings = R"glsl(
in vec3 world,N,vcolor,localP,panelNormal;
in vec2 tex;
in vec3 projected;
flat in int material;
out vec4 color;
uniform sampler2DShadow shadows;
float visibility(){
    if(any(lessThan(projected.xy,vec2(0.)))||any(greaterThan(projected.xy,vec2(1.))))return 1.;
    float lit=texture(shadows,vec3(projected.xy,projected.z-.00022));
#ifdef WEATHER_VIEW
    float factor=(1.-smoothstep(.62,.976,cloudDeck))*(1.-.41*night);
    return mix(1.,lit,mix(.977,.46,cloudDeck)*factor);
#else
    return lit;
#endif
}
)glsl";

// Pack groups 11 (vegetation and spectators) and 12 (unfiltered wire)
// have no asphalt, vehicle contact or surface-gradient calculations.
static const char *cutout = R"glsl(
uniform sampler2DArray surfaces;
void main(){
    vec3 c=vcolor;
    if(material==8){
        vec2 gap=abs(fract(tex*vec2(11.,12.))-.5);
        if(min(gap.x,gap.y)>.041 || length(world-eye)>52.)discard;
        c*=.56;
    } else {
        vec4 leaf=texture(surfaces,vec3(tex,float(material-1)));
        if(leaf.a<.42)discard;
        c*=leaf.rgb*leaf.rgb;
    }
    vec3 n=normalize(N);
    float light=material==8 ? max(0.,dot(n,sun)) : .54+.16*abs(dot(n,sun));
    float indirect=material==8 ? .24+.15*n.y : .29;
    float shade=visibility();
#ifdef WEATHER_VIEW
    vec3 lit=c*(indirect*skyLight+light*shade*directLight);
#else
    vec3 lit=c*(indirect*vec3(.84,.97,1.2)+light*shade*vec3(1.02,.95,.81));
#endif
    float dist=length(world-eye);
#ifdef WEATHER_VIEW
    color=vec4(film(mix(lit,horizon,rainFog(dist))),1.);
#else
    float fog=1.-exp(-.000007*dist*dist);
    color=vec4(film(mix(lit,vec3(.59,.67,.76),fog)),1.);
#endif
})glsl";

static const char *ground = R"glsl(
uniform sampler2DArray surfaces;
uniform vec3 car;
uniform vec2 forward;
uniform int rivals;
uniform vec4 footprint[7];
uniform vec3 pixelX,pixelY;
#ifdef NX_STAFF
uniform float staffMagnify;
#endif
// Original CityFacade.cginc's structural window bounds, family tags,
// screen-space integral and measured roof/window locations. Light-weight
// facade shading omits the desktop ray-marched room interiors and probes.
float bayCoverage(vec2 p,vec2 b,vec2 width){
    vec2 d=clamp((b-abs(p))/width+.5,0.,1.);return d.x*d.y;
}
float roomKey(vec2 p){
    vec3 a=fract(p.xyx*vec3(.1031,.1030,.0973));
    a+=dot(a,a.yzx+33.33);return fract((a.x+a.y)*a.z);
}
vec3 cityFacadeLite(inout vec3 colour,vec2 bay,vec3 n,vec3 view,float power){
    bool curtain=material==15;
    float family=floor(bay.y/128.);
    bay.y-=family*128.+(family>.5?2.:0.);
    vec2 coord=fract(bay)-.5,stepXY=max(vec2(.0004),fwidth(bay)),grid=floor(bay);
    float seed=floor(.5+dot(colour,vec3(211.21,426.17,127.33)))+53.*family;
    float tenancy=roomKey(vec2(seed+1.,.425));
    bool house=family==5.||family==8.,depot=family==6.;
    vec2 room=curtain?vec2(.462,.387):vec2(.372,.295);
    if(family==2.)room=vec2(.362,.416);
    if(family==3.)room=vec2(.471,.246);
    if(family==4.)room=vec2(.296,.317);
    if(house)room=family==8.?vec2(.253,.263):vec2(.352,.345);
    if(depot)room=vec2(.429,.197);
    if(family==7.)room=vec2(.412,.342);
    room+=(tenancy-.5)*vec2(.022,.051);
    vec2 bevel=min(vec2(.499),room+vec2(.019,.041)),trim=min(vec2(.5),room+vec2(.032,.061));
    float window=bayCoverage(coord,room,stepXY),border=bayCoverage(coord,bevel,stepXY)-window;
    float frame=bayCoverage(coord,trim,stepXY)-window-border;
    float farGate=smoothstep(.35,1.318,max(stepXY.x,stepXY.y));
    float stock=4.*room.x*room.y,trimStock=4.*bevel.x*bevel.y;
    window=mix(window,stock,farGate);border=mix(border,trimStock-stock,farGate);
    frame=mix(frame,4.*trim.x*trim.y-trimStock,farGate);
    float lit=roomKey(grid+seed),block=roomKey(vec2(floor((grid.x+2.)/floor(2.+3.*tenancy)),grid.y)+seed);
    float floorKey=roomKey(vec2(grid.y+seed,seed+.155));
    float mullion=bayCoverage(coord,vec2(house?.021:.013,room.y),stepXY);
    float transom=bayCoverage(coord-vec2(0.,.48*room.y),vec2(room.x,.014),stepXY);
    float divider=max(mullion*(curtain?.193:(family==3.?.06:.772)),transom*((family==4.||family==7.)?.84:depot?.59:0.));
    float glass=window*(1.-divider*(1.-farGate));
    float nv=clamp(dot(n,view),0.,1.),edge=pow(1.-nv,4.);
    vec3 tint=curtain?vec3(.573,.734,.846):vec3(.566,.634,.701);
    vec3 reflected=clamp(environment(reflect(-view,n),2.14+1.72*farGate),vec3(0.),vec3(1.5));
    vec3 emission=glass*reflected*tint*(.12+.36*edge)*(.86+.14*lit)*(1.-.84*power);
    float occ=smoothstep(.392,.68,.481*block+.197*floorKey+.322*lit-(curtain?.006:.021));
    vec3 roomLight=mix(vec3(.743,.984,1.154),vec3(1.349,.852,.524),smoothstep(.447,.753,.45*floorKey+.35*block+.20*lit));
    emission+=power*glass*roomLight*(.05+.15*occ)*(.7+.3*block)*(1.-.49*edge);
    vec3 backing=colour*.96;
    colour=mix(backing,mix(vec3(.018,.023,.028),colour*(curtain?.39:.214),.49),window);
    colour=mix(colour,backing*.697,divider*window*(1.-farGate));
    colour=mix(colour,vec3(.064,.071,.079),border)+.063*frame;
    return emission;
}
// Match World.shader's world-metre rotation and pitch for asphalt aggregate.
// tex.y is the packed longitudinal station. After 2 km successive metres
// can round to the same half float and must not set the grain's pitch.
vec2 roadGrain(vec2 p){return (p.x*vec2(.69,.724)+p.y*vec2(-.724,.69))*.236;}
void main(){
    vec3 n=dot(N,N)>1.e-8?normalize(N):vec3(0.,1.,0.);
    // Desktop World.shader is two sided and orients the normal to the lens.
    if(dot(n,eye-world)<-.002)n=-n;
    float light=max(0.,dot(n,sun));
    float shade=visibility();
    vec3 c=vcolor;
    float indirect=.24+.15*n.y;
    vec3 delta=world-eye;
    float dist=length(delta);
#ifdef NX_STAFF
    // Same screen-height threshold as SGSTAFF. Keep the discard entirely
    // out of the ordinary asphalt / opaque pass.
    float visible=smoothstep(.0049,.0102,.895*staffMagnify/max(dist,.01));
    float threshold=fract(52.982*fract(dot(floor(gl_FragCoord.xy),vec2(.06711056,.00583715))));
    if(visible<=threshold)discard;
#endif
    vec3 emission=vec3(0.);
#ifdef WEATHER_VIEW
    float power=weather[7].x;
#else
    float power=0.;
#endif
    if(material>=1 && material<=4){
        vec2 st=world.xz*.19;
#ifdef NX_GRAIN_REFERENCE
        if(material==1)st=tex*vec2(.18,.15);
#else
        if(material==1)st=roadGrain(world.xz);
#endif
        // Project one pixel in each direction onto the tangent plane.
        // Implicit quad gradients at thin triangle edges can depend on which
        // helper fragments survive early depth testing. Both culling paths
        // use the same footprint, even for small distant strips of grass.
        float incidence=dot(n,delta);
        vec3 ray=delta*(sign(incidence)/max(abs(incidence),.001));
        vec2 dx=(pixelX-ray*dot(pixelX,n)).xz/gl_FragCoord.w;
        vec2 dy=(pixelY-ray*dot(pixelY,n)).xz/gl_FragCoord.w;
#ifdef NX_GRAIN_REFERENCE
        vec2 sx=dx*(material==1?.165:.19),sy=dy*(material==1?.165:.19);
#else
        vec2 sx=material==1?roadGrain(dx):dx*.19,sy=material==1?roadGrain(dy):dy*.19;
#endif
        vec3 sampleColor=textureGrad(surfaces,vec3(st,float(material-1)),sx,sy).rgb;
        if(material==1){
#ifdef NX_GRAIN_REFERENCE
            // Preserve the historical broken shader exactly for RoadGrain.
            float center=abs(tex.x);
            float track=1.-.13*exp(-pow(abs(center-1.5)*.32,2.));
            float asphalt=dot(sampleColor,vec3(.29,.52,.19));
            c=(.022+asphalt*.54)*track*vec3(.93,.98,1.06);
            float line=exp(-abs(center-1.15)*1.12);
            c*=1.-line*.14;
            c+=.053*pow(max(0.,1.-abs(dot(n,delta/dist))),5.);
#else
            // Original two-scale asphalt material, in scene-linear space.
            // Both fine aggregate and coarse variation use world metres;
            // never reintroduce the half-float station UV streak.
            vec3 coarseMap=textureGrad(surfaces,vec3(world.xz*.0793,3.),dx*.0793,dy*.0793).rgb;
            float fine=dot(sampleColor*sampleColor,vec3(.265,.58,.155));
            float coarse=dot(coarseMap*coarseMap,vec3(.27,.6,.13));
            float value=.0226+fine*1.782+coarse*.382;
            c=value*vec3(.979,.985,1.013);
            // Match the desktop binder's rough diffuse base; no invented
            // tire-line placement or station-dependent texture discontinuity.
            c*=.839/(1.+2.87*max(0.,value-.023));
            // The lightweight NX diffuse pass has no desktop pavement BRDF
            // or aggregate ambient probe. Keep the original texture colour
            // and compensate its missing mean diffuse response rather than
            // darkening the entire track (seven frozen PC camera references).
            vec3 chroma=clamp(sampleColor*sampleColor/max(fine,.004),vec3(.64),vec3(1.58));
            c*=1.55*mix(vec3(1.),chroma,.40);
            c+=.027*pow(max(0.,1.-abs(dot(n,delta/max(dist,.001)))),5.);
#endif
        } else if(material==2){
            c*=sampleColor*sampleColor*vec3(1.2,1.18,.95);
        } else if(material==3)c*=sampleColor*sampleColor*1.45;
        else c*=.22+sampleColor*sampleColor;
    } else if(material==9||material==33)c=mix(c,vec3(.13,.19,.24),.63);
    else if(material==10)c=vec3(.13,.25,.29);
    else if(material==13)c+=.32;
    else if(material==15||material==16)emission=cityFacadeLite(c,tex,n,-delta/max(dist,.01),power);
    else if(material==17){
        // Actual Japanese/English gantry and shop lettering atlas.
        vec3 ink=texture(surfaces,vec3(tex,7.)).rgb;
        c=ink*ink*.91;emission=c*power*.24;
    } else if(material==18){
        emission=sqrt(c)*vec3(1.88,.521,.144)*power*mix(.22,1.,smoothstep(16.,85.,world.y))*(.74+.25*cos(world.y*.185));
    } else if(material==19){
        emission=c*(mix(.722,.273,power)+2.22*step(c.r,.056)*step(.39,c.g));
        c*=.09;
    } else if(material==30){
        emission=c*(power*.187+.018);
    } else if(material==31){
        // Light lenses are separate from the bezel and should not turn
        // every Tokyo edge marker into an equally bright rectangle.
        float face=clamp(-n.y,0.,1.);c*=.076+.406*face;emission+=vec3(1.,.86,.68)*power*face*.8;
    } else if(material==32){
        // Original concrete texture in world-coordinate wall metres.
        // Avoid discontinuous large half-float station UV on Tokyo walls.
        vec2 axis=normalize(vec2(n.z,-n.x)+vec2(.000001));
        vec2 wall=abs(n.y)>.74?world.xz:vec2(dot(world.xz,axis),world.y);
        vec3 fleck=texture(surfaces,vec3(wall*vec2(.497,.523),8.)).rgb;
        c*=.43+1.12*fleck*fleck;
    }
#ifdef WEATHER_VIEW
    vec3 lit=c*(indirect*skyLight+light*shade*directLight)+emission;
#else
    vec3 lit=c*(indirect*vec3(.84,.97,1.2)+light*shade*vec3(1.02,.95,.81))+emission;
#endif
#ifdef WEATHER_VIEW
    vec3 floodLight=fixtures(world);
    lit+=floodLight*c*(.42+.68*max(0.,n.y));
    if(material==13)lit+=vec3(1.,.78,.54)*(2.4*night+.46*dusk);
    if(lamps>.5)lit+=headlight(world)*(c+vec3(.052))*max(.08,n.y);
    if(water>.001 && (material==1 || material==11 || material==12)){
        vec3 view=delta/max(dist,.0001);
        vec3 r=reflect(view,n);
        float grazing=pow(1.-clamp(-dot(n,view),.0,1.),4.);
        float amount=clamp(water*(.77+.23*weather[7].y),.0,1.);
        // Filter the original environment in linear light on the wet surface.
        vec3 reflection=environment(r,3.6-2.*amount)*skyLight*.62;
        reflection=mix(horizon,reflection,smoothstep(.0,.28,r.y));
        reflection+=directLight*pow(max(0.,dot(sun,r)),47.)*shade*1.14;
        reflection+=floodLight*(.15+.38*grazing);
        lit=lit*(1.-.35*amount)+reflection*amount*(.055+.48*grazing);
    }
#endif
    // Both shadow footprints fit within 4 m, including the solar offset.
    vec2 rel=world.xz-car.xz;
    if(((material>=1 && material<=4) || material==11 || material==12) && dot(rel,rel)<16.){
        vec2 local=vec2(dot(rel,vec2(forward.y,-forward.x)),dot(rel,forward));
        vec2 offset=local+vec2(dot(sun.xz,vec2(forward.y,-forward.x)),dot(sun.xz,forward))*.48;
        float groundShadow=1.-smoothstep(.0,.39,length(max(abs(offset)-vec2(.86,2.12),vec2(0.))));
        float contact=1.-smoothstep(.0,.54,length(max(abs(local)-vec2(.76,1.84),vec2(0.))));
        lit*=1.-.73*contact;
        lit*=1.-.54*groundShadow*shade;
    }
    if(rivals>0 && (material==1 || material==2 || material==3 || material==4 || material==11 || material==12)){
        for(int i=0;i<rivals;++i){
            vec2 offset=world.xz-footprint[i].xy;
            if(dot(offset,offset)<16.){
                vec2 facing=footprint[i].zw;
                vec2 local=vec2(dot(offset,vec2(facing.y,-facing.x)),dot(offset,facing));
                lit*=.30+.70*smoothstep(0.,.57,length(max(abs(local)-vec2(.78,1.94),vec2(0.))));
            }
        }
    }
#ifdef WEATHER_VIEW
    color=vec4(film(mix(lit,horizon,rainFog(dist))),1.);
#else
    float fog=1.-exp(-.000007*dist*dist);
    color=vec4(film(mix(lit,vec3(.59,.67,.76),fog)),1.);
#endif
})glsl";

// The exact original Atelier / Pavilion / TunerBay mesh and material areas.
// Keep the existing native light budget; screen reflections, probe refresh
// and full photometric studio lighting belong to the later quality pass.
static const char *studio=R"glsl(
uniform sampler2DArray surfaces;
uniform sampler2D marinaMap;
uniform int studioIndex;
uniform float studioDark;
uniform vec2 carSize;
uniform float carBias;
void main(){
    vec3 p=world,n=normalize(N),v=normalize(eye-p),c=vcolor;
    vec3 lum;
    if(material==7){
        vec3 d=normalize(p-vec3(0,1.84,0));
        vec2 uv=vec2(fract(.5+atan(d.z,d.x)*.15915494+.287),.5-asin(d.y)*.31830989);
        vec4 hdr=textureLod(marinaMap,uv,.46);lum=min(hdr.rgb*hdr.a*12.*3.23,vec3(9.68))+vec3(.052,.079,.094);
    }else if(material==1){
        vec2 st=p.xz;
        vec3 texel=texture(surfaces,vec3(st*.184,9.)).rgb;
        float g=dot(texel*texel,vec3(.32,.52,.16));
        vec2 slab=abs(fract((st+vec2(.08,.04))*vec2(.4,.34)+.5)-.5);
        float gap=1.-smoothstep(.0004,.00237,min(slab.x,slab.y));
        vec2 q=(p.xz-vec2(0.,carBias))/max(vec2(.1),carSize*.61);
        float contact=1.-.64*exp2(-2.1*dot(q,q));
        lum=(studioIndex==1?vec3(.23,.22,.20):vec3(.942,.997,1.043)*(.046+.20*g))*contact*(1.-.62*gap);
    }else if(material==4||material==8){
        float warm=smoothstep(3.3,5.8,abs(p.z));
        vec3 tint=mix(vec3(.871,.946,1.164),vec3(1.213,1.014,.823),warm);
        lum=c*tint*(2.8+.167*p.y)*mix(.394,1.,abs(dot(n,v)));
    }else if(material==5)lum=c*2.43;
    else if(material==6)lum=c*.83;
    else if(material==2)lum=c*vec3(.967,1.08,1.268)*(.573+.353*smoothstep(1.24,4.42,p.y));
    else{
        float bright=.611+.221*max(0.,n.y)+.27*max(0.,dot(n,normalize(vec3(.458,.765,.614))));
        float stepped=clamp((p.y+.241)*.73,0.,1.)*.48+.52;
        lum=c*bright*stepped*(studioIndex==1?vec3(.91,.91,.85):vec3(.71,.84,1.02));
        if(material==3||material==10)lum+=.024*pow(1.-clamp(dot(n,v),0.,1.),2.);
    }
    if(studioDark>.5)lum*=material==4||material==8?.27:.19;
    color=vec4(film(lum),1.);
})glsl";

static const char *registration=R"glsl(
uniform sampler2D stamp;
uniform float showroom;
void main(){
    vec3 ink=texture(stamp,tex).rgb,n=normalize(N);
    float shade=showroom>.5?1.:visibility();
    vec3 light=vec3(.48,.54,.64)+vec3(.72,.67,.59)*max(0.,dot(n,sun))*shade;
    color=vec4(film(ink*ink*vcolor*light),1.);
})glsl";

static const char *body = R"glsl(
uniform vec3 paint;
uniform vec3 car;
uniform float braking;
uniform float showroom,studioDark;
uniform int studioIndex;
uniform vec3 panelFlags,panelDimensions,bonnetPaint,canopyPaint;
uniform float panelBias;
uniform sampler2D transferMap,paintNumbers;
uniform vec3 accentPaint,alloyPaint,caliperPaint;
uniform vec2 accessoryPigments;
uniform int finishMode,stripeMode,paintNumber,rimFinish,meshGroup;
uniform float flakeAmount,coatClear;
float stripeMask(float x,float a,float b){
    float w=max(.001,fwidth(x)*.66);return smoothstep(a-w,a+w,x)*(1.-smoothstep(b-w,b+w,x));
}
vec3 graphicsNative(vec3 c){
    if(stripeMode==0)return c;
    vec3 p=localP;float x=p.x/panelDimensions.x,h=p.y/panelDimensions.y,z=p.z/panelDimensions.z;
    float mask=0.;
    if(stripeMode==1)mask=stripeMask(abs(x),.008,.074)+stripeMask(abs(x),.082,.091);
    else if(stripeMode==2){
        mask=stripeMask(abs(x),.347,.359)+stripeMask(abs(x),.371,.415);
        mask=max(mask,stripeMask(h-.082*z,.227,.313)*smoothstep(.35,.412,abs(x)));
    }else if(stripeMode==3)mask=stripeMask(x+.213,.024,.174)+stripeMask(x+.213,.189,.203);
    else if(stripeMode==4){
        float sweep=h-z*.588-abs(x)*.234;
        mask=max(stripeMask(sweep,.194,.297)+stripeMask(sweep,.317,.343),stripeMask(abs(x),.016,.119)*(1.-smoothstep(.236,.453,z)));
        c=mix(c,c*.133,stripeMask(sweep,-2.,.152));
    }else if(stripeMode==5){
        float q=abs(x)*1.366+z+max(0.,.61-h)*1.163;
        mask=stripeMask(q,.403,.47)+stripeMask(q,.477,.487)+stripeMask(q,.495,.511);
        c=mix(c,c*.157,smoothstep(.619,.625,q));
    }else if(stripeMode==6){
        mask=stripeMask(abs(z)+.132*h,.301,.406);
        c=mix(c,vec3(.023,.025,.028),smoothstep(.121,.124,abs(z))*(1.-smoothstep(.3,.327,h)));
    }
    vec3 rgb=mix(c,accentPaint,clamp(mask,0.,1.));
    if(stripeMode>=4&&abs(x)>.32){
        vec2 st=vec2((p.z*sign(x)+.18)/.434,1.-(p.y-.344)/.409);
        float cut=stripeMask(st.x,0.,1.)*stripeMask(st.y,0.,1.);
        vec2 duv=vec2((float(st.x<.5?paintNumber/10:paintNumber%10)+fract((st.x-.047)*2.211))*.1,1.22-st.y*1.13);
        float glyph=texture(paintNumbers,duv).r*stripeMask(st.x,.047,.951)*stripeMask(st.y,.21,.93);
        vec3 patch=mix(vec3(.899,.891,.845),vec3(.006,.012,.019),clamp(glyph,0.,1.));
        patch=mix(patch,accentPaint,stripeMask(st.y,.008,.147));rgb=mix(rgb,patch,cut);
    }
    return rgb;
}
vec3 decals(vec3 c){
    c=graphicsNative(c);
    if(panelFlags.x+panelFlags.y+panelFlags.z<.5)return c;
    vec3 p=localP,n=normalize(panelNormal);
    vec3 u=vec3(p.x/panelDimensions.x,p.y/panelDimensions.y-.5,(p.z-panelBias)/panelDimensions.z);
    if(panelFlags.y+panelFlags.z>.5){
        float bonnet=smoothstep(.12,.128,u.z)*(1.-smoothstep(.437,.447,u.z))*
            (1.-smoothstep(.349,.361,abs(u.x)))*smoothstep(.414,.596,n.y)*(1.-smoothstep(.706,.726,u.y+.5));
        float roof=smoothstep(.838,.859,u.y+.5)*smoothstep(.16,.456,n.y);
        c=mix(c,bonnetPaint,panelFlags.y*bonnet);c=mix(c,canopyPaint,panelFlags.z*roof);
    }
    if(panelFlags.x<.5)return c;
    vec3 f=abs(n),du=dFdx(u),dv=dFdy(u);
    vec2 uv,dx,dy;vec4 tile;
    if(f.y>f.x&&f.y>f.z){tile=vec4(0,.5,.5,.5);uv=u.xz;dx=du.xz;dy=dv.xz;}
    else if(f.x>=f.z){vec2 mirror=vec2(p.x<0.?-1.:1.,1.);tile=vec4(0,p.x<0.?0.:.25,1.,.25);uv=u.zy*mirror;dx=du.zy*mirror;dy=dv.zy*mirror;}
    else {vec2 mirror=vec2(u.z>=0.?-1.:1.,1.);tile=vec4(.5,u.z>=0.?.5:.75,.5,.25);uv=u.xy*mirror;dx=du.xy*mirror;dy=dv.xy*mirror;}
    vec2 st=tile.xy+clamp(uv+.5,.003,.997)*tile.zw;
    vec4 coat=textureGrad(transferMap,st,dx*tile.zw,dy*tile.zw);
    float cov=(1.-smoothstep(.492,.5,max(abs(uv.x),abs(uv.y))))*(1.-smoothstep(.016,.052,max(length(dx),length(dy))));
    return c*(1.-coat.a*cov)+coat.rgb*cov;
}
void main(){
    vec3 n=normalize(N), v=normalize(eye-world);
    float f=pow(1.-clamp(dot(n,v),0.,1.),4.);
    vec3 r=reflect(-v,n);
    float l=max(0.,dot(n,sun));
    float shade=showroom>.5?1.:visibility();
    float h=max(0.,dot(normalize(sun+v),n));
    float y=world.y-car.y;
    float ao=smoothstep(-.06,.74,y);
    vec3 c=vcolor, highlight=vec3(1.,.95,.86);
    float reflectance=.024, gloss=48., rough=4.6;
    if(material==20){
        c=decals(paint)*(.28+vcolor.b*1.46)*(.79+.22*n.y);
        reflectance=.14+.46*f; gloss=390.;rough=1.55;
        // Coarse equivalent of original filmRoughness at current NX lighting
        // quality, not a replacement for the final photometric pass.
        if(finishMode==2){reflectance*=.23;gloss=36.;rough=4.5;}
        else if(finishMode==4){reflectance=.57+.32*f;gloss=480.;rough=1.0;}
        else if(finishMode==1){reflectance+=.08+.10*flakeAmount;gloss=310.;rough=1.66;}
        else if(finishMode==3){c=mix(c,accentPaint,f*.72);reflectance+=.09;gloss=370.;}
        rough=clamp(rough+coatClear*8.,.8,5.);

    } else if(material==21){
        c=vec3(.009,.014,.022);reflectance=.25+.54*f;gloss=470.;rough=1.1;
    } else if(material==22){
        c*=.66;reflectance=.34;gloss=82.;rough=3.;
    } else if(material==23){
        c=vec3(.29,.001,.002);reflectance=.08;gloss=194.;rough=2.5;
    } else if(material==24){
        c=vec3(.18,.21,.24);reflectance=.40;gloss=130.;rough=2.;
    } else if(material==25){
        c*=1.1;reflectance=.009;gloss=18.;
    } else if(material==26)reflectance=.046+.06*f;
    if(meshGroup>0&&meshGroup<=4&&material==22){
        if(accessoryPigments.x>.5)c=alloyPaint*(.5+.5*vcolor.g);
        if(rimFinish==3){reflectance=.095;gloss=30.;rough=5.;}
        else if(rimFinish==4){reflectance=.62;gloss=420.;rough=1.15;}
        else if(rimFinish==2){reflectance=.22;gloss=70.;rough=3.5;}
    }
    if(meshGroup>4&&accessoryPigments.y>.5)c=caliperPaint*(.5+.5*vcolor.g);
    vec3 spec;
    if(showroom>.5){
        // Static reflections of the authored atelier ceiling panels, with
        // smooth roughness widening and no dynamic reflection capture.
        float height=max(.0,5.04-world.y),t=height/max(.04,r.y);
        vec2 hit=world.xz+r.xz*t;
        float ux=min(min(abs(hit.x+1.72)/.545,abs(hit.x+.47)/.276),abs(hit.x-1.384)/.6455);
        float uz=abs(abs(hit.y)-2.09)/2.036,b=.13+rough*.065;
        float panel=(1.-smoothstep(1.-b,1.+b,ux))*(1.-smoothstep(1.-b,1.+b,uz))*smoothstep(.01,.12,r.y);
        float end=exp2(-pow((abs(hit.y)-5.94)*1.9,2.))*smoothstep(.02,.16,r.y);
        spec=mix(vec3(.055,.065,.083),vec3(.27,.33,.42),max(0.,r.y))+vec3(.90,.96,1.10)*(2.1*panel+.5*end);
        highlight=vec3(.82,.89,1.0);if(studioDark>.5){spec*=.48;highlight*=.44;}
    }else{
        spec=environment(r,rough);
        vec3 ground=vec3(.063,.069,.075)+max(0.,1.+r.y)*.045;
        float trees=.073+.033*sin(16.*r.x+12.*r.z)+.016*cos(38.*r.z);
        spec=mix(ground,spec,smoothstep(trees-.015,trees+.005,r.y));spec*=.55+.45*shade;
    }
#ifdef WEATHER_VIEW
    float wet=weather[6].y*weather[7].z;
    spec*=skyLight*(.72+.23*wet);
    highlight=directLight;
    if(material==20)reflectance*=1.+.22*wet;
    vec3 col=c*(skyLight*(.31+.114*n.y)+highlight*(1.36*l*shade));
    col+=fixtures(car)*(.52+.36*n.y)*(c+vec3(.043));
    if(lamps>.5 && dot(car.xz-driverPos.xz,car.xz-driverPos.xz)>2.)col+=c*headlight(world)*.58;
#else
    vec3 col=c*(vec3(.29,.34,.44)*(.76+.35*n.y)+highlight*(1.36*l*shade));
#endif
    col+=spec*reflectance;
    col+=highlight*pow(h,gloss)*reflectance*shade*9.;
    col*=mix(.43,1.,ao);
    if(material==23)col+=vec3(1.8,.029,.006)*(.066+braking);
#ifdef WEATHER_VIEW
    if(material==23)col+=vec3(.6,.011,.002)*lamps;
    if(material==24)col+=vec3(.82,.91,1.)*(.12+lamps*1.5);
    color=vec4(film(mix(col,horizon,rainFog(length(eye-world)))),1.);
#else
    if(material==24)col+=vec3(.17,.19,.21);
    color=vec4(film(col),1.);
#endif
})glsl";

// Integrate each periodic wire over the projected pixel. Drawing this group
// after opaque geometry lets a subpixel wire transmit the actual background.
static const char *wire = R"glsl(
vec2 integral(vec2 x) {
    x-=.459;
    return floor(x)*.082 + min(fract(x),vec2(.082));
}
void main(){
    vec2 grid=tex*vec2(11.,12.);
    vec2 extent=max(fwidth(grid),vec2(.0001));
    vec2 fill=clamp((integral(grid+extent*.5)-integral(grid-extent*.5))/extent,0.,1.);
    float dist=length(world-eye);
    float coverage=(fill.x+fill.y-fill.x*fill.y)*(1.-smoothstep(43.,52.,dist));
    vec3 n=normalize(N);
    float light=max(0.,dot(n,sun))*visibility();
#ifdef WEATHER_VIEW
    vec3 lit=vcolor*.56*((.24+.15*n.y)*skyLight+light*directLight);
    color=vec4(film(mix(lit,horizon,rainFog(dist))),coverage);
#else
    vec3 lit=vcolor*.56*((.24+.15*n.y)*vec3(.84,.97,1.2)+light*vec3(1.02,.95,.81));
    color=vec4(film(mix(lit,vec3(.59,.67,.76),1.-exp(-.000007*dist*dist))),coverage);
#endif
}
)glsl";

static const char *resolve = R"glsl(
in vec2 uv;
uniform sampler2D scene;
uniform vec2 pixel;
uniform float fade;
uniform int filterMode;
out vec4 color;
float luma(vec3 a){return dot(a,vec3(.299,.587,.114));}
vec3 readScene(vec2 pos){return textureLod(scene,pos,0.).rgb;}
float intensity(vec2 pos){return luma(readScene(pos));}

// Short edge search based on Lottes' FXAA white paper. Work in display
// space after tone mapping and before HUD. No history or extra framebuffers.
vec3 resolveEdge(vec3 center){
    vec2 dx=vec2(pixel.x,0.),dy=vec2(0.,pixel.y);
    vec3 up=readScene(uv+dy),down=readScene(uv-dy);
    vec3 left=readScene(uv-dx),right=readScene(uv+dx);
    vec3 avg=(up+down+left+right)*.25;
    if(filterMode==0) return mix(center,avg,.46*smoothstep(.095,.47,length(center-avg)));
    float c=luma(center),n=luma(up),s=luma(down),w=luma(left),e=luma(right);
    float hi=max(c,max(max(n,s),max(w,e))),lo=min(c,min(min(n,s),min(w,e)));
    float contrast=hi-lo;
    // Linear upsampling already blends edges at 540p. Limit the second
    // filter there to isolated, high-contrast features using the five taps.
    if(filterMode==4) {
        // Keep the MSAA coverage ramp and soften only high-frequency changes
        // across opposing neighbors, including isolated subpixel wires.
        float isolated=abs(c-luma(avg))/max(contrast,.03);
        float steep=smoothstep(.035,.30,contrast);
        return mix(center,avg,steep*min(.55,.12+.53*isolated));
    }
    if(filterMode==3) {
        float steep=smoothstep(.045,.38,contrast);
        float isolated=clamp(abs(c-luma(avg))/max(contrast,.01),0.,1.);
        return mix(center,avg,.48*steep*sqrt(isolated));
    }
    if(contrast<max(.045,hi*.135)) return center;

    float nw=intensity(uv-dx+dy),ne=intensity(uv+dx+dy);
    float sw=intensity(uv-dx-dy),se=intensity(uv+dx-dy);
    float h=2.*abs(n+s-2.*c)+abs(nw+sw-2.*w)+abs(ne+se-2.*e);
    float v=2.*abs(w+e-2.*c)+abs(nw+ne-2.*n)+abs(sw+se-2.*s);
    vec2 along=h>=v?dx:dy;
    vec2 across=h>=v?dy:dx;
    float above=h>=v?n:e,below=h>=v?s:w;
    bool negative=abs(below-c)>abs(above-c);
    if(negative) across=-across;
    float delta=(negative?below:above)-c;
    float middle=c+.5*delta;
    vec2 origin=uv+.5*across;
    float threshold=.25*abs(delta);
    float a=intensity(origin-along)-middle,b=intensity(origin+along)-middle;
    float da=1.,db=1.;
    if(abs(a)<threshold){da=2.5;a=intensity(origin-2.5*along)-middle;}
    if(abs(b)<threshold){db=2.5;b=intensity(origin+2.5*along)-middle;}
    if(abs(a)<threshold){da=5.;a=intensity(origin-5.*along)-middle;}
    if(abs(b)<threshold){db=5.;b=intensity(origin+5.*along)-middle;}
    if(abs(a)<threshold) da=8.;
    if(abs(b)<threshold) db=8.;
    float offset=(da<db?a:b)*delta>0. ? .5-min(da,db)/(da+db) : 0.;
    float thin=smoothstep(.22,.92,abs(luma(avg)-c)/contrast);
    return mix(readScene(uv+across*offset),avg,.29+.4118*thin);
}
void main(){
    vec3 c=readScene(uv);
    if(filterMode!=2) c=resolveEdge(c);
    vec2 p=(uv-.5)*vec2(1.22,1.);
    if(fade>=0.){c*=1.-.28*dot(p,p);c*=mix(1.,(.19+.81*smoothstep(.0,.46,uv.y))*(1.-.43*smoothstep(.81,1.,uv.y)),fade);}
    color=vec4(c,1.);
})glsl";

static const char *ui = R"glsl(
layout(location=0) in vec2 pos;
layout(location=1) in vec2 uv;
layout(location=2) in vec4 tint;
layout(location=3) in float fontRange;
out vec2 st;
out vec4 paint;
flat out float field;
void main(){
    gl_Position=vec4(pos.x/640.-1.,1.-pos.y/360.,0.,1.);
    st=uv;paint=tint;field=fontRange;
})glsl";
static const char *uiFrag = R"glsl(
in vec2 st;
in vec4 paint;
out vec4 color;
uniform sampler2D font;
uniform sampler2D letters,homeIcons;
flat in float field;
// Shared ShiftDial.cginc uses HLSL spelling and top-down coordinates.
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define atan2 atan
float saturate(float v){return clamp(v,0.,1.);}
uniform float _Electric;
uniform vec4 _Motor;
uniform vec4 _Pedal;
)glsl";
static const char *uiMain = R"glsl(
void main(){
    if(field==999.){
        vec4 band=shiftArc(st);
        color=vec4(sqrt(max(band.rgb,vec3(0.)))*paint.rgb,band.a*paint.a);
        return;
    }
    if(field==997.){vec4 icon=texture(homeIcons,st);color=vec4(icon.rgb*paint.rgb,icon.a*paint.a);return;}
    if(field==998.){
        float d=length(st*2.-1.);
        color=vec4(paint.rgb,paint.a*(1.-smoothstep(1.-fwidth(d),1.,d)));
        return;
    }
    if(st.x<0.){color=paint;return;}
    if(field==0.){color=vec4(paint.rgb,paint.a*texture(font,st).r);return;}
    float d=texture(letters,st).r;
    float shape=clamp((d-.5)*abs(field)+(field<0.?.59:.5),0.,1.);
    if(field>0.){color=vec4(paint.rgb,paint.a*shape);return;}
    // Adapt the original MenuGlyphs contour to the handheld pixel grid.
    // Sample only inside the padded cell. The atlas is bottom-up.
    vec2 stepUV=vec2(min(.69*6./abs(field),2.15)/4096.);
    vec2 e=vec2(-stepUV.x,stepUV.y);
    float a=texture(letters,st+stepUV).r,b=texture(letters,st+e).r;
    float crest=max(d,max(max(a,b),max(texture(letters,st-stepUV).r,texture(letters,st-e).r)));
    float rim=clamp((crest-.5)*abs(field)+.91,0.,1.)*clamp(crest*9.,0.,1.);
    float back=.95*rim+(1.-.95*rim)*.58*smoothstep(.02,.7,max(a,b));
    float cover=shape+(1.-shape)*back;
    color=vec4(mix(vec3(.024,.035,.053),paint.rgb,shape/max(.001,cover)),paint.a*cover);
})glsl";
}
