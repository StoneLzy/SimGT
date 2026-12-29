using static SimGT.Trackside.Mic;
using Mic=SimGT.Trackside.Mic;

namespace SimGT
{
    // These are mix decisions, not measured manifold dimensions. One row per
    // model key, in garage order. Source identities, including substitutions
    // and modified exhausts, are documented in Notices/Trackside.
    readonly struct EngineVoicing
    {
        public readonly Mic pull,induction,coast,idle;
        public readonly float pipeHz,inletHz,opening,level,cam;
        EngineVoicing(Mic pull,Mic induction,Mic coast,Mic idle,
                      float pipeHz,float inletHz,float opening,float level,float cam=0){
            this.pull=pull;this.induction=induction;this.coast=coast;this.idle=idle;
            this.pipeHz=pipeHz;this.inletHz=inletHz;this.opening=opening;this.level=level;this.cam=cam;
        }
        // Source layers ordered by load, resonator centres (Hz), induction
        // gain, trim and optional onset of the upper cam/port in revs/min.
        public static EngineVoicing For(string model,bool built=false)=>model switch{
            "FD"                 =>new(Rotor,      Induction, RotorOff,     CentoIdle,    287, 925,.48f, .960f,4900),
            "Civic"              =>new(Crx,        Vtec,      CivicOff,     CorollaIdle,  271, 916,.64f,  .98f,5700),
            "R34"                =>new(Skyline,    Six,       LexusOff,     SkylineIdle,  188, 632,.58f, .940f),
            "Ferrari"            =>new(Circuit,    Vtec,      RingTen,      ItaliaIdle,   284,1040,.61f, 1.03f),
            "Turbo"              =>new(FlatSix,    Opposed,   FlatSixOff,   FlatIdle,     139, 466,.41f,  .99f),
            "R35"                =>new(VR,         Six,       VROff,        VRIdle,       164, 553,.48f, .940f),
            "Trueno"             =>new(Hachi,      TwinCam,   RoadsterOff,  RoadsterIdle, 244, 787,.56f, .875f),
            "Roadster"           =>new(Roadster,   Jazz,      RoadsterOff,  RoadsterIdle, 228, 705,.43f,  .99f),
            "NSX"                =>new(Tail,       Vtec,      Back,         Idle,         231, 846,.57f, 1.01f,5500),
            "E36"                =>new(Bavaria,    Cabin,     LexusOff,     ZedIdle,      203, 651,.51f, 1.01f),
            "Kenmeri"            =>new(Classic,    Bavaria,   LexusOff,     SkylineIdle,  191, 682,.57f, .955f),
            "Stingray"           =>new(SmallBlock, Ford,      SmallOff,     SmallIdle,    128, 501,.45f, 1.02f),
            "Cooper"             =>new(Cooper,     TwinCam,   CooperOff,    CooperIdle,   197, 635,.43f, .892f),
            "Corolla"            =>new(Cooper,     Panda,     CooperOff,    CorollaIdle,  210, 532,.37f,  .93f),
            "Quattro"            =>new(Five,       Mount,     DiamondBack,  BoxIdle,      171, 599,.50f, .970f),
            "Elise"              =>new(Elise,      Vtec,      EliseOff,     RoadsterIdle, 278, 957,.60f, 1.02f,6150),
            "FordGT"             =>new(Detroit,    SmallBlock,SmallOff,     SmallIdle,    156, 593,.55f,1.030f),
            "LeMans"             =>new(Tdi,        Cabin,     TdiOff,       TdiIdle,      123, 413,.37f, 1.01f),
            "Fit"                =>new(Jazz,       Casing,    CivicOff,     CorollaIdle,  243, 693,.36f,  .93f),
            "Golf"               =>new(Golf,       Bimmer,    Lift,         CooperIdle,   212, 613,.47f,  .98f),
            "Uno"                =>new(Panda,      Cooper,    CooperOff,    CentoIdle,    225, 586,.35f,  .91f),
            "Swift"              =>new(SwiftRev,   Jazz,      CivicOff,     SwiftIdle,    237, 714,.39f,  .94f),
            "Abarth"             =>new(Cento,      Mount,     CentoOff,     CentoIdle,    205, 708,.51f, .940f),
            "City"               =>new(Coil,       Coil,      Coil,         Coil,           0,   0,   0, 1.00f),
            "Hako"               =>new(Classic,    Cabin,     LexusOff,     SkylineIdle,  173, 627,.61f, .970f),
            "MR2"                =>new(Diamond,    TwinCam,   DiamondBack,  DiamondIdle,  197, 698,.54f, 1.01f),
            "E30"                =>new(Bimmer,     TwinCam,   Lift,         RoadsterIdle, 249, 751,.58f, 1.02f),
            "Mustang"            =>new(Ford,       SmallBlock,SmallOff,     SmallIdle,    118, 422,.42f, 1.01f),
            "R8"                 =>new(SmallBlock, Circuit,   SmallOff,     LexusIdle,    205, 746,.55f, 1.02f),
            "SVJ"                =>new(V12,        RingTen,   V12Off,       V12Idle,      258, 951,.57f,1.230f),
            "LMP"                =>new(Detroit,    Circuit,   SmallOff,     AmgIdle,      172, 625,.54f,1.000f),
            "GT1"                =>new(FlatSix,    Carrera,   FlatSixOff,   FlatIdle,     212, 814,.61f, 1.07f),
            "LMS"                =>new(Circuit,    RingTen,   RingTen,      V12Idle,      268, 985,.63f,1.050f),
            "Hybrid"             =>new(Rally,      Cento,     DiamondBack,  DiamondIdle,  193, 892,.52f, .899f),
            "EcoGT"              =>new(VR,         M3Top,     VROff,        VRIdle,       184, 721,.53f, .932f),
            "Carrera"            =>new(Carrera,    FlatSix,   FlatSixOff,   FlatIdle,     175, 624,.47f, .879f),
            "Savanna"            =>new(Rotor,      Roadster,  RotorOff,     BoxIdle,      223, 776,.42f, .912f,3970),
            "Bug"                =>new(BoxFour,    Opposed,   CooperOff,    BoxFourIdle,  144, 489,.46f,  .95f),
            "Yaris"              =>new(Jazz,       Golf,      Compression,  CorollaIdle,  209, 554,.33f,  .91f),
            "Supra"              =>new(Six,        Skyline,   LexusOff,     SkylineIdle,  161, 559,.49f, 1.01f),
            "Altezza" when built =>new(Diamond,    Elise,     DiamondBack,  DiamondIdle,  188, 924,.65f,  .97f,5100),
            "Altezza"            =>new(Elise,      S2000,     EliseOff,     RoadsterIdle, 247, 819,.60f,  .99f,5100),
            "AMGGT"              =>new(SmallBlock, LexusV8,   SmallOff,     AmgIdle,      134, 542,.45f, 1.05f),
            "LC500"              =>new(LexusLow,   LexusV8,   SmallOff,     LexusIdle,    168, 604,.51f, 1.01f,4300),
            "GRYaris"            =>new(Triple,     Fiesta,    TripleOff,    DiamondIdle,  315, 761,.54f, .972f),
            "MustangGT3"         =>new(Detroit,    Ford,      SmallOff,     CoyoteIdle,   165, 752,.53f, .975f),
            "M4GT3"              =>new(M3Top,      Six,       M3Off,        BmwIdle,      194, 830,.54f, .945f),
            "MaseratiGT3"        =>new(VR,         FlatSix,   VROff,        VRIdle,       235, 790,.61f, .863f),
            "AMGGT3"             =>new(SmallBlock, Detroit,   SmallOff,     AmgIdle,      153, 655,.56f, 1.10f),
            "SupraGT300"         =>new(LexusV8,    Detroit,   SmallOff,     LexusIdle,    186, 836,.57f, 1.06f),
            "CorvetteGT3"        =>new(Detroit,    RingTen,   SmallOff,     SmallIdle,    228, 867,.63f, 1.07f),
            "FerrariGT3"         =>new(VR,         Circuit,   VROff,        VRIdle,       248, 890,.59f, .907f),
            "GT3RS"              =>new(Carrera,    RingTen,   FlatSixOff,   FlatIdle,     233, 998,.64f, 1.08f),
            "M3Comp"             =>new(M3,         M3Top,     M3Off,        BmwIdle,      188, 692,.46f, .944f),
            "SLS"                =>new(SmallBlock, Ford,      SmallOff,     AmgIdle,      145, 602,.51f, 1.05f),
            "AMGGT16"            =>new(SmallBlock, Casing,    SmallOff,     AmgIdle,      119, 495,.37f,  .97f),
            "GRSupra"            =>new(M3,         Six,       M3Off,        BmwIdle,      172, 598,.41f,  .99f),
            "Mazda787B"          =>new(Rotor,      Circuit,   RotorOff,     CentoIdle,    336,1310,.57f, .982f,6530),
            "Ferrari499P"        =>new(VR,         RingTen,   VROff,        VRIdle,       271,1032,.56f, .906f),
            "Porsche963"         =>new(LexusV8,    Circuit,   SmallOff,     SmallIdle,    178, 836,.54f,1.009f),
            "Z432"               =>new(Classic,    M3Top,     M3Off,        ZedIdle,      218, 792,.52f, .954f),
            "Z240"               =>new(Bavaria,    Classic,   LexusOff,     BmwIdle,      167, 608,.38f, .938f),
            "AZ1"                =>new(Triple,     SwiftRev,  TripleOff,    SwiftIdle,    326,1055,.44f, .974f),
            "Prius"              =>new(Crx,        Jazz,      CivicOff,     CorollaIdle,  204, 587,.26f, .720f),
            "Evo3"               =>new(Diamond,    Mount,     DiamondBack,  DiamondIdle,  172, 599,.43f,  .98f),
            "Evo9"               =>new(Diamond,    Rally,     DiamondBack,  DiamondIdle,  219, 742,.58f,  .96f,4410),
            "EvoX"               =>new(Cento,      Mount,     CentoOff,     CentoIdle,    222, 685,.48f, .961f),
            "Evo9Wide"           =>new(Rally,      Diamond,   DiamondBack,  DiamondIdle,  168, 812,.52f,1.035f,4200),
            _            =>default
        };
    }
}
