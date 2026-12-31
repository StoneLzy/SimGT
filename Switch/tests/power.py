"""Check reported configuration against measured clocks, including restoration."""
from pathlib import Path
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"tools"))
import trace


def lap(n,h,config,rc,gpu,mem):
    result=dict(window="lap",scenario=6,docked=0,apm_mode=0,clock_samples=640,
                height=h,apm_config=config,apm_rc=rc)
    result["pass"]=n
    for k,value in zip(trace.CLOCKS,(1020000,gpu,mem)):
        result["min_"+k]=result["max_"+k]=value
    return result


for correct in (lap(1,720,0x20003,-1,307200,1331200),
                lap(2,720,0x92220008,0,460800,1331200),
                lap(3,720,0x92220007,0,460800,1600000),
                lap(4,540,0x92220007,0,460800,1600000),
                lap(5,720,0x20003,0,307200,1331200)):
    assert trace.verified_power(correct)
    for override in (dict(min_gpu_khz=76800), dict(min_cpu_khz=None), dict(max_emc_khz=0),
                     dict(apm_config=None), dict(apm_mode=1),dict(apm_rc=-2),dict(docked=1),
                     dict(clock_samples=0),dict(window="+0..+2")):
        assert not trace.verified_power({**correct,**override})
print("Five power targets verified. Missing samples and mixed clocks rejected.")
