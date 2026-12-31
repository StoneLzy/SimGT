#pragma once
#include "platform.h"

// A normal release always uses its own RomFS. Explicitly linked development
// NROs use only the checked, fixed own release paths. Preserve the 060 base.
#ifdef __SWITCH__
#include <switch/nro.h>
#endif
namespace scenes {
#ifdef __SWITCH__
inline bool mounted=false;
constexpr const char* source060="sdmc:/switch/SimGT-NX-Drive-060/SimGT-NX-Drive-060.nro";
constexpr const char* source0713="sdmc:/switch/SimGT-NX-Drive-0713/SimGT-NX-Drive-0713.nro";
constexpr const char* source0711="sdmc:/switch/SimGT-NX-Drive-0711/SimGT-NX-Drive-0711.nro";
inline const char* path(){return mounted?"base060:/circuits.pack":"romfs:/circuits.pack";}
inline void stop(){
    if(mounted)romfsUnmount("base060");
    mounted=false;
}
inline bool start(){
    const char* source=source060;
    FILE *manifest=fopen("romfs:/base060.ref","rb");
    if(!manifest){manifest=fopen("romfs:/base0711.ref","rb");source=source0711;}
    if(!manifest){manifest=fopen("romfs:/base0713.ref","rb");source=source0713;}
    if(!manifest)return true;
    struct Reference { NroStart start; NroHeader header; NroAssetHeader assets; } expected{},actual{};
    static_assert(sizeof(Reference)==184);
    bool valid=fread(&expected,1,sizeof expected,manifest)==sizeof expected && fgetc(manifest)==EOF;
    fclose(manifest);
    if(!valid || expected.header.magic!=NROHEADER_MAGIC || expected.assets.magic!=NROASSETHEADER_MAGIC ||
        expected.assets.version>NROASSETHEADER_VERSION || !expected.assets.romfs.size)return false;
    FILE *base=fopen(source,"rb");
    if(!base)return false;
    valid=fread(&actual,1,128,base)==128 && !fseek(base,expected.header.size,SEEK_SET) &&
          fread(&actual.assets,1,sizeof actual.assets,base)==sizeof actual.assets &&
          !memcmp(&expected,&actual,sizeof expected) && !fseek(base,0,SEEK_END) &&
          uint64_t(ftell(base))==actual.header.size+actual.assets.romfs.offset+actual.assets.romfs.size;
    fclose(base);
    if(!valid)return false;
    mounted=R_SUCCEEDED(romfsMountFromFsdev(source,actual.header.size+actual.assets.romfs.offset,"base060"));
    return mounted;
}
#else
inline bool start(){return true;}
inline void stop(){}
inline const char* path(){return "circuits.pack";}
#endif
}
