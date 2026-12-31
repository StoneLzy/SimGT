using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SimGT;

// Same planar tile geometry, paired-side rules, original letterforms and masks
// as desktop VinylPress. Render only when actual marks/materials change.
internal sealed unsafe class VinylOutput {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_finish(int accent,int alloy,int caliper,int finish,int stripe,int number,int flake,int clear,int rim);
    [DllImport(Native)] static extern int drive_identity_numbers(byte* png,int length);
    [DllImport(Native)] static extern int drive_vinyl_init(byte* png,int length);
    [DllImport(Native)] static extern int drive_vinyl(float* points,int count,float width,float height,float length,float bias,int bonnet,int canopy);
    Setup cached,source;
    bool initialized,numbers;
    readonly List<float> points=new List<float>(4096);
    static float Linear(int rgb,int shift){
        float x=((rgb>>shift)&255)/255f;
        return x<=.04045f?x/12.92f:MathF.Pow((x+.055f)/1.055f,2.4f);
    }
    internal void Update(Setup tune){
        if(ReferenceEquals(source,tune))return;source=tune;
        if(cached!=null&&cached.car==tune.car&&cached.SameDesign(tune)&&cached.paint==tune.paint&&cached.accent==tune.accent&&
            cached.rimPaint==tune.rimPaint&&cached.stripes==tune.stripes&&cached.finish==tune.finish&&cached.number==tune.number)return;
        if(tune.stripes>=4&&!numbers){var png=Drive.Data("IdentityNumbers");fixed(byte* p=png)numbers=drive_identity_numbers(p,png.Length)==1;}
        drive_finish(PaintPalette.Rgb(tune,1),tune.alloy,tune.caliper,tune.finish,tune.stripes,tune.number,tune.flake,tune.clear,tune.rimFinish);
        cached=tune.Copy();points.Clear();var m=Model.All[tune.car];
        foreach(var d in tune.marks){
            if(d.hidden||d.alpha<=0)continue;
            Draw(m,d,false);if(d.pair&&d.side<2)Draw(m,d,true);
        }
        if(points.Count>0&&!initialized){
            var png=Drive.Data("Letterforms");
            fixed(byte* p=png)initialized=drive_vinyl_init(p,png.Length)==1;
            if(!initialized)throw new InvalidOperationException("Original vinyl atlas initialization");
        }
        float[] raw=points.ToArray();
        fixed(float* p=raw)if(drive_vinyl(p,raw.Length/12,m.width,m.height,m.length,m.BumperBias,tune.bonnet,tune.canopy)!=1)
            throw new InvalidOperationException("Panel transfers");
    }
    void Draw(Model m,Mark d,bool paired){
        int side=paired?1-d.side:d.side;
        bool broad=side<2,plan=side==2;
        float width=broad?m.length:m.width,height=plan?m.length:m.height;
        float tx=broad||plan?0:.5f,ty=broad?side*.25f:plan?.5f:.5f+(side-3)*.25f,tw=broad?1:.5f,th=plan?.5f:.25f;
        float theta=(paired?-1:1)*d.angle*MathF.PI/180,cs=MathF.Cos(theta),sn=MathF.Sin(theta);
        float ox=.5f+d.x*(paired?-1:1)*.001f,oy=.5f+d.y*.001f;
        bool mirror=d.reverse^(paired&&!d.Lettering);
        float r=Linear(d.rgb,16),g=Linear(d.rgb,8),b=Linear(d.rgb,0),a=d.alpha*.01f;
        void Quad(float x,float y,float w,float h,int shape,int id,float red,float green,float blue){
            for(int k=0;k<6;k++){
                int corner=k switch{0=>0,1=>1,2=>2,3=>0,4=>2,_=>3};
                float sx=corner==1||corner==2?1:-1,sy=corner>=2?1:-1;
                float u=(sx*w+x)*(mirror?-1:1)*.0005f*d.w*width,
                      v=(sy*h+y)*.0005f*d.h*height;
                float px=ox+(cs*u-sn*v)/width,py=oy+(sn*u+cs*v)/height;
                points.Add(tx+px*tw);points.Add(ty+py*th);
                points.Add(px);points.Add(py);
                points.Add(sx);points.Add(sy);points.Add(shape);points.Add(id);
                points.Add(red);points.Add(green);points.Add(blue);points.Add(a);
            }
        }
        if(!d.Lettering){Quad(0,0,1,1,d.shape,0,r,g,b);return;}
        bool plate=d.shape==(int)Stencil.Plate;
        if(plate)Quad(0,0,1,1,(int)Stencil.Ellipse,0,r,g,b);
        var label=d.text;if(string.IsNullOrWhiteSpace(label))return;
        if(plate){bool light=r*.2126f+g*.7152f+b*.0722f>.265f;
            r=light?.012f:.97f;g=light?.016f:.97f;b=light?.02f:.97f;}
        float span=plate?.773f:1,advance=2*span/label.Length;
        for(int i=0;i<label.Length;i++){int id=Mark.Alphabet.IndexOf(label[i]);
            if(id>=0&&label[i]!=' ')Quad(advance*(i+.5f)-span,0,advance*.652f,plate?.83f:1,(int)Stencil.Type,id,r,g,b);}
    }
}
