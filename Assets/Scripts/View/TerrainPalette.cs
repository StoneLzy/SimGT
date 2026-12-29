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
            "TC"=>new(.552f,.917f,.945f,.136f, .933f,.886f,.814f,.84f,  19,2.90f,.045f),
            "SZ"=>new(.486f,.877f,.911f,.121f, .994f,.968f,.931f,.87f, -26,3.62f,.068f),
            "FJ"=>new(.418f,.809f,.913f,.139f, .992f,1.01f,1.038f,1.0f,  36,4.60f,.049f),
            // Mediterranean soils, short spring grass, dry summer hillsides.
            "LS"=>new(1.010f,.904f,.801f,.661f, 1.048f,.868f,.643f,.22f,-68,4.74f,.014f),
            "MN"=>new(.548f,.881f,.875f,.201f, 1.016f,.973f,.901f,.90f, 31,3.73f,.043f),
            "IM"=>new(.610f,.871f,.877f,.174f, 1.004f,.911f,.745f,.79f,-41,3.56f,.051f),
            // Kent, the Ardennes and the Murtal have distinctly different greens.
            "BH"=>new(.479f,.931f,.966f,.122f, .879f,.812f,.721f,.83f, 52,3.67f,.084f),
            "SP"=>new(.441f,.810f,.896f,.089f, .889f,.869f,.859f,.92f,-14,3.16f,.034f),
            "RB"=>new(.591f,.962f,.867f,.138f, 1.052f,1.021f,.977f,.96f,-55,4.47f,.087f),
            "PI"=>new(.505f,.877f,.953f,.165f, 1.008f,.905f,.771f,.81f,-20,4.21f,.037f),
            "NN" or "NG" or "NE"=>new(.493f,.858f,.912f,.134f, .866f,.852f,.779f,.73f, -8,4.2f,.067f),
            "DY"=>new(.615f,1.135f,1.147f,.099f, .950f,.905f,.841f,.76f,  0,5.10f,.099f),
            "YM"=>new(.655f,1.216f,.989f,.113f, 1.114f,1.037f,.929f,.00f, 42,3.16f,.052f),
            _=>new(.568f,1.036f,.971f,.119f, .901f,.873f,.835f,.60f,-30,2.98f,.022f)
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
