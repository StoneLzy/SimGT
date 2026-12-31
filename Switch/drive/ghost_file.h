// Only integer keys derived from the shared car/layout/weather/time record ID.
// The existing valid lap remains recoverable until the replacement is verified.
namespace {
constexpr int lapLimit=2*1024*1024;
std::vector<int> scratchLaps;
bool lapPath(int key,char* path,size_t cap,const char* suffix,bool create=false){
    if(key<0 || key>999999 || !location(0,path,cap,create))return false;
    auto start=strrchr(path,'/');if(!start)return false;
    size_t space=cap-size_t(++start-path);
    int n=snprintf(start,space,"ghost-%d.lap%s",key,suffix);
    return n>0&&size_t(n)<space;
}
bool lapMatches(const char* file,const unsigned char* expected,int length){
    FILE* f=fopen(file,"rb");if(!f)return false;
    unsigned char page[4096];bool ok=true;
    for(int at=0;ok&&at<length;){int bytes=std::min<int>(sizeof page,length-at);
        ok=fread(page,1,bytes,f)==size_t(bytes)&&!memcmp(page,expected+at,bytes);at+=bytes;}
    if(fclose(f))ok=false;
    return ok;
}
int lapSize(const char* path){
    FILE *f=fopen(path,"rb");if(!f)return errno==ENOENT?0:-1;
    uint32_t header[6];bool ok=fread(header,1,sizeof header,f)==sizeof header && fseek(f,0,SEEK_END)==0;
    long bytes=ok?ftell(f):-1;fclose(f);
    return bytes>=24 && bytes<=lapLimit && header[0]==0x53474c34 && header[5]>=600 &&
        24ULL+84ULL*header[5]==uint64_t(bytes)?int(bytes):-1;
}
void cleanScratchLaps(){
    char path[512];
    for(int k:scratchLaps)for(auto ext:{"",".pending",".previous"})
        if(lapPath(k,path,sizeof path,ext))unlink(path);
    scratchLaps.clear();
}
}
extern "C" int drive_ghost_read(int key,void* dst,int capacity){
    char p[512];
    if(!lapPath(key,p,sizeof p,""))return 0;
    int n=lapSize(p);
    if(n<=0){if(!lapPath(key,p,sizeof p,".previous"))return 0;n=lapSize(p);}
    if(!dst || n<=0)return n>0?n:0;
    if(capacity!=n)return -1;
    FILE* f=fopen(p,"rb");if(!f)return -1;
    bool ok=fread(dst,1,n,f)==size_t(n);if(fclose(f))ok=false;return ok?n:-1;
}
extern "C" int drive_ghost_save(int key,const void* src,int n){
    char path[512],temp[512],old[512];
    if(!src||n<24||n>lapLimit||!lapPath(key,path,sizeof path,"",true)||
       !lapPath(key,temp,sizeof temp,".pending")||!lapPath(key,old,sizeof old,".previous"))return 0;
    int existing=lapSize(path);
    if(existing<0)return 0; // preserve unknown/corrupt primary for recovery
    if(scratch[0]&&std::find(scratchLaps.begin(),scratchLaps.end(),key)==scratchLaps.end())scratchLaps.push_back(key);
    FILE* f=fopen(temp,"wb");if(!f)return 0;
    bool ok=fwrite(src,1,n,f)==size_t(n)&&fflush(f)==0&&fsync(fileno(f))==0;if(fclose(f))ok=false;
    if(!ok||lapSize(temp)!=n||!lapMatches(temp,static_cast<const unsigned char*>(src),n)){unlink(temp);return 0;}
    // The previous generation is still independently readable if an SD write
    // or power loss interrupts the final rename.
    if(existing>0){
        if(lapSize(old)<0){unlink(temp);return 0;}
        if(unlink(old)&&errno!=ENOENT){unlink(temp);return 0;}
        if(rename(path,old)){unlink(temp);return 0;}
    }
    if(rename(temp,path)){if(existing>0)rename(old,path);unlink(temp);return 0;}
    return 1;
}
