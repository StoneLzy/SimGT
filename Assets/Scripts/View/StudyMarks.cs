using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    // A single depth-tested mesh follows the actual surface, including
    // banking. These are visual marks, never barriers or contact geometry.
    public sealed class StudyMarks : IDisposable
    {
        readonly Mesh mesh;
        readonly MeshRenderer drawing;
        readonly Material paint;
        public StudyMarks(Transform root,Road road,Lesson task)
        {
            var vertices=new List<Vector3>(256);
            var colours=new List<Color32>(256);
            var indices=new List<int>(384);
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color baseColor,Color top)
            {
                int i=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                colours.Add(baseColor);colours.Add(baseColor);colours.Add(top);colours.Add(top);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
            void Bar(float s,float from,float to,float depth,Color tint)
            {
                var a=road.At(s);var b=road.At(s+depth);
                Face(a.Point3(from,.072f),a.Point3(to,.072f),b.Point3(to,.072f),b.Point3(from,.072f),tint,tint);
            }
            void Flag(float station,float d,int side,Color tint)
            {
                var n=road.At(station);
                var foot=n.Point3(d,.063f);var normal=Vector3.up;
                var across=n.Point3(d+.16f*side,.063f);
                var high=normal*1.27f;
                var upper=Color.Lerp(tint,Color.white,.64f);
                Face(foot,across,across+high,foot+high,tint,upper);
                Face(foot+high,across+high,across+high*1.38f,foot+high*1.38f,upper,new Color(1,1,1,.03f));
                var tip=n.Point3(d+.56f*side,.063f);
                Face(foot+normal*.91f,tip+normal*.91f,tip+high,foot+high,tint,tint);
            }
            Color azure=new Color(.29f,.91f,1,.91f),mint=new Color(.35f,1,.71f,.92f);
            for(int i=0;i<task.gates.Length;i++){
                float s=task.gates[i],d=task.GateCentre(road,i),w=task.HalfWindow;
                Bar(s-.19f,d-w,d+w,.38f,azure);
                Flag(s,d-w,-1,azure);Flag(s,d+w,1,azure);
            }
            int end=task.finish;
            if(task.Stop){
                float edge=road.At(end).width-.35f;
                for(int i=0;i<task.box;i++){
                    Bar(end+i,-edge,edge,1,new Color(.08f,.95f,.58f,.16f));
                    Bar(end+i,-edge-.16f,-edge,1,mint);Bar(end+i,edge,edge+.16f,1,mint);
                }
                var red=new Color(1,.32f,.12f,.88f);
                Bar(end,-edge,edge,.37f,mint);
                Bar(end+task.box-.37f,-edge,edge,.37f,red);
                for(int side=-1;side<=1;side+=2){
                    Flag(end,side*edge,side,mint);Flag(end+task.box,side*edge,side,red);
                }
            }else if(!task.Lap){
                float w=road.At(end).width-.23f;
                const int cells=24;
                for(int j=0;j<2;j++)for(int i=0;i<cells;i++){
                    var c=(i+j)%2==0?new Color(1,1,1,.89f):new Color(.04f,.09f,.15f,.74f);
                    Bar(end+(j-1)*2*w/cells,(2*i/(float)cells-1)*w,(2*(i+1)/(float)cells-1)*w,2*w/cells,c);
                }
                Flag(end,-w,-1,mint);Flag(end,w,1,mint);
            }
            mesh=new Mesh{name="Course marks"};
            mesh.SetVertices(vertices);mesh.SetColors(colours);mesh.SetTriangles(indices,0);
            paint=VFX.Paint("Veil",7,Texture2D.whiteTexture);
            paint.renderQueue=2951;
            drawing=VFX.Draw(root,"Course marks",mesh,paint,VFX.Effects,false,false);
        }
        public void Show(bool active){if(drawing.enabled!=active)drawing.enabled=active;}
        public void Dispose()
        {
            drawing.enabled=false;VFX.Drop(drawing.gameObject);VFX.Drop(mesh);VFX.Drop(paint);
        }
    }
}
