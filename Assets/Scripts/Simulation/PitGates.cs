// From SourceArt/pitgates.py. Gaps in the Blender crash barrier, in metres.
namespace SimGT
{
    public sealed partial class Road
    {
        static (int,int,int,int) PitOpenings(string code,int entry,int exit){
            switch(code){
                case "NN":return (-167,-117,194,251);
                case "NG":return (-511,-371,395,521);
                case "NE":return (-399,-264,395,520);
                case "DY":return (-498,-300,301,527);
                case "PI":return (-769,-686,26,164);
                case "TK":return (-341,-194,207,378);
                case "TC":return (-350,-272,113,172);
                case "LS":return (-482,-354,554,649);
                case "SZ":return (-297,-154,376,552);
                case "FJ":return (-608,-194,458,692);
                case "BH":return (-402,-301,51,173);
                case "MN":return (-253,-105,340,500);
                case "SP":return (-227,-167,448,565);
                case "RB":return (-481,-405,466,608);
                case "IM":return (-541,-376,229,502);
                case "YM":return (-279,-128,710,884);
                default:return (entry,entry+60,exit-60,exit);
            }
        }
    }
}
