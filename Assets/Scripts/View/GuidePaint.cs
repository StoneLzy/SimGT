using UnityEngine;

namespace SimGT
{
    // Shared by the strip on the circuit and its preview in Settings.
    internal static class GuidePaint
    {
        static readonly Color Roll=VFX.Hex(0x70b789),Lift=VFX.Hex(0xe5c77b),Stop=VFX.Hex(0xd96655);
        internal static Color At(float need,bool gold){
            if(gold)return Color.Lerp(Lift,Stop,SMath.Smooth((need-.12f)/.76f));
            return need<.43f?Color.Lerp(Roll,Lift,SMath.Smooth(need/.43f)):
                              Color.Lerp(Lift,Stop,SMath.Smooth((need-.43f)/.46f));
        }
    }
}
