using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Session
    {
        readonly bool networkGrid;
        public int WeekendSeed{get;private set;}
        // The race director supplies a serial number. Replays, qualification
        // lessons and roll-in runs don't consume a number or change the tapes.
        public void BriefDrivers(int serial,bool qualify=true){
            if(OpenLaps||demo||field.Length<2||ticks!=0||WeekendSeed!=0)return;
            WeekendSeed=serial>0?serial:1;
            bool localField=!networkGrid;
#if SIMGT_ONLINE
            localField&=room==null;
#endif
            // Form determines the two main contenders before the lights.
            // Orders, grid slots, telemetry and race positions have no vote.
            int first=-1,second=-1;
            float top=float.MinValue,next=float.MinValue;
            for(int i=directing?0:1;i<field.Length;i++){
                var ai=field[i].ai;
                ai.Weekend(i,WeekendSeed,road.length,difficulty,localField);
                if(i==0||!localField)continue;
                float score=ai.RaceForm;
                if(score>top){second=first;next=top;first=i;top=score;}
                else if(score>next){second=i;next=score;}
            }
            if(!localField)return;
            if(qualify)Qualifying();
            // The top contender follows the selected difficulty. A second
            // rival uses more of the exit than the pack, leaving two distinct
            // challenges, even where both crews chose the same tyres.
            for(int i=1;i<field.Length;i++){
                float tier=i==first?difficulty:i==second?difficulty*.58f:difficulty*.50f;
                float reserve=i==first?.204f-.051f*difficulty:
                    i==second?.395f-.043f*difficulty:.495f-.009f*difficulty;
                field[i].ai.SetChallenge(i,tier,reserve);
            }
        }
        // Reserve the player's chosen box. A hand-set grid (for example
        // a qualifying result) already has its own order and takes priority.
        void Qualifying(){
            int own=player.startPosition;
            for(int i=1;i<field.Length;i++)
                if(field[i].startPosition!=(i<own?i:i+1))return;
            for(int i=1;i<field.Length;i++){
                var e=field[i];
                int box=1;
                for(int j=1;j<field.Length;j++){
                    float lead=field[j].ai.QualifyingForm-e.ai.QualifyingForm;
                    if(lead>0||lead==0&&j<i)box++;
                }
                if(box>=own)box++;
                if(e.startPosition==box)continue;
                int slot=box-1;
                float start=rolling?FormationStart(slot):road.GridLine-7-road.GridPitch*slot;
                var here=road.At(start).p;
                var v=e.car;
                v.rain=Weather.Film(sky,0,here.x,here.z);
                v.flood=Weather.Flood(sky,0,here.x,here.z);
                v.Reset(start,rolling?0:slot%2==0?-2.25f:2.25f,convoySpeed);
                e.rank=e.startPosition=box;e.started=start>=0;
                if(paths!=null){
                    e.incomingWater=Weather.Rate(sky,0,here.x,here.z)*(1-road.Roof(start));
                    e.wipers.Prime(v.spec.setup.car,i,e.incomingWater);
                }
                e.lowBeam=LightsAt(e);e.lampTravel=-1;e.MoveLights(0);
            }
        }
    }

    public sealed partial class Driver
    {
        public int CoachLevel{get;private set;}=-1;
        public int ReferenceReads{get;private set;}
        public float BrakeBiasTime{get;private set;}
        public float ExitPatience{get;private set;}
        public float PlannedShift=>notesOffset;
        public float PlannedTempo=>notesFactor;
        public string Approach=>BrakeBiasTime<-.083f?"晚刹抢点":ExitPatience>.58f?"稳住出弯":
            apexPhase<-.28f?"提前入弯":apexPhase>.26f?"延后切弯":boldness>.68f?"积极进攻":"平顺循迹";
        float listenAt,notesOffset,notesFactor=1,sectorRhythm,sectorFrequency,sectorStrength,copyLine;
        float arcWeight,attack,raceReserve,pedalRise=6;
        internal float Reaction{get;private set;}
        internal float QualifyingForm{get;private set;}
        internal float RaceForm{get;private set;}

        // The dry reference is a spatial curve, not a steering or speed
        // replay. Take its wider entries and linked apexes when alone.
        // Ease back to the shared corridors before cars draw alongside.
        void PlanArc(float dt,float room,bool blocked){
            var r=car.road;
            if(r.ProLine==null||r.Superspeedway){arcWeight=0;return;}
            float skillBlend=.435f+.216f*confidence+.164f*experience+.112f*lineTraining;
            float wetMargin=1-.267f*car.rain-.091f*car.flood;
            skillBlend=Lerp(skillBlend,.976f,attack*(1-car.rain));
            float target=blocked||recover?0:room*skillBlend*wetMargin;
            // After aborting a pass under braking, do not stack the new
            // outside-entry path on a still-unwinding lateral offset.
            if(CoachLevel>=0&&target>0&&Abs(lane)>1.03f&&car.GroundSpeed>19){
                int i=r.Index((int)(car.s+car.GroundSpeed*.71f));
                ref var lead=ref r.nodes[i];
                float shift=r.ProLine[i]-lead.line;
                if(shift*lane>0){
                    float spare=lead.width-1.72f-Abs(lead.line+lane);
                    target=Min(target,Sat(spare/Max(.1f,Abs(shift))));
                }
            }
            arcWeight=Approach(arcWeight,target,dt*(target>arcWeight?.528f:.87f));
        }
        static float ArcLine(Road r,float s,float original,float weight){
            int k=(int)Floor(s);
            float reference=Lerp(r.ProLine[r.Index(k)],r.ProLine[r.Index(k+1)],s-k);
            return Lerp(original,reference,weight);
        }
        // Preview the same path used for steering. Feeding the yaw of the
        // old narrow line while setting up wide causes a second, spurious
        // turn across the outside edge under braking.
        static float ArcCurve(Road r,float s,float weight){
            V2 Position(float station){
                int i=r.Index((int)station);
                ref var n=ref r.nodes[i];
                return n.Point(Lerp(n.line,r.ProLine[i],weight));
            }
            float station=Floor(s+.5f);
            V2 origin=Position(station);
            V2 a=origin-Position(station-10),b=Position(station+10)-origin;
            return 2*a.Cross(b)/Max(.01f,a.Length*b.Length*(a+b).Length);
        }
        // Sample a repeatable weekend form once, never a random steering
        // angle per tick. The original driver's preference is still dominant.
        static float Variation(ref uint value){
            value=unchecked(value*1664525u+1013904223u);
            return ((value>>8)*(1f/8388608f))-1;
        }
        internal void Weekend(int identity,int serial,int metres,int grade,bool defer=false){
            // Local opponents build the pace envelope after we know the
            // whole field's form. Network bots keep their original grade.
            if(!defer)PrepareRacePace(identity,grade);
            uint seed=unchecked((uint)serial*2654435761u+(uint)(identity+41)*747796405u+
                (uint)metres*277803737u+(uint)car.spec.setup.car*65537u);
            float mood=Variation(ref seed);
            float entry=Variation(ref seed),front=Variation(ref seed),paceDelta=Variation(ref seed);
            boldness=Clamp(boldness*.89f+.053f+.215f*mood,.12f,.98f);
            preference=Clamp(.83f*preference+.59f*Variation(ref seed),-.99f,.99f);
            widthBias=Clamp(.86f*widthBias+.51f*front,-.95f,.95f);
            apexPhase=Clamp(.79f*apexPhase+.56f*entry,-1,1);
            BrakeBiasTime=Clamp((.54f-boldness)*.224f+entry*.092f,-.149f,.202f);
            ExitPatience=Sat(.45f+.32f*paceDelta+.36f*(.61f-boldness));
            sectorRhythm=Variation(ref seed)*PI;
            sectorFrequency=(4+Limit((int)(3+3*Variation(ref seed)),0,5))*2*PI/metres;
            sectorStrength=(.62f+.29f*Variation(ref seed))*(1.21f-.36f*experience);
            copyLine=.13f+.125f*experience+.108f*Variation(ref seed);
            CoachLevel=Limit((int)Floor(.15f+2.39f*confidence+.59f*paceDelta),0,2);
            listenAt=0;
            // Reuse the existing seeded draws. A strong qualifying lap
            // favours precise entries and front-end confidence, while a
            // whole race puts more weight on consistent tempo.
            QualifyingForm=level+9*mood-13*paceDelta+5*entry+3*front;
            RaceForm=level+10*mood-15*paceDelta;
        }
        // Read curvature, an actual lift/brake transition and the shape of
        // the speed trace. Never copy R34 speed as a command for another car.
        // Traffic, pits and the wet-surface planner have final authority.
        void ReferencePlan(float dt,float look,float speed,float bend,bool constrained){
            if(CoachLevel<0)return;
            if(constrained||recover||speed<6){
                notesOffset=0;notesFactor=1;listenAt=0;
                return;
            }
            listenAt-=dt;
            if(listenAt>0)return;
            listenAt=.055f;
            var r=car.road;
            float station=car.s+look-BrakeBiasTime*speed;
            float wave=Sin(sectorRhythm+car.s*sectorFrequency);
            float turn=Sat(bend);
            float damp=(1-.74f*car.rain)*(1-.5f*car.flood);
            float rhythm=wave*sectorStrength;
            float line=.36f*rhythm*(1-.56f*turn);
            float factor=1+.009f*rhythm*(1-.73f*turn);
            if(r.GhostPace(station,CoachLevel,out var point)&&
               r.GhostPace(station+Clamp(speed*.84f,9,54),CoachLevel,out var next)){
                ReferenceReads++;
                float delta=point.speed-next.speed;
                float entry=Sat(.69f*next.brake+.49f*point.brake+Max(0,delta)/12);
                float exit=Sat(next.gas*(.28f+Max(0,-delta)/6)+.59f*point.brake*(1-next.brake));
                float loss=Sat((Max(0,delta)+.5f*entry)/Max(12,point.speed));
                float lineDifference=Clamp(point.line-r.At(station).line,-1.46f,1.46f);
                float confidenceAtBend=1-.66f*Smooth((turn-.42f)/.54f);
                line+=lineDifference*copyLine*confidenceAtBend;
                // Short-lift before the brake point, then roll the power
                // back in. A bolder driver can stay closer to the envelope.
                float lifting=Sat(1-point.gas-point.brake)*Smooth((turn-.1f)/.48f);
                factor-=entry*(.011f+BrakeBiasTime*.111f+loss*.012f);
                factor-=lifting*(.007f+ExitPatience*.014f);
                factor+=exit*(.006f-.019f*ExitPatience)*(.39f+.61f*turn);
            }
            notesOffset=Clamp(line*damp,-.56f,.56f);
            notesFactor=Clamp(1+(factor-1)*damp,.951f,1.009f);
        }
    }
}
