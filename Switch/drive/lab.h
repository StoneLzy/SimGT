#pragma once
#include "trace.h"

// Only the launcher's nxlink peer can receive data. No command server on NX.
namespace live {
enum Test { Off=0, Laps=1, Capture=2, Preview=3, Suite=4, Profile=5, Power=6, AA=7, Stills=8, Drive=9, Auto=10, Race=11, Grid=12, Fleet=13, Quality=14, Tour=15, Enduro=16, Climate=17, Wet=18, Cup=19, Career=20, Interface=21, School=22, Guides=23, Mastery=24, RoadGrain=25, M5=26, Showroom=27, Paintwork=28, Home=29 };
int openSession();
bool connected();
void record(unsigned sequence,const trace::Frame &frame);
void preview(GLint output);
bool still(int shot,int height,bool aa);
void course(int index,const char *code,const float *p,int64_t micros,size_t active,size_t capacity);
void vehicle(int id,const char *key,int ticks);
void inventory(bool success);
void m5Report(int ok,int car,int slot,int balance,int layers,int driver);
void atlasReport(int courses,int regions,int modes);
void homeReport(int count,int balance,int car,int vin,int slot);
void appearanceReport(int ok,int rgb,int layers,int style,int rims,int arches,int wing,int kit);
void coverage(int low,int high);
void classification(const float *p);
void climate(int row,const float *p);
void finish(bool complete);
void service();
void closeSession();
}

struct Bench {
    int test=0,pass=0,requested=0;
    bool done=false, marked=false, advance=false, saved=false;
    int captureResult=-1, shot=0, tickWait=0;
    int64_t nextActivity=0, stageStart=0;
    struct Summary {
        int frames=0, peak=0;
        int64_t total=0,triangleTotal=0;
        double fps() const {return total?frames*1e6/total:0;}
    } samples[6];
    bool active() const {return pass>0 && !done;}
    bool study() const {return test==live::School || test==live::Guides || test==live::Mastery;}
    bool calendar() const {return test==live::Cup || test==live::Career;}
    bool untimed() const {
        return test==live::Home || test==live::Paintwork || test==live::M5 || test==live::RoadGrain || study() || test==live::Interface || test==live::Stills || test==live::Grid || test==live::Fleet ||
            test==live::Tour || test==live::Enduro || calendar() || test==live::Climate;
    }
    bool race() const {return calendar() || test==live::Wet || test==live::Enduro || test==live::Race || test==live::Grid || test==live::Quality;}
    int passes() const {
        switch (test) {
            case live::Home: case live::Paintwork: case live::M5: case live::RoadGrain: case live::Mastery: case live::Guides: case live::School: case live::Interface: case live::Career: case live::Cup: case live::Climate: case live::Wet: case live::Enduro: case live::Tour: case live::Fleet: case live::Quality: case live::Race: case live::Grid: case live::Preview: case live::Stills: return 1;
            case live::Suite: case live::Drive: case live::Showroom: return 4;
            case live::Power: case live::Auto: return 5;
            case live::Profile: case live::AA: return 6;
            default: return 2;
        }
    }
    bool capturePair() const {
        return test==live::Capture || (test==live::Suite && pass>2) || (test==live::Profile && pass>4);
    }
    bool candidate() const {return test!=live::Profile || (pass!=1 && pass!=4);}
    bool adaptive() const {return test==live::Auto && (pass==2 || pass==4);}
    bool filtered(bool selected) const {
        if (test==live::Laps || test==live::Preview) return selected;
        return test==live::Home || test==live::Paintwork || test==live::Showroom || test==live::M5 || test==live::RoadGrain || study() || test==live::Interface || test==live::Climate || test==live::Tour || test==live::Fleet || race() || test==live::Drive || test==live::Auto || (test==live::AA && pass!=1 && pass!=3);
    }
    int targetHeight() const {
        if(test==live::Showroom)return pass%2?540:720;
        if (test==live::Home || test==live::Paintwork || test==live::M5 || test==live::RoadGrain || race() || study() || test==live::Interface || test==live::Climate || test==live::Fleet || test==live::Tour) return 540;
        if (test==live::Drive || test==live::Auto) return pass==3?720:540;
        if (test==live::AA) return pass==1 || pass==2 || pass==5 ? 540 : 720;
        if (test==live::Power) return pass==4 ? 540 : 720;
        if (test==live::Profile) return pass==3 || pass==4 ? 720 : 540;
        return test==live::Laps || test==live::Suite ? (pass==2?720:540) : resolution;
    }
    const char *label(int n) const {
        if(test==live::Showroom){static const char *names[]={"R34 540", "R34 720", "HEAVY 540", "HEAVY 720"};return names[n-1];}
        if(test==live::Home)return "港湾主页";
        if(test==live::Paintwork)return "涂装与车身";
        if (test==live::M5)return "M5  GARAGE";
        if (test==live::RoadGrain)return "ROAD GRAIN";
        if (test==live::Mastery) return "大师课程";
        if (test==live::Guides) return "赛道基准";
        if (test==live::School) return "驾校检查";
        if (test==live::Interface) return "界面检查";
        if (test==live::Career) return "CAREER";
        if (test==live::Cup) return "CLUB CUP";
        if (test==live::Wet) return "WET RACE";
        if (test==live::Climate) return "WEATHER";
        if (test==live::Enduro) return "ENDURANCE";
        if (test==live::Tour) return "CIRCUITS";
        if (test==live::Fleet) return "FLEET";
        if (race()) return "SPRINT";
        if (test==live::Stills) return "IMAGES";
        if (test==live::Preview) return "PREVIEW";
        if (test==live::Auto) {
            static const char *stages[]={"540 AA","AUTO 1","720 AA","AUTO 2","END 540"};
            return stages[n-1];
        }
        if (test==live::Drive) {
            static const char *stages[]={"A 540 AA","B 540 AA","B 720 AA","A 540 AA"};
            return stages[n-1];
        }
        if (test==live::AA) {
            static const char *stages[]={"540 BASE","540 AA","720 BASE","720 AA","540 AA","720 AA"};
            return stages[n-1];
        }
        if (test==live::Power) {
            static const char *stages[]={"START 720","GPU 720","MEM 720","MEM 540","END 720"};
            return stages[n-1];
        }
        if (test==live::Profile) {
            static const char *stages[]={"540p A","540p B","720p B","720p A","CONTROL B","SAVE B"};
            return stages[n-1];
        }
        if (test==live::Capture || n>2) return n==passes()?"VIDEO SAVE":"CONTROL";
        return n==1?"540p":"720p";
    }
    int resolution=540;
    void process(const trace::Frame &f);
    void sample(const float *p);
};
