// No access to Music or its library. Exercise actual Apple event objects
// and replies in process, with escaped text and a simulated stream.
#define SIM_MUSIC_TEST
#include "../SourceArt/Metal/Music.mm"
#include <cassert>
namespace {
int denied=0,artCalls=0;
OSType mode='kPSP',last=0;
bool unnamed=false,stream=false;
AE *Send(AE *event,int &status){
    status=denied;
    if(status)return nil;
    if(event.eventClass=='hook'){last=event.eventID;return nil;}
    if(event.eventID=='setd'){
        assert([event paramDescriptorForKeyword:keyAEData].int32Value==55);
        last='setd';return nil;
    }
    assert(event.eventClass=='core'&&event.eventID=='getd');
    AE *request=[event paramDescriptorForKeyword:keyDirectObject];
    assert(request.descriptorType==typeObjectSpecifier);
    AE *record=[request coerceToDescriptorType:typeAERecord];
    assert([record descriptorForKeyword:keyAEDesiredClass].typeCodeValue==typeProperty);
    assert([record descriptorForKeyword:keyAEKeyForm].enumCodeValue==formPropertyID);
    OSType which=[record descriptorForKeyword:keyAEKeyData].typeCodeValue;
    AE *parent=[record descriptorForKeyword:keyAEContainer];
    switch(which){
        case 'pRaw':case 'pPCT':{
            AE *art=[parent coerceToDescriptorType:typeAERecord];
            assert([art descriptorForKeyword:keyAEDesiredClass].typeCodeValue=='cArt');
            assert([art descriptorForKeyword:keyAEKeyData].int32Value==1);
            ++artCalls;
            NSMutableData *png=[NSMutableData data];
            CGImageDestinationRef output=CGImageDestinationCreateWithData((__bridge CFMutableDataRef)png,CFSTR("public.png"),1,nil);
            CGColorSpaceRef rgb=CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
            CGContextRef c=CGBitmapContextCreate(nullptr,24,16,8,96,rgb,kCGImageAlphaPremultipliedLast);
            CGContextSetRGBFillColor(c,1,0,0,1);CGContextFillRect(c,CGRectMake(0,0,24,16));
            CGContextSetRGBFillColor(c,0,0,1,1);CGContextFillRect(c,CGRectMake(0,0,24,8));
            CGImageRef pic=CGBitmapContextCreateImage(c);
            CGImageDestinationAddImage(output,pic,nil);
            assert(CGImageDestinationFinalize(output));
            CFRelease(output);CGImageRelease(pic);CGContextRelease(c);CGColorSpaceRelease(rgb);
            return [AE descriptorWithDescriptorType:'PNGf' data:png];
        }
        case 'pVol':return [AE descriptorWithInt32:55];
        case 'pMut':return [AE descriptorWithBoolean:NO];
        case 'pPlS':return [AE descriptorWithEnumCode:mode];
        case 'pTrk':return stream?nil:Property('pTrk');
        case 'pnam':
            assert(parent.descriptorType==typeObjectSpecifier);
            return unnamed?nil:[AE descriptorWithString:@"测试 «Harbour Run» 🎛️"];
        case 'pArt':return [AE descriptorWithString:[@"試聽" stringByPaddingToLength:960 withString:@"曲" startingAtIndex:0]];
        case 'pDur':return stream?nil:[AE descriptorWithDouble:115.048];
        case 'pPos':return [AE descriptorWithDouble:12.345];
        default:assert(false);
    }
}
}
int main(){
    @autoreleasepool{
        AE *target=[AE currentProcessDescriptor];
        (void)MusicQueue();
        auto a=Fetch(target,Poll);
        assert(last==0&&a.state==Playing&&a.duration==115.048&&a.position==12.345);
        assert([@(a.title) isEqualToString:@"测试 «Harbour Run» 🎛️"]);
        assert(strlen(a.artist)==1023&&@(a.artist)!=nil);
        char title[1024],artist[1024];double position,length;int state,cmd,volume;
        Done(a);
        assert(!SGMusicRead(&state,&cmd,&volume,&position,&length,title,artist,32));
        assert(SGMusicRead(&state,&cmd,&volume,&position,&length,title,artist,1024));
        assert(state==Playing&&cmd==Poll&&position==12.345&&length==115.048&&!strcmp(title,a.title));
        assert(!SGMusicRead(&state,&cmd,&volume,&position,&length,title,artist,1024));
        uint8_t pixels[Bytes]={};
        assert(!SGMusicCover(pixels,32)&&SGMusicCover(pixels,Bytes)&&!SGMusicCover(pixels,Bytes));
        assert(pixels[2]>245&&pixels[Bytes-4]>245); // blue bottom, red top
        assert(volume==55&&Fetch(target,155).volume==55&&last=='setd');
        assert(artCalls==1&&Cover([AE descriptorWithString:@"not image data"])==nil);
        mode='kPSp';
        assert(Fetch(target,Toggle).state==Paused&&last=='PlPs');
        assert(Fetch(target,Next).state==Paused&&last=='Next');
        assert(Fetch(target,Previous).state==Paused&&last=='Prev');
        assert(Fetch(target,Pause).state==Paused&&last=='Paus');
        assert(artCalls==1);
        Error(Busy,Poll);
        assert(SGMusicRead(&state,&cmd,&volume,&position,&length,title,artist,1024));
        assert(state==Busy);
        assert(Fetch(target,Poll).cover!=nil&&artCalls==2);
        mode='kPSS';assert(Fetch(target,Poll).state==Idle);
        mode='kPSP';stream=true;unnamed=true;
        a=Fetch(target,Poll);assert(a.state==Playing&&a.title[0]==0&&a.duration==0);
        denied=errAEEventNotPermitted;assert(Fetch(target,Poll).state==Denied);
        denied=errAEEventWouldRequireUserConsent;assert(Fetch(target,Toggle).state==Consent);
        denied=errAETimeout;assert(Fetch(target,Poll).state==Busy);
        Error(Closed,Connect);assert(SGMusicRead(&state,&cmd,&volume,&position,&length,title,artist,1024));
        assert(state==Closed&&cmd==Connect);
        puts("Apple events: properties, control, UTF-8, stream, consent and bounded queue passed");
    }
}
