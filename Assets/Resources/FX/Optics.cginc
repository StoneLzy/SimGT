#ifndef SG_OPTICS
#define SG_OPTICS
// Finite reflector cup seen through a small prismatic cover. The ray at
// the rear surface is displaced by the view-dependent lens thickness.
// Filter the facet and ring detail independently to avoid temporal aliasing.
float mould(float phase) {
    return cos(phase*6.2831853)*(1.-smoothstep(.25,.66,fwidth(phase)));
}
float reflector(float2 q) {
    float gridX=mould(q.x),gridY=mould(q.y);
    float ribs=mould(3.*q.y);
    return .92+.14*gridX-.13*gridY+.36*gridX*gridY+.167*ribs;
}
// Local view directions matter on a headlamp. Above the dipped cut-off
// the viewer sees a silver bowl and the refracted image of the filament.
// Looking into the beam produces a much brighter, tightly confined source.
float onAxis(float3 look) {
    float2 a=look.xy;
    float axis=exp2(-dot(a*float2(19.,127.),a));
    float elevation=1.-smoothstep(-.013,.059,a.y);
    return (.216+axis*(.482+.673*elevation))*smoothstep(.133,.923,look.z);
}
// Each reflector has an unlit return from the environment. The filament,
// the horizontal hot zone and the edge of the cup have distinct falloffs.
float dippedCup(float2 q,float3 eye,float beam) {
    float2 v=q-.22*eye.xy;
    float r2=dot(v,v);
    float r=sqrt(r2);
    float2 w=fwidth(v);
    float sigma=min(1.,dot(w,w)*.43);
    float iris=exp2(-9.*r2/(1.+sigma*9.))/(1.+sigma*9.);
    float core=exp2(-39.*r2/(1.+sigma*39.))/(1.+sigma*39.);
    float band=exp2(-3.45*v.x*v.x-29.*v.y*v.y);
    float chrome=exp2(-36.*(r-.54)*(r-.54));
    float bowl=(.413+.391*chrome+.197*mould(7.*r)-.323*v.y)*
               (.914+.163*mould(v.y*6.)+.147*mould(v.x*14.));
    float aperture=1.-smoothstep(.71,1.05,length(q));
    return beam*aperture*(max(.026,bowl)*(.057+.636*onAxis(eye))+
               (.254*chrome+.779*band+3.26*iris+12.96*core)*onAxis(eye));
}
// Scatter is confined to the actual plastic cover. This also models
// how the front face re-images a lamp obscured by the source's bulb cap.
float3 coverScatter(float3 p,float3 eye) {
    if(_Head<=.0001||p.z<1.48)return 0.;
    float x=abs(p.x);
    float2 local=float2(x,p.y);
    float3 v=eye*float3(sign(p.x),1.,1.);
    float t=onAxis(v);
    if(_Model==56.){
        // Broad pressed CE9A glass over its inboard incandescent cup.
        float2 face=local-float2(.544,.632);
        float2 q=(face-v.xy*.027)/float2(.075,.056);
        float bulb=dippedCup(q,v,_Head);
        float shield=1.-smoothstep(.16,.29,length(q));
        float ribs=.81+.149*mould(face.x*128.)+.076*mould(face.y*77.);
        float support=1.-smoothstep(.613,.642,x);
        return float3(1.23,.986,.736)*bulb*(1.-shield*.94)*.45*ribs*support;
    }
    if(_Model==23.&&p.z>1.813){
        float2 pos=(local-float2(.564,.710))/float2(.059,.058);
        float2 cell=pos-.237*v.xy;
        float edge=1.-smoothstep(.51,.73,length(pos));
        float window=1.-smoothstep(.27,.55,length(cell));
        float cutoff=1.-smoothstep(-.092,.065,cell.y-.115*cell.x);
        float bar=exp2(-19.*cell.x*cell.x-175.*(cell.y+.036)*(cell.y+.036));
        float frame=exp2(-136.*pow(abs(length(cell)-.454),2.));
        float profile=edge*(.063+frame*.23+window*(.33+cutoff*.81)+bar*3.71);
        // The Honda e projector is smaller than one pixel at long
        // range. Integrate the footprint of the existing beam over a
        // pixel. The on-axis integral is .871, the centre and spread
        // come from the first two moments of the cup and cutoff above.
        float2 pitch=max(fwidth(pos),.001);
        float width=max(pitch.x,pitch.y);
        if(width>.297){
            float2 q=pos-.206*v.xy-float2(.0052,-.0569);
            float2 scale=float2(10.36,11.85);
            float2 lo=rcp(1.+exp2(clamp((q-.5*pitch)*scale,-32.,32.)));
            float2 hi=rcp(1.+exp2(clamp((q+.5*pitch)*scale,-32.,32.)));
            float2 fraction=(lo-hi)/pitch;
            float filtered=.871*fraction.x*fraction.y;
            profile=lerp(profile,filtered,smoothstep(.297,.493,width));
        }
        return _Head*float3(.84,.933,1.112)*profile*(.281+t*2.08);
    }
    if(_Model==1){
        float2 uv=(local-float2(.516,.589))/float2(.112,.069);
        float cut=smoothstep(1.888,1.945,p.z+(x-.516)*.69);
        float2 aimed=uv-.21*v.xy;
        float rib=clamp(.769+.14*mould(uv.y*11.)+.097*mould(uv.x*18.),.35,1.2);
        float source=dippedCup(uv,v,_Head)*.872;
        float silver=exp2(-1.34*dot(aimed,aimed))*rib*_Head*(.024+.09*t);
        float marker=exp2(-2520.*dot(local-float2(.665,.586),local-float2(.665,.586)));
        return cut*(float3(1.21,1.,.676)*(source*rib+silver)+float3(.172,.105,.049)*marker*_Head);
    }
    if(_Model==2||_Model==5){
        bool old=_Model==2;
        float2 centre=old?float2(.5805,.626):float2(.682,.679);
        float depth=p.z+(x-centre.x)*.662;
        float front=smoothstep(old?1.982:1.92,old?2.017:1.966,depth);
        float2 projected=local-centre-v.xy*(old?.094:.124);
        float2 q=projected/(old?float2(.060,.039):float2(.043,.038));
        float r2=dot(q,q);
        float2 w=fwidth(q);
        float den=1.+min(15.,4.5*dot(w,w));
        float scattering=.066*exp2(-.451*r2)+1.297*exp2(-2.84*r2);
        float seed=exp2(-16.*r2/den)/den;
        float pupil=seed*13.38+exp2(-1.28*q.x*q.x-26.*q.y*q.y)*.311;
        return front*_Head*(old?float3(1.018,1.,.998):float3(.942,1.,1.119))*
               ((.135+1.12*t)*scattering+(.047+1.16*t)*pupil);
    }
    return 0.;
}
// The early R35 lamp has a clear centre and a deep red annulus. The two
// units have different diameters, but share the prism and reflector design.
// Work in the circular aperture, before the cut of the sloping cover.
float2 gtrAperture(float3 p){
    bool outer=abs(p.x)>.58;
    float2 loc=float2(abs(p.x),p.y)-(outer?float2(.6944,.892):float2(.4851,.891));
    return loc/(outer?float2(.0981,.0971):float2(.0782,.0768));
}
void gtrCentre(float3 p,float3 localView,float3 localHalf,inout float3 colour,inout float3 emission){
    bool outer=abs(p.x)>.58;
    float2 uv=gtrAperture(p)/(outer?.51:.478);
    float radius=length(uv);
    float2 tangent=float2(sign(p.x),1.);
    float2 refract=uv-.215*localView.xy*tangent;
    float depth=length(refract);
    float flutes=mould(depth*8.63);
    float scale=mould(atan2(refract.y,refract.x+.00001)*4.45634);
    float prism=reflector(refract*float2(6.,9.2));
    float rim=rangeMask(radius,.782,.905)+.87*rangeMask(radius,.938,.967);
    float hot=exp2(-17.*dot(uv-.61*localHalf.xy*tangent,uv-.61*localHalf.xy*tangent));
    float filament=exp2(-17.*depth*depth);
    float grid=clamp(.48+.24*flutes+.26*scale+.3*prism,.23,1.48);
    float bowl=.241+.245*uv.y+.211*rim+filament*.322+.112*rangeMask(depth,.38,.57);
    float3 lamp=outer?float3(.844,.386,.092):float3(.512,.54,.581);
    colour=lerp(float3(.565,.598,.637),lamp,outer?.53*filament:.12);
    colour*=saturate(.68+.32*prism)*grid*max(.036,bowl+hot*.446);
    colour*=1.-.89*smoothstep(.931,1.02,radius);
    emission=lamp*filament*.223+hot*.089;
    if(!outer)emission+=float3(1.,.986,.937)*_Reverse*grid*(2.21+filament*9.17);
}
float3 gtrRing(float3 p,float3 view,float3 surface){
    float2 uv=gtrAperture(p);
    float radius=length(uv);
    float2 axis=float2(view.x*sign(p.x),view.y);
    float2 rel=uv-axis*.058;
    float band=length(rel);
    float ribs=mould(band*12.);
    float angle=atan2(rel.y,rel.x+1e-6);
    float cells=mould(angle*3.183099);
    float flutes=mould(angle*9.5493);
    float diode=saturate(.52+.48*cells)*exp2(-270.*(band-.72)*(band-.72));
    float channel=rangeMask(radius,.54,.918);
    float edgeBand=rangeMask(radius,.912,.957)+rangeMask(radius,.498,.561);
    float linings=1.-.64*edgeBand;
    float detail=.85+.121*ribs+.139*flutes+.176*cells;
    float bright=channel*(.166*diode+.071*detail);
    float3 crystal=float3(.68,.004,.0018)*bright*linings;
    float through=.37+.168*detail+.11*diode;
    float edge=1.-.68*smoothstep(.94,.995,radius);
    float3 body=(surface*through+crystal)*edge;
    float beam=(.34+1.18*diode+.26*detail)*channel;
    return body+float3(1.,.007,.002)*beam*(.679*_Head+4.87*_Brake);
}
void vehicleLens(float k,float3 p,float2 uv,float3 view,float nv,float3 highlight,
                 inout float3 c,inout float3 emission,inout float coat) {
    float side=sign(p.x);
    float2 look=float2(view.x*side,view.y);
    float2 glint=float2(highlight.x*side,highlight.y);
    coat=.92;
    if(k==20||k==21){
        bool strip=abs(p.x)<.156;
        float2 loc=strip?float2(p.x/.071,(p.y-.96)/.014):uv;
        float radius=strip?max(abs(loc.x),abs(loc.y)):length(loc);
        float2 refracted=loc-.115*look*saturate(1.08-radius*radius);
        float radial=length(refracted);
        float ring=mould(radial*14.86);
        float sector=mould(atan2(refracted.x,refracted.y+.00001)*6.3662);
        float prism=reflector(refracted*float2(7.77,10.39));
        float die=1.-smoothstep(.934,1.02,radius);
        float bead=rangeMask(radius,.86,.912)+.7*rangeMask(radius,.947,.969);
        float edge=rangeMask(radius,.915,.944);
        float mask=1.-.57*edge;
        float inner=rangeMask(radius,.346,.418);
        float2 specAxis=refracted-.47*glint;
        float pool=saturate(1.-length(specAxis));
        float hot=pow(pool,3.3)*1.53;
        float outer=.42+(.40-.22*loc.y)*saturate(radial);
        float light=strip?.73+.23*mould(p.x*106.):(.87+.19*ring+.135*sector)*lerp(1.,prism,.672);
        float focus=strip?1.:.41+.56*saturate(1.29-abs(radial-.54)*2.17)+hot;
        float hoop=1.+.24*inner+.51*bead;
        c*=die*mask*hoop*max(.12,light*(outer+hot*.86));
        c+=die*float3(.047,.008,.004)*bead;
        if(k==20){
            // Keep the lamp cup behind its cover. A stop filament sends a
            // narrow warm flux through the centre and a larger, dimmer
            // bundle through the annular reflector. The cover still carries
            // the exterior highlights when the bulb is on.
            float2 bulb=loc-.194*look;
            float pupil=exp2(-47.*dot(bulb,bulb));
            float crown=rangeMask(radial,.433,.821);
            float seam=rangeMask(radial,.333,.434)+.72*rangeMask(radius,.837,.888);
            float blaze=exp2(-112.*(radial-.602)*(radial-.602));
            float spoke=mould(atan2(refracted.y,refracted.x+.00001)*2.54648);
            float optics=max(.031,.751+.207*ring+.159*sector+.19*spoke+.317*(prism-.78));
            float fresnel=lerp(.49,1.,saturate(nv*1.421));
            float shade=saturate(.66+loc.y*.358-.21*loc.x*loc.x);
            float filament=exp2(-144.*(bulb.x*bulb.x+3.*bulb.y*bulb.y));
            float cup=(.229+.44*crown+.615*blaze+.314*shade+.386*pupil)*
                      (1.-.76*seam)*lerp(.248,1.,optics);
            // The high-mounted stop light is independent of the tail
            // filament and only follows the service brake switch.
            float current=strip?0.:.004+.152*_Head;
            float pulse=strip?(.872+.281*mould(p.x*101.))*(1.-.437*abs(loc.x)):
                (cup*(1.-.413*edge)+.186*bead)*fresnel;
            float window=1.-smoothstep(.734,1.02,radius);
            float ringLamp=.173+.214*bead+.473*crown+.69*blaze+.197*shade;
            float idle=current*ringLamp*light*(1.-.806*seam)*(.14+.86*window);
            float punch=_Brake*pulse*(strip?1.68:1.56)*(.244+.756*window);
            emission=float3(1.,.0054,.00136)*die*(idle+punch);
            if(!strip){
                bool large=abs(p.x)>.497;
                float core=(pupil*.541+filament*1.43);
                float outerSpot=.097*exp2(-52.*(radial-.577)*(radial-.577))*(1.+.47*spoke);
                float direct=(large?core:0.)*(.212*_Head+1.786*_Brake);
                emission+=float3(1.25,.086,.015)*die*(direct+outerSpot*(.394*_Head+1.17*_Brake));
                c*=.79*(1.-.48*seam)*(.32+.68*window);
            }
        }else{
            // Amber centre lens. A parked indicator catches ambient
            // highlights, but is not illuminated by the stop switch.
            c*=.79*mask;
            emission=float3(.0011,.00023,.0001)*light*focus*die;
        }
        return;
    }
    if(k==25){
        // BNR34. The three recesses occupy different planes. The
        // outer low-beam bowl illuminates the road, the inner high-beam
        // bowl catches reflected light, and a small sidelight remains.
        float ax=abs(p.x);
        bool main=p.z>1.866&&p.z<1.944;
        bool inboard=p.z>=1.944;
        float2 center=inboard?float2(.4541,.6193):main?float2(.5805,.626):float2(.664,.630);
        float2 q=(float2(ax,p.y)-center)/(main?float2(.081,.052):float2(.068,.052));
        float2 v=q-.27*look;
        float radius2=dot(v,v);
        float rings=.94+.181*mould(sqrt(radius2)*6.25);
        float body=reflector(q*float2(5.11,4.72));
        float silver=body*rings;
        c*=silver*(.187+.63*exp2(-6.*radius2)+.226*rangeMask(length(q),.74,.89));
        float light=main?dippedCup(q,float3(look,view.z),_Head):0.;
        float park=inboard?.008+.028*exp2(-3.*radius2):.021+.216*exp2(-13.*radius2);
        emission=float3(1.02,1.,1.013)*(light*clamp(.445+.579*silver,.274,1.64)+_Head*park*silver);
        return;
    }
    bool narrow=abs(p.x)>.8&&p.z<1.1;
    float2 q=narrow?float2(p.z,p.y):p.xy;
    float2 loc=k==24||abs(p.x)>.34?float2(0,0):uv;
    float radius=max(abs(loc.x),abs(loc.y));
    float edge=rangeMask(radius,.81,.94);
    float faceted=reflector((q-look*.0083)*float2(124.,180.));
    float filament=1.-saturate(length(loc-.43*look));
    float bulb=pow(filament,2.3);
    float light=faceted*(.53+.27*loc.y+.35*edge+.82*bulb);
    light*=1.-smoothstep(.924,1.013,radius)*.87;
    c*=light;
    if(k==24)emission=float3(.0034,.00087,.00012)*light;
    if(k==22)emission=float3(.023,.001,.00051)*light*_Head*_RainState.x;
    if(k==23){
        float2 r=_Model==1?(float2(abs(p.x),p.y)-float2(.619,.77))/float2(.077,.039):uv;
        float hot=exp2(-4.*dot(r,r));
        float shape=1.-smoothstep(.638,1.16,dot(r*r,r*r));
        emission=float3(1,.924,.782)*light*(_Reverse*(.174+.471*shape+3.694*hot)+.0018);
    }
}
#endif
