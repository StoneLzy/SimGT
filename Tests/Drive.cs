using System;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void TransferTest(){
        passed=failed=0;
        using var csv=new StreamWriter(".work/logs/Transfer.csv");
        csv.WriteLine("car,mode,rain,seconds,kmh,rpm,gear,throttle,brake,steer,slip_front,slip_rear,yaw_rad_s,ay_g,ax_g,request,pressure,front_share,front_Nm,rear_Nm");
        foreach(var id in new[]{2,5}){
            string car=Model.All[id].code;
            float Signal(float f=0,float r=0,float gas=1,float brake=0,int response=50,float yaw=0,float steer=0,int ticks=480){
                var v=New(id,speed:89,edit:a=>a.response=response);
                v.steer=steer;v.yawRate=yaw;
                v.requestedThrottle=gas;v.brake=brake;
                v.wheels[0].slip=v.wheels[1].slip=f;
                v.wheels[2].slip=v.wheels[3].slip=r;
                for(int i=0;i<ticks;i++)v.coupling.Advance(v,Step);
                return v.coupling.pressure;
            }
            float front=Signal(f:.17f),rear=Signal(r:.17f),dry=Signal(),idle=Signal(gas:.118f);
            Check(rear>dry+.09f&&rear<=.5f,car+" rear slip engages front axle");
            Check(front<dry*.3f&&front>=0,car+" front slip vents pressure");
            Check(idle<.01f&&Signal(r:.18f,brake:.94f)<.01f,car+" cruise and service brake");
            Check(Signal(response:100)>Signal(response:0)+.086f,car+" response adjustment");
            float left=Signal(steer:-.029f,yaw:-.52f),right=Signal(steer:.029f,yaw:.52f);
            Check(Abs(left-right)<.0001f,car+" symmetric yaw response");
            if(id==5)Check(left>Signal(steer:-.029f,yaw:0)+.086f,car+" yaw correction");
            float time=Signal(r:.178f,ticks:24);
            Check(time>.212f&&time<.49f,car+" non-instantaneous engagement");
            Console.WriteLine($"{car}: default {dry:P1}, front slip {front:P1}, rear slip {rear:P1}, pressure at 100ms {time:P1}, cruise {idle:P1}");
            foreach(int mode in new[]{-1,5,33,75})foreach(float wet in new[]{0f,1f}){
                var v=New(id,wet>0?4:1,wet,true,edit:t=>{if(mode>0){t.centre=1;t.driveSplit=mode;}});
                Grid(v);
                float maxShare=0,maxError=0,maxLoss=0,maxDeviation=0,braking=0,steady=0,end=0;
                for(int i=0;i<240*14;i++){
                    float t=i*Step;
                    // Launch, steady low throttle, corner entry, lift, exit
                    // power, unwind and an ABS stop. No orientation resets.
                    Command cmd=floorIt;
                    if(t>=5&&t<7)cmd.throttle=.113f;
                    if(t>=7&&t<11){
                        cmd.throttle=t<7.8f?0f:t<8.3f?.08f:.825f;
                        cmd.brake=t<7.65f?.41f:0;
                        cmd.steer=.083f*Smooth((t-7)/.63f)*Smooth((11-t)/.56f);
                    }
                    if(t>=11)cmd=emergency;
                    var w=v.wheels;var m=v.spec.model;
                    float ff=m.radiusF/m.radius,rf=m.radiusR/m.radius;
                    float omegaF=(w[0].omega+w[1].omega)*.5f*ff,omegaR=(w[2].omega+w[3].omega)*.5f*rf;
                    float dF=w[0].omega-w[1].omega,dR=w[2].omega-w[3].omega;
                    v.Tick(cmd);
                    var c=v.coupling;
                    float output=v.shaftTorque*v.spec.ratios[v.gear]*.921f;
                    float tf=(w[0].drive+w[1].drive)/ff,tr=(w[2].drive+w[3].drive)/rf;
                    maxError=Max(maxError,Abs(tf+tr-output));
                    float gain=(tf-c.pressure*output)*(omegaF-omegaR)+
                        (w[0].drive-w[1].drive)*dF*.5f+(w[2].drive-w[3].drive)*dR*.5f;
                    maxLoss=Max(maxLoss,gain);
                    maxShare=Max(maxShare,c.share);
                    if(mode>0)maxDeviation=Max(maxDeviation,Abs(c.share-mode*.01f));
                    if(t>11.37f&&t<12.9f)braking=Max(braking,c.pressure);
                    if(t>6.43f&&t<6.99f)steady=Max(steady,c.pressure);
                    if(t>8.5f&&t<10.95f)end=Max(end,c.pressure);
                    if(i%6==0)csv.WriteLine(FormattableString.Invariant($"{car},{mode},{wet},{t:F4},{v.Kmh:F3},{v.rpm:F0},{v.gear},{v.throttle:F3},{v.brake:F3},{v.steer:F4},{.5f*(w[0].slip+w[1].slip):F4},{.5f*(w[2].slip+w[3].slip):F4},{v.yawRate:F4},{v.lateralG:F3},{v.longitudinalG:F3},{c.command:F4},{c.pressure:F4},{c.share:F4},{tf:F3},{tr:F3}"));
                }
                string tag=$"{car} mode={mode} wet={wet}";
                Safe(v,tag);
                Check(maxError<.006f,tag+" torque conservation "+maxError);
                Check(maxLoss<.025f,tag+" no net energy introduced by the couplers "+maxLoss);
                if(mode>0)Check(maxDeviation<1e-5f,tag+" fixed override");
                else{
                    Console.WriteLine($"{tag}: peak {maxShare:P2}, low-load {steady:P2}, exit {end:P2}, maximum torque error {maxError:F5} Nm");
                    Check(maxShare<=.50001f&&maxShare>.33f,tag+" dynamic range");
                    Check(steady<.051f&&end>.09f,tag+" lift and return");
                    Check(braking<.006f,tag+" release before ABS");
                }
                v.Reset(540,0,10);
                Check(v.coupling.frontTorque==0&&v.coupling.rearTorque==0,tag+" clear transfer on reset");
            }
        }
        Complete();
    }
}
