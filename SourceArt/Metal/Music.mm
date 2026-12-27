// Host transport for the Music app installed on macOS. Uses public Apple
// events (Music.sdef) only. No file, library, account or audio stream access.
#import <AppKit/AppKit.h>
#import <Foundation/Foundation.h>
#import <CoreServices/CoreServices.h>
#import <ImageIO/ImageIO.h>
#include <atomic>
#include <algorithm>
#include <cmath>
#include <cstring>

namespace {
using AE=NSAppleEventDescriptor;
enum Command { Poll=0, Connect, Previous, Toggle, Next, Pause };
enum State { Closed=0, Consent, Denied, Idle, Paused, Playing, Busy };
struct Packet {
    int state=Busy,command=Poll,volume=-1;
    double position=0,duration=0;
    char title[1024]={},artist[1024]={};
    NSData *cover=nil;
};
Packet response;
std::atomic<int> exchange{0}; // 0 ready, 1 worker owns it, 2 available
dispatch_queue_t MusicQueue(){
    static auto queue=dispatch_queue_create("com.meridianworks.simgt.music",DISPATCH_QUEUE_SERIAL);
    return queue;
}
AE *Property(OSType code,AE *container=nil){
    AE *spec=[AE recordDescriptor];
    [spec setDescriptor:[AE descriptorWithTypeCode:typeProperty] forKeyword:keyAEDesiredClass];
    [spec setDescriptor:[AE descriptorWithEnumCode:formPropertyID] forKeyword:keyAEKeyForm];
    [spec setDescriptor:[AE descriptorWithTypeCode:code] forKeyword:keyAEKeyData];
    [spec setDescriptor:container?:[AE nullDescriptor] forKeyword:keyAEContainer];
    return [spec coerceToDescriptorType:typeObjectSpecifier];
}
AE *Event(AE *target,OSType cls,OSType code,AE *what=nil){
    AE *e=[AE appleEventWithEventClass:cls eventID:code targetDescriptor:target
        returnID:kAutoGenerateReturnID transactionID:kAnyTransactionID];
    if(what)[e setParamDescriptor:what forKeyword:keyDirectObject];
    return e;
}
#ifndef SIM_MUSIC_TEST
AE *Send(AE *event,int &status){
    NSError *error=nil;
    AE *reply=[event sendEventWithOptions:NSAppleEventSendWaitForReply|NSAppleEventSendNeverInteract|NSAppleEventSendDontRecord
        timeout:.42 error:&error];
    status=error?(int)error.code:[reply paramDescriptorForKeyword:keyErrorNumber].int32Value;
    if(!reply&&status==0)status=errAETimeout;
    return status?nil:[reply paramDescriptorForKeyword:keyDirectObject];
}
#else
AE *Send(AE *event,int &status);
#endif
void Text(AE *desc,char (&out)[1024]){
    NSString *s=desc.stringValue;
    if(!s||desc.descriptorType==typeNull||desc.typeCodeValue=='msng')return;
    NSUInteger count=0;
    [s getBytes:out maxLength:sizeof(out)-1 usedLength:&count encoding:NSUTF8StringEncoding
        options:0 range:NSMakeRange(0,s.length) remainingRange:nullptr];
    out[count]=0;
}
int Failure(int error){
    if(error==errAEEventNotPermitted)return Denied;
    if(error==errAEEventWouldRequireUserConsent)return Consent;
    if(error==procNotFound||error==connectionInvalid)return Closed;
    return Busy;
}
// Request only artwork #1 of the same track that supplied the title.
// Never follow an album URL. Cloud radio can legitimately expose no bytes.
AE *FirstArtwork(AE *track){
    AE *spec=[AE recordDescriptor];
    [spec setDescriptor:[AE descriptorWithTypeCode:'cArt'] forKeyword:keyAEDesiredClass];
    [spec setDescriptor:[AE descriptorWithEnumCode:formAbsolutePosition] forKeyword:keyAEKeyForm];
    [spec setDescriptor:[AE descriptorWithInt32:1] forKeyword:keyAEKeyData];
    [spec setDescriptor:track forKeyword:keyAEContainer];
    return [spec coerceToDescriptorType:typeObjectSpecifier];
}
constexpr int Side=256,Bytes=Side*Side*4;
NSData *Cover(AE *raw){
    if(!raw||raw.descriptorType==typeNull)return nil;
    NSData *data=raw.data;
    if(data.length<48||data.length>32*1024*1024)return nil;
    CGImageSourceRef input=CGImageSourceCreateWithData((__bridge CFDataRef)data,nullptr);
    if(!input)return nil;
    NSDictionary *opts=@{(__bridge NSString*)kCGImageSourceCreateThumbnailFromImageAlways:@YES,
                         (__bridge NSString*)kCGImageSourceThumbnailMaxPixelSize:@384,
                         (__bridge NSString*)kCGImageSourceCreateThumbnailWithTransform:@YES};
    CGImageRef image=CGImageSourceCreateThumbnailAtIndex(input,0,(__bridge CFDictionaryRef)opts);
    CFRelease(input);
    if(!image)return nil;
    size_t w=CGImageGetWidth(image),h=CGImageGetHeight(image);
    if(!w||!h){CGImageRelease(image);return nil;}
    NSMutableData *small=[NSMutableData dataWithLength:Bytes];
    CGColorSpaceRef rgb=CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGContextRef context=CGBitmapContextCreate(small.mutableBytes,Side,Side,8,Side*4,rgb,
        static_cast<uint32_t>(kCGImageAlphaPremultipliedLast)|static_cast<uint32_t>(kCGBitmapByteOrder32Big));
    CGColorSpaceRelease(rgb);
    if(!context){CGImageRelease(image);return nil;}
    double scale=Side/(double)std::min(w,h);
    CGContextSetInterpolationQuality(context,kCGInterpolationHigh);
    // Unity's texture memory starts at the lower left.
    CGContextTranslateCTM(context,0,Side);CGContextScaleCTM(context,1,-1);
    CGContextDrawImage(context,CGRectMake((Side-w*scale)*.5,(Side-h*scale)*.5,w*scale,h*scale),image);
    CGContextRelease(context);CGImageRelease(image);
    return small;
}
NSData *pendingCover=nil;
static NSString *lastKey=nil;
static int tries=0;
void Artwork(Packet &out,AE *target,AE *ref){
    if(!out.title[0])return;
    NSString *key=[NSString stringWithFormat:@"%@\n%@",@(out.title),@(out.artist)];
    if(![lastKey isEqualToString:key]||out.command==Connect){
        lastKey=key;tries=0;
    }
    // Decode once per song. Retry a delayed cloud thumbnail at ~2 s and ~6 s.
    if(tries>8)return;
    int pass=tries++;
    if(pass!=0&&pass!=3&&pass!=8)return;
    AE *art=FirstArtwork(ref);
    int status=0;
    auto raw=[&](OSType field){return Send(Event(target,kAECoreSuite,kAEGetData,Property(field,art)),status);};
    out.cover=Cover(raw('pRaw'));
    if(!out.cover&&status!=errAETimeout&&status!=errAEEventNotPermitted)out.cover=Cover(raw('pPCT'));
    if(out.cover)tries=9;
}
Packet Fetch(AE *target,int command){
    Packet out;
    out.command=command;
    int status=0;
    // A fixed list of transports. Never evaluate user or metadata strings.
    if(command>=Previous&&command<=Pause){
        const OSType control[]={'Prev','PlPs','Next','Paus'};
        Send(Event(target,'hook',control[command-Previous]),status);
        if(status){out.state=Failure(status);return out;}
    }
    if(command>=100&&command<=200){
        AE *set=Event(target,kAECoreSuite,kAESetData,Property('pVol'));
        [set setParamDescriptor:[AE descriptorWithInt32:command-100] forKeyword:keyAEData];
        Send(set,status);
        if(status){out.state=Failure(status);return out;}
    }
    auto get=[&](OSType code,AE *within=nil)->AE *{
        return Send(Event(target,kAECoreSuite,kAEGetData,Property(code,within)),status);
    };
    AE *state=get('pPlS');
    if(status||!state){out.state=Failure(status);return out;}
    OSType value=state.enumCodeValue;
    out.state=value=='kPSS'?Idle:value=='kPSp'?Paused:
        value=='kPSP'||value=='kPSR'||value=='kPSF'?Playing:Busy;
    AE *vol=get('pVol');
    if(vol&&!status)out.volume=std::clamp((int)vol.int32Value,0,100);
    if(get('pMut').booleanValue)out.volume=-2;
    if(out.state==Idle||out.state==Busy){lastKey=nil;return out;}
    // Resolve a single current-track reference, then use its properties.
    // Streamed/radio tracks may expose only the explicit player property.
    AE *ref=get('pTrk');
    if(!ref||ref.descriptorType!=typeObjectSpecifier)ref=Property('pTrk');
    Text(get('pnam',ref),out.title);
    if(status==errAEEventNotPermitted||status==errAETimeout){out.state=Failure(status);return out;}
    Text(get('pArt',ref),out.artist);
    double length=get('pDur',ref).doubleValue;
    double position=get('pPos').doubleValue;
    if(std::isfinite(position)&&position>0)out.position=position;
    if(std::isfinite(length)&&length>0)out.duration=length;
    Artwork(out,target,ref);
    return out;
}
void Done(Packet packet){
    // A timeout, an unresolvable stream title or a terminated player can
    // clear Unity's label. Allow a fresh thumbnail on the next valid poll.
    if((packet.state!=Playing&&packet.state!=Paused)||!packet.title[0])lastKey=nil;
    response=packet;
    exchange.store(2,std::memory_order_release);
}
void Error(int mode,int action){
    Packet packet;packet.command=action;packet.state=mode;Done(packet);
}
#ifndef SIM_MUSIC_TEST
void Query(int command){
    dispatch_async(MusicQueue(),^{@autoreleasepool {
        @try {
            // Target an existing process. Polling must never launch Music
            // or put a permission request over the middle of a race.
            NSRunningApplication *app=[NSRunningApplication runningApplicationsWithBundleIdentifier:@"com.apple.Music"].firstObject;
            if(!app||app.terminated){Error(Closed,command);return;}
            AE *target=[AE descriptorWithProcessIdentifier:app.processIdentifier];
            OSStatus result=AEDeterminePermissionToAutomateTarget(target.aeDesc,typeWildCard,typeWildCard,command==Connect);
            if(result){Error(Failure(result),command);return;}
            Done(Fetch(target,command));
        } @catch(NSException *exception) { Error(Busy,command); }
    }});
}
#endif
}

#define SG_MUSIC extern "C" __attribute__((visibility("default")))
#ifndef SIM_MUSIC_TEST
SG_MUSIC int SGMusicRequest(int command){
    if(command<Poll||(command>Pause&&command<100)||command>200)return 0;
    int expected=0;
    if(!exchange.compare_exchange_strong(expected,1))return 0;
    if(command==Connect&&![NSRunningApplication runningApplicationsWithBundleIdentifier:@"com.apple.Music"].count){
        NSWorkspace *workspace=NSWorkspace.sharedWorkspace;
        NSURL *url=[workspace URLForApplicationWithBundleIdentifier:@"com.apple.Music"];
        if(!url){Error(Closed,command);return 1;}
        NSWorkspaceOpenConfiguration *config=[NSWorkspaceOpenConfiguration configuration];
        config.activates=NO;
        [workspace openApplicationAtURL:url configuration:config completionHandler:
            ^(NSRunningApplication *app,NSError *error){
                if(!app||error)Error(Closed,command);else Query(command);
            }];
    }else Query(command);
    return 1;
}
#endif
SG_MUSIC int SGMusicRead(int *state,int *command,int *volume,double *position,double *duration,char *title,char *artist,int size){
    if(exchange.load(std::memory_order_acquire)!=2||size<1024)return 0;
    *state=response.state;*command=response.command;*volume=response.volume;
    *position=response.position;*duration=response.duration;
    std::memcpy(title,response.title,1024);std::memcpy(artist,response.artist,1024);
    pendingCover=response.cover;
    response=Packet{};
    exchange.store(0,std::memory_order_release);
    return pendingCover?2:1;
}
SG_MUSIC int SGMusicCover(uint8_t *out,int size){
    if(!out||size<Bytes||pendingCover.length!=Bytes)return 0;
    std::memcpy(out,pendingCover.bytes,Bytes);pendingCover=nil;
    return 1;
}
