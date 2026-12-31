using System;
using System.Runtime.InteropServices;
using SimGT;

internal sealed unsafe class RegistrationOutput {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern int drive_plate_aspects(int model,float* aspect);
    [DllImport(Native)] static extern int drive_plate_texture(int slot,int height,byte* rgba);
    Session last;Registration lastPlate;int lastCar=-1;
    static readonly Registration Default=new Registration{style=0,text="SIM-GT"};
    readonly int[] model={-1,-1,-1,-1,-1,-1,-1,-1};
    readonly Registration[] tags=new Registration[8];
    internal void Update(Session session,DriverCard card,Registration? draft=null){
        int id=session.player.car.spec.setup.car;
        Registration player=draft??card?.plate??Default;
        if(!ReferenceEquals(last,session)){
            last=session;
            for(int i=1;i<session.field.Length;i++){
                int car=session.field[i].car.spec.setup.car;Send(i,car,Registration.ForCar(null,car,i));
            }
        }
        if(lastCar!=id||!lastPlate.Equals(player)){lastCar=id;lastPlate=player;player.Validate();Send(0,id,player);}
    }
    void Send(int slot,int id,Registration tag){
        if(model[slot]==id&&tags[slot].Equals(tag))return;
        model[slot]=id;tags[slot]=tag;
        float* aspect=stackalloc float[2];
        if(drive_plate_aspects(id,aspect)!=1)throw new InvalidOperationException("Registration carrier lookup");
        if(tag.style==Registration.Factory||aspect[0]==0){if(drive_plate_texture(slot,0,null)!=1)throw new InvalidOperationException("Factory registration");return;}
        var rgba=PlateStamp.PrintNative(tag,aspect[0],aspect[1]);
        fixed(byte* p=rgba)if(drive_plate_texture(slot,aspect[1]>0?384:192,p)!=1)throw new InvalidOperationException("Stamped registration upload");
    }
}
