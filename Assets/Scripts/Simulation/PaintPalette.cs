namespace SimGT
{
    // Exact original Finishes palette; shared by the Unity coat shader adapter
    // and the NX paint editor. Encoded custom inks still use RGB+1.
    internal static class PaintPalette {
        internal static readonly int[] Colors={
            0xDA2920,0xCB1017,0xF2F2EC,0x134DB6,0xFAAD17,0xF1EEDF,0x191a1d,0xb0b1b2,
            0x176654,0x7FAFA7,0x56368A,0x272F48,0xE64711,0x147BB6,0x0D3745,0x94A19B,
            0xB0DB2D,0x6F1831,0x8895AA,0xF4BED0,0xEDCC73,0x26362C,0x6C87D2,0xFB6327
        };
        internal static readonly int[] Rims={0x35373d,0xc8cbd1,0x737885,0xc79859,0xf2eee8,0x835c38,0xb3211c,0x38364a};
        internal static int Rgb(Setup t,int zone){
            int ink=t.Ink(zone);
            return ink!=0?ink-1:zone switch{
                1=>Colors[t.accent],2=>Rims[t.rimPaint],3=>0xb92820,
                4 or 5=>Rgb(t,0),_=>Colors[t.paint]
            };
        }
    }
}
