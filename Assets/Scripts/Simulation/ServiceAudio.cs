using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // The same offsets and strokes are used by ServiceTeam.Show. Reading
    // the recorded phase also supports a seek into the middle of a stop.
    public static class ServiceAction
    {
        public static float LocalTime(float seconds,int wheel,float wheelbase)=>seconds+.117f*Sin(wheel*17+wheelbase);
        public static float Tighten(float t)=>
            Smooth((t-.53f)/.346f)*(1-Smooth((t-1.066f)/.284f))+
            Smooth((t-3.947f)/.263f)*(1-Smooth((t-4.66f)/.24f));
    }
    sealed class ServiceAudio
    {
        struct Tool
        {
            Resonator socket,hammer;
            float wheel,target,rotor,impact;
            public void Set(float time){
                target=Smooth((ServiceAction.Tighten(time)-.31f)*1.48f);
            }
            public float Sample(float dt,float n,float speed,float grain){
                if(target==0&&wheel<.00004f)return 0;
                wheel+=dt*36*(target-wheel);
                rotor+=dt*speed*(.48f+.52f*wheel);
                if(rotor>=1){rotor-=1;impact=1;}
                impact*=1-dt*249;
                float pulse=socket.Band(n,Min(.7f,dt*PI*speed*21),.29f);
                float knock=hammer.Band(grain,dt*PI*239,.23f);
                return wheel*((.088f+.634f*impact)*pulse+impact*(.57f*knock+.092f*grain));
            }
        }
        readonly Tool[] corners=new Tool[4];
        Resonator air,sump;
        float jack,jackTarget,whine,connect,feed,pump,apron;
        bool active,electric,previous;
        public void Begin(float time,bool refill,Model model,bool splice){
            if(refill!=previous&&!splice)connect=1;
            previous=refill;electric=model.Electric;pump=refill?1:0;
            if(!active&&!refill&&time<0)return;
            for(int i=0;i<4;i++)corners[i].Set(time<0?-1:ServiceAction.LocalTime(time,i,model.wheelbase));
            jackTarget=Smooth((time-.42f)*11)*(1-Smooth((time-.71f)*9))
                    +Smooth((time-5.02f)*11)*(1-Smooth((time-5.34f)*14));
            apron=time>=0||refill?1:0;
            active=true;
        }
        public void Sample(float dt,float n,float m,float low,out float body,out float side){
            if(!active){body=side=0;return;}
            jack+=dt*54*(jackTarget-jack);feed+=dt*23*(pump-feed);
            connect*=1-dt*27;
            float left=corners[0].Sample(dt,n,43,m)+corners[2].Sample(dt,-m,39,low);
            float right=corners[1].Sample(dt,-n,48,low)+corners[3].Sample(dt,m,41,n);
            float rush=air.Band(m,Min(.74f,dt*PI*1238),.71f);
            float hose=sump.Band(n,dt*PI*129,.52f);
            whine+=dt*(electric?547:174);whine-=Floor(whine);
            float transfer=feed*(electric?.014f*Sin(2*PI*whine)+rush*.019f
                :.015f*Sin(2*PI*whine)+hose*.216f+.126f*low);
            body=.65f*(left+right)+transfer+jack*(.167f*rush+.206f*low)+connect*(.53f*hose+.127f*rush);
            side=(left-right)*.42f-transfer*.23f;
            if(apron==0&&feed+connect+jack<.00001f)active=false;
        }
    }
}
