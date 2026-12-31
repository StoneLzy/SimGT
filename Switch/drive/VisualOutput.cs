using System;
using System.Runtime.InteropServices;
using SimGT;

// Original model/setup values dispatched on session or draft changes only.
internal sealed unsafe class VisualOutput {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern int drive_visual(int slot,int model,int* options,float* fit);
    Session last;Setup preview;
    internal void Update(Session session,Setup appearance){
        if(ReferenceEquals(session,last)&&ReferenceEquals(appearance,preview))return;
        if(!ReferenceEquals(session,last)){
            last=session;for(int i=1;i<session.field.Length;i++)Send(i,session.field[i].car.spec.setup);
        }
        preview=appearance;Send(0,appearance);
    }
    static void Send(int slot,Setup setup){
        var model=Model.All[setup.car];var body=new BodyFit(setup);
        int* options=stackalloc int[]{setup.rims,setup.wing,setup.splitter,setup.skirts,setup.diffuser,setup.Hardtop?1:0,setup.Team69?1:0};
        float* fit=stackalloc float[]{setup.MeanRide*.001f,(setup.ride-setup.RearRide)*.001f/model.wheelbase,
            body.trackF,body.trackR,body.widthF/model.widthF,body.widthR/model.widthR,body.widthF/.248f,body.widthR/.248f,
            model.radiusF,model.radiusR,setup.camberF*.1f*SMath.Rad,setup.camberR*.1f*SMath.Rad,body.width,model.length,body.flareF,body.flareR,model.wheelbase*.5f,model.width*.5f,
            Math.Max(0,-setup.ride-30)*.00082f,Math.Max(0,-setup.RearRide-30)*.00082f};
        if(drive_visual(slot,setup.car,options,fit)!=1)throw new InvalidOperationException("Original body fit and equipment");
    }
}
