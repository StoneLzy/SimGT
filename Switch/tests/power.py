"""Check reported configuration against measured clocks, including restoration."""
from pathlib import Path
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"tools"))
import trace


def lap(n,h,config,rc,gpu,mem,scenario=6,variant=1):
    result=dict(window="lap",scenario=scenario,docked=0,apm_mode=0,clock_samples=640,
                variant=variant,clock_missing_frames=0,
                height=h,apm_config=config,apm_rc=rc)
    result["pass"]=n
    for k,value in zip(trace.CLOCKS,(1020000,gpu,mem)):
        result["min_"+k]=result["max_"+k]=value
    return result


for correct in (lap(1,720,0x20003,-1,307200,1331200),
                lap(2,720,0x92220008,0,460800,1331200),
                lap(3,720,0x92220007,0,460800,1600000),
                lap(4,540,0x92220007,0,460800,1600000),
                lap(5,720,0x20003,0,307200,1331200),
                lap(1,540,0x20003,-1,307200,1331200,7,1),
                lap(2,540,0x20003,-1,307200,1331200,7,2),
                lap(3,720,0x92220007,0,460800,1600000,7,1),
                lap(4,720,0x92220007,0,460800,1600000,7,2),
                lap(5,540,0x92220007,0,460800,1600000,7,2),
                lap(6,720,0x20003,0,307200,1331200,7,2),
                lap(1,540,0x20003,-1,307200,1331200,9,2),
                lap(2,540,0x92220007,0,460800,1600000,9,2),
                lap(3,720,0x92220007,0,460800,1600000,9,2),
                lap(4,540,0x20003,0,307200,1331200,9,2),
                lap(1,540,0x92220007,0,460800,1600000,10,2),
                lap(2,0,0x92220007,0,460800,1600000,10,2),
                lap(3,720,0x92220007,0,460800,1600000,10,2),
                lap(4,0,0x92220007,0,460800,1600000,10,2),
                lap(5,540,0x20003,0,307200,1331200,10,2)):
    assert trace.verified_power(correct)
    for override in (dict(min_gpu_khz=76800), dict(min_cpu_khz=None), dict(max_emc_khz=0),
                     dict(apm_config=None), dict(apm_mode=1),dict(apm_rc=-2),dict(docked=1),
                     dict(clock_samples=0),dict(clock_missing_frames=1),dict(window="+0..+2"),
                     dict(variant=0),dict(height=1080),{"pass":0}):
        assert not trace.verified_power({**correct,**override})
    dock=dict(correct,docked=1,apm_mode=1,apm_rc=-1,apm_config=0x10001,
              min_gpu_khz=768000,max_gpu_khz=768000,min_emc_khz=1600000,max_emc_khz=1600000)
    assert trace.verified_power(dock) and trace.verified_power(dict(dock,apm_rc=-2))
    for override in (dict(apm_mode=0),dict(docked=0),dict(apm_config=0x92220007),
                     dict(apm_rc=0),dict(min_gpu_khz=460800),dict(clock_missing_frames=1)):
        assert not trace.verified_power({**dock,**override})
print("Synthetic power, AA and driving profiles passed. Missing samples and mixed clocks rejected.")
