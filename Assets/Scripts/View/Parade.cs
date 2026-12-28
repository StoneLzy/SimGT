using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A separate photo call on the start straight. Only render poses
        // change. Neither vehicle state nor the final replay sample is moved.
        RoadCar[] prizeCars;
        int winnerId;
        static Motion ParcFerme(Entrant e,Road road,float station)
        {
            var model=e.car.spec.model;
            var line=road.At(station);
            float side=e.rank==2?1:e.rank==3?-1:0;
            float row=side==0?0:-1.42f;
            float shift=side*Mathf.Clamp(line.width-1.54f,2.87f,3.57f);
            float at=station+row;
            var asphalt=road.At(at);
            var p=CarPose.Static(model);
            p.center=asphalt.Point3(shift);
            p.yaw=asphalt.t.Angle+.256f*side;
            p.recordedLamps=true;p.lampTravel=e.lampTravel;
            Vector3 gradient=asphalt.SlopeAt(shift).XYZ();
            p.pitch=Vector3.Dot(gradient,p.Forward);
            p.roll=Vector3.Dot(gradient,p.Right);
            for(int i=0;i<4;i++){
                float lateral=(i<2?e.car.spec.fit.trackF:e.car.spec.fit.trackR)*(i%2==0?-.5f:.5f);
                p.heights[i]+=p.center.y+lateral*p.roll+(i<2?.5f:-.5f)*model.wheelbase*p.pitch;
                p.wheelSpin[i]=e.car.wheels[i].angle;
            }
            return new Motion(p,at,-1);
        }
        void RestoreGridCars()
        {
            if(!paradeMounted)return;
            paradeMounted=false;prizeCars=null;
            rig.field=cars;
            foreach(var car in cars)car.root.SetActive(true);
            director.Cut();
        }
        void ParadeView(float dt)
        {
            bool first=!paradeMounted;
            var road=race.road;
            float station=road.GridLine+3.2f;
            if(first){
                if(!race.demo&&!resultBoard)sound.Prize();
                prizeCars=new RoadCar[Mathf.Min(3,cars.Length)];
                for(int j=0;j<cars.Length;j++){
                    var e=race.field[j];var car=cars[j];bool placed=e.rank<=3;
                    car.Inside(false);
                    if(placed){
                        if(e.rank==1)winnerId=j;
                        prizeCars[e.rank-1]=car;
                        frame[j]=ParcFerme(e,road,station);
                        car.Pose(frame[j].pose);
                    }else{
                        car.root.SetActive(false);
                        frame[j]=new Motion(CarPose.Static(car.model),0,-1);
                    }
                }
                techs.Show(cars,frame);
                rig.field=prizeCars;
                rig.FocusCar(prizeCars[0]);
                paradeMounted=true;
                effects.spray.Draw(frame,null,0,0,rig.camera,0,false);
                effects.haze.Draw(lateTape,lateTape.End+5,rig.camera);
                effects.Run(false,false,race.time);
            }
            var leader=frame[winnerId].pose;
            float t=Mathf.Min(AwardAge,AwardLength);
            float clock=race.time+t;
            stage.Animate(clock);
            var sky=Weather.At(race.sky,clock,road.Temperate,plan.TimeOfDay,leader.center.x,leader.center.z);
            rig.AdvanceSky(sky,sky.water);
            effects.ShowSurface(lateTape,false,race.time);
            var cam=rig.camera;
            float pull=Smooth01(t/3.04f);
            float drift=Smooth01((t-2.19f)/5.98f);
            float angle=Mathf.Lerp(.573f,-.138f,pull)+.226f*drift;
            float distance=Mathf.Lerp(5.67f,11.86f,pull)-.58f*drift;
            float height=Mathf.Lerp(.74f,1.56f,pull)+.54f*drift;
            Vector3 right=leader.Orientation*Vector3.right;
            Vector3 up=leader.Orientation*Vector3.up;
            Vector3 fore=leader.Orientation*Vector3.forward;
            var eye=leader.center+(right*Mathf.Sin(angle)+fore*Mathf.Cos(angle))*distance+up*height;
            var target=leader.center+up*Mathf.Lerp(.68f,.51f,pull)+fore*(.72f*(1-pull));
            cam.cullingMask=VFX.AllMask;
            cam.ResetProjectionMatrix();cam.nearClipPlane=.096f;
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,up));
            cam.fieldOfView=(32.5f+pull*.7f)*Mathf.Max(1,1.74f/cam.aspect);
            var film=rig.film;
            film.travelling=film.motion=film.rain=0;film.inkTime=clock;
            film.aperture=Mathf.Lerp(1.72f,.49f,pull);
            film.focalDistance=Vector3.Distance(eye,target)-.63f;
            film.exposure=pilot.exposure*.01f*rig.metering;
            film.Shutter(cam,prizeCars,dt,clock,first,false);
            rig.seeBehind=false;
            rig.Capture(leader.center,up,first,true);
            effects.rain?.Draw(frame,winnerId,Viewpoint.Trackside,rig.climate,false);
            effects.verge.Show(cam,rig.quality);
            sound.Quiet(Volume);
        }
    }
}

