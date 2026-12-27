// macOS routes supported Xbox motors through Game Controller localities.
// Only the serial queue talks to Core Haptics. Device probing is read-only.
#import <GameController/GameController.h>
#import <CoreHaptics/CoreHaptics.h>
#import <Foundation/Foundation.h>
#import <QuartzCore/CAMediaTiming.h>
#include <atomic>
#include <cmath>
#include <algorithm>

namespace {
dispatch_queue_t Queue(){
    static auto q=dispatch_queue_create("com.meridianworks.simgt.feedback",DISPATCH_QUEUE_SERIAL);
    return q;
}
GCController *Xbox(){
    GCController *match=nil;
    for(GCController *pad in GCController.controllers){
        if(![pad.extendedGamepad isKindOfClass:GCXboxGamepad.class] &&
           ![pad.productCategory isEqualToString:GCProductCategoryXboxOne])continue;
        if(match)return nil; // Unity's device-specific path can disambiguate.
        match=pad;
    }
    return match;
}
int Channels(GCController *pad){
    GCDeviceHaptics *h=pad.haptics;
    if(!h)return 0;
    NSSet *set=h.supportedLocalities;
    if(![set containsObject:GCHapticsLocalityLeftHandle]||
       ![set containsObject:GCHapticsLocalityRightHandle])return 1;
    return [set containsObject:GCHapticsLocalityLeftTrigger]&&
           [set containsObject:GCHapticsLocalityRightTrigger]?4:2;
}
struct Voice {
    CHHapticEngine *engine=nil;
    id<CHHapticPatternPlayer> player=nil;
    double end=0;
    float value=0;
    void stop(bool close){
        if(player)[player stopAtTime:CHHapticTimeImmediate error:nil];
        player=nil;value=0;
        if(close&&engine){[engine stopWithCompletionHandler:nil];engine=nil;}
    }
    bool send(GCDeviceHaptics *h,GCHapticsLocality channel,float amount,float sharpness){
        if(amount<=.002f){stop(false);return true;}
        NSError *error=nil;
        if(!engine){
            engine=[h createEngineWithLocality:channel];
            if(!engine||![engine startAndReturnError:&error]){stop(true);return false;}
        }
        if(player&&engine.currentTime>=end)stop(false);
        if(player&&std::abs(amount-value)<.003f)return true;
        CHHapticDynamicParameter *gain=[[CHHapticDynamicParameter alloc]
          initWithParameterID:CHHapticDynamicParameterIDHapticIntensityControl value:amount relativeTime:0];
        if(player){
            if(![player sendParameters:@[gain] atTime:CHHapticTimeImmediate error:&error]){
                stop(true);return false;
            }
        }else{
            // Install initial gain in the pattern to avoid a full-scale first tick.
            auto p=[[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:1];
            auto s=[[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:sharpness];
            auto e=[[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous
                          parameters:@[p,s] relativeTime:0 duration:9];
            auto pattern=[[CHHapticPattern alloc] initWithEvents:@[e] parameters:@[gain] error:&error];
            player=pattern?[engine createPlayerWithPattern:pattern error:&error]:nil;
            if(!player||![player startAtTime:CHHapticTimeImmediate error:&error]){
                stop(true);return false;
            }
            end=engine.currentTime+8.94;
        }
        value=amount;
        return true;
    }
};
Voice voices[4];
GCController *owner=nil;
dispatch_source_t watchdog=nil;
double pulseUntil=0;
std::atomic<unsigned> epoch{0};
std::atomic<int> failure{0};
void Silence(bool close){
    for(auto &v:voices)v.stop(close);
    if(watchdog){dispatch_source_cancel(watchdog);watchdog=nil;}
    if(close)owner=nil;
}
void Guard(double sent){
    pulseUntil=sent+.155;
    if(watchdog)return;
    watchdog=dispatch_source_create(DISPATCH_SOURCE_TYPE_TIMER,0,0,Queue());
    dispatch_source_set_timer(watchdog,dispatch_time(DISPATCH_TIME_NOW,25*NSEC_PER_MSEC),
                               25*NSEC_PER_MSEC,3*NSEC_PER_MSEC);
    dispatch_source_set_event_handler(watchdog,^{
        if(CACurrentMediaTime()>=pulseUntil)Silence(true);
    });
    dispatch_resume(watchdog);
}
}
#define SG_PAD extern "C" __attribute__((visibility("default")))
SG_PAD int SGPadModes(){
    @autoreleasepool{return Channels(Xbox());}
}
SG_PAD void SGPadQuiet(){
    ++epoch;
    dispatch_async(Queue(),^{@autoreleasepool{Silence(true);}});
}
SG_PAD int SGPadPlay(int mode,float low,float high,float lt,float rt){
    if(mode!=1&&mode!=2&&mode!=4)return 0;
    if(failure.exchange(0)!=0)return 0;
    unsigned ticket=epoch.load();
    double sent=CACurrentMediaTime();
    dispatch_async(Queue(),^{
      @autoreleasepool{
        if(ticket!=epoch.load()||CACurrentMediaTime()-sent>.10)return;
        if(std::max(std::max(low,high),std::max(lt,rt))<=.002f){Silence(false);return;}
        GCController *pad=owner?:Xbox();
        if(!pad||(!owner&&Channels(pad)!=mode)){failure=1;Silence(true);return;}
        owner=pad;
        GCHapticsLocality keys[]={mode==1?GCHapticsLocalityDefault:GCHapticsLocalityLeftHandle,
            GCHapticsLocalityRightHandle,GCHapticsLocalityLeftTrigger,GCHapticsLocalityRightTrigger};
        const float amounts[]={mode==1?std::max(low,high):low,high,lt,rt};
        const float sharpness[]={mode==1?.48f:.18f,.83f,.52f,.65f};
        Guard(sent);
        for(int i=0;i<mode;i++){
            if(ticket!=epoch.load()||CACurrentMediaTime()>pulseUntil){Silence(true);return;}
            if(!voices[i].send(pad.haptics,keys[i],std::clamp(amounts[i],0.f,1.f),sharpness[i])){
                failure=1;Silence(true);return;
            }
        }
      }
    });
    return 1;
}
#if defined(SIM_PAD_TEST)
#include <cstdio>
int main(){
    @autoreleasepool{
        int n=SGPadModes();
        printf("Xbox Core Haptics localities: %d. Probe only.\n",n);
        if(n!=0&&n!=1&&n!=2&&n!=4)return 2;
        if(SGPadPlay(3,0,0,0,0)!=0)return 3;
        SGPadQuiet();
        dispatch_sync(Queue(),^{});
        for(auto &v:voices)if(v.player||v.engine||v.value)return 4;
    }
    return 0;
}
#endif
