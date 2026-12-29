#ifndef SIM_SEALED_BEAM
#define SIM_SEALED_BEAM
// Project the existing lens mesh into the coordinate frame of the lamp
// at its mechanical stop. The moulded grooves, mirrored bowl and filament
// remain registered to the lamp as the buckets rotate below that stop.
float lensEdge(float2 p,float radius){
    float2 q=abs(p)-(1.-radius);
    return length(max(q,0.))+min(max(q.x,q.y),0.)-radius;
}
float lensBand(float d,float w,float blur){return 1.-smoothstep(w,w+blur,abs(d));}
float3 sealedBeam(float3 localPoint,float3 world,float3 V,float3 L,float3 sky,float3 key,
                  float lod,bool fd){
    bool fixedLens=!fd&&_Blades.w<.1;
    float id=_Model;
    float a=radians(fd?31.:_Blades.w);
    float s=sin(a),c=cos(a);
    float hand=sign(localPoint.x);
    float3 up=normalize(mul((float3x3)unity_ObjectToWorld,float3(0.,c,s)));
    float3 forward=normalize(mul((float3x3)unity_ObjectToWorld,float3(0.,-s,c)));
    float3 across=normalize(mul((float3x3)unity_ObjectToWorld,float3(hand,0.,0.)));
    float3 eye=float3(dot(V,across),dot(V,up),dot(V,forward));
    float2 centre=fd?float2(.592,-.025):_Reflector.xy;
    float2 size=fd?float2(.094,.051):_Reflector.zw;
    float2 xy=float2(abs(localPoint.x),localPoint.y*c+localPoint.z*s+((fd||fixedLens)?0.:_Socket));
    float lampPower=1.,facet=0.,ribCount=12.;
    bool circular=false,outerPane=false;
    if(fixedLens){
        // The glass can span two individual bowls. Work in the coordinates
        // of the nearer bowl, keeping the main beam and fog lamps unpowered.
        float2 second=float2(-3.,0.),dims=size;
        circular=true;
        if(id==9.){second=float2(.414,.584);dims=float2(.056,.056);outerPane=true;ribCount=9.;}
        if(id==10.){second=float2(.492,.622);ribCount=12.;}
        if(id==12.){ribCount=9.;facet=.84;}
        if(id==13.){second=float2(.442,.662);outerPane=true;ribCount=12.;}
        if(id==14.){
            second=float2(.454,.68);dims=float2(.067,.047);circular=false;ribCount=8.;
            if(xy.y<.593){second=float2(.54,.503);dims=float2(.089,.047);}
        }
        if(id==15.){ribCount=9.;facet=.16;}
        if(id==16.){ribCount=10.;facet=.42;}
        if(id==19.){second=float2(.337,.624);dims=float2(.061,.062);ribCount=14.;facet=.61;}
        if(id==20.){circular=false;ribCount=21.;}
        if(id==24.){second=float2(.49,.59);ribCount=13.;facet=.34;}
        if(id==26.){second=float2(.39,.616);ribCount=10.;facet=.57;}
        if(id==27.){second=float2(.636,.637);dims=float2(.036,.038);ribCount=10.;facet=1.;}
        if(id==37.){ribCount=16.;facet=.84;}
        if(id==60.){second=float2(.831,.354);dims=float2(.078,.078);ribCount=10.;facet=.71;}
        if(id==63.){ribCount=12.;facet=.34;}
        if(id==64.){ribCount=16.;facet=.74;}
        if(id==65.){ribCount=9.;facet=.86;}
        float r1=length((xy-centre)/size),r2=length((xy-second)/dims);
        if(r2<r1){centre=second;size=dims;lampPower=id==60.?.77:0.;ribCount*=.828;}
        if(id==9.&&xy.x>.65||id==10.&&xy.y<.53||id==16.&&xy.y<.377||
           id==26.&&xy.y<.399||id==27.&&xy.y<.49)lampPower=0.;
    }
    float2 p=(xy-centre)/size;
    bool roundUnit=(!fd&&_Model==7.)||circular;
    bool ns=!fd&&_Model==8.;
    float d=roundUnit?length(p)-1.:lensEdge(p,fd?.28:ns?.137:.176);
    float aa=max(.007,min(.23,fwidth(d)));
    float edge=1.-smoothstep(-.079-aa,-.051+aa,d);
    float bead=lensBand(d+.053,.017,aa);
    float facing=saturate(eye.z);
    float spread=max(.008,min(.5,max(fwidth(p.x),fwidth(p.y))));
    // Broad cut-glass prisms in different zones redistribute the
    // beam. Filter groove edges and the filament separately.
    float horizontal=fixedLens?2.+.5*fmod(id,4.):2.35;
    float level=floor((p.y+1.)*horizontal);
    float lane=frac((p.y+1.)*horizontal);
    float field=step(.05,p.y);
    float ribs=fixedLens?ribCount:fd?13.:roundUnit?11.:ns?17.:14.;
    float rate=lerp(.81,1.23,step(.5,frac(.33*level)));
    float clocking=fixedLens?.019*fmod(id,3.)-.019:0.;
    float row=(p.x+.019*level+.022*p.x*p.y+clocking*p.y)*ribs*lerp(1.,rate,.75);
    float cover=fd?.95:ns?.28:roundUnit?.74:_Model==6.?.55:.68;
    if(fixedLens)cover=outerPane?.47:id==14.?.837:circular?.77:.63;
    float groove=mould(row);
    float ribAA=1.-smoothstep(.18,.55,fwidth(row));
    float split=(1.-smoothstep(.009,.026+spread*horizontal,min(lane,1.-lane)))*
        (1.-smoothstep(.024,.117,spread));
    // A pressed flute has a smoothly rounded lip. Keep the polished front
    // almost continuous. Refract the surface behind it, never the bulb itself.
    float slope=sin(row*6.2831853)*.45*ribAA;
    float arc=mould(row*.489+.067*p.y)+.16*mould(p.y*9.16+.31*level);
    if(fixedLens){
        arc+=facet*.49*mould(length(p)*7.8+.62*p.y);
        split*=.68;
        if(outerPane)slope*=.66;
    }
    float rib=saturate(.69+cover*(.268*groove+.117*arc));
    float3 tangent=across*(p.x*(roundUnit?.216:.107)+slope*.009)
                 +up*(p.y*(roundUnit?.201:.129)+.0027*arc);
    if(outerPane)tangent=across*(.22*sign(xy.x)+.057*p.x+slope*.007)+up*(p.y*.038);
    float3 pane=normalize(forward+tangent);
    // Light reflected at the first glass/air surface, kept separate from
    // light passing twice through the prism to the concave silver bowl.
    float fres=.042+.854*pow(1.-saturate(dot(pane,V)),5.);
    float3 returnRay=reflect(-V,pane);
    float3 outer=simReflect(world,returnRay,clamp(lod+.41,.58,5.4));
    float sun=pow(saturate(dot(returnRay,L)),246.);
    float windowEdge=lensBand(p.y-.29-.23*p.x-.42*eye.y,.012,spread*.46);
    float3 glint=outer*(fres+.14*bead+windowEdge*.219)+key*sun*(.87+2.6*fres);
    // These glass shells are now separate reflective surfaces. Keep just
    // the secondary, refracted return on the inner pressed optical face.
    if(id==64.||id==65.)glint*=.29;
    float2 phi=eye.xy/max(.65,eye.z);
    float2 v=p-phi*float2(.245,.284);
    v.x+=slope*.026*cover;
    v.y+=.0039*arc*cover;
    float2 q=ns?float2((v.x-.478*sign(v.x))/.472,v.y/.858):v;
    float r=length(q);
    float rim=lensBand(r-.797,.034,spread);
    float housing=ns?1.-smoothstep(.93,1.1,r):1.;
    float3 bowlNormal=normalize(forward-across*q.x*.718-up*q.y*.678);
    float3 chrome=simReflect(world,reflect(-V,bowlNormal),clamp(lod+.97,1.14,5.73));
    float3 fieldLight=sky+.364*key*saturate(dot(L,forward));
    float cup=.237+.582*abs(q.y)+.064*arc+.082*mould(r*6.);
    float3 silver=chrome*(.378+.394*rib)+fieldLight*(max(.061,cup)*.51+.228*rim+.39*bead);
    silver*=lerp(.27,1.,housing)*(.763+.266*rib-.182*split);
    float3 surround=fieldLight*(.048+.192*bead)+outer*(.039+.213*bead);
    if(fixedLens){
        float ridge=lensBand(r-.892,.014,spread);
        float wedge=lensBand(q.y+.34+.17*q.x*q.x,.018,spread);
        float brushed=.764+.09*mould(atan2(q.y,q.x+.00001)*5.73)+.13*mould(8.*r);
        silver*=brushed*lerp(.692,.922,lampPower);
        silver+=chrome*(.124*ridge+.105*wedge);
        surround=fieldLight*(.022+.119*bead)+chrome*(.035+.163*bead);
        if(outerPane)surround+=fieldLight*(.019+.018*groove);
    }
    float3 body=lerp(surround,silver,edge);
    float lip=smoothstep(.675,1.,abs(p.x))+.49*smoothstep(.63,1.,abs(p.y));
    float socket=lensBand(r-.17,.024,spread)*smoothstep(.35,.8,facing);
    body=body*(1.-.21*socket)+outer*(.12*rim+.064*socket);
    float fade=saturate(1.-lip*.64);
    float2 h=q+phi*float2(.168,.197);
    float detail=1.-smoothstep(.023,.138,spread);
    float2 bulbSpace=float2(h.x*1.16,h.y+.036);
    float tube=length(bulbSpace);
    float cap=(1.-smoothstep(.133,.162+spread,tube))*detail;
    float collar=lensBand(tube-.176,.013,spread);
    float quartz=lensBand(tube-.117,.007,spread);
    float wire=lensBand(abs(h.x)-.081,.005,spread)*lensBand(h.y+.113,.084,spread);
    float3 socketMetal=chrome*(.19+.36*saturate(-h.y*6.))+fieldLight*(.036+.127*quartz);
    body=lerp(body,socketMetal,cap*edge*.84);
    body+=edge*detail*(.21*collar*chrome+fieldLight*(.23*quartz+.113*wire));
    float3 light=0.;
    if(_Head>.001){
        float lit=ns?smoothstep(-.041,.05,p.x):lampPower;
        // A horizontal tungsten filament, its folded reflection, and
        // the cutoff in the silver cup. No radial sprite over the lens.
        float width=.022+min(.34,spread)*.517;
        float coil=lensBand(h.y+.036-.022*h.x,.020,width)*lensBand(h.x,.123,width);
        float quartzGlow=exp2(-41.*dot(bulbSpace,bulbSpace));
        coil=coil*(.92+.08*mould(33.*h.x))+.409*quartzGlow+.145*quartz;
        float fold=lensBand(abs(q.y+.042)-(.22+.139*q.x*q.x),.032,width)*lensBand(q.x,.745,width);
        float fan=.043+.187*rib+.036*field+.042*arc;
        float striation=max(.29,.65+.214*groove+.116*arc+.078*mould(7.47*q.x+q.y*1.71));
        float cut=1.-.63*smoothstep(.123,.56,q.y-.093*q.x);
        float silverBand=exp2(-21.*abs(abs(q.y-.143*q.x)-.498))*striation;
        float parabolic=1.-smoothstep(.122,.306+spread,abs(q.y+.068+.131*q.x*q.x));
        float hotStrip=parabolic*max(.08,.61+.166*arc+.183*groove);
        float axis=exp2(-12.*eye.x*eye.x-72.*(eye.y+.034)*(eye.y+.034));
        float power=.056+.88*axis+.029*facing;
        float output=max(.024,fan+.113*rim-.131*split)*cut+.4*silverBand;
        output+=(hotStrip*.94+fold*.42)*striation*fade*cut+coil*4.12;
        if(fixedLens){
            // Different filament shields and flute pitch break up the
            // reflection in older sealed units and later ellipsoidal lamps.
            float visor=id==9.||id==26.?1.:id==20.||id==14.?.72:.24;
            float position=length(float2(q.x*1.09,q.y-.136));
            float mask=(1.-smoothstep(.148,.211+spread,position))*visor;
            output=output*(1.-.926*mask)+.31*visor*lensBand(position-.239,.049,spread);
            output+=.411*visor*exp2(-6.*abs(q.y+.177+.211*q.x))*striation;
        }
        output*=lerp(.698,1.08,rib)*(.47+.53*fade);
        float filter=saturate(1.-spread*.636);
        output=lerp(.487,output,filter);
        float3 bulb=ns?float3(1.125,1.,.769):float3(1.245,.945,.585);
        if(fixedLens){
            float arcBand=lensBand(h.y-.311+h.x*h.x*.413,.053,spread);
            output=(output*.856+.384*arcBand*striation+.177*rim)*lerp(1.,1.33,facet);
            if(id==9.||id==15.||id==26.)bulb=float3(1.179,.971,.741);
        }
        light=bulb*_Head*edge*lerp(.009,1.,lit)*housing*output*(.225+power*2.72)*(.086+.914*facing);
    }
    float3 result=body*(1.-fres)+glint+light;
    float back=smoothstep(.04,.27,eye.z);
    if(fixedLens){
        float3 outerLens=surround+glint*lerp(.96,.335,saturate(d));
        result=lerp(result,outerLens,smoothstep(.03,.32,d));
        if(id==9.&&xy.x>.65){
            float flute=.74+.18*mould(xy.x*184.)+.079*mould(xy.y*135.);
            result=glint+float3(.504,.151,.016)*flute*(fieldLight*.815+_Head*.162);
        }
        if(id==10.&&xy.y<.53||id==16.&&xy.y<.377||id==26.&&xy.y<.399||id==27.&&xy.y<.49){
            float3 aux=fieldLight*(.141+.041*mould(xy.x*176.))+outer*.168;
            result=glint*.72+aux;
        }
    }
    return lerp(surround,result,back);
}
#endif
