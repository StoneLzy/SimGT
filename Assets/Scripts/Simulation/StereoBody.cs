using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Two short paths from intake and silencer to the opposite sides of
    // the cabin or the rear quarters. Use metres and the device clock.
    sealed class StereoBody
    {
        const int Mask=4095;
        readonly float[] intake=new float[Mask+1],exhaust=new float[Mask+1];
        int head,age,near,far,more,late;
        float left,cut,angle,turn,follow,wide,lf,rf,body,depth,handed,air;
        public void Begin(Model model,int rate,bool reset,float camera,float onRoad,float view){
            left=Clamp(model.driverX*1.86f,-.84f,.84f);
            bool front=model.drive==Drive.FR||model.drive==Drive.FF;
            turn=Clamp(view,-1,1)*(front?1:-.11f);
            angle=Sat(onRoad);cut=1-Exp(-PI*2*(5410-2830*camera)/rate);
            float k=rate/343f,span=model.width,baseLine=front?.834f*model.wheelbase:.382f*model.wheelbase;
            // Front/rear wheel arch, dashboard return, and rear bulkhead.
            near=Limit((int)(k*span*.57f),1,Mask);
            far=Limit((int)(k*(span*1.17f+baseLine*.56f)),1,Mask);
            more=Limit((int)(k*(span*.76f+baseLine)),1,Mask);
            late=Limit((int)(k*(span*1.71f+baseLine*1.25f)),1,Mask);
            if(reset){
                head=age=0;lf=rf=body=depth=air=0;
                follow=angle;wide=turn;handed=left;
            }
        }
        float Tap(float[] src,int n)=>age<n?0:src[(head-n)&Mask];
        public void Mix(float inlet,float pipe,float direct,float dt,float cab,float facing,out float centre,out float side){
            follow+=dt*25*(angle-follow);wide+=dt*32*(turn-wide);handed+=dt*21*(left-handed);
            // A separate low path stays centred on small speakers.
            body+=dt*937*(pipe-body);depth+=dt*817*(inlet-depth);
            air+=dt*576*(direct-air);
            intake[head]=(inlet-depth)+.27f*(direct-air);
            exhaust[head]=(pipe-body)+.189f*(direct-air);
            float id=handed*cab,s=1-follow;
            float l=Tap(intake,near)*(.29f-.135f*id)+Tap(exhaust,more)*(.213f+.073f*id)+Tap(intake,late)*.14f;
            float r=Tap(intake,far)*(.308f+.098f*id)+Tap(exhaust,near)*(.19f-.07f*id)+Tap(exhaust,late)*.136f;
            head=(head+1)&Mask;age=System.Math.Min(Mask,age+1);
            lf+=cut*(l-lf);rf+=cut*(r-rf);
            float wall=.815f-.246f*cab;
            centre=s*.26f*(lf+rf)*wall;
            side=s*(.484f*(lf-rf)*wall*facing+wide*(.19f*pipe-.31f*inlet)+.091f*id*(direct-air));
        }
    }
}
