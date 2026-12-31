#pragma once
#include "trace.h"

#ifdef __SWITCH__
namespace probes {
// Application Performance Management owns the operating limits. Never write
// clocks directly, override a system module or submit a docked profile here.
struct Power {
    static constexpr u32 Stock=0x00020003, FastGpu=0x92220008, FastMemory=0x92220007;
    bool psm=false, ts=false, sensorOpen=false, eligible=false, changed=false;
    u32 original=0, config=0;
    int mode=-1, rc=-1, charger=-1, battery=-1, soc=-1, mv=-1, ma=-1;
    int64_t next=0;
    TsSession sensor{};

    void start() {
        *this=Power{};
        psm=R_SUCCEEDED(psmInitialize());
        ts=hosversionAtLeast(10,0,0) && R_SUCCEEDED(tsInitialize());
        sensorOpen=ts && R_SUCCEEDED(tsOpenSession(&sensor,TsDeviceCode_LocationExternal));
    }

    void read() {
        mode=int(appletGetPerformanceMode());
        if (R_FAILED(appletGetCurrentPerformanceConfiguration(&config))) config=0;
        charger=battery=soc=mv=ma=-1;
        if (psm) {
            u32 pct=0;
            if (R_SUCCEEDED(psmGetBatteryChargePercentage(&pct))) battery=int(pct);
            PsmChargerType type;
            if (R_SUCCEEDED(psmGetChargerType(&type))) charger=int(type);
            PsmBatteryChargeInfoFields fields{};
            if (R_SUCCEEDED(psmGetBatteryChargeInfoFields(&fields))) {
                // Negotiated limits only. These are not power measurements.
                mv=int(fields.charger_input_voltage_limit);
                ma=int(fields.charger_input_current_limit);
            }
        }
        float value=0;
        if (sensorOpen && R_SUCCEEDED(tsSessionGetTemperature(&sensor,&value)))
            soc=int(value*1000);
    }

    bool handheld() const {
        return appletGetOperationMode()==AppletOperationMode_Handheld &&
               appletGetPerformanceMode()==ApmPerformanceMode_Normal &&
               appletGetFocusState()==AppletFocusState_InFocus;
    }

    void restore() {
        eligible=false;
        if (!changed) return;
        rc=int(apmSetPerformanceConfiguration(ApmPerformanceMode_Normal,original));
        if (!rc) changed=false;
        next=0;
    }

    void pass(int index) {
        next=0;
        if (index==1) {
            // Only change a known stock, restorable handheld configuration.
            read();
            eligible=handheld() && config==Stock &&
                R_SUCCEEDED(apmGetPerformanceConfiguration(ApmPerformanceMode_Normal,&original)) &&
                original==config;
            return;
        }
        if (index==5) {restore();return;}
        if (!eligible || !handheld()) {
            restore();
            if (!changed) rc=-2;
            return;
        }
        if (index==4) return; // Keep the third pass's profile for 540p.
        rc=int(apmSetPerformanceConfiguration(ApmPerformanceMode_Normal,index==2?FastGpu:FastMemory));
        if (!rc) changed=true;
    }

    void sample(int64_t now,trace::Frame &f) {
        if (eligible && !handheld()) restore();
        if (now>=next) {
            read();
            next=now+1000000000;
        }
        f.apmMode=mode;f.apmConfig=config;f.apmRc=rc;
        f.charger=charger;f.battery=battery;f.socMc=soc;
        f.usbMv=mv;f.usbMa=ma;
    }

    void stop() {
        restore();
        if (sensorOpen) tsSessionClose(&sensor);
        if (ts) tsExit();
        if (psm) psmExit();
    }
};
}
#endif
