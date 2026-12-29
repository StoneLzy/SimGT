#ifndef SG_FLEET_OPTICS
#define SG_FLEET_OPTICS
// Positions and dimensions are measured on the specific lamp supports.
// Projector, brake, reverse and marker inputs are independent. The lifted
// projector's normal follows the actual hinge, even when a replay is paused.
float4 _Reflector, _Lens, _Blades;
float _Socket;
// Average a finite-width light strip over the pixel. The effective
// half-width is the integral of the original smooth edge. At a normal
// close-up distance keep the exact lens profile.
float stripCoverage(float offset,float inner,float outer){
    float radius=.5*(inner+outer);
    float pitch=max(.0001,fwidth(offset));
    float halfSpan=.5*pitch;
    float overlap=max(0.,min(radius,offset+halfSpan)-max(-radius,offset-halfSpan));
    return lerp(1.-smoothstep(inner,outer,abs(offset)),saturate(overlap/pitch),
                smoothstep(.92*(inner+outer),1.65*(inner+outer),pitch));
}
void fleetOptic(float k,float3 p,float3 v,float4 tex,inout float3 c,inout float3 e){
    float2 plane=float2(abs(p.x),p.y);
    float layout=_Blades.y;
    float3 signal=float3(1.,.0069,.0019);
    float3 white=_Blades.x<.5?float3(1.164,.965,.651):float3(.962,1.,1.127);
    float cells=reflector(float2(plane.x+.221*p.z,plane.y)*float2(134.,155.));
    // These donors have distinct sockets, red emitters, and clear reverse
    // bulbs. Keep the silver carrier and its front reflector off the stop
    // and reverse circuits. 499P and 963 use Cluster as the lamp itself.
    bool separate=layout>=50.&&layout<=60.&&layout!=55.&&layout!=56.;
    if(k==34.&&separate){
        float prism=.865+.135*mould(plane.y*91.+plane.x*12.);
        c=lerp(c,min(c,.51),.7)*(.69+.31*cells)*prism;
        e=0.;
        if(layout==50.&&p.z>1.62&&plane.x<.637){
            float2 loc=(plane-float2(.544,.632))/float2(.098,.064);
            c+=float3(.15,.153,.16)*prism*exp2(-1.41*dot(loc,loc));
            e=white*_Head*prism*exp2(-2.21*dot(loc,loc))*(.074+onAxis(v)*.315);
        }
        return;
    }
    if(k==35.&&separate){
        // Individual pressed reflector cups, with the centre feed separate
        // from the running filament. No fictitious white centre on braking.
        float2 bowl=(plane-_Lens.xy)/float2(.0515,.0515);
        float relief=.92+.108*mould(plane.y*128.)+.077*mould((plane.x-.36*p.z)*142.);
        float feed=1.;
        if(layout==50.){
            float dx=abs(plane.x-.615)-.070;
            bowl=float2(dx/.075,(plane.y-.790)/.067);
            feed=smoothstep(.432,.469,plane.x)*(1.-smoothstep(.729,.797,plane.x));
        }else if(layout==51.){
            bool outer=plane.x>.651;
            bowl=(plane-(outer?float2(.707,.792):float2(.596,.799)))/float2(.0525,.051);
        }else if(layout==52.){
            bool outer=plane.x>.691;
            float2 axis=outer?float2(.742,.972):plane.x<.565?float2(.506,.961):float2(.625,.975);
            bowl=(plane-axis)/float2(outer?.032:.049,.049);
            if(outer)feed=.42;
        }else if(layout==53.){
            // Aftermarket twin guides on the wide-body, plus the high stop.
            bool centre=plane.x<.22;
            float groove=.83+.17*mould(plane.x*83.+p.z*21.);
            c=float3(.143,.002,.001)*groove;
            e=signal*(centre?_Brake*1.52:.331*_Head+1.72*_Brake)*groove;
            return;
        }else if(layout==54.){
            bowl=(plane-_Lens.xy)/float2(.057,.022);
        }else if(layout==57.||layout==58.){
            float h=layout==57.?.074:.082;
            bowl=float2((abs(plane.x-_Lens.x)-h)/h,(plane.y-_Lens.y)/.037);
            relief*=.90+.10*mould(plane.x*89.);
        }else if(layout==60.){
            // Three independent rows of hybrid rear LEDs. The bottom, low
            // red reflector is on a different carrier below the indicator.
            bool band=plane.y<.914;
            float2 o=plane.x<.637?float2(.620,1.054):plane.x<.673?
                     float2(.655,1.041):float2(.701,1.025);
            float u=(plane.x-o.x)*59.;
            float y=(plane.y-o.y)*37.;
            float diode=.5+.5*mould(y);
            float vertical=exp2(-1.92*u*u);
            float chips=vertical*(.38+diode*diode);
            if(band)chips=(.65+.22*mould(plane.x*97.))*
                             exp2(-.88*(plane.y-.826)*(plane.y-.826)*1820.);
            c=float3(.167,.003,.002)*relief*(.71+.35*cells);
            e=signal*(.12+chips)*relief*(.301*_Head+1.83*_Brake);
            return;
        }
        float2 offset=bowl-v.xy*float2(.088,.12);
        float r=length(offset);
        float centre=exp2(-4.5*r*r);
        float ring=exp2(-47.*(r-.718)*(r-.718));
        float prism=.83+.17*mould(r*7.1);
        float rim=1.-smoothstep(.82,1.094,r);
        float glass=(.76+.24*cells)*relief;
        c=float3(.217,.0034,.0017)*glass*(.63+.328*prism+.193*rim);
        float returnLight=.115+.413*rim*prism+.413*ring+.72*centre;
        e=signal*glass*feed*returnLight*(.267*_Head+1.76*_Brake);
        return;
    }
    if(k==38){
        if(layout>=50.&&layout<=53.||layout==60.){
            // Only the filament and its return are bright. In particular
            // the Evo X projects its holder and lead on the same material.
            float2 socket=layout==50.?float2(.464,.633):layout==51.?float2(.696,.606):
                          layout==52.?float2(.575,.648):float2(.658,.518);
            float radius=layout==50.?.013:layout==52.?.017:.038;
            float2 offset=(plane-socket)/radius-.108*v.xy;
            float r=length(offset);
            float rim=exp2(-72.*(r-.747)*(r-.747));
            float bulb=exp2(-24.*dot(offset,offset));
            float core=exp2(-4.38*dot(offset,offset));
            float prism=.85+.15*mould(r*6.5);
            c=(c*.31+(.049+.096*rim)*prism)*cells;
            float current=(.013+.24*core+.72*bulb+.057*rim)*prism;
            if(layout==60.)current=(.058+.029*mould(plane.y*95.+p.z*26.))*cells;
            e=white*_Head*(.381+.76*onAxis(v))*current;
            return;
        }
        c*=.143*cells;
        float pitch=layout==5.?129.:layout==15.?109.:layout==23.?168.:144.;
        float along=(plane.x-.31*p.z+.64*plane.y)*pitch;
        float segments=.861+.139*mould(along);
        e=white*_Head*(.294+.712*onAxis(v))*segments*(.76+.24*cells);
    }else if(k==37){
        c=float3(.134,.003,.002)*cells;
        e=signal*_Brake*(1.14+.64*cells);
    }else if(k==36){
        float window=1.;
        if(layout==8.){
            float2 d=abs(plane-float2(.563,.719));
            window=(1.-smoothstep(.035,.047,d.x))*(1.-smoothstep(.031,.042,d.y));
        }
        if(layout==23.)window=1.-smoothstep(.68,1.15,length((plane-_Lens.zw)/float2(.097,.023)));
        c=lerp(float3(.041,.016,.009),float3(.218,.216,.218),window)*cells;
        e=float3(1.,.922,.803)*_Reverse*window*(1.15+1.96*cells);
    }else{
        float2 x=plane-_Lens.xy;
        float2 r=plane-_Lens.zw;
        float2 dims=layout==2.?float2(.144,.047):float2(.103,.056);
        float2 b=x/dims;
        float spread=layout==3.?max(abs(b.x),abs(b.y)):length(b);
        float bright=1.-smoothstep(.743,1.19,spread);
        float2 internal=b;
        float2 u=r/(layout==3.?float2(.057,.024):float2(.037,.036));
        float inv=1.-smoothstep(.774,1.14,length(u));
        // Factory lens boundaries. Preserve amber corners, clear windows
        // and the recessed badge area in the original albedo.
        if(layout==0.){
            // Early three-door Trueno. The clear window is a separate
            // chamber cut into the lower red band on the shared atlas.
            // Filter its edge at pixel scale, retain a narrow lens rim,
            // and keep the amber outer chamber off the stop circuit.
            float2 q=plane-float2(.467,.686);
            float2 box=abs(q)-float2(.035,.034);
            float sd=length(max(box,0.))+min(max(box.x,box.y),0.)-.004;
            float aa=clamp(.57*fwidth(sd),.0011,.037);
            float clearWindow=1.-smoothstep(-aa,aa,sd);
            float bevel=1.-smoothstep(-aa,aa,sd+.0037);
            float border=clearWindow-bevel;
            float width=clamp(fwidth(plane.x)*.59,.001,.035);
            float amber=smoothstep(.622-width,.625+width,plane.x);
            float2 cup=float2((abs(plane.x-.47)-.089)/.063,(plane.y-.718)/.055);
            float filament=exp2(-2.54*dot(cup,cup));
            float prism=reflector((q-v.xy*.0035)*float2(112.,138.));
            float ribs=.88+.115*mould(plane.y*153.)+.131*mould(plane.x*96.);
            float cavity=1.-.39*(1.-smoothstep(.0008,.004+aa,abs(plane.y-.726)));
            float silver=(.46+.209*exp2(-2.7*dot(q/.036,q/.036)))*prism;
            float3 baseRed=float3(.145+.164*tex.r,.004,.002)*ribs;
            c=lerp(baseRed,float3(.339,.068,.005)*cells,amber);
            c=lerp(c,float3(.951,.96,1.)*silver,clearWindow)*(1.-.53*border);
            float redMask=(1.-clearWindow)*(1.-amber)*rangeMask(plane.x,.306,.619);
            float output=redMask*rangeMask(plane.y,.657,.773)*(.303+.762*filament)*ribs*cells*cavity;
            e=signal*output*(.163*_Head+1.53*_Brake);
            e+=float3(1.,.932,.825)*bevel*prism*_Reverse*(.897+2.67*exp2(-4.*dot(q/.034,q/.034)));
            return;
        }
        if(layout==3.){
            float mask=smoothstep(.012,.062,tex.r-1.7*tex.g);
            bright=mask*(1.-smoothstep(.98,1.51,spread));
        }
        if(layout==1.){
            float2 b2=(plane-float2(.424,.693))/float2(.068,.056);
            float2 disk=(plane-float2(.424,.692))/float2(.029,.031);
            float perimeter=length(b2);
            inv=1.-smoothstep(.83,1.07,length(disk));
            float ring=smoothstep(.47,.625,perimeter)*(1.-smoothstep(.887,1.13,perimeter));
            // Integrate the two edges of the NA annulus together. A
            // pixel straddling the clear insert still receives light
            // from the ring, so don't cut a second hole in that sample.
            float2 footprint=fwidth(b2);
            float pitch=max(footprint.x,footprint.y);
            float width=clamp(.804*pitch,.21,1.29);
            float annulus=saturate(.5+(1.009-perimeter)/width)-saturate(.5+(.551-perimeter)/width);
            float phase=smoothstep(.35,.79,pitch);
            bright=lerp(ring*(1.-inv),annulus,phase);
            internal=float2(lerp(abs(perimeter-.777),.146,phase),0.);
        }
        if(layout==2.){
            internal.x=abs(b.x)-.474;
            bright*=smoothstep(.313,.428,plane.x);
        }
        if(layout==4.){
            float rr=length(float2(min(abs(x.x),abs(plane.x-_Blades.z)),x.y))/.079;
            bright=smoothstep(.218,.44,rr)*(1.-smoothstep(.8,1.,rr));
            inv=1.-smoothstep(.284,.393,length(float2(plane.x-_Blades.z,x.y))/.079);
        }
        if(layout==6.||layout==10.){
            float2 rad=layout==6.?float2(.036,.052):float2(.052,.042);
            internal=x/rad;
            bright=1.-smoothstep(.767,1.263,length(internal));
            if(layout==6.){
                float span=clamp(fwidth(plane.x),.001,.12);
                float window=rangeMask(plane.x,.532,.597)*rangeMask(plane.y,.516,.613);
                bright=lerp(bright,window,smoothstep(.035,.074,span));
            }
            inv=1.-smoothstep(.75,1.142,length(r/(rad*float2(.78,.554))));
            // The GT40's upper red lens and lower reversing lens are
            // separate castings, with the lower one set further forward.
            if(layout==10.){
                bright*=smoothstep(.458,.476,p.y);
                inv*=1.-smoothstep(.441,.457,p.y);
            }
        }
        if(layout==7.||layout==8.){
            float2 rad=layout==7.?float2(.114,.049):float2(.078,.055);
            float2 box=abs(x/rad);
            bright=1.-smoothstep(.812,1.084,max(box.x,box.y));
            internal=float2(abs(box.x)-.424,box.y);
            inv=layout==8.?0.:1.-smoothstep(.741,1.123,length(r/float2(.048,.039)));
        }
        if(layout==11.){
            float top=plane.y-r18Height(plane.x);
            float strip=1.-smoothstep(.011,.024,abs(top));
            float upright=rangeMask(plane.y,.577,.623)*
                          (1.-smoothstep(.007,.016,min(abs(plane.x-.806),abs(plane.x-.984))));
            bright=max(strip,upright)*smoothstep(2.012,2.069,-p.z);
            internal=float2(.44*mould(plane.x*93.),.39);
            inv=(1.-smoothstep(.776,1.127,length(r/float2(.038,.025))))*smoothstep(1.926,2.07,-p.z);
        }
        if(layout==12.||layout==14.||layout==16.){
            float2 rad=layout==12.?float2(.094,.065):layout==14.?float2(.094,.059):float2(.048,.065);
            internal=x/rad;
            float2 lens=abs(internal);
            bright=1.-smoothstep(.76,1.184,layout==16.?length(lens):max(lens.x,lens.y));
            float2 clearLens=r/(layout==12.?float2(.062,.032):float2(.041,.037));
            inv=1.-smoothstep(.79,1.16,length(clearLens));
        }
        if(layout==13.||layout==15.){
            float2 rad=layout==13.?float2(.133,.046):float2(.129,.066);
            internal=x/rad;
            bright=1.-smoothstep(.718,1.182,max(abs(internal.x),abs(internal.y)));
            internal.x=abs(internal.x)-.43;
            inv=layout==15.?1.-smoothstep(.73,1.092,length(r/float2(.074,.03))):0.;
        }
        if(layout==17.){
            bright=1.;
            inv=1.-smoothstep(.021,.046,length(r));
            internal=float2(.4*mould(plane.x*332.),.42);
        }
        if(layout==18.){
            internal=x/float2(.085,.052);
            bright=1.-smoothstep(.733,1.172,max(abs(internal.x),abs(internal.y)));
            inv=1.-smoothstep(.712,1.124,max(abs(r.x)/.057,abs(r.y)/.044));
        }
        if(layout==19.){
            internal=float2(min(abs(x.x),abs(plane.x-_Blades.z)),x.y)/float2(.071,.051);
            bright=1.-smoothstep(.763,1.15,length(internal));inv=0.;
        }
        if(layout==20.){
            internal=x/float2(.103,.064);
            bright=1.-smoothstep(.898,1.103,max(abs(internal.x),abs(internal.y)));
            inv=0.;
        }
        if(layout==21.){
            float rib=abs(frac((x.x+.042)*11.90476)-.5);
            internal=float2(rib*2.76,x.y/.063);
            bright=(1.-smoothstep(.79,1.1,max(abs(internal.x),abs(internal.y))))*(1.-smoothstep(.10,.125,abs(x.x)));inv=0.;
        }
        if(layout==22.){
            internal=x/float2(.207,.056);
            float bar=1.-smoothstep(.844,1.116,max(abs(internal.x),abs(internal.y+.113*internal.x)));
            bright=bar*(.66+.34*mould(plane.x*317.));inv=1.-smoothstep(.8,1.17,length(r/float2(.064,.023)));
        }
        if(layout==23.){
            // The SVJ has three moulded Y guides, spaced 114 and 111 mm
            // apart. The clear blades under them share this mesh. Follow
            // the actual junctions instead of stamping a repeated V over
            // the three branches. The inboard reflector is unpowered.
            float y=plane.y-.797+.066*(plane.x-.566);
            float fork=plane.x+max(.48*y,-.725*y);
            float dx=min(abs(fork-.566),min(abs(fork-.680),abs(fork-.791)));
            float guide=1.-smoothstep(.008,.014,min(abs(y),dx));
            float pitch=max(fwidth(plane.x),fwidth(plane.y));
            // Once a branch and the blade beneath it share one pixel,
            // integrate their measured area on the support.
            float area=lerp(guide,.481,smoothstep(.015,.051,pitch));
            bright=area*smoothstep(.496,.522,plane.x);
            internal=float2(.565,.21);
            inv=(1.-guide)*(1.-smoothstep(.739,1.14,length((plane-float2(.581,.768))/float2(.047,.016))));
        }
        if(layout==24.){
            internal=x/.026;
            bright=1.-smoothstep(.817,1.32,length(internal));
            float phase=smoothstep(.022,.052,max(fwidth(plane.x),fwidth(plane.y)));
            bright=lerp(bright,.859*step(.797,plane.x),phase);
            internal*=1.-.553*phase;
            inv=1.-smoothstep(.64,1.023,length(r/.025));
        }
        if(layout==25.||layout==26.){
            float2 q=layout==25.?float2(.162,.054):float2(.231,.052);
            internal=x/q;
            float trimmed=max(abs(internal.y+.163*internal.x),abs(internal.x));
            bright=(1.-smoothstep(.7,1.18,trimmed))*(layout==25.?1.:.78+.22*mould(plane.x*190.));
            inv=1.-smoothstep(.67,1.13,length(r/float2(.047,.026)));
        }
        if(layout==27.){
            internal=float2(0.,.53);
            bright=.644+.356*mould(plane.y*421.);
            inv=1.-smoothstep(.009,.027,abs(r.y));
        }
        if(layout==28.){
            internal=x/float2(.092,.093);
            bright=1.-smoothstep(.166,.334,abs(length(internal)-.818));
            inv=1.-smoothstep(.019,.047,length(r));
        }
        if(layout==29.){
            float a=plane.x;
            float offset=plane.y-.799+.024*smoothstep(.56,.805,a);
            float redLine=stripCoverage(offset,.006,.014);
            float blades=stripCoverage(offset+.015,.011,.019)*(.76+.24*mould(a*137.));
            float outer=smoothstep(.462,.623,a)*(1.-smoothstep(.795,.835,a));
            internal=float2(0.,.53);
            bright=max(redLine*.64,blades*outer);
            inv=outer*stripCoverage(offset+.041,.005,.014);
            float d=(.225*_Head*redLine+_Brake*outer*blades*1.46);
            c=float3(.137,.003,.002)*(.254+.649*bright)*cells;
            e=signal*(d+outer*.133*_Head*blades)*(.872+.128*mould(plane.x*122.));
            e+=white*inv*_Reverse*2.58;
            return;
        }
        if(layout==30.){
            internal=x/float2(.169,.038);
            bright=1.-smoothstep(.788,1.023,max(abs(internal.x),abs(internal.y)));
            bright*=.83+.17*mould(plane.x*45.);
            // The FC lens is only 75 mm high. At long range distribute
            // its vertical intensity over the existing polygon. Leave
            // the horizontal cut and the dimmer ends of the strip intact.
            float span=smoothstep(.047,.068,fwidth(plane.y));
            float y=abs(internal.y);
            float led=.710*(1.-smoothstep(.788,1.023,abs(internal.x)));
            bright=lerp(bright,led*max(0.,1.-.56*(y-.493)),span);
            internal.y=lerp(y,.464,span);
            inv=0.;
        }
        if(layout==31.){
            internal=x/float2(.055,.078);
            bright=1.-smoothstep(.68,1.055,length(internal));
            inv=0.;
        }
        bool prototypeRail=layout==55.||layout==56.;
        if(layout==32.||layout==35.||layout==36.||layout==37.||layout==38.||(layout>=40.&&layout<=49.)||prototypeRail){
            // Real guide meshes separate the two Yaris bars, the GT R
            // strip and the LC's stepped reflectors. The clear reverse
            // inserts have their own k==36 surface on each of these cars.
            float along=plane.x*97.+plane.y*19.;
            if(layout==36.&&plane.y<.753)along=plane.y*113.+plane.x*17.;
            bright=.858+.142*mould(along);
            // The A90 has a textured horseshoe and an unlit return inside
            // it. Follow the donor's diode mask along the whole outer guide.
            if(layout==49.&&k==34.)bright*=.78+.37*saturate(tex.r*1.5);
            internal=float2(.21,.43);
            inv=0.;
        }
        if(layout==33.){
            // Twin red incandescent chambers inboard of the amber lens.
            float d=min(abs(x.x),abs(plane.x-_Blades.z));
            internal=float2(d/.040,x.y/.043);
            bright=1.-smoothstep(.92,1.23,length(internal));
            inv=0.;
        }
        if(layout==34.){
            internal=x/float2(.074,.076);
            bright=1.-smoothstep(.90,1.04,length(internal));
            inv=0.;
        }
        if(layout==39.){
            // M4 has separated inner and outer chambers. Read the recessed
            // insert through the actual cover. Keep the clear slot unlit.
            float u=plane.x-.57;
            float ridgeY=.761+.038*u;
            float stem=stripCoverage(plane.y-ridgeY,.006,.012);
            float arc=stripCoverage(plane.y-.708-.053*u,.010,.018)*smoothstep(.53,.63,plane.x);
            float turn=stripCoverage(plane.x-.763+.34*(plane.y-.73),.006,.013);
            float guide=max(max(stem,arc),turn);
            internal=float2(.2,.52);bright=.087+.913*guide;
            inv=stripCoverage(plane.y-.744,.003,.006)*(1.-smoothstep(.04,.055,abs(plane.x-.494)));
        }
        if(k==35){
            bright=1.;inv=0.;
            internal=layout==9.?x/float2(.048,.044):float2((plane.x-.51)*4.67,(plane.y-.845)*17.2);
            if(layout==54.)internal=x/float2(.064,.023);
        }
        if(layout!=1.)bright*=1.-inv;
        float3 filterColour=lerp(min(c,.23),float3(.338,.0028,.0011),bright);
        float ridge=.89+.173*mould(plane.y*204.)+.107*mould(plane.x*179.);
        c=lerp(filterColour,float3(.164,.161,.152),inv)*cells*ridge;
        float radial=dot(internal,internal);
        float filamentCore=exp2(-2.61*radial);
        float diffuse=(.33+.76*filamentCore)*(.64+.36*cells)*ridge;
        if(layout==4.)diffuse=.738*ridge*cells;
        if(layout==5.)diffuse=(.637+.246*mould(plane.x*67.))*(.8+.2*cells);
        // The colored lens transmits a very narrow spectrum. Give the
        // running circuit its own current, especially for fine LED rings.
        float running=layout==17.?.585:layout==27.?.448:layout==24.?.376:layout==10.?.265:.196;
        float rated=layout==17.?2.861:layout==27.?2.481:1.843;
        if(layout==32.||layout==35.||layout==36.||layout==37.||layout==38.||(layout>=40.&&layout<=49.)||prototypeRail){
            running=layout==35.?.441:.332;
            rated=layout==35.?2.396:2.097;
            if(layout==45.||prototypeRail){
                // Keep the full-width central light pipe a running light.
                // Only the two outer chambers brighten under braking.
                float shoulder=smoothstep(.413,.499,plane.x);
                running=lerp(.204,.365,shoulder);
                rated*=shoulder;
            }
        }
        e=signal*diffuse*bright*(running*_Head+rated*_Brake);
        e+=float3(.886,.019,.005)*bright*exp2(-13.6*radial)*(.073*_Head+.748*_Brake);
        e+=float3(1.,.947,.834)*cells*inv*_Reverse*3.71;
    }
}
#endif
