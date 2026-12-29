using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // All letterforms are baked once into a virtual printing plate. This
        // includes the actual driver's Unicode name and race number. A card
        // viewed in the academy is never written to disk or to the profile.
        sealed class LicencePress
        {
            const int Width=2048,Height=1280;
            readonly Material metal;
            readonly Mesh card;
            RenderTexture plate,stage;
            static readonly Color[] Enamel={
                new(.039f,.244f,.67f), new(.031f,.41f,.46f), new(.59f,.061f,.077f),
                new(.194f,.12f,.48f), new(.205f,.145f,.081f)
            };
            static readonly Color[] Foil={
                new(.56f,.815f,1f),new(.59f,.98f,.872f),new(.97f,.843f,.716f),
                new(.85f,.79f,1f),new(1f,.70f,.277f)
            };
            public readonly Color accent;
            public readonly int grade,gold,silver,bronze;
            public bool Honours=>gold==DrivingSchool.PerStage;
            public LicencePress(ClubGame game,int level){
                grade=level;
                var book=game.Book;
                gold=book.CountAt(level,3);
                silver=book.CountAt(level,2)-gold;
                bronze=book.CountAt(level,1)-silver-gold;
                metal=VFX.Paint("Permit");
                card=Blank();
                int local=level%DrivingSchool.PageStages;
                bool master=level>=DrivingSchool.PageStages;
                Color foil=Honours?Foil[Foil.Length-1]:Foil[local];
                if(master&&!Honours)foil=Color.Lerp(foil,new Color(.91f,.946f,1f),.27f);
                accent=foil.gamma;
                // Deeper enamel and a lighter foil keep the colour family of
                // each class while the distinct two-letter mark identifies it.
                var tone=Color.Lerp(Enamel[local],new Color(.098f,.069f,.046f),Honours?.44f:0);
                if(master)tone=Color.Lerp(tone,new Color(.012f,.017f,.036f),.58f);
                tone.a=local==DrivingSchool.PageStages-1||Honours?1:0;
                metal.SetVector("_Studio",tone);
                metal.SetVector("_Foil",foil);
                metal.SetTexture("_Mark",game.Motif("SimGT"));
                metal.SetTexture("_Wreath",game.Motif("Laurel"));
                int k=grade*DrivingSchool.PerStage;
                var m=book.medals;
                metal.SetVector("_Medals0",new Vector4(m[k],m[k+1],m[k+2],m[k+3]));
                metal.SetVector("_Medals1",new Vector4(m[k+4],m[k+5],m[k+6],m[k+7]));
                metal.SetVector("_Medals2",new Vector4(m[k+8],m[k+9],0,0));
                Print(game);
            }
            static Mesh Blank(){
                // Closed bevelled ID-1 blank. A curved shoulder on each side
                // carries the highlight across the edge as the card turns.
                const int steps=10,ring=(steps+1)*4;
                var p=new List<Vector3>(ring*8);
                var n=new List<Vector3>(ring*8);
                var uv=new List<Vector2>(ring*8);
                var triangles=new List<int>(ring*48);
                void Ring(float z,float radius,float angle){
                    int start=p.Count;
                    for(int j=0;j<4;j++){
                        Vector2 corner=new(j==0||j==3?.922f:-.922f,j<2?.547f:-.547f);
                        for(int i=0;i<=steps;i++){
                            float a=(j+i/(float)steps)*Mathf.PI*.5f;
                            Vector2 edge=new(Mathf.Cos(a),Mathf.Sin(a));
                            Vector2 here=corner+edge*radius;
                            p.Add(new Vector3(here.x,here.y,z));
                            uv.Add(new Vector2(.5f+here.x*.5f,.5f-here.y*.8f));
                            n.Add(new Vector3(edge.x*Mathf.Cos(angle),edge.y*Mathf.Cos(angle),Mathf.Sin(angle)));
                        }
                    }
                    if(start<ring)return;
                    for(int i=0;i<ring;i++){
                        int a=start+i,b=start+(i+1)%ring;
                        triangles.Add(a-ring);triangles.Add(b-ring);triangles.Add(b);
                        triangles.Add(a-ring);triangles.Add(b);triangles.Add(a);
                    }
                }
                Ring(.0125f,.071f,Mathf.PI*.5f);Ring(.0113f,.0746f,1.06f);Ring(.009f,.077f,.49f);
                Ring(.006f,.078f,0);Ring(-.006f,.078f,0);
                Ring(-.009f,.077f,-.49f);Ring(-.0113f,.0746f,-1.06f);Ring(-.0125f,.071f,-Mathf.PI*.5f);
                for(int i=1;i<ring-1;i++){
                    triangles.Add(0);triangles.Add(i);triangles.Add(i+1);
                    int b=p.Count-ring;
                    triangles.Add(b);triangles.Add(b+i+1);triangles.Add(b+i);
                }
                var mesh=new Mesh{name="SimGT / licence blank"};
                mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.UploadMeshData(true);return mesh;
            }
            void Print(ClubGame game){
                plate=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
                    name="SimGT / embossing plate",useMipMap=true,autoGenerateMips=false,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
                plate.Create();
                var old=RenderTexture.active;
                var batch=new Mesh{name="SimGT / foil transfer"};
                var pos=new List<Vector3>(160);
                var uv=new List<Vector2>(160);
                var indices=new List<int>(240);
                var bright=new Vector4(.99f,0,0,0);var fine=new Vector4(0,.96f,0,0);
                var raised=new Vector4(0,0,1,0);
                // x and y are centreline positions in the 2048 x 1280 design.
                void TypeLine(Face face,string label,float x,float y,float size,float maxWidth,
                    float tracking,Vector4 channel,bool centre=false){
                    if(string.IsNullOrEmpty(label))return;
                    var font=game.fonts[(int)face];
                    int raster=Mathf.Clamp(Mathf.CeilToInt(size*1.2f),34,face==Face.Italic?406:144);
                    font.RequestCharactersInTexture(label,raster);
                    var metrics=new CharacterInfo[label.Length];
                    float width=0,top=-9999,bottom=9999;
                    for(int i=0;i<label.Length;i++){
                        if(!font.GetCharacterInfo(label[i],out var c,raster)){
                            width+=raster*.32f;continue;
                        }
                        metrics[i]=c;
                        top=Mathf.Max(top,c.maxY);bottom=Mathf.Min(bottom,c.minY);
                        width+=c.advance+(i>0?tracking*raster/size:0);
                    }
                    if(width<=0||bottom>top)return;
                    float scale=Mathf.Min(size/raster,maxWidth/width);
                    float baseline=y+(top+bottom)*.5f*scale;
                    float pen=x-(centre?width*.5f*scale:0);
                    pos.Clear();uv.Clear();indices.Clear();
                    foreach(var ch in metrics){
                        if(ch.maxX>ch.minX&&ch.maxY>ch.minY){
                            float l=(pen+ch.minX*scale)/Width,r=(pen+ch.maxX*scale)/Width;
                            float t=(baseline-ch.maxY*scale)/Height,b=(baseline-ch.minY*scale)/Height;
                            int k=pos.Count;
                            pos.Add(new Vector3(l,b));pos.Add(new Vector3(r,b));pos.Add(new Vector3(r,t));pos.Add(new Vector3(l,t));
                            uv.Add(ch.uvBottomLeft);uv.Add(ch.uvBottomRight);uv.Add(ch.uvTopRight);uv.Add(ch.uvTopLeft);
                            indices.Add(k);indices.Add(k+2);indices.Add(k+1);
                            indices.Add(k);indices.Add(k+3);indices.Add(k+2);
                        }
                        pen+=scale*((ch.advance==0?raster*.32f:ch.advance)+tracking*raster/size);
                    }
                    if(pos.Count==0)return;
                    batch.Clear();batch.SetVertices(pos);batch.SetUVs(0,uv);batch.SetTriangles(indices,0);
                    metal.mainTexture=font.material.mainTexture;metal.SetVector("_Ink",channel);
                    metal.SetPass(0);UnityEngine.Graphics.DrawMeshNow(batch,Matrix4x4.identity);
                }
                try{
                    RenderTexture.active=plate;
                    GL.Clear(false,true,Color.clear);
                    var driver=game.pilot.card;
                    string code=DrivingSchool.Codes[grade];
                    bool master=grade>=DrivingSchool.PageStages;
                    TypeLine(Face.Inter,master?"MASTER   LICENCE":"DRIVING   ACADEMY",589,165,42,737,8,bright);
                    TypeLine(Face.Inter,"LICENCE   HOLDER",146,402,36,895,7,fine);
                    bool cjk=false;foreach(char ch in driver.name)if(ch>127){cjk=true;break;}
                    TypeLine(cjk?Face.Medium:Face.Headline,driver.name,136,551,158,988,1,bright);
                    TypeLine(Face.Medium,LicenceLabel(grade),145,721,56,master?432:300,4,bright);
                    TypeLine(Face.Inter,"/    No. "+driver.number.ToString("000"),master?632:475,721,48,439,4,fine);
                    TypeLine(Face.Italic,code,1574,625,master?392:510,master?340:434,0,raised,true);
                    TypeLine(Face.Inter,Honours?"GOLD   EDITION":"RACING   LICENCE",1570,1119,36,585,5.6f,fine,true);
                    TypeLine(Face.Inter,Honours?"ALL    GOLD":"QUALIFIED",146,1118,38,598,8,fine);
                    TypeLine(Face.Instruments,"10 / 10",788,1116,49,352,2,bright);

                }finally{
                    RenderTexture.active=old;VFX.Drop(batch);
                }
                plate.GenerateMips();
                metal.SetTexture("_Plate",plate);metal.mainTexture=null;
            }
            public RenderTexture View(float time,float w,float h,float pixelScale,float handover=-1){
                // Spend samples on the near-horizontal polished edge. Cap
                // total storage even on a very wide or high-DPI display.
                float g=Mathf.Min(Mathf.Clamp(pixelScale*1.12f,.745f,1.32f),
                    Mathf.Min(Mathf.Sqrt(3340000f/(w*h)),SystemInfo.maxTextureSize/Mathf.Max(w,h)));
                int width=Mathf.CeilToInt(w*g*.125f)*8;
                int height=Mathf.CeilToInt(h*g*.125f)*8;
                if(!stage||stage.width!=width||stage.height!=height){
                    VFX.Release(ref stage);
                    var desc=new RenderTextureDescriptor(width,height,RenderTextureFormat.ARGBHalf,24){
                        useMipMap=false,autoGenerateMips=false,
                        msaaSamples=SystemInfo.graphicsMemorySize<4096?2:4
                    };
                    desc.msaaSamples=Mathf.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
                    stage=new RenderTexture(desc){name="SimGT / academy studio",filterMode=FilterMode.Bilinear,
                        wrapMode=TextureWrapMode.Clamp};
                    if(!stage.Create()){
                        VFX.Drop(stage);
                        stage=VFX.Target(width,height,24,"SimGT / academy studio",true);
                    }
                }
                float t=time;
                float move=Smooth01((t-.19f)/1.68f);
                float step=Smooth01((t-.42f)/1.16f);
                float carry=1-move;
                float after=Smooth01((t-1.34f)/1.38f);
                float breathe=Mathf.Sin((t-2.5f)*.71f);
                float y=-172+186*step-19*after+4*breathe;
                float x=-23*carry-11*move+12*after+1.7f*Mathf.Sin(t*.97f);
                float z=-17*carry+3.1f*move-3.56f*after+.72f*Mathf.Sin(t*.75f);
                float vertical=-.106f*carry+.018f+.011f*breathe;
                float horizontal=-.301f*carry+.003f*breathe;
                float scale=.944f-.23f*carry+.171f*Mathf.Sin(Mathf.PI*move)+.014f*breathe;
                float sweep=-.93f+1.92f*Smooth01((t-2.07f)/1.54f);
                float snap=Mathf.Exp(-Mathf.Pow((t-.981f)/.10f,2));
                // Close the certificate edge-on in the same studio. Its
                // polished edge becomes the light revealing the vehicle.
                float fold=Smooth01(handover/.40f);
                if(fold>0){
                    x=Mathf.Lerp(x,-90,fold);y*=1-fold;z*=1-fold;
                    horizontal*=1-fold;vertical=Mathf.Lerp(vertical,.02f,fold);
                    scale=Mathf.Lerp(scale,.60f,fold);
                    snap=Mathf.Exp(-Mathf.Pow((handover-.38f)/.10f,2));
                }
                metal.SetMatrix("_Spin",Matrix4x4.Rotate(Quaternion.Euler(x,y,z)));
                metal.SetVector("_Cue",new Vector4(t,sweep,step,snap));
                metal.SetVector("_Hero",new Vector4(horizontal,vertical,scale,0));
                metal.SetVector("_Stand",new Vector4(grade,1920/w,1080/h,0));
                var old=RenderTexture.active;
                try{
                    UnityEngine.Graphics.Blit(Texture2D.whiteTexture,stage,metal,1);
                    if(fold<1){
                        RenderTexture.active=stage;
                        GL.Clear(true,false,Color.black);
                        metal.SetPass(2);
                        UnityEngine.Graphics.DrawMeshNow(card,Matrix4x4.identity);
                    }
                }finally{RenderTexture.active=old;}
                return stage;
            }
            public void Release(){
                VFX.Release(ref stage);VFX.Release(ref plate);
                VFX.Drop(metal);VFX.Drop(card);
            }
        }
    }
}
