using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // IMGUI creates its dynamic font atlas on the first use of each
        // glyph, including inside CalcSize. Both drawing and fitting use the
        // same advance widths here. Leave shaped/unknown text (driver names,
        // music, input composition etc.) as a complete run for native layout.
        sealed class MenuGlyphs
        {
            struct Letter
            {
                internal float advance;
                internal Rect box,uv;
            }
            readonly Dictionary<int,Letter> letters;
            readonly float[] baselines;
            readonly Texture2D image;
            readonly Material ink;
            static readonly int pigment=Shader.PropertyToID("_Ink");
            static readonly int contour=Shader.PropertyToID("_RaceStroke");
            static readonly int cell=Shader.PropertyToID("_LetterCell");
            static readonly int layer=Shader.PropertyToID("_GlyphLayer");
            int currentLayer;
            static readonly int range=Shader.PropertyToID("_Range");
            readonly float unitU,unitV,padding;
            readonly float atlasRange,strokeRange;
            float currentContour,currentRange;

            MenuGlyphs(BinaryReader input){
                if(input.ReadUInt32()!=0x33544753)throw new InvalidDataException("Menu glyph version");
                int width=input.ReadUInt16(),height=input.ReadUInt16(),em=input.ReadUInt16();
                baselines=new float[input.ReadUInt16()];
                int count=input.ReadInt32(),spread=input.ReadUInt16();
                for(int i=0;i<baselines.Length;i++)baselines[i]=input.ReadSingle();
                letters=new Dictionary<int,Letter>(count);
                float scale=1f/em;
                unitU=1f/width;unitV=1f/height;
                // Leave a short, transparent margin outside every stroke.
                float pad=spread;
                padding=pad*scale;
                for(int i=0;i<count;i++){
                    int key=input.ReadUInt16()<<16|input.ReadUInt16();
                    float u=input.ReadUInt16(),v=input.ReadUInt16();
                    float w=input.ReadByte(),h=input.ReadByte(),x=input.ReadSByte(),y=input.ReadSByte();
                    letters.Add(key,new Letter{
                        advance=input.ReadSingle(),
                        box=new Rect((x-pad)*scale,(y-pad)*scale,w==0?0:(w+pad*2)*scale,(h+pad*2)*scale),
                        uv=new Rect((u-pad)/width,(v-pad)/height,(w+pad*2)/width,(h+pad*2)/height)
                    });
                }
                int total=width*height;
                var raw=input.ReadBytes(total);
                if(raw.Length!=total)throw new EndOfStreamException();
                ink=VFX.Paint("MenuGlyphs");
                atlasRange=2*spread;
                strokeRange=1.21f*em;
                ink.SetFloat(range,currentRange=atlasRange);
                image=new Texture2D(width,height,TextureFormat.R8,false,true){
                    name="Menu glyphs",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                image.LoadRawTextureData(raw);
                image.Apply(false,true);
            }
            internal void Dispose(){VFX.Drop(image);VFX.Drop(ink);}
            internal static MenuGlyphs Load(){
                if(!SystemInfo.SupportsTextureFormat(TextureFormat.R8)||SystemInfo.maxTextureSize<4096)return null;
                var source=Resources.Load<TextAsset>("Style/MenuGlyphs");
                if(!source)return null;
                try{
                    using var stream=new MemoryStream(source.bytes,false);
                    using var input=new BinaryReader(new GZipStream(stream,CompressionMode.Decompress));
                    return new MenuGlyphs(input);
                }catch(Exception e){
                    Debug.LogWarning("Falling back to platform fonts. "+e.Message);return null;
                }finally{Resources.UnloadAsset(source);}
            }

            // Headline and Latin fonts are subsets. Match the weight of
            // the complete CJK cut for mixed labels and missing glyphs.
            bool Lookup(int prefix,char c,out Letter letter){
                if(letters.TryGetValue(prefix|c,out letter))return true;
                int backup=(int)(prefix==((int)Face.DisplayCN<<16)||prefix==((int)Face.Headline<<16)?Face.Medium:Face.CN);
                return letters.TryGetValue(backup<<16|c,out letter);
            }

            internal bool Layout(string text,Face kind,int size,out float width){
                width=0;
                if(string.IsNullOrEmpty(text))return false;
                int prefix=(int)kind<<16;
                for(int i=0;i<text.Length;i++){
                    if(!Lookup(prefix,text[i],out Letter letter))return false;
                    width+=letter.advance;
                }
                width*=size;
                return true;
            }
            // Each vertex carries the limits of its own atlas cell. Submit
            // the soft silhouettes first, then all faces, in one draw. This
            // keeps neighbouring letters bright without screen-wide blur.
            static void Corner(float x,float y,float u,float v){
                GL.MultiTexCoord2(0,u,v);
                GL.Vertex3(x,y,0);
            }
            internal void Draw(Rect bounds,string text,float width,Face kind,Align align,int size,Color color,
                float stroke,bool shadow=false,bool halo=false){
                float x=bounds.x+(align==Align.R?bounds.width-width:align==Align.C?(bounds.width-width)*.5f:0);
                float baseline=Mathf.Round(bounds.center.y+baselines[(int)kind]*size);
                int prefix=(int)kind<<16;
                ink.SetVector(pigment,color.linear);
                int mode=halo?2:shadow?1:0;
                if(mode!=currentLayer){ink.SetFloat(layer,mode);currentLayer=mode;}
                if(stroke!=currentContour){ink.SetFloat(contour,stroke);currentContour=stroke;}
                // Small HUD labels can fit less than the shader's 0.60 px
                // antialiasing radius in the atlas gutter. Ensure a zero
                // texel stays transparent even in the 540p weather legend.
                float distance=stroke>0?Mathf.Max(atlasRange,strokeRange/size):atlasRange;
                if(distance!=currentRange){ink.SetFloat(range,distance);currentRange=distance;}
                // The extra space is measured in screen pixels. Small type
                // needs room for an edge wider than the baked SDF margin.
                if(halo){
                    ink.mainTexture=image;
                    if(!ink.SetPass(0))return;
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
                    GL.MultMatrix(GUI.matrix);
                    GL.Begin(GL.QUADS);
                }
                try{
                    for(int pass=halo?1:0;pass>=0;--pass){
                        bool cast=shadow||pass!=0;
                        float at=x,line=baseline+(pass==1?.49f*stroke:0);
                        float extra=cast?(halo?3.402f:2.1f)*stroke:Mathf.Max(0,1.38f*stroke+.74f-padding*size);
                        float below=cast?extra:extra+stroke*1.32f;
                        for(int i=0;i<text.Length;i++){
                            Lookup(prefix,text[i],out Letter letter);
                            var b=letter.box;
                            float left=at+b.x*size;
                            at+=letter.advance*size;
                            if(b.width<=0)continue;
                            var rect=new Rect(left,line+b.y*size,b.width*size,b.height*size);
                            var uv=letter.uv;
                            if(stroke>0){
                                if(halo){
                                    GL.MultiTexCoord2(1,uv.x-unitU,uv.y-unitV);
                                    GL.MultiTexCoord3(2,uv.xMax+unitU,uv.yMax+unitV,pass);
                                }else ink.SetVector(cell,new Vector4(uv.x-unitU,uv.y-unitV,uv.xMax+unitU,uv.yMax+unitV));
                                float u=uv.width/rect.width,v=uv.height/rect.height;
                                rect=new Rect(rect.x-extra,rect.y-extra,rect.width+2*extra,rect.height+extra+below);
                                uv=new Rect(uv.x-u*extra,uv.y-v*below,uv.width+2*u*extra,uv.height+v*(extra+below));
                            }
                            if(halo){
                                Corner(rect.x,rect.y,uv.x,uv.yMax);
                                Corner(rect.x,rect.yMax,uv.x,uv.y);
                                Corner(rect.xMax,rect.yMax,uv.xMax,uv.y);
                                Corner(rect.xMax,rect.y,uv.xMax,uv.yMax);
                            }else UnityEngine.Graphics.DrawTexture(rect,image,uv,0,0,0,0,Color.white,ink);
                        }
                    }
                }finally{
                    if(halo){GL.End();GL.PopMatrix();}
                }
            }
        }
        MenuGlyphs menuGlyphs;
        bool nativeLayout;
        bool UseMenuGlyphs(Face kind)=>menuGlyphs!=null&&!nativeLayout&&!hudTextStock&&
            kind!=Face.Grid&&(kind!=Face.Instruments||raceLettering)&&
            (uiMeter==null||!uiMeter.useLegacyText);
    }
}
