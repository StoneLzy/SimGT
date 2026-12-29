using System;
using UnityEngine;

namespace SimGT
{
    // Each road fragment only visits cars touching its 2m tile. Repeat
    // a small mask every 64m and reject alias candidates in world space.
    // Three 8-bit masks pack exactly into the mantissa of a single float.
    internal sealed class TyreContact
    {
        const int Count=8,Stride=8;
        internal bool nominalEnvelope;
        readonly Vector4[] mask=new Vector4[86],entries=new Vector4[Count*Stride],clearance=new Vector4[Count];
        readonly Vector4[] passage=new Vector4[Count/4];
        static readonly int fade=Shader.PropertyToID("_GripFade");
        static readonly int tiles=Shader.PropertyToID("_GripTiles"),
            shapes=Shader.PropertyToID("_GripShapes"),belly=Shader.PropertyToID("_BellyPlane"),active=Shader.PropertyToID("_GripEnabled");
        internal void Bind(ComputeShader test){
            test.SetFloat(active,1);
            test.SetVectorArray(tiles,mask);
            test.SetVectorArray(shapes,entries);test.SetVectorArray(belly,clearance);
            test.SetVectorArray(fade,passage);
        }
        public void Upload(RoadCar[] field,bool studio,string test){
            bool use=!studio&&field!=null&&test!="Pads";
            bool visible=use&&test!="NoGrip";
            Shader.SetGlobalFloat(active,visible?1:0);
            if(field==null)return;
            if(visible)Array.Clear(mask,0,mask.Length);
            for(int i=0;i<field.Length;i++){
                var car=field[i];
                if(car==null||!car.root||car.ghost)continue;
                car.GroundReceiver(use&&i<Count);
                if(!visible||i>=Count||!car.root.activeInHierarchy)continue;
                passage[i>>2][i&3]=car.passage;
                var p=car.pose;
                var m=car.model;
                var f=p.Forward;
                float sx=car.groundGrade.x,sz=car.groundGrade.y;
                float bias=m.BumperBias,halfWidth=car.fit.width*.49f,halfLength=m.length*.48f;
                if(!nominalEnvelope){
                    // Locate the shadow in the tangent frame of the actual
                    // floor. The kit projects forward and outboard but does
                    // not make the rear diffuser longer.
                    bool fitted=car.setup.splitter>0&&car.lipReach.y>0;
                    float front=fitted?Mathf.Max(m.bumper,car.lipReach.y):m.bumper;
                    float rear=m.bumper-m.length;
                    float lateral=fitted?Mathf.Max(.5f*car.fit.width,car.lipReach.x):.5f*car.fit.width;
                    float sill=fitted||m.Competition?.012f:.036f;
                    front-=sill;
                    rear+=.054f;
                    halfWidth=lateral-sill;
                    halfLength=(front-rear)*.5f;
                    bias=(front+rear)*.5f/Mathf.Sqrt(1+sz*sz);
                }
                Vector3 center=p.center+f*bias;
                int first=i*Stride;
                entries[first]=new Vector4(center.x,center.z,f.x,f.z);
                entries[first+1]=new Vector4(halfWidth,halfLength,
                    car.groundGrade.z+sz*bias,p.lift);
                entries[first+2]=new Vector4(sx,sz,car.fit.widthF*.5f,car.fit.widthR*.5f);
                entries[first+3]=new Vector4(m.radiusF,m.radiusR,bias,car.setup.MeanRide*.001f);
                // Height of the sprung body above the wheel support plane.
                // Use the actual pose so brake dive, heave, roll and the rake
                // selected in the workshop are not mistaken for road grade.
                var normal=car.hull.up;
                float reciprocal=1/Mathf.Max(.35f,normal.y);
                float across=-Vector3.Dot(normal,p.Right)*reciprocal-sx;
                float along=-Vector3.Dot(normal,f)*reciprocal-sz;
                float gap=car.hull.position.y-car.groundGrade.z+bias*along;
                clearance[i]=new Vector4(gap,across,along,m.Competition?.093f:.147f);
                for(int j=0;j<4;j++)entries[first+4+j]=car.sole[j];
                // The box is a conservative bound including tyre penumbrae,
                // steering angle and changes in body clearance.
                float w=halfWidth+1.03f,l=halfLength+1.03f;
                float x=Mathf.Abs(f.z)*w+Mathf.Abs(f.x)*l;
                float z=Mathf.Abs(f.x)*w+Mathf.Abs(f.z)*l;
                int endX=Mathf.FloorToInt((center.x+x)*.5f),endZ=Mathf.FloorToInt((center.z+z)*.5f);
                for(int row=Mathf.FloorToInt((center.z-z)*.5f);row<=endZ;row++){
                    for(int col=Mathf.FloorToInt((center.x-x)*.5f);col<=endX;col++){
                        int tile=((row&31)<<5)+(col&31);
                        int channel=tile/3;
                        mask[channel>>2][channel&3]+=1<<(i+8*(tile%3));
                    }
                }
            }
            if(visible){
                Shader.SetGlobalVectorArray(tiles,mask);
                Shader.SetGlobalVectorArray(shapes,entries);Shader.SetGlobalVectorArray(belly,clearance);
                Shader.SetGlobalVectorArray(fade,passage);
            }
        }
    }
}
