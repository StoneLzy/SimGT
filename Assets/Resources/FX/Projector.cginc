#ifndef SG_ELLIPSOIDAL_OPTICS
#define SG_ELLIPSOIDAL_OPTICS
// Project through the existing lamp mesh onto the optical carrier, in metres.
// The moulding and the projector are separate layers. Angle-dependent depth
// and a shutter give a different appearance head-on and above the cutoff.
float3 projectorUnit(float3 pt,float3 world,float3 N,float3 V,float3 L,float3 ambient,float3 key,float lod){
    float id=_Model;
    float3 up=normalize(mul((float3x3)unity_ObjectToWorld,float3(0.,1.,0.)));
    float3 ahead=normalize(mul((float3x3)unity_ObjectToWorld,float3(0.,0.,1.)));
    float3 right=normalize(mul((float3x3)unity_ObjectToWorld,float3(sign(pt.x),0.,0.)));
    float3 v=float3(dot(right,V),dot(up,V),dot(ahead,V));
    float2 uv=float2(abs(pt.x),pt.y);
    float2 reach=v.xy/max(.6,v.z);
    bool modules=id==17.||id==33.;
    bool enclosed=id==18.||id==22.||id==31.||id==34.||id==35.||modules;
    float3 face=reflect(-V,N);
    float fresnel=.038+.662*pow(1.-saturate(dot(N,V)),5.);
    float3 reflection=simReflect(world,face,clamp(.43+lod,.53,5.85));
    float3 casing=reflection*fresnel+key*.94*pow(saturate(dot(face,L)),238.);
    float3 env=ambient+.467*key*saturate(dot(N,L));
    float3 housing=env*float3(.025,.029,.034)+reflection*.019;
    float power=1.;
    float2 aim=_Reflector.xy,size=max(_Reflector.zw,.001);
    float2 port=uv;
    float extrusion=.003;
    // Individual LC projectors sit behind one continuous outer lens.
    // Resolve them from their real fore-aft seats, including the top unit.
    if(_Blades.y==36.){
        bool upper=pt.z<1.85;
        aim=upper?float2(.715,.675):uv.x>.679?float2(.709,.631):float2(.649,.643);
        size=float2(.034,.0228);
        power=upper?.57:.83;
    }
    // The RZ has three independent mirror bowls at different depths. Use
    // each source centre and its elliptical aperture in the vehicle frame.
    if(_Blades.y==37.){
        bool inner=uv.x<.543;
        bool outer=uv.x>.619;
        aim=inner?float2(.5081,.7151):outer?float2(.6569,.7642):float2(.5811,.7387);
        size=inner?float2(.0342,.0447):outer?float2(.0401,.052):float2(.0372,.049);
        extrusion=.012;
        power=inner?.45:outer?.79:.87;
    }
    // A single source mesh also carries the unlit secondary lamp.
    if(id==30.&&uv.x>.801){
        aim=float2(.879,.441);size=float2(.056,.055);power=0.;
    }
    if(id==22.&&uv.y<.643){
        aim=float2(.626,.571);size=float2(.063,.057);power=0.;
    }
    if(id==18.){size=float2(.101,.096);extrusion=.046;}
    if(id==22.&&power>0.){size=float2(.08,.074);extrusion=.022;}
    if(id==31.){
        size=float2(.081,.077);extrusion=.052;
        if(uv.y>.598&&uv.x>.67){aim=float2(.716,.635);size=float2(.051,.048);power=0.;}
    }
    if(id==17.){
        // Two tapered banks divided by the real vertical support.
        bool outside=uv.x>.79;
        float base=outside?.86:.72;
        float offset=clamp(floor((uv.y-.304)/.078),0.,3.);
        aim=float2(base+(offset-1.5)*.006,.343+offset*.078);
        size=float2(.047,.033);power=outside?.42:1.;extrusion=.019;
    }
    if(id==33.){
        // The outer lens runs over two banks of four shallow reflectors.
        float s=uv.x>.683?1.:-1.;
        float row=clamp(floor((uv.y-.34)/.076),0.,3.);
        aim=float2(.683+s*.062+(row-1.5)*.004,.378+row*.076);
        size=float2(.05,.0345);power=.92-.112*row;extrusion=.016;
    }
    if(id==34.){
        float k=clamp(floor((uv.x-.562)/.098),0.,2.);
        aim=float2(.611+.098*k,.602+.009*k);
        size=float2(.045,.043);power=.45+.35*k;extrusion=.016;
    }
    if(_Blades.y==38.){
        // Three two-by-two LED banks plus inboard auxiliary lights.
        float row=clamp(floor((uv.x-.562)/.0915),0.,2.);
        aim=float2(.607+.0915*row,.576+.005*row);
        aim+=float2(uv.x<aim.x?-.015:.015,uv.y<aim.y?-.013:.013);
        size=float2(.0148,.0135);power=.59;extrusion=.005;
        if(uv.x<.488){aim=float2(.418,.555);size=float2(.033,.027);power=.49;}
    }
    if(_Blades.y==39.){
        bool second=uv.x>.61;
        aim=second?float2(.708,.574):float2(.497,.551);
        size=float2(.047,.025);power=second?.97:.73;extrusion=.008;
    }
    if(_Blades.y==41.){
        // Staggered row of three independent AMG main beams.
        float bank=clamp(floor((uv.x-.629)/.062),0.,2.);
        aim=float2(.660+.062*bank,.575+.0145*bank);
        size=float2(.030,.024+.006*bank);power=.715;extrusion=.009;
    }
    if(_Blades.y==42.){
        // The six GR modules are mounted in two offset rows.
        float bank=clamp(floor((uv.x-.493)/.073),0.,2.);
        bool upper=uv.y>.508+.006*bank;
        aim=upper?float2(.539+.0645*bank,.525+.0075*bank):
                  float2(.525+.075*bank,.490+.0065*bank);
        size=float2(upper?.031:.035,.0186);power=upper?.482:.63;extrusion=.006;
    }
    if(_Blades.y==43.){
        bool outer=uv.x>.730;
        aim=outer?float2(.757,.612):float2(.704,.594);
        size=float2(.0265,.026);power=outer?.788:.989;extrusion=.0075;
    }
    if(_Blades.y==45.){
        // The four guide inserts of the 992 surround one recessed lens.
        aim=float2(.688,.706);size=float2(.036,.027);
        power=.967;extrusion=.008;
    }
    if(_Blades.y==46.){
        // G80 lamp cartridges have distinct heights and fore-aft seats.
        bool outer=uv.x>.566;
        aim=outer?float2(.640,.672):float2(.492,.650);
        size=float2(outer?.033:.031,.012);power=outer?.995:.759;extrusion=.006;
    }
    float3 directOptic=0.;
    if(id==29.||_Blades.y==44.){
        // These are small real diode surfaces. Let their own silhouette
        // determine coverage rather than projecting a second circular mask.
        float facets=.84+.12*mould(uv.x*252.)+.061*mould(uv.y*321.);
        float mask=smoothstep(.06,.57,v.z);
        float falloff=exp2(-12.*v.x*v.x-78.*v.y*v.y);
        directOptic=casing+env*.127+float3(.814,.934,1.12)*(_Head*facets*(.782+falloff*3.15)*mask);
    }
    if(id==23.){
        // The Honda's source geometry contains a luminous annulus and a
        // transparent centre, handled separately on the outer cover.
        float u=length((uv-aim)/size);
        float lineShape=lensBand(u-.932,.062,.021+min(.15,fwidth(u)));
        directOptic=casing+env*.158+float3(.895,.962,1.084)*_Head*(.7+lineShape*1.61);
    }
    float2 p=(port-aim-reach*extrusion)/size;
    float aa=clamp(max(fwidth(p.x),fwidth(p.y)),.004,.46);
    float r=length(p);
    float d=modules?lensEdge(p,.38):r-1.;
    float edge=1.-smoothstep(-.015-aa,.062+aa,d);
    float rim=lensBand(d+.096,.053,aa);
    float ring=lensBand(d+.226,.014,aa);
    float axis=smoothstep(.18,.91,v.z)*exp2(-13.*v.x*v.x-86.*(v.y+.019)*(v.y+.019));
    float2 inner=p-reach*.184;
    float2 ball=clamp(p,-1.19,1.19);
    float3 pane=normalize(ahead+right*ball.x*.663+up*ball.y*.729);
    float3 bowl=normalize(ahead-right*ball.x*.84-up*ball.y*.725);
    float3 glass=simReflect(world,reflect(-V,pane),clamp(.19+lod,.45,5.8));
    float3 silver=simReflect(world,reflect(-V,bowl),clamp(lod+.96,1.13,6.));
    float angle=atan2(inner.y,inner.x+.00001);
    float fine=mould(3.82*angle);
    float ripple=mould(8.913*angle);
    float iris=length(inner);
    float stepRing=lensBand(iris-.47,.029,aa);
    float seat=.135+.243*abs(inner.y)+.075*fine+.038*ripple;
    float3 relief=silver*(.163+.32*rim+.037*fine)+env*(seat*.464+.43*ring+.32*rim);
    // Glass edge highlights and the silver retaining ring stay visible
    // when dipped beam is off. There is no emissive point on the cap.
    float3 meniscus=glass*(.061+.178*stepRing+.296*ring)*float3(.813,.946,1.15);
    float hood=1.-smoothstep(-.073-aa,-.016+aa,inner.y-inner.x*.096);
    float focus=1.-smoothstep(.36-aa*.33,.543+aa,iris);
    float arc=lensBand(inner.y+.123-.075*inner.x,.061,.032+.48*aa)*
              lensBand(inner.x,.286,.041+aa);
    float glint=lensBand(iris-.422,.02,aa)*saturate(-inner.y*2.);
    float group=.0;
    // The return from the front coating slides across the stationary
    // emitter. Filter out the retaining lip below its pixel footprint.
    float micro=1.-smoothstep(.024,.139,aa);
    float lensR=length(p-reach*.054);
    float rimLight=lensBand(lensR-.417,.009,aa);
    float glassCut=lensBand(p.y-.206+.28*p.x*p.x-.12*reach.y,.018,aa)*focus;
    meniscus+=glass*float3(.68,.889,1.03)*(rimLight*.116+glassCut*.139)*micro;
    relief*=1.-.205*micro*focus;
    if(modules){
        float2 cell=abs(inner);
        float facet=.69+.22*mould(2.9*inner.y)+.074*mould(4.*inner.x);
        float bar=lensBand(cell.y-.283,.082,aa)*lensBand(cell.x,.539,aa);
        float die=lensBand(cell.x,.351,aa)*lensBand(cell.y,.117,aa);
        float kerf=lensBand(cell.x-.13,.007,aa)*die*micro;
        float phosphor=lensBand(cell.x-.316,.012,aa)*lensBand(cell.y,.111,aa);
        relief=relief*(1.-.41*die*micro)+env*(.065*die+.17*phosphor)*micro;
        group=(die*4.47-.81*kerf+bar*.58+facet*(.23+.338*hood+.15*rim))*saturate(1.17-.32*r);
        relief*=float3(.891,.932,1.)*(.68+.31*facet);
    }else{
        float shield=lensBand(inner.y+.053-inner.x*.096,.011,aa)*focus;
        float barrel=lensBand(iris-.35,.021,aa);
        relief+=micro*(env*(.145*shield+.078*barrel)+silver*barrel*.124);
        group=focus*(.19+.833*hood+.288*stepRing)+arc*4.92+.493*glint+.108*ring+.068;
        if(id==18.||id==22.){
            // Segmented reflector behind a curved clear road-car cover.
            float hy=inner.y+.134*inner.x*inner.x;
            float row=floor((hy+.05)*6.8);
            float strips=.677+.293*mould(hy*6.8)+.099*mould(3.9*inner.x+.113*row);
            float3 rf=normalize(ahead-right*(.97*inner.x)+up*(.28*strips-.18*row));
            float3 bright=simReflect(world,reflect(-V,rf),clamp(.87+lod,1.,6.));
            float baffle=1.-smoothstep(.156-aa,.18+aa,iris);
            float stay=lensBand(inner.y,.018,aa)*lensBand(inner.x,.67,aa);
            float flash=lensBand(iris-.204,.027,aa);
            group=(.22+.3*hood+.346*flash+.094*iris)*strips+.061*ring+.26*glint;
            relief=bright*(.29+.192*strips)+env*float3(.92,.965,1.)*(.11+.134*strips+.42*rim);
            relief=lerp(relief,glass*.39+env*(.06+.28*flash),max(stay,baffle));
            group*=1.-.92*max(stay,baffle);
            meniscus=glass*.041;
        }
    }
    float3 bulb=_Blades.x<.5?float3(1.205,.963,.706):_Blades.x<1.5?
                float3(.93,1.,1.126):float3(.856,.964,1.14);
    if(id==34.)bulb=float3(1.34,1.013,.157);
    float factor=smoothstep(.059,.47,v.z)*(.442+3.272*axis);
    float3 energy=bulb*power*_Head*factor*lerp(group,.427,smoothstep(.127,.575,aa));
    float3 mount=lerp(housing,relief,edge);
    float barBack=exp2(-52.*(d-.145)*(d-.145));
    if(enclosed){
        float baffles=exp2(-39.*abs(frac(uv.y*93.)-.5));
        mount+=env*(.03+.055*baffles+.036*barBack);
    }
    if(id==18.||id==22.){
        // The top repeater has a fluted lens of its own. Keep it unlit.
        float range=id==22.?uv.y-.789:uv.y-.826+(uv.x-.606)*.378;
        float sx=id==22.?uv.x-.552:uv.x-.647;
        float band=lensBand(range-.024,.024,.004)*lensBand(sx,.08,.009);
        float stripe=mould(uv.x*162.+.035*mould(range*218.));
        float3 chrome=reflection*(.203+.067*stripe)+env*(.249+.112*stripe);
        mount+=env*.28*lensBand(range,.003,.002)*lensBand(sx,.081,.008);
        mount=lerp(mount,chrome,band);
        energy*=1.-band;
    }
    if(id==30.){mount+=.135*env*(1.+rim);energy*=2.46;}
    if(id==33.||id==17.){
        float guide=id==33.?uv.x-.683-.051*(uv.y-.493):uv.x-.664-.075*(uv.y-.47);
        float bridge=lensBand(guide,.005,.002)*lensBand(uv.y-.49,.136,.01);
        mount+=bridge*(env*.42+float3(.71,.832,1.)*_Head*.9);
    }
    if(id==35.){
        // 992: four small running-light guides around a single recessed
        // projector. View-dependent pupil shift is behind the sloped lens.
        float2 carrier=float2(p.x-.19*p.y,p.y);
        float2 dots=abs(carrier)-float2(.511,.452);
        float guide=lensBand(dots.x+.113*dots.y,.131,.029+.53*aa)
                   *lensBand(dots.y,.063,.023+.46*aa);
        float chip=lensBand(dots.y,.018,.035+aa*.52)*lensBand(dots.x,.121,.048+aa*.58);
        float2 lensPoint=(carrier-.15*reach)*float2(2.1,2.67);
        float sphere=length(lensPoint);
        float main=1.-smoothstep(.848-aa,.99+aa,sphere);
        float alloy=lensBand(sphere-.916,.05,.041+aa);
        float channel=lensBand(length(carrier)-.887,.027,.02+aa);
        float wings=lensBand(dots.y,.118,.015+aa)*lensBand(dots.x,.218,.028+aa);
        float bar=lensBand(lensPoint.y+.123,.092,.096+aa)*lensBand(lensPoint.x,.657,.07+aa);
        float3 glow=float3(.848,.936,1.115);
        mount=lerp(housing,relief*.63,main);
        mount+=env*(.183*channel+.42*guide+.347*alloy+.09*wings)+silver*(.19*wings+.24*alloy);
        meniscus=glass*(.025+.155*main+.099*channel);
        float low=main*(.233+.654*hood+bar*3.1)*(.342+3.07*axis);
        energy=glow*_Head*(low+guide*1.68+chip*1.864+.024*channel)*smoothstep(.06,.542,v.z);
        energy=lerp(energy,glow*_Head*.52,smoothstep(.16,.54,aa));
    }
    float clear=enclosed?1.:.37;
    float3 hoodLight=mount+edge*(meniscus+energy)+casing*clear;
    return max(0.,id==23.||id==29.||_Blades.y==44.?directOptic:hoodLight);
}
#endif
