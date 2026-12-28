// Native macOS backend for SimGT's single-bounce vehicle reflections.
// Same triangle IDs as the portable CPU-baked BVH. Unity owns all lighting,
// shading and output textures. Never submit or wait on Unity's command buffer.
#import <Metal/Metal.h>
#import <Foundation/Foundation.h>
#import <AppKit/AppKit.h>
#include <mach/mach_time.h>
#include "IUnityInterface.h"
#include "IUnityGraphics.h"
#include "IUnityGraphicsMetal.h"
#include <array>
#include <vector>
#include <memory>
#include <cstring>
#include <cstdio>
#include <algorithm>
#include <cstdint>

namespace {
IUnityGraphicsMetalV2* gpu=nullptr;
// Three boot/wing assemblies share the original shell. Lower extensions
// are independent tiny BLASes, avoiding 3 x 3 x 3 copies of each body.
constexpr unsigned Options=3,MaxCars=8,Spider=3,Panels=6,MaxInstances=MaxCars*4;
static unsigned bodyIndex(unsigned car,unsigned kit,unsigned models){
    return (car==Spider&&kit>=Options?models:car)*Options+(kit%Options);
}
static unsigned accessory(unsigned car,unsigned part,unsigned models){
    return (models+1)*Options+car*Panels+part;
}
constexpr const char *program = R"msl(
#include <metal_stdlib>
#include <metal_raytracing>
using namespace metal;
using namespace raytracing;
struct Constants {
    float4 eye;
    uint first[32];
};
kernel void reflectVehicles(
        texture2d<float,access::read> glass [[texture(0)]],
        texture2d<float,access::write> hit [[texture(1)]],
        instance_acceleration_structure vehicles [[buffer(0)]],
        device const uint* faceIds [[buffer(1)]],
        constant Constants& frame [[buffer(2)]],
        uint2 at [[thread_position_in_grid]]) {
    float4 s=glass.read(at);
    float4 result=0.f;
    if(s.w>=1.f) {
        uint bits=uint(s.w)-1u;
        float2 p=float2(bits & 4095u,bits >> 12u)*(2.f/4095.f)-1.f;
        float3 n=float3(p,1.f-abs(p.x)-abs(p.y));
        if(n.z<0.f) n.xy=(1.f-abs(n.yx))*select(float2(-1.f),float2(1.f),n.xy>=0.f);
        n=normalize(n);
        float3 v=normalize(s.xyz-frame.eye.xyz);
        if(dot(n,v)>0.f)n=-n;
        ray r;
        r.direction=reflect(v,n);
        r.origin=s.xyz+n*.009f+r.direction*.004f;
        r.min_distance=.047f;
        r.max_distance=26.f;
        intersector<triangle_data,instancing> query;
        query.assume_geometry_type(geometry_type::triangle);
        query.force_opacity(forced_opacity::opaque);
        auto h=query.intersect(r,vehicles,0xffu);
        if(h.type==intersection_type::triangle) {
            uint owner=frame.first[h.instance_id];
            uint source=faceIds[(owner>>3u)+h.primitive_id];
            result=float4(h.distance,float((source<<3u) | (owner&7u)),0.f,1.f);
        }
    }
    hit.write(result,at);
}
)msl";
struct Node{float low[3];int skip;float high[3];int start;};
struct Face{float a[4],b[4],c[4];};
struct Vertex{float x,y,z;};
struct Instance{
    float matrix[12]; // Four contiguous columns of a packed affine transform.
    uint32_t model, wing, splitter, mask;
};
struct Constants{float eye[4];uint32_t first[MaxInstances];};
static_assert(sizeof(Instance)==64&&sizeof(Face)==48&&sizeof(Node)==32&&sizeof(Constants)==144);
struct Scene{
    id<MTLDevice> device;
    id<MTLComputePipelineState> ray;
    id<MTLBuffer> faceMap;
    struct Car {
        id<MTLAccelerationStructure> accel;
        uint32_t first;
    };
    unsigned models=0;
    std::vector<Car> library;
    // Only the render thread touches these. Work on a given Unity command
    // queue is ordered, including full AS builds and dependent ray queries.
    id<MTLAccelerationStructure> top;
    id<MTLBuffer> temp;
    bool init(id<MTLDevice> d,const uint8_t* blob,size_t bytes) {
        if(!d||!d.supportsRaytracing||!blob||bytes<32)return false;
        device=d;
        NSError *err=nil;
        MTLCompileOptions *options=[MTLCompileOptions new];
        options.languageVersion=MTLLanguageVersion3_0;
        auto lib=[d newLibraryWithSource:[NSString stringWithUTF8String:program] options:options error:&err];
        if(!lib){NSLog(@"SimOptics shader: %@",err);return false;}
        auto fn=[lib newFunctionWithName:@"reflectVehicles"];
        ray=[d newComputePipelineStateWithFunction:fn error:&err];
        if(!ray){NSLog(@"SimOptics pipeline: %@",err);return false;}
        auto header=reinterpret_cast<const uint32_t*>(blob);
        if(header[0]!=0x32524753||header[1]<1||header[1]>1024)return false;
        models=header[1];
        size_t offset=(models+4)*sizeof(int32_t);
        if(offset>bytes)return false;
        library.resize((models+1)*Options+models*Panels);
        auto roots=reinterpret_cast<const int32_t*>(blob+8);
        int n=roots[models],m=roots[models+1];
        if(n<=0||m<=0||m>2000000||offset+sizeof(Node)*n+sizeof(Face)*m!=bytes)return false;
        auto nodes=reinterpret_cast<const Node*>(blob+offset);
        auto faces=reinterpret_cast<const Face*>(blob+offset+sizeof(Node)*n);
        auto queue=[d newCommandQueue];
        auto commands=[queue commandBuffer];
        commands.label=@"Vehicle reflection surfaces";
        auto encoder=[commands accelerationStructureCommandEncoder];
        std::vector<uint32_t> mapping;
        std::vector<Vertex> v;
        for(unsigned car=0;car<models;++car) {
            int first=roots[car],end=roots[car+1];
            if(first<0||end<=first||end>n)return false;
            const unsigned bodies=car==Spider?2*Options:Options;
            for(unsigned kit=0;kit<bodies+Panels;++kit){
                bool attachment=kit>=bodies;
                auto& dst=library[attachment?accessory(car,kit-bodies,models):bodyIndex(car,kit,models)];
                dst.first=uint32_t(mapping.size());
                v.clear();
                for(int j=first;j<end;++j){
                    int flags=nodes[j].start;
                    if(flags<0)continue;
                    int begin=flags>>3, stop=begin+(flags&7);
                    if(stop>m)return false;
                    for(int f=begin;f<stop;++f) {
                        const auto& t=faces[f];
                        unsigned slot=unsigned(t.b[3]);
                        // Slots 4 and 5 remain the legacy front lip and
                        // removable roof. New pairs are nose, sill, tail.
                        if(attachment){
                            unsigned part=kit-bodies;
                            if(slot!=6+part&&!(slot==4&&part<2))continue;
                        }else if(slot && (slot<4?slot!=(kit%3)+1:(slot!=5||kit<Options)))continue;
                        mapping.push_back(f);
                        v.push_back({t.a[0],t.a[1],t.a[2]});
                        v.push_back({t.a[0]+t.b[0],t.a[1]+t.b[1],t.a[2]+t.b[2]});
                        v.push_back({t.a[0]+t.c[0],t.a[1]+t.c[1],t.a[2]+t.c[2]});
                    }
                }
                if(v.empty()){
                    if(attachment)continue;
                    return false;
                }
                auto geo=[MTLAccelerationStructureTriangleGeometryDescriptor descriptor];
                geo.vertexBuffer=[d newBufferWithBytes:v.data() length:v.size()*sizeof(Vertex) options:MTLResourceStorageModeShared];
                geo.vertexStride=sizeof(Vertex);
                geo.vertexFormat=MTLAttributeFormatFloat3;
                geo.triangleCount=v.size()/3;
                geo.opaque=YES;
                auto desc=[MTLPrimitiveAccelerationStructureDescriptor descriptor];
                desc.geometryDescriptors=@[geo];
                auto sizes=[d accelerationStructureSizesWithDescriptor:desc];
                dst.accel=[d newAccelerationStructureWithSize:sizes.accelerationStructureSize];
                auto scratch=[d newBufferWithLength:sizes.buildScratchBufferSize options:MTLResourceStorageModePrivate];
                if(!dst.accel||!scratch||!geo.vertexBuffer)return false;
                [encoder buildAccelerationStructure:dst.accel descriptor:desc scratchBuffer:scratch scratchBufferOffset:0];
            }
        }
        [encoder endEncoding];
        faceMap=[d newBufferWithBytes:mapping.data() length:mapping.size()*sizeof(uint32_t) options:MTLResourceStorageModeShared];
        [commands commit];
        [commands waitUntilCompleted];
        if(commands.error)NSLog(@"SimOptics geometry: %@",commands.error);
        return !commands.error&&faceMap!=nil;
    }
};
using SceneRef=std::shared_ptr<Scene>;
struct Work {
    SceneRef scene;
    id<MTLTexture> input,output;
    id<MTLBuffer> transforms,workSpace;
    id<MTLAccelerationStructure> structure;
    Constants params{};
    unsigned count;
    Instance data[MaxCars];
    bool encode(id<MTLCommandBuffer> cb) {
        auto& group=*scene;
        auto dev=group.device;
        MTLAccelerationStructureInstanceDescriptor list[MaxInstances]{};
        auto refs=[NSMutableArray<id<MTLAccelerationStructure>> arrayWithCapacity:count*4];
        unsigned instances=0;
        for(unsigned i=0;i<count;i++) {
            Instance& v=data[i];
            auto add=[&](unsigned index){
                auto& record=group.library[index];
                if(!record.accel)return;
                [refs addObject:record.accel];
                params.first[instances]=(record.first<<3u)|i;
                auto& item=list[instances];
                memcpy(&item.transformationMatrix,v.matrix,sizeof(v.matrix));
                item.mask=v.mask;
                item.options=MTLAccelerationStructureInstanceOptionOpaque;
                item.accelerationStructureIndex=instances++;
            };
            add(bodyIndex(v.model,v.wing+((v.splitter&2u)?Options:0),group.models));
            for(unsigned j=0;j<3;j++){
                unsigned style=(v.splitter>>(2+2*j))&3u;
                if(j==0&&style==0)style=v.splitter&1u;
                if(style==1||style==2)add(accessory(v.model,j*2+style-1,group.models));
            }
        }
        transforms=[dev newBufferWithBytes:list length:sizeof(list[0])*instances options:MTLResourceStorageModeShared];
        auto inst=[MTLInstanceAccelerationStructureDescriptor descriptor];
        inst.instancedAccelerationStructures=refs;
        inst.instanceDescriptorBuffer=transforms;
        inst.instanceCount=instances;
        auto sizes=[dev accelerationStructureSizesWithDescriptor:inst];
        if(!group.top||group.top.size<sizes.accelerationStructureSize)
            group.top=[dev newAccelerationStructureWithSize:sizes.accelerationStructureSize];
        if(!group.temp||group.temp.length<sizes.buildScratchBufferSize)
            group.temp=[dev newBufferWithLength:sizes.buildScratchBufferSize options:MTLResourceStorageModePrivate];
        structure=group.top;
        workSpace=group.temp;
        if(!structure||!workSpace||!transforms||!cb)return false;
        auto builder=[cb accelerationStructureCommandEncoder];
        builder.label=@"Vehicle instances";
        [builder buildAccelerationStructure:structure descriptor:inst scratchBuffer:workSpace scratchBufferOffset:0];
        [builder endEncoding];
        auto encoder=[cb computeCommandEncoder];
        encoder.label=@"Body and glazing reflections";
        [encoder setComputePipelineState:group.ray];
        [encoder setTexture:input atIndex:0];
        [encoder setTexture:output atIndex:1];
        [encoder setAccelerationStructure:structure atBufferIndex:0];
        [encoder setBuffer:group.faceMap offset:0 atIndex:1];
        [encoder setBytes:&params length:sizeof(params) atIndex:2];
        for(id<MTLAccelerationStructure> a in refs)[encoder useResource:a usage:MTLResourceUsageRead];
        [encoder dispatchThreads:MTLSizeMake(input.width,input.height,1) threadsPerThreadgroup:MTLSizeMake(8,8,1)];
        [encoder endEncoding];
        return true;
    }
};
void UNITY_INTERFACE_API render(int,void* p) {
    @autoreleasepool {
        auto job=static_cast<Work*>(p);
        if(!gpu||!job){delete job;return;}
        gpu->EndCurrentCommandEncoder();
        auto cb=gpu->CurrentCommandBuffer();
        if(!job->encode(cb)){delete job;return;}
        [cb addCompletedHandler:^(id<MTLCommandBuffer> done){
            if(done.error)NSLog(@"SimOptics trace error: %@",done.error);
            delete job;
        }];
    }
}
} // namespace

#define SG_API extern "C" UNITY_INTERFACE_EXPORT
// Queried on the main thread in the benchmark only. This inspects
// the player itself, never the titles or contents of other windows.
SG_API int SGPresentation() {
    if(![NSThread isMainThread]||NSApp==nil)return -1;
    return (NSApp.active?1:0)|((NSApp.occlusionState&NSApplicationOcclusionStateVisible)?2:0);
}
// A monotonic absolute deadline prevents a succession of timer errors
// from accumulating. The caller sleeps for all unused time, no busy-wait.
SG_API void SGPace(int hz) {
    static uint64_t nextTick=0;
    static mach_timebase_info_data_t base{};
    static dispatch_source_t alarm;
    static dispatch_semaphore_t ready;
    if(hz<=0){nextTick=0;return;}
    if(!base.denom){
        mach_timebase_info(&base);
        ready=dispatch_semaphore_create(0);
        auto q=dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0);
        alarm=dispatch_source_create(DISPATCH_SOURCE_TYPE_TIMER,0,DISPATCH_TIMER_STRICT,q);
        dispatch_source_set_event_handler(alarm,^{dispatch_semaphore_signal(ready);});
        dispatch_activate(alarm);
    }
    uint64_t interval=uint64_t(1000000000)*base.denom/(base.numer*uint64_t(hz));
    uint64_t now=mach_absolute_time();
    if(nextTick>now&&nextTick-now<=interval){
        uint64_t waitNanos=(nextTick-now)*base.numer/base.denom;
        dispatch_source_set_timer(alarm,dispatch_time(DISPATCH_TIME_NOW,waitNanos),DISPATCH_TIME_FOREVER,50000);
        // Never leave the player waiting indefinitely if the OS is
        // suspended or a device disappears mid-frame.
        dispatch_semaphore_wait(ready,dispatch_time(DISPATCH_TIME_NOW,100000000));
        now=mach_absolute_time();
    }
    if(!nextTick||now>nextTick+interval/3||now+interval<nextTick)nextTick=now;
    nextTick+=interval;
}
SG_API void UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* u){gpu=u->Get<IUnityGraphicsMetalV2>();}
SG_API void UNITY_INTERFACE_API UnityPluginUnload(){gpu=nullptr;}
SG_API void* SGStart(const uint8_t* blob,int bytes) {
    @autoreleasepool {
        if(!gpu||bytes<=0)return nullptr;
        auto h=std::make_shared<Scene>();
        if(!h->init(gpu->MetalDevice(),blob,size_t(bytes)))return nullptr;
        return new SceneRef(h);
    }
}
SG_API void SGStop(void* handle){delete static_cast<SceneRef*>(handle);}
SG_API UnityRenderingEventAndData SGEvent(){return render;}
SG_API void* SGQueue(void* handle,void* from,void* to,const float* eye,const Instance* list,unsigned count) {
    @autoreleasepool {
        if(!handle||!from||!to||!eye||!list||count==0||count>MaxCars)return nullptr;
        for(unsigned i=0;i<count;i++)if(list[i].model>=(*static_cast<SceneRef*>(handle))->models||list[i].wing>2)return nullptr;
        auto job=new Work();
        job->scene=*static_cast<SceneRef*>(handle);
        job->input=(__bridge id<MTLTexture>)from;
        job->output=(__bridge id<MTLTexture>)to;
        job->count=count;
        memcpy(job->params.eye,eye,3*sizeof(float));
        memcpy(job->data,list,sizeof(Instance)*count);
        return job;
    }
}
#ifdef SIM_OPTICS_TEST
int main(){
    @autoreleasepool {
        auto data=[NSData dataWithContentsOfFile:@"Assets/Resources/Radiance/VehicleRays.bytes"];
        auto d=MTLCreateSystemDefaultDevice();
        auto h=std::make_shared<Scene>();
        if(!h->init(d,(const uint8_t*)data.bytes,data.length))return 2;
        Work job{};
        job.scene=h;
        auto desc=[MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatRGBA32Float width:8 height:8 mipmapped:NO];
        desc.storageMode=MTLStorageModeShared;
        desc.usage=MTLTextureUsageShaderRead;
        job.input=[d newTextureWithDescriptor:desc];
        desc.pixelFormat=MTLPixelFormatRG32Float;
        desc.usage=MTLTextureUsageShaderRead|MTLTextureUsageShaderWrite;
        job.output=[d newTextureWithDescriptor:desc];
        float points[64][4]{};
        for(int i=0;i<32;++i){
            points[i][0]=.007f*i;
            points[i][1]=.6f;
            points[i][2]=-4.f;
            points[i][3]=4096.f*2048.f+4096.f;
        }
        job.params.eye[1]=.6f;job.params.eye[2]=-5.f;
        auto region=MTLRegionMake2D(0,0,8,8);
        [job.input replaceRegion:region mipmapLevel:0 withBytes:points bytesPerRow:sizeof(points[0])*8];
        job.count=2;
        for(int i=0;i<2;++i){
            auto& u=job.data[i];
            u.matrix[0]=u.matrix[4]=u.matrix[8]=1;
            u.matrix[9]=i==0?25:0;
            u.mask=255;
        }
        auto queue=[d newCommandQueue];
        for(unsigned k=0;k<h->models;++k){
            job.data[1].model=k;
            // Include lower parts on both cars. The second body can have
            // a nontrivial instance ID but must still return vehicle 1.
            unsigned variant=1+(k&1u);
            for(unsigned i=0;i<2;i++){
                job.data[i].wing=(k+i)%3;
                job.data[i].splitter=1u|(variant<<2u)|((3u-variant)<<4u)|(variant<<6u);
                if(k==Spider&&i==1)job.data[i].splitter|=2u;
            }
            auto cb=[queue commandBuffer];
            if(!job.encode(cb))return 3;
            [cb commit];[cb waitUntilCompleted];
            if(cb.error){NSLog(@"%@",cb.error);return 4;}
            float r[64][2]{};
            [job.output getBytes:r bytesPerRow:8*sizeof(r[0]) fromRegion:region mipmapLevel:0];
            unsigned hits=0;
            for(int i=0;i<64;i++){
                if(r[i][0]>0.f){
                    if((uint32_t(r[i][1])&7u)!=1||r[i][0]<1.35f||r[i][0]>6.7f||i>=32)return 5;
                    ++hits;
                }
            }
            printf("model %u, %u hits, centre %.3f m, triangle %d, time %.3f ms\n",k,hits,r[0][0],int(r[0][1])/8,(cb.GPUEndTime-cb.GPUStartTime)*1000.);
            if(hits<24)return 6;
        }
        return 0;
    }
}
#endif
