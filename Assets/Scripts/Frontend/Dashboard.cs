using UnityEngine;
using System;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Material arc;
        RenderTexture binnacle;
        int previousGear;
        float gearStamp=-1,shiftNeedle,displaySpeed,intervention,brakeAssist,stabilityLamp;
        void ReleasePanel(){
            VFX.Release(ref binnacle);VFX.Drop(arc);
            VFX.Drop(echoMap);ReleaseNavigator();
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
            float flash=ev?0:Mathf.Clamp01((revs/v.spec.limit-.934f)*43)*(.529f+.471f*Mathf.Sin(interfaceClock*33));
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
            Image(pool,x-609,y-71,1218,496,Shade(.907f));
            Image(pool,x-440,y-21,880,383,Shade(.989f));
            Image(binnacle,x-406,y,812,243,Color.white);
            for(int i=0;i<=marks;i++){
                float a=(i/(float)marks-.5f)*1.13f;
                float u=x+Mathf.Sin(a)*622,vv=y+642-Mathf.Cos(a)*622;
                var c=ev?output<0?mint:ice:i*1000>v.spec.limit?ruby:frost;
                DropType((ev?i*10:i).ToString(),u-20,vv-16,40,32,18,c,Face.Headline,Align.C);
            }
            var rpm=flash>.59f?ruby:frost;
            int speed=Mathf.RoundToInt(displaySpeed);
            float beat=Mathf.Clamp01(1-(interfaceClock-gearStamp)*4.9f);
            Digits(speed.ToString(),x-211,y+92,170,103,76,frost,Align.R);
            Letter("km/h",x-133,y+178,87,31,18,pearl,Align.R);
            Box(x-9,y+110,1,85,Snow(.34f));
            float gear=64+10*beat;
            if(flash>.13f||beat>.01f)Image(pool,x-16,y+57,151,157,A(flash>.13f?ruby:ice,.652f*Mathf.Max(flash,beat)));
            Type(v.gear==0?"R":ev?"D":v.gear.ToString(),x+13,y+92-8*beat,89,104,gear,rpm,Face.Headline,Align.C);
            Letter(ev?"EV":v.aids.automatic?"AT":"MT",x+18,y+177,80,32,18,pearl,Align.C);
            Digits(ev?Mathf.RoundToInt(Mathf.Abs(output)).ToString():Mathf.RoundToInt(v.rpm).ToString("0000"),x+104,y+125,110,35,20,ev&&output<0?mint:frost,Align.C);
            Letter(ev?"kW":"rpm",x+104,y+154,110,32,16,cloud,Align.C);
            if(pilot.showInputs){
                if(v.handbrake>.045f){
                    Panel(x-390,y+91,114,42,12,A(nightInk,.94f));
                    Type("手刹",x-389,y+89,112,39,18,honey,Face.Medium,Align.C);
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
                Box(x+324,y+199,54,2.12f,Snow(.26f));
                Box(x+324,y+199,54*shiftNeedle,2.12f,output<0?mint:ice);
                return;
            }
            if(v.spec.model.hasKers){
                var unit=v.kers;
                var tint=unit.Display<-.001f?mint:unit.assist>1?ice:pearl;
                float power=unit.Display;
                Letter("ERS",x+313,y+161,57,36,15,tint,Align.C);
                Digits(Mathf.RoundToInt(unit.Fill*100)+"%",x+367,y+161,68,36,16,tint,Align.L);
                Box(x+322,y+197,96,4,Snow(.269f));
                Box(x+322,y+197,96*unit.Fill,4,tint);
                if(unit.lapLimited){
                    Box(x+322,y+204,96,2.5f,Snow(.269f));
                    Box(x+322,y+204,96*unit.RemainingBudget,2.5f,ice);
                }
                Letter(Mathf.Abs(power)<.99f?"":(power>0?"+":"−")+Mathf.RoundToInt(Mathf.Abs(power))+" kW",x+304,y+126,130,34,15.6f,tint,Align.C);
                return;
            }
            string induction=v.spec.model.Turbo||v.spec.setup.turbo>0?Mathf.RoundToInt(v.boost*100)+"%":"NA";
            Letter(induction,x+308,y+161,80,36,16,pearl,Align.C);
            if(v.spec.model.Turbo||v.spec.setup.turbo>0){
                Box(x+325,y+199,48,2.12f,Snow(.253f));Box(x+325,y+199,48*Mathf.Clamp01(v.boost),2.12f,ice);
            }
        }
        void RubberHUD(Vehicle v,float x,float y){
            Image(pool,x-236,y-115,813,479,Shade(.925f));
            Image(pool,x-161,y-79,676,404,Shade(.803f));
            Letter("TYRE",x,y,119,34,15.6f,cloud);
            Title(RubberCodes[(int)v.tyre],x+54,y-2,71,37,23,frost);
            Word(Tyres[(int)v.tyre],x+118,y+5,16.8f,mistGrey,106,Align.R);
            float ideal=Compound.All[(int)v.tyre].ideal;
            float dy=y+54;
            Box(x+110,dy+12,2,65,Snow(.61f));
            Box(x+85,dy+12,52,2,Snow(.628f));
            Box(x+85,dy+77,52,2,Snow(.628f));
            Dot(x+111,dy+12,5.3f,frost);Dot(x+111,dy+77,5.3f,frost);
            for(int j=0;j<4;j++){
                var t=v.wheels[j];
                float delta=t.temperature-ideal;
                var c=delta>18?ruby:delta>9?sun:delta< -15?ice:mint;
                bool right=j%2==1;
                float a=x+(right?140:61),b=dy+(j/2)*65-10;
                Panel(a-2,b-2,25,51,5,Shade(.839f));
                Panel(a,b,21,47,4,Snow(.217f));
                float life=47*Mathf.Clamp01(1-t.wear);
                Panel(a,b+47-life,21,life,3,Color.Lerp(c,porcelain,.633f));
                for(int k=1;k<=3;k++)Box(a+2,b+11.75f*k,17,1,Shade(.636f));
                if(t.brakeHeat>583)Box(a+(right?-6:24),b+3,3.3f,39,ruby);
                // Inside strip shows retained debris. The light bar is
                // tread life, red marks overheating brakes.
                if(t.grit>.035f)Box(a+5,b+44*(1-t.grit)+1,11,44*t.grit,A(honey,.84f));
                float textX=x+(right?167:-28);
                Letter(Mathf.RoundToInt(t.temperature)+"°",textX,b-2,82,27,17.7f,Color.Lerp(c,porcelain,.374f),right?Align.L:Align.R);
                Letter(Mathf.RoundToInt(t.livePressure)+" kPa",textX,b+23,82,23,14.8f,Snow(.83f),right?Align.L:Align.R);
            }
            bool electric=v.spec.model.Electric;
            Letter(electric?"BATTERY":"FUEL",x,y+168,121,36,15.2f,cloud);
            Letter(electric?(v.Remaining*100).ToString("0.0")+" %":v.fuel.ToString("0.0")+" L",x+68,y+166,156,38,18,v.Remaining<.147f?sun:frost,Align.R);
            Box(x,y+209,224,3,Snow(.247f));
            Box(x,y+209,224*v.Remaining,3,v.Remaining<.147f?sun:electric?mint:frost);
            if(pilot.showInputs&&v.spec.model.drive==Drive.AWD)Distribution(x+(race.directing?236:276),y+61,v.coupling.share,v.DriveTorque);
        }
        void Distribution(float x,float y,float share,float torque){
            float fraction=Mathf.Clamp01(share);
            int front=Mathf.RoundToInt(fraction*100);
            bool active=Mathf.Abs(torque)>12;
            Letter("F",x,y,29,31,14.8f,ice);
            Letter("R",x,y+42,29,31,14.8f,pearl);
            Letter(active?front+"%":"–",x+20,y,61,31,17,ice,Align.R);
            Letter(active?(100-front)+"%":"–",x+20,y+42,61,31,17,pearl,Align.R);
            Box(x,y+34,81,3.5f,Snow(.217f));
            if(active){
                Box(x,y+34,81*fraction,3.5f,ice);
                Box(x+81*fraction,y+34,81*(1-fraction),3.5f,pearl);
                Box(x+81*fraction-1,y+31,2,10,ink);
            }
        }
    }
}
