using UnityEngine;

namespace SimGT
{
    // Linear reflectance ratios relative to the scanned turf and gravel.
    // Reuse these for the loose shoulder geometry and the underlying slope.
    internal readonly struct TerrainPalette
    {
        readonly Vector4 grass,stone,swath;
        TerrainPalette(float r,float g,float b,float straw,
            float sr,float sg,float sb,float furrow,float bearing,float width,float contrast){
            grass=new Vector4(r,g,b,straw);
            stone=new Vector4(sr,sg,sb,furrow);
            var a=bearing*Mathf.Deg2Rad;
            swath=new Vector4(Mathf.Cos(a),Mathf.Sin(a),Mathf.PI/width,contrast);
        }
        internal static TerrainPalette Region(string code)=>code switch{
            // Kanto short-grass club circuit and the central Japan foothills.
            "TC"=>new(.771f,1.317f,.913f,.161f, .933f,.886f,.814f,.84f,  19,2.90f,.045f),
            "SZ"=>new(.732f,1.406f,.915f,.139f, .994f,.968f,.931f,.87f, -26,3.62f,.068f),
            "FJ"=>new(.697f,1.301f,.962f,.213f, .992f,1.01f,1.038f,1.0f,  36,4.60f,.049f),
            // Mediterranean soils, short spring grass, dry summer hillsides.
            "LS"=>new(1.084f,.957f,.781f,.693f, 1.048f,.868f,.643f,.22f,-68,4.74f,.014f),
            "MN"=>new(.773f,1.261f,.813f,.266f, 1.016f,.973f,.901f,.90f, 31,3.73f,.043f),
            "IM"=>new(.829f,1.239f,.833f,.249f, 1.004f,.911f,.745f,.79f,-41,3.56f,.051f),
            // Kent, the Ardennes and the Murtal have distinctly different greens.
            "BH"=>new(.694f,1.422f,.934f,.100f, .879f,.812f,.721f,.83f, 52,3.67f,.084f),
            "SP"=>new(.604f,1.286f,.918f,.063f, .889f,.869f,.859f,.92f,-14,3.16f,.034f),
            "RB"=>new(.835f,1.487f,.817f,.166f, 1.052f,1.021f,.977f,.96f,-55,4.47f,.087f),
            "PI"=>new(.784f,1.382f,.967f,.204f, 1.008f,.905f,.771f,.81f,-20,4.21f,.037f),
            "DY"=>new(.663f,1.488f,.886f,.101f, .950f,.905f,.841f,.76f,  0,5.10f,.099f),
            "YM"=>new(.673f,1.486f,.967f,.090f, 1.114f,1.037f,.929f,.00f, 42,3.16f,.052f),
            _=>new(.593f,1.234f,.951f,.103f, .901f,.873f,.835f,.60f,-30,2.98f,.022f)
        };
        internal static TerrainPalette CutFace=>new(1,1,1,0,
            .854f,.891f,.914f,0,-14,3.16f,0);
        internal void Bind(Material material,bool strip=false){
            material.SetVector("_FieldColour",grass);
            material.SetVector("_StoneColour",stone);
            material.SetVector("_Swath",swath);
            material.SetFloat("_VergeUV",strip?1:0);
        }
    }
}
