namespace SimGT
{
    public sealed partial class ClubGame
    {
        void EndPassing(){
            if(rig?.passing==null)return;
            rig.passing.Dispose();
            rig.passing=null;
        }

        bool PresentPassing(int focus,float stamp,bool replay){
            if(!race.noContact||cars.Length<2){
                if(rig.passing!=null)EndPassing();
                return false;
            }
            rig.passing??=new PassingCars(cars);
            return rig.passing.Step(focus,stamp,replay);
        }
    }
}
