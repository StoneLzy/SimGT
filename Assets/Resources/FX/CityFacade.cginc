#ifndef SG_CITY_FACADE
#define SG_CITY_FACADE
// One UV unit is a structural bay by a floor. Distinct mullions, spandrels
// and glazing are filtered in screen space, including the mirrored passes.
float sgBoxCoverage(float2 p,float2 b,float2 h){
    float2 d=saturate((b-abs(p))/h+.5);
    return d.x*d.y;
}
float roomKey(float2 p){
    float3 p3=frac(p.xyx*float3(.1031,.1030,.0973));
    p3+=dot(p3,p3.yzx+33.33);
    return frac((p3.x+p3.y)*p3.z);
}
void cityFacade(float2 bay,float3 pos,float3 normal,float3 view,float nv,float wet,
                inout float3 colour,out float3 emission,out float gloss,out float polish){
    bool curtain=_Kind==18.;
    // Shiodome's float UVs have an unused gap between families. The legacy
    // Azabu set has no family tag and retains its original floor numbers.
    float family=floor(bay.y/128.);
    bay.y-=family*128.+(family>.5?2.:0.);
    float2 coord=frac(bay)-.5;
    float2 stepXY=max(.0004,fwidth(bay));
    float2 grid=floor(bay);
    float seed=floor(.5+dot(colour,float3(211.21,426.17,127.33)))+53.*family;
    float tenancy=roomKey(float2(seed+1.,.425));
    bool house=(family==5.||family==8.);
    bool depot=family==6.;
    float2 room=curtain?float2(.462,.387):float2(.372,.295);
    if(family==2.)room=float2(.362,.416); // high fins
    if(family==3.)room=float2(.471,.246); // continuous bands
    if(family==4.)room=float2(.296,.317); // cut stone reveals
    if(house)room=family==8.?float2(.253,.263):float2(.352,.345);
    if(depot)room=float2(.429,.197);
    if(family==7.)room=float2(.412,.342); // shop fronts
    room+=(tenancy-.5)*float2(.022,.051);
    float2 bevel=min(float2(.499,.499),room+float2(.019,.041));
    float2 trim=min(float2(.5,.5),room+float2(.032,.061));
    float window=sgBoxCoverage(coord,room,stepXY);
    float border=sgBoxCoverage(coord,bevel,stepXY)-window;
    float frame=sgBoxCoverage(coord,trim,stepXY)-window-border;
    float stock=4.*room.x*room.y;
    float trimStock=4.*bevel.x*bevel.y;
    float farGate=smoothstep(.35,1.318,max(stepXY.x,stepXY.y));
    window=lerp(window,stock,farGate);
    border=lerp(border,trimStock-stock,farGate);
    frame=lerp(frame,4.*trim.x*trim.y-trimStock,farGate);
    // Mix independent bays with neighbouring suites and a lower-frequency
    // floor term. Stable per-building colours also seed the older Azabu set.
    float span=curtain?floor(2.+4.*tenancy):floor(1.+(house?2.:3.)*tenancy);
    float2 cluster=float2(floor((grid.x+2.)/span),grid.y);
    float floorKey=roomKey(float2(grid.y+seed,seed+.155));
    float blockKey=roomKey(cluster+seed);
    float lit=roomKey(grid+seed);
    float bias=(curtain?.006:.021)+.129*(tenancy-.5);
    float occ=smoothstep(.392,.68,.481*blockKey+.197*floorKey+.322*lit-bias);
    float blind=smoothstep(.168,.855,lit)*smoothstep(.518,.849,blockKey);
    float rolled=smoothstep(.189-stepXY.y*.42,.216+stepXY.y*.42,coord.y+blind*.609)*smoothstep(.093,.239,blind);
    float mullion=sgBoxCoverage(coord,float2(house?.021:.013,room.y),stepXY);
    float transom=sgBoxCoverage(coord-float2(0.,.48*room.y),float2(room.x,.014),stepXY);
    float crossbar=(family==4.||family==7.)?.84:(depot?.59:.0);
    float3 direction=reflect(-view,normal);
    direction.y+=(lit-.5)*.013*(1.-farGate);
    float horizon=1.-smoothstep(-.142,.1,direction.y);
    float3 source=skyColour(direction);
    if(_EnvPass<.5)source=lerp(source,texCUBElod(_Environment,float4(direction,2.14+farGate*1.72)).rgb,.196+.306*horizon);
    float divider=max(mullion*(curtain?.193:(family==3.?.06:.772)),transom*crossbar);
    float glass=window*(1.-divider*(1.-farGate));
    float3 tint=curtain?float3(.573,.734,.846):float3(.566,.634,.701);
    tint+=float3(.117,.021,-.079)*(tenancy-.5);
    tint+=family==2.?float3(-.058,.041,.031):float3(0.,0.,0.);
    // Keep the upper sky in unoccupied glazing. Only the reflected
    // light changes with angle, never the suite assignment.

    float edge=pow(1.-nv,4.);
    float shine=.152+.475*edge+.023*(1.-horizon);
    emission=glass*source*tint*shine*lerp(.931+.183*lit-.206*rolled,.91,farGate);
    if(_VenuePower>.002){
        // Office lights are grouped by tenancy. A single warm desk lamp
        // does not colour all the cool fluorescent rows behind it.
        float kelvin=.342*floorKey+.329*blockKey+.174*tenancy+.155*lit;
        float warm=smoothstep(.447,.753,kelvin+(curtain?-.068:(house?.201:.091)));
        float3 phosphor=lerp(float3(.743,.984,1.154),float3(1.349,.852,.524),warm);
        float3 wallTone=lerp(float3(.874,1.,1.081),float3(1.326,.849,.478),warm);
        float fade=smoothstep(.129,.573,max(stepXY.x,stepXY.y));
        // Lighting that stays below the pixel still contributes its average
        // energy in the coat probe. Do not discard a whole floor in the mips.
        float serviceScale=house?.87:(depot?.68:1.);
        float fitted=curtain?1.:.8;
        float service=roomKey(float2(seed+1.,grid.y+.271));
        float afterHours=lerp(.196,1.06,smoothstep(.198,.846,service));
        afterHours*=.684+.395*blockKey+.269*lit;
        float level=afterHours*fitted;
        float3 interior=wallTone*(.185*level);
        if(fade<.995&&occ>.002&&glass>.001){
            // Project the eye through the glazing into a suite. The ceiling
            // is continuous across bays up to the actual party walls.
            float2 along=float2(dot(view.xz,float2(-normal.z,normal.x)),view.y);
            float2 slope=along*(curtain?float2(-.439,-.262):float2(-.289,-.297))/max(.028,nv);
            float unit=grid.x+2.-cluster.x*span;
            float2 xlimit=float2(-unit-room.x,span-1.-unit+room.x);
            float2 endFace=float2(slope.x<0.?xlimit.x:xlimit.y,slope.y<0.?-room.y:room.y);
            float depth=curtain?6.67:4.12;
            float2 edgeDist=(endFace-coord)*sign(slope+.000001)/max(abs(slope),.000001);
            float stopAt=max(0.,min(depth,min(edgeDist.x,edgeDist.y)));
            float2 surface=coord+slope*stopAt;
            float side=1.-smoothstep(.0,.019,min(surface.x-xlimit.x,xlimit.y-surface.x));
            float ceiling=smoothstep(room.y-.024,room.y-.005,surface.y);
            float2 footprint=stepXY*(1.+.153*stopAt/max(nv,.08));
            float aa=clamp(.753*footprint.y/max(.056,abs(slope.y)),.009,.498);
            float wide=clamp(footprint.x,.012,.495);
            // A repeated pair of linear emitters recessed in the ceiling.
            float strip=abs(frac(stopAt*.519+.173+.14*service)-.5);
            float tube=(saturate((.052-strip)/aa+.5)-saturate((-.052-strip)/aa+.5));
            tube=lerp(tube,.104,smoothstep(.221,.492,aa));
            float cp=abs(frac(surface.x+.5)-.5);
            float panel=1.-smoothstep(.393-.5*wide,.393+.5*wide,cp);
            float slot=1.-smoothstep(.042-.5*wide,.042+.5*wide,cp);
            float3 fittings=phosphor*(.86+.225*service)*tube*ceiling*panel*(1.-.272*slot);
            float interiorKey=roomKey(float2(floor(surface.x+.5)+grid.x,grid.y)+seed+.181);
            float desk=abs(frac(surface.x+.34*interiorKey)-.5);
            float silhouette=1.-smoothstep(.119-wide*.5,.119+wide*.5,desk);
            float floorLine=-room.y+.047+.184*silhouette+.086*interiorKey;
            float openArea=smoothstep(floorLine-.017-2.*stepXY.y,floorLine+.021+stepXY.y,surface.y);
            float column=1.-smoothstep(.016-wide*.5,.016+wide*.5,abs(cp-.411));
            float partition=(1.-.347*side)*(1.-.473*column*(1.-ceiling));
            float light=(.026+.137*openArea+.109*ceiling)*partition;
            light*=.879+.283*interiorKey-.142*stopAt/depth;
            float3 roomLight=wallTone*light+fittings*2.374;
            // Translucent roller blinds have a narrow dark bottom rail.
            float slats=sin(coord.y*(curtain?152.:132.))*(1.-smoothstep(.007,.039,stepXY.y));
            float h=coord.y+blind*.609;
            float folded=1.-smoothstep(.004,.012+stepXY.y,abs(h-.202));
            float cloth=smoothstep(.072,.671,lit);
            float3 screen=wallTone*(.064+.078*cloth+.016*slats+.028*coord.y);
            float3 nearWindow=lerp(roomLight,screen,rolled*.927)*(1.-.469*folded*rolled);
            float sill=smoothstep(0.,.079,room.y+coord.y);
            nearWindow*=level*(.752+.248*sill)*(.764+.359*lit);
            interior=lerp(nearWindow,interior,fade);
        }
        float3 distant=curtain?float3(.055,.062,.065):float3(.041,.033,.023);
        // The prefiltered far colour varies by building, independent of
        // sampling phase. Avoid a uniformly lit skyline above the road.
        float3 radiance=serviceScale*lerp(interior*occ,distant*(1.228-.456*tenancy),farGate);
        emission+=_VenuePower*glass*radiance*(1.-.092*wet)*(1.-.49*edge);
    }
    float3 backing=colour*(.96-.053*wet);
    if(family==4.||family==8.){
        // Rusticated stone and running-bond brick resolve only nearby.
        float pitch=family==8.?23.:6.;
        float2 courses=bay*float2(.426*pitch,pitch);
        courses.x+=frac(.5*floor(courses.y));
        float2 jointWidth=float2(.019,.04);
        float2 footprint=stepXY*float2(.426*pitch,pitch);
        float2 joint=1.-smoothstep(jointWidth-.5*footprint,jointWidth+.5*footprint,abs(frac(courses)-.5));
        backing*=1.-.227*max(joint.x,joint.y)*(1.-smoothstep(.11,.58,max(footprint.x,footprint.y)));
    }
    float3 reflected=lerp(float3(.018,.023,.028),colour*(curtain?.39:.214),lerp(.367+.264*blind,.49,farGate));
    colour=lerp(backing,reflected,window);
    colour=lerp(colour,backing*.697,divider*window*(1.-farGate));
    colour=lerp(colour,float3(.064,.071,.079),border)+.063*frame;
    gloss=lerp(.013,.115,glass);
    polish=lerp(.196,.87,glass);
}
#endif
