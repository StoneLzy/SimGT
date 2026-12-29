using UnityEngine;
using System;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Material arc;
        RenderTexture binnacle;
        Texture2D treadHatch;
        static readonly Color wornTread=VFX.Hex(0x59262b),wearHatch=VFX.Hex(0xff8a61);
        int previousGear;
        float gearStamp=-1,shiftNeedle,displaySpeed,intervention,brakeAssist,stabilityLamp;
        void ReleasePanel(){
            VFX.Release(ref binnacle);VFX.Drop(arc);
            VFX.Drop(echoMap);VFX.Drop(treadHatch);ReleaseNavigator();
        }
        void DrawGauges(Vehicle v,float y){
            const float x=960;
            if(!arc)arc=VFX.Paint("ShiftArc");
            int w=(Mathf.CeilToInt(unit*812)+3)&~3;
            if(binnacle&&binnacle.width!=w)VFX.Release(ref binnacle);
            if(!binnacle)binnacle=VFX.Target(w,Mathf.RoundToInt(w*(243f/812f)),0,"Shift band",false);
            bool ev=v.spec.model.Electric;
            int marks=ev?10:Mathf.CeilToInt((v.spec.limit+160)*.001f);
            float maximum=marks*1000;
            float output=v.battery.NetKW;
            float revs=ev?Mathf.Clamp01(Mathf.Abs(output)/(output<0?46+5.8f*v.spec.setup.intake:v.spec.hp*.7355f))*maximum:Mathf.Max(0,v.rpm);
            if(previousGear!=v.gear){previousGear=v.gear;gearStamp=interfaceClock;}
            float flash=v.spec.model.Direct?0:Mathf.Clamp01((revs/v.spec.limit-.934f)*43)*(.529f+.471f*Mathf.Sin(interfaceClock*33));
            bool manualInput=!race.ComputerDriver&&!Player.Guided&&!Player.done;
            // On a standing start the staged motor already has inertia.
            // A scripted needle sweep would indicate revs with no input.
            shiftNeedle=!started&&!race.OpenLaps?revs/maximum:
                Mathf.Lerp(shiftNeedle,revs/maximum,1-Mathf.Exp(-uiDt*41));
            float gas=manualInput?v.requestedThrottle:v.throttle;
            displaySpeed=Mathf.Lerp(displaySpeed,v.Kmh,1-Mathf.Exp(-uiDt*38));
            float steer=Mathf.Clamp(v.steer/.423f,-1,1);
            arc.SetVector("_Motor",new Vector4(shiftNeedle,ev?1.01f:v.spec.limit/maximum,marks,flash));
            arc.SetFloat("_Electric",ev?output<0?-1:1:0);
            arc.SetVector("_Pedal",new Vector4(v.brake,gas,steer,pilot.showInputs?1:0));
            var prior=RenderTexture.active;
            UnityEngine.Graphics.Blit(Texture2D.whiteTexture,binnacle,arc,0);
            RenderTexture.active=prior;
            Image(binnacle,x-406,y+1.5f,812,243,Shade(.86f));
            Image(binnacle,x-406,y,812,243,Color.white);
            for(int i=0;i<=marks;i++){
                float a=(i/(float)marks-.5f)*1.13f;
                float u=x+Mathf.Sin(a)*622,vv=y+642-Mathf.Cos(a)*622;
                var c=ev?output<0?mint:ice:i*1000>v.spec.limit?ruby:frost;
                Type((ev?i*10:i).ToString(),u-20,vv-16,40,32,18,c,Face.Headline,Align.C);
            }
            var rpm=flash>.59f?ruby:frost;
            int speed=Mathf.RoundToInt(displaySpeed);
            float beat=Mathf.Clamp01(1-(interfaceClock-gearStamp)*4.9f);
            Digits(speed.ToString(),x-211,y+92,170,103,76,frost,Align.R);
            Letter("km/h",x-133,y+178,87,31,18,pearl,Align.R);
            Box(x-9,y+110,1,85,Snow(.34f));
            float gear=64+10*beat;
            if(flash>.13f||beat>.01f)Image(pool,x-16,y+57,151,157,A(flash>.13f?ruby:ice,.652f*Mathf.Max(flash,beat)));
            Type(v.spec.model.GearText(v.gear),x+13,y+92-8*beat,89,104,gear,rpm,Face.Headline,Align.C);
            Letter(ev?"EV":v.spec.model.eCVT?"e-CVT":v.aids.automatic?"AT":"MT",x+18,y+177,80,32,18,pearl,Align.C);
            Digits(ev?Mathf.RoundToInt(Mathf.Abs(output)).ToString():Mathf.RoundToInt(v.rpm).ToString("0000"),x+104,y+125,110,35,20,ev&&output<0?mint:frost,Align.C);
            Letter(ev?"kW":"rpm",x+104,y+154,110,32,16,cloud,Align.C);
            if(pilot.showInputs){
                if(v.handbrake>.045f){
                    Type("手刹",x-389,y+89,112,39,19,honey,Face.Medium,Align.C);
                    Pill(x-376,y+124,86*Mathf.Clamp01(v.handbrake),4,honey);
                }
                Letter("BRK",x-267,y+201,66,24,13.7f,v.brake>.05f?ruby:mistGrey,Align.C);
                Letter("THR",x+201,y+201,66,24,13.7f,gas>.05f?mint:mistGrey,Align.C);
                if(manualInput&&started&&!race.guidanceLocked){
                    // Leave the live pedal and steering bars in physical units.
                    // Amber legends indicate only what guidance is adding.
                    if(race.BrakeAssist>.01f||race.LiftAssist>.04f)
                        Letter(race.BrakeAssist>.01f?"BRAKE":"LIFT",x-196,y+205,76,24,13.7f,sun,Align.C);
                    if(Mathf.Abs(race.TurnAssist)>.0015f)
                        Letter("TURN",x+120,y+205,76,24,13.7f,sun,Align.C);
                }
            }
            brakeAssist=v.absActive?1:Mathf.Max(0,brakeAssist-4.9f*uiDt);
            intervention=v.tcActive?1:Mathf.Max(0,intervention-4.9f*uiDt);
            stabilityLamp=v.espActive?1:Mathf.Max(0,stabilityLamp-4.9f*uiDt);
            void Assist(string key,float dx,bool enabled,float active){
                var c=enabled?Color.Lerp(mistGrey,sun,active):slate;
                if(active>0)Image(pool,x+dx-64,y+136,128,101,A(sun,.237f*active));
                Letter(key,x+dx-39,y+162,78,33,14.4f,c,Align.C);
                Box(x+dx-11,y+199,22,2.12f,A(c,enabled?.724f:.22f));
            }
            Assist("ABS",-337,v.aids.abs,brakeAssist);
            Assist("TCS",-284,v.aids.tc>0,intervention);
            Assist("ESC",287,v.aids.stability>0,stabilityLamp);
            if(ev){
                Letter(output<-.5f?"REGEN":"POWER",x+305,y+161,92,36,14.3f,output<-.5f?mint:ice,Align.C);
                HudTrack(x+324,y+199,54,2.12f);
                Box(x+324,y+199,54*shiftNeedle,2.12f,output<0?mint:ice);
                return;
            }
            if(v.spec.model.Hybrid){
                var unit=v.kers;
                var tint=unit.Display<-.001f?mint:unit.assist>1?ice:pearl;
                float power=unit.Display;
                Letter(v.spec.model.eCVT?"HYB":"ERS",x+313,y+161,57,36,15,tint,Align.C);
                Digits(Mathf.RoundToInt(unit.Fill*100)+"%",x+367,y+161,68,36,16,tint,Align.L);
                HudTrack(x+322,y+197,96,4);
                Box(x+322,y+197,96*unit.Fill,4,tint);
                if(unit.lapLimited){
                    HudTrack(x+322,y+204,96,2.5f);
                    Box(x+322,y+204,96*unit.RemainingBudget,2.5f,ice);
                }
                Letter(Mathf.Abs(power)<.99f?"":(power>0?"+":"−")+Mathf.RoundToInt(Mathf.Abs(power))+" kW",x+304,y+126,130,34,15.6f,tint,Align.C);
                return;
            }
            string induction=v.spec.model.Turbo||v.spec.setup.turbo>0?Mathf.RoundToInt(v.boost*100)+"%":"NA";
            Letter(induction,x+308,y+161,80,36,16,pearl,Align.C);
            if(v.spec.model.Turbo||v.spec.setup.turbo>0){
                HudTrack(x+325,y+199,48,2.12f);Box(x+325,y+199,48*Mathf.Clamp01(v.boost),2.12f,ice);
            }
        }
        static Color TreadHeat(in Compound tyre,float degrees){
            // Use the same window as the setup screen and tyre solver. Ease
            // the colour outside each limit so a degree of slip cannot flash it.
            if(degrees<tyre.Low)return Color.Lerp(ice,mint,1+(degrees-tyre.Low)*.5f);
            if(degrees<=tyre.High)return mint;
            float excess=degrees-tyre.High;
            if(excess<2)return Color.Lerp(mint,sun,excess*.5f);
            return Color.Lerp(sun,ruby,Mathf.InverseLerp(.30f,.58f,excess/tyre.window));
        }
        void RubberHUD(Vehicle v,float x,float y){
            bool distribution=pilot.showInputs&&v.spec.model.drive==Drive.AWD;
            // One header covers all four corners. Report the limiting
            // wheel rather than an average which can hide a worn tyre.
            int least=100;
            for(int j=0;j<4;j++)
                least=Mathf.Min(least,Mathf.RoundToInt(100*Mathf.Clamp01(1-v.wheels[j].wear)));
            Title(RubberCodes[(int)v.tyre],x-7,y-2,40,37,22,frost);
            Type(Tyres[(int)v.tyre],x+35,y,75,34,16.8f,pearl,Face.Medium);
            Type(race.constantSupplies?"磨损关闭":"最低余量 "+least+"%",x+119,y,112,34,16.2f,
                least<=10?wearHatch:least<=25?honey:frost,Face.Medium,Align.R);
            if(!treadHatch)treadHatch=Pattern(104,200,(u,vv)=>
                Mathf.Clamp01(1.75f-Mathf.Abs(Mathf.Repeat(50*vv-18*u,8)-4)));
            var compound=Compound.All[(int)v.tyre];
            float dy=y+54;
            Box(x+109,dy+12,4,65,Shade(.76f));
            Box(x+86,dy+11,50,4,Shade(.76f));Box(x+86,dy+76,50,4,Shade(.76f));
            Box(x+110,dy+12,2,65,Snow(.83f));
            Box(x+86,dy+12,50,2,Snow(.83f));Box(x+86,dy+77,50,2,Snow(.83f));
            Dot(x+111,dy+12,5.3f,frost);Dot(x+111,dy+77,5.3f,frost);
            for(int j=0;j<4;j++){
                var t=v.wheels[j];
                var c=TreadHeat(compound,t.temperature);
                var fill=Color.Lerp(c,porcelain,.25f);
                bool right=j%2==1;
                float a=x+(right?136:60),b=dy+(j/2)*65-12;
                // Fill height and diagonal hatching encode wear even in
                // greyscale. Keep heat on the rim and digits at zero tread.
                const float w=26,h=50;
                float spent=h*Mathf.Clamp01(t.wear),life=h-spent;
                Panel(a-2.1f,b-2.1f,w+4.2f,h+4.2f,6,nightInk);
                Panel(a,b,w,h,4,wornTread);
                if(spent>0)Rounded(treadHatch,a,b,w,h,4,wearHatch);
                if(life>0){
                    float bevel=Mathf.Min(4,life*.5f);
                    Panel(a,b+spent,w,life,bevel,fill);
                    if(spent>=bevel)Box(a,b+spent,w,bevel,fill);
                    for(int k=1;k<4;k++)if(spent<k*h*.25f-1)
                        Box(a+3,b+k*h*.25f-1,w-6,1.6f,Shade(.61f));
                }
                Rim(a-1,b-1,w+2,h+2,5,c,1.4f);
                if(t.brakeHeat>583)Box(a+(right?-7:29),b+4,3.4f,42,ruby);
                // Put debris on the outside edge; it must not fill in
                // the missing tread or conceal the brake on the inside.
                if(t.grit>.035f)Box(a+(right?26:-3),b+46-42*t.grit,3,42*t.grit,honey);
                float textX=x+(right?170:-30);
                Letter(Mathf.RoundToInt(t.temperature)+"°",textX,b-2,82,27,19,fill,right?Align.L:Align.R);
                Letter(Mathf.RoundToInt(t.livePressure)+" kPa",textX,b+23,82,25,15.7f,pearl,right?Align.L:Align.R);
            }
            bool electric=v.spec.model.Electric;
            Letter(electric?"BATTERY":"FUEL",x,y+168,121,36,15.2f,cloud);
            Letter(electric?(v.Remaining*100).ToString("0.0")+" %":v.fuel.ToString("0.0")+" / "+v.Capacity+" L",x+68,y+166,156,38,18,v.Remaining<.147f?sun:frost,Align.R);
            HudTrack(x,y+209,224,3);
            Box(x,y+209,224*v.Remaining,3,v.Remaining<.147f?sun:electric?mint:frost);
            if(distribution)Distribution(x+(race.directing?255:276),y+61,v.coupling.share,v.DriveTorque);
        }
        void Distribution(float x,float y,float share,float torque){
            float fraction=Mathf.Clamp01(share);
            int front=Mathf.RoundToInt(fraction*100);
            bool active=Mathf.Abs(torque)>12;
            Letter("F",x,y,29,31,14.8f,ice);
            Letter("R",x,y+42,29,31,14.8f,pearl);
            Letter(active?front+"%":"–",x+20,y,61,31,17,ice,Align.R);
            Letter(active?(100-front)+"%":"–",x+20,y+42,61,31,17,pearl,Align.R);
            HudTrack(x,y+34,81,3.5f);
            if(active){
                Box(x,y+34,81*fraction,3.5f,ice);
                Box(x+81*fraction,y+34,81*(1-fraction),3.5f,pearl);
                Box(x+81*fraction-1,y+31,2,10,ink);
            }
        }
    }
}
