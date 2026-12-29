using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    // Permanent, passive track furniture. Build both gates once, since a
    // session can select a different pit rule on the same physical track.
    internal sealed class PitLimitMarkers : IDisposable
    {
        readonly Mesh mesh;
        readonly Material paint;

        public PitLimitMarkers(Transform root,Session race){
            var road=race.road;
            if(road.code=="PI")return; // Already modelled in the circuit mesh.
            bool miles=road.code=="DY";
            int speed=Mathf.RoundToInt(race.PitSpeed*(miles?1/.44704f:3.6f));
            var batch=new Builder();
            batch.Gate(road,road.limitIn,speed,miles,false);
            batch.Gate(road,road.limitOut,speed,miles,true);
            mesh=batch.Finish();
            paint=VFX.Paint("World",0);
            VFX.Draw(root,mesh.name,mesh,paint,VFX.Buildings);
        }
        public void Dispose(){VFX.Drop(mesh);VFX.Drop(paint);}

        sealed class Builder
        {
            readonly List<Vector3> vertices=new List<Vector3>(4096);
            readonly List<Color32> colours=new List<Color32>(4096);
            readonly List<int> triangles=new List<int>(6144);
            Vector3 centre,right,forward;
            const int white=0xeeeeda,red=0xd02029,steel=0x879298,dark=0x24292b;
            const int sides=48;
            public Mesh Finish(){
                var m=new Mesh{name="Pit speed control lines and signs"};
                m.SetVertices(vertices);m.SetColors(colours);m.SetTriangles(triangles,0);
                m.RecalculateNormals();m.UploadMeshData(true);
                return m;
            }
            void Triangle(Vector3 a,Vector3 b,Vector3 c,int colour){
                int n=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);
                Color32 ink=VFX.Hex(colour);
                colours.Add(ink);colours.Add(ink);colours.Add(ink);
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int colour){
                int n=vertices.Count;
                Triangle(a,b,c,colour);
                vertices.Add(d);colours.Add(colours[n]);
                triangles.Add(n+2);triangles.Add(n+3);triangles.Add(n);
            }
            public void Gate(Road road,int station,int speed,bool miles,bool exit){
                // Match the longitudinal lane paint widths, including
                // Yas Marina's separate lower road.
                bool narrow=road.ClubApron,link=road.OnLink(station);
                V2 Axis(float s)=>(road.PitPath(s+1)-road.PitPath(s-1)).Unit;
                Vector3 Ground(float s,float lateral,float lift){
                    var sample=road.At(s);
                    float lane=road.FastLane(s,sample.lane);
                    if(!road.OnLink(s))return sample.Point3(lane+lateral,lift);
                    road.ServiceProfile(s,lane,sample,out float y,out _,out float bank);
                    return (road.PitPath(s)+Axis(s).Right*lateral).XYZ(y-lateral*bank+lift);
                }
                // Measure the stripe thickness on the pit route. Carry the
                // surface grade across both edges instead of levelling it.
                if(road.code!="DY"){ // The oval already has full-width timing stripes.
                    float half=narrow?1.38f:link&&road.code=="YM"?2.33f:1.94f;
                    float ds=.21f/Mathf.Max(.5f,road.PitArc(station+1)-road.PitArc(station-1));
                    Quad(Ground(station-ds,-half,.019f),Ground(station+ds,-half,.019f),
                        Ground(station+ds,half,.019f),Ground(station-ds,half,.019f),0xe4e2cf);
                }

                // Use the paddock shoulder, always outside the marked lane.
                float offset=road.side*(narrow?2.24f:link&&road.code=="YM"?2.62f:2.84f);
                var t=Axis(station);
                forward=t.XYZ();right=t.Right.XYZ();
                centre=Ground(station,offset,0);
                Post(.18f,-.09f,.055f,0x353a3d);
                Post(.104f,.055f,.115f,0x676967);
                Post(.044f,.115f,1.94f,steel);
                centre+=Vector3.up*1.68f-forward*.084f;
                Mount(.142f);Mount(-.142f);
                Ring(.472f,.056f,0,.056f,0x949b9b);
                Ring(.472f,.056f,.481f,.042f,steel);
                Ring(.481f,.042f,.481f,.007f,0x555f63);
                Ring(.481f,.007f,.472f,0,0xb3b6af);
                Ring(.461f,0,.472f,0,dark);
                Ring(.442f,0,.461f,0,white);
                Ring(.359f,0,.442f,0,exit?white:red);
                Ring(0,0,.359f,0,white);
                int ink=exit?0x9b9b91:0x14181a;
                float baseline=miles?.047f:0;
                Digit(speed/10,-.128f,baseline,ink);
                Digit(speed%10,.128f,baseline,ink);
                if(miles)Mph(ink);
                if(exit){
                    var along=(right+Vector3.up)*.70710678f;
                    var across=(right-Vector3.up)*.70710678f;
                    for(int j=-2;j<=2;j++){
                        float d=j*.074f;
                        var mid=centre+across*d-forward*.009f;
                        var u=along*Mathf.Sqrt(.436f*.436f-d*d);var v=across*.019f;
                        Quad(mid-u-v,mid+u-v,mid+u+v,mid-u+v,dark);
                    }
                }
            }
            void Post(float radius,float low,float high,int colour){
                Vector3 P(int i)=>centre+right*(radius*Mathf.Cos(i*Mathf.PI/6))+forward*(radius*Mathf.Sin(i*Mathf.PI/6));
                for(int i=0;i<12;i++){
                    var a=P(i);var b=P(i+1);
                    Quad(a+Vector3.up*low,a+Vector3.up*high,b+Vector3.up*high,b+Vector3.up*low,colour);
                    var top=Vector3.up*high;
                    Triangle(a+top,centre+top,b+top,colour);
                }
            }
            void Mount(float y){
                var a=centre+Vector3.up*y+forward*.092f;
                var u=right*.261f;var v=Vector3.up*.038f;
                Quad(a-u-v,a+u-v,a+u+v,a-u+v,0x59666a);
                Quad(a-u+v,a+u+v,a+u+v-forward*.036f,a-u+v-forward*.036f,steel);
            }
            void Ring(float r0,float z0,float r1,float z1,int colour){
                Vector3 Direction(int i){
                    float a=i*(2*Mathf.PI/sides);
                    return right*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a);
                }
                var a=Direction(0);var inner=centre+forward*z0;var outer=centre+forward*z1;
                for(int i=1;i<=sides;i++){
                    var b=Direction(i);
                    if(r0==0)Triangle(inner,outer+b*r1,outer+a*r1,colour);
                    else if(r1==0)Triangle(inner+a*r0,inner+b*r0,outer,colour);
                    else Quad(inner+a*r0,inner+b*r0,outer+b*r1,outer+a*r1,colour);
                    a=b;
                }
            }

            // A small set of road-sign numerals. Solid strokes pick up real
            // light, with no font atlas or extra pass for a pair of signs.
            void Digit(int digit,float x,float y,int ink){
                var origin=centre+right*x+Vector3.up*y-forward*.004f;
                void Bar(float ax,float ay,float bx,float by,float thickness=.058f){
                    var a=origin+right*ax+Vector3.up*ay;var b=origin+right*bx+Vector3.up*by;
                    var n=(right*(by-ay)+Vector3.up*(ax-bx)).normalized*(thickness*.5f);
                    Quad(a-n,a+n,b+n,b-n,ink);
                }
                void Arc(float cy,float radius,float from,float to){
                    Vector3 Dir(float angle){
                        float r=angle*Mathf.Deg2Rad;
                        return right*Mathf.Cos(r)+Vector3.up*Mathf.Sin(r);
                    }
                    int steps=Mathf.CeilToInt((to-from)/15);
                    var c=origin+Vector3.up*cy;var a=Dir(from);
                    for(int i=1;i<=steps;i++){
                        var b=Dir(Mathf.Lerp(from,to,(float)i/steps));
                        Quad(c+a*(radius-.029f),c+b*(radius-.029f),c+b*(radius+.029f),c+a*(radius+.029f),ink);
                        a=b;
                    }
                }
                switch(digit){
                    case 0:
                        Arc(.078f,.077f,0,180);Arc(-.078f,.077f,180,360);
                        Bar(-.077f,-.078f,-.077f,.078f);Bar(.077f,-.078f,.077f,.078f);break;
                    case 4:
                        Bar(.037f,-.184f,.037f,.071f);Bar(-.098f,-.059f,.101f,-.059f);
                        Bar(-.073f,-.063f,.016f,.174f);break;
                    case 5:
                        Bar(-.089f,.151f,.088f,.151f);Bar(-.061f,.159f,-.077f,-.009f);
                        Arc(-.077f,.078f,192,499);break;
                    case 6:
                        Arc(-.077f,.078f,0,360);Bar(-.078f,-.077f,-.078f,.055f);
                        Arc(.077f,.078f,18,180);Bar(-.078f,.045f,-.078f,.077f);break;
                    case 8:
                        Arc(.083f,.071f,0,360);Arc(-.078f,.078f,0,360);break;
                }
            }
            void Mph(int ink){
                var middle=centre-Vector3.up*.213f-forward*.004f;
                void Line(float x,float y,float a,float b){
                    var p=middle+right*x+Vector3.up*y;var q=middle+right*a+Vector3.up*b;
                    var n=(right*(b-y)+Vector3.up*(x-a)).normalized*.009f;
                    Quad(p-n,p+n,q+n,q-n,ink);
                }
                Line(-.133f,-.044f,-.133f,.044f);Line(-.133f,.042f,-.10f,-.017f);
                Line(-.1f,-.017f,-.067f,.042f);Line(-.067f,.044f,-.067f,-.044f);
                Line(-.026f,-.044f,-.026f,.044f);Line(-.029f,.036f,.026f,.036f);
                Line(.024f,.036f,.024f,-.002f);Line(.026f,-.002f,-.026f,-.002f);
                Line(.069f,-.044f,.069f,.044f);Line(.126f,-.044f,.126f,.044f);
                Line(.069f,0,.126f,0);
            }
        }
    }
}
