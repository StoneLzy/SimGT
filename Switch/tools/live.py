"""Deploy a SimGT NX test with devkitPro nxlink and consume its return stream."""
import argparse
from datetime import datetime
import hashlib
import ipaddress
import math
import os
from pathlib import Path
import signal
import shutil
import struct
import subprocess
import sys
import zlib
from nxversion import SLOT, VERSION

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/"Builds/NX"
NX = Path(os.environ.get("NX_DEV_ROOT",ROOT.parent/"Switch_Games_Devs"))/".local/bin/nxlink"
TESTS = {"laps":1, "save":2, "preview":3, "suite":4, "profile":5, "power":6, "aa":7, "stills":8, "drive":9, "auto":10, "race":11, "grid":12, "fleet":13,"quality":14,"tour":15,"enduro":16,"climate":17,"wet":18,"cup":19,"career":20,"ui":21,"school":22,"guides":23,"mastery":24,"roadgrain":25,"m5":26,"showroom":27,"paintwork":28,"home":29}
FIELDS = ("frame,start_us,frame_us,thread_us,input_us,sim_us,draw_us,audio_us,swap_us,steps,"
          "mode,view,height,lap_ms,station_dm,draws,tris,mark,applet,gc0,used_kib,scenario,pass,"
          "docked,capture_rc,capture_us,tail_mpx,simulation_ms,stream_us,"
          "variant,setup_us,sky_us,track_us,car_us,resolve_us,hud_us,probe_us,gpu_frame,gpu_us,"
          "cpu_khz,gpu_khz,emc_khz,clock_age_ms,"
          "audio_blocks,audio_mix_us,audio_gap_us,audio_empty,activity_rc,"
          "apm_mode,apm_config,apm_rc,charger,battery_pct,soc_mc,usb_mv,usb_ma")
PRIVATE = [ipaddress.ip_network(n) for n in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")]


def private(text):
    try:
        address=ipaddress.IPv4Address(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError(str(error)) from error
    if not any(address in block for block in PRIVATE):
        raise argparse.ArgumentTypeError("Use the Switch's private LAN IPv4 address.")
    return str(address)


def read_still(stream, packed, output=(1280,720)):
    if output not in ((1280,720),(1920,1080)):raise ValueError("Invalid display dimensions")
    size=output[0]*output[1]*4
    if not 0<=packed<size:
        raise ValueError("Invalid still packet length")
    expected=packed or size
    data=stream.read(expected)
    if len(data)!=expected:
        raise ValueError(f"Short still packet {len(data)}/{expected}")
    if not packed: return data
    try:
        from compression import zstd
    except ImportError:
        import zstandard as zstd
        if zstd.frame_content_size(data)!=size: raise ValueError("Unexpected image size")
        return zstd.ZstdDecompressor(max_window_size=8192).decompress(data,max_output_size=size,allow_extra_data=False)
    info=zstd.get_frame_info(data)
    if info.decompressed_size!=size: raise ValueError("Unexpected image size")
    reader=zstd.ZstdDecompressor()
    image=reader.decompress(data,max_length=size+1)
    if not reader.eof or reader.unused_data: raise ValueError("Malformed compressed image")
    return image


def write_picture(data, folder, name="latest.png", full=False, output=(1280,720)):
    # Preview already arrives top-down. A full pre-HUD readback uses GL row order.
    width,height=output if full else (320,180)
    if len(data)!=width*height*4:
        raise ValueError("Incomplete preview")
    def chunk(name, body):
        return struct.pack(">I",len(body))+name+body+struct.pack(">I",zlib.crc32(name+body))
    header=struct.pack(">IIBBBBB",width,height,8,6,0,0,0)
    stride=4*width
    starts=range(0,len(data),stride)
    if full: starts=reversed(starts)
    rows=b"".join(b"\x00"+data[i:i+stride] for i in starts)
    png=b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",header)+chunk(b"IDAT",zlib.compress(rows,1))+chunk(b"IEND",b"")
    temp=folder/".frame.tmp"
    temp.write_bytes(png)
    temp.replace(folder/name)


def summary(rows):
    times=sorted(r['frame_us'] for r in rows)
    if not times or not sum(times): return "no frames"
    return (f"{len(times)*1e6/sum(times):5.1f} FPS   "
            f"p99 {times[math.ceil(len(times)*.99)-1]/1000:6.2f} ms   max {max(times)/1000:6.2f} ms")


def read_stream(stream,folder,test,*,roadgrain_shots=8):
    path=folder/"frames.csv"
    header=f"SimGT-NX/{VERSION} {TESTS[test]}".encode()
    for _ in range(64):
        line=stream.readline(1024)
        if not line:
            raise ValueError("No test stream from the NRO")
        if line.strip()==header: break
        print(line.decode(errors="replace").strip(),flush=True)
    else:
        raise ValueError("Wrong nxlink return stream")
    if stream.readline(1024).strip()!=FIELDS.encode(): raise ValueError("Unexpected trace schema")
    state=[]
    pictures=0
    stills=[(n,h,a) for n in (1,2,3) for h in (540,720) for a in (0,1)]
    fleet={}
    venues=[]
    if test=="tour":stills=[(i,540,1) for i in range(1,18)]
    weather=[]
    forecasts=[(0,2),(7,1),(2,2),(5,4),(3,3),(4,0),(6,5),(0,4),(0,3),(0,2)]
    if test=="climate":stills=[(i,540,1) for i in range(1,1+len(forecasts))]
    stops=[]
    if test=="enduro":stills=[(i,540,1) for i in range(1,5)]
    if test=="roadgrain":stills=[(i,540,1) for i in range(1,roadgrain_shots+1)]
    master=[]
    if test=="mastery":stills=[(i,540,1) for i in range(1,7)]
    guide=None
    personal=[]
    school=[]
    if test in ("school","guides"):stills=[(i,540,1) for i in range(1,10)]
    season=None
    field=6 if test=="career" else 8
    if test in ("cup","career"):stills=[(i,540,1) for i in range(1,4)]
    outputs=[]
    if test=="ui":stills=[(i,540,1) for i in range(1,17)]
    inventory=False
    m5=None;appearance=None;home=None;atlas=None
    if test=="home":stills=[(i,540,1) for i in range(1,23)]
    if test=="paintwork":stills=[(i,540,1) for i in range(1,9)]
    if test=="m5":stills=[(i,540,1) for i in range(1,13)]
    if test in ("grid","fleet"):
        stills=[(i,540,1) for i in range(1,6)]
    classification=[]
    coverage=None
    last=None
    count=0
    start=0
    complete=False
    marks=[]
    keys=FIELDS.split(",")
    with path.open("x",encoding="ascii") as out:
        out.write(FIELDS+"\n")
        while True:
            raw=stream.readline(768)
            if not raw: break
            if raw.startswith(b"@end "):
                complete=raw==b"@end ok\n"
                break
            if raw.startswith(b"@coverage "):
                if test not in ("stills","quality") or coverage is not None:
                    raise ValueError("Unexpected coverage report")
                coverage=tuple(map(int,raw.split()[1:]))
                (folder/"coverage.txt").write_text(raw.decode("ascii"))
                print("MSAA sample count at 540p and 720p",coverage,flush=True)
                continue
            if raw.startswith(b"@venue "):
                import re
                src=(ROOT/"Assets/Scripts/Simulation/Tracks.cs").read_text()
                codes=re.findall(r'"([A-Z]{2})"',re.search(r'Code=\{(.*?)\}',src)[1])
                _,idx,code,*rest=raw.decode("ascii").split()
                if test!="tour" or len(venues)>=17 or int(idx)!=len(venues)%16 or code!=codes[int(idx)]:
                    raise ValueError(f"Unexpected track selection {raw!r}")
                values=tuple(map(int,rest))
                with (ROOT/"Assets/Resources/Courses"/(code+".bytes")).open("rb") as src:
                    _,metres,_,entry,exit,box,s1,s2=struct.unpack("<8i",src.read(32))
                if values[:6]!=(metres,s1,s2,entry,exit,box):raise ValueError("Mismatched layout "+code)
                ticks,elapsed,loading,active,capacity=values[6:]
                if ticks<1200 or elapsed<4999 or loading<=0 or not 0<active<=capacity<=512*1024**2:
                    raise ValueError("Invalid track timing or geometry allocation")
                if venues and venues[0][-1]!=capacity:raise ValueError("Inconsistent geometry allocation")
                venues.append((int(idx),code,*values))
                print(f"{code}  {metres} m  {loading/1e6:.3f} seconds to load track  {active/2**20:.1f} MiB active",flush=True)
                continue
            if raw.startswith(b"@atlas "):
                atlas=tuple(map(int,raw.split()[1:]))
                if test!="home" or atlas!=(65535,552,31):raise ValueError(f"Invalid world route coverage {atlas}")
                (folder/"atlas.txt").write_bytes(raw);continue
            if raw.startswith(b"@home "):
                home=tuple(map(int,raw.split()[1:]))
                if test!="home" or len(home)!=5 or home[0:2]!=(14,175000) or home[3:]!=(0,0):raise ValueError(f"Invalid isolated home completion {home}")
                (folder/"home.txt").write_bytes(raw);continue
            if raw.startswith(b"@appearance "):
                appearance=tuple(map(int,raw.split()[1:]))
                if test!="paintwork" or appearance!=(1,0x33669a,1,1,1,1,1,111):raise ValueError(f"Invalid appearance reload {appearance}")
                (folder/"appearance.txt").write_bytes(raw);continue
            if raw.startswith(b"@m5 "):
                m5=tuple(int(x) for x in raw.split()[1:])
                if test!="m5" or m5!=(1,6,1,125200,6,8):raise ValueError(f"Invalid isolated M5 reload {m5}")
                (folder/"m5.txt").write_bytes(raw)
                print("Driver, independent balance, drift build, slot B and cold reload OK",flush=True)
                continue
            if raw.startswith(b"@inventory "):
                if test!="fleet" or inventory: raise ValueError("Unexpected inventory result")
                inventory=raw==b"@inventory ok\n"
                (folder/"inventory.txt").write_bytes(raw)
                print("Isolated purchase, paint, A/B/C, tyre bill, reload and tuned grid", "OK" if inventory else "FAILED",flush=True)
                continue
            if raw.startswith(b"@car "):
                tag,idx,key,steps=raw.decode("ascii").split()
                index=int(idx)
                if (test!="fleet" or index in fleet or not 0<=index<128 or not key.isalnum()
                        or int(steps)<=0 or key in {r[0] for r in fleet.values()}):
                    raise ValueError(f"Invalid vehicle test {raw!r}")
                fleet[index]=(key,int(steps))
                continue
            if raw.startswith(b"@master "):
                row=tuple(int(v) for v in raw.split()[1:])
                id,sky,gates,passed,lap,ms,rank,paid,g1,g2,ok=row
                if (test!="mastery" or ok!=1 or rank!=3 or len(master)>1 or
                    (not master and (id!=87 or not sky or lap or not gates or passed!=gates or paid!=0 or g1!=-1 or g2!=-1)) or
                    (master and (id!=99 or lap!=1 or ms<300000 or (paid,g1,g2)!=(30100,62,61)))):
                    raise ValueError(f"Wrong advanced physical result / gift reload: {row}")
                master.append(row)
                continue
            if raw.startswith(b"@personal "):
                row=tuple(int(v) for v in raw.split()[1:])
                num,ms,standard,car,normal,credits,ok=row
                if (test!="guides" or guide is None or (num,standard,car,normal,credits,ok)!=(len(personal)+1,guide[2],2,1,175000,1)
                        or not 60000<ms<100000 or (len(personal) and ms!=personal[0][1])):
                    raise ValueError(f"Invalid saved personal ghost / independent standard record: {row}")
                personal.append(row);continue
            if raw.startswith(b"@guide "):
                guide=tuple(int(v) for v in raw.split()[1:])
                track,level,ms,rank,prior,record,car,valid=guide
                if test!="guides" or (track,level,prior,car,valid)!=(0,0,0,2,1) or ms!=record or not 65000<ms<84000 or rank not in (2,3):
                    raise ValueError(f"Invalid independent benchmark record {guide}")
                continue
            if raw.startswith(b"@school "):
                s=tuple(int(v) for v in raw.split()[1:])
                if test!="school" or len(s)!=10 or len(school)>=4:raise ValueError("Unexpected school outcome")
                watch,reason,rank,ms,station,paid,balance,medal,car,reload=s
                expected=[(1,1,3,0,175000,0),(0,6,0,0,175000,0),(0,1,3,4900,179900,3),(0,1,3,0,179900,3)]
                if ((watch,reason,rank,paid,balance,medal)!=expected[len(school)] or car!=2 or reload!=1 or ms<=0
                        or (not 222000<=station<=240000 if reason==1 else station<=240000)):
                    raise ValueError(f"Wrong physical verdict / reload in school attempt {len(school)+1}: {s}")
                school.append(s)
                continue
            if raw.startswith(b"@season "):
                if test not in ("cup","career") or season is not None: raise ValueError("Unexpected season result")
                season=tuple(int(v) for v in raw.split()[1:])
                rnd,rank,points,credits,xp,valid=season
                if (valid!=1 or rnd!=1 or not 1<=rank<=field
                        or points!=((2+int(rank<=5)) if test=="career" else (20,15,12,10,8,6,4,2)[rank-1])
                        or credits<=175000 or xp<=0):raise ValueError(f"Invalid reloaded season {season}")
                (folder/"season.csv").write_text("round,rank,points,credits,xp,verified\n"+",".join(map(str,season))+"\n")
                print(f"Reloaded {test} round {rnd}, P{rank}, {points} points, {credits} CR, {xp} XP.",flush=True)
                continue
            if raw.startswith(b"@sky "):
                row=tuple(int(v) for v in raw.split()[1:])
                num,sky,hour,minutes,lamps,tyre,rain,water,night,elapsed,ticks=row
                if (test!="climate" or num!=len(weather) or num>=len(forecasts)
                        or (sky,hour)!=forecasts[num] or num!=pictures
                        or not 0<=minutes<1440 or not 0<=tyre<12 or lamps not in (0,1)
                        or not all(0<=x<=1000 for x in (rain,water,night)) or elapsed<3999 or ticks<960
                        or (sky in (2,5) and (rain!=1000 or not lamps or tyre!=4 or water<500))
                        or (hour==4 and (not lamps or night!=1000))
                        or (sky==0 and (rain or water or tyre!=1))):
                    raise ValueError(f"Invalid weather frame {row}")
                weather.append(row)
                continue
            if raw.startswith(b"@stops "):
                _,driver,done,missed=raw.split()
                if (test!="enduro" or int(driver)!=len(stops) or len(stops)>=8 or
                        len(classification)!=len(stops)+1 or int(done)<1 or int(missed)!=0):
                    raise ValueError(f"Invalid endurance stop record {raw!r}")
                stops.append((int(driver),int(done),int(missed)))
                continue
            if raw.startswith(b"@place "):
                order=tuple(int(v) for v in raw.split()[1:])
                if test not in ("race","grid","quality","enduro","wet","cup","career") or len(order)!=6 or len(classification)>=field:
                    raise ValueError("Unexpected standings")
                slot,model,rank,laps,penalty,total=order
                if not (slot==len(classification) and 0<=model<128 and model not in {c[1] for c in classification} and 1<=rank<=field and laps==(4 if test=="enduro" else 2 if test=="cup" else 1) and 0<=penalty<total):
                    raise ValueError(f"Invalid race result {order}")
                classification.append(order)
                continue
            if raw.startswith(b"@still "):
                parts=raw.split()
                if len(parts) not in (5,7): raise ValueError("Malformed still header")
                output=tuple(map(int,parts[5:7])) if len(parts)==7 else (1280,720)
                ids=tuple(int(v) for v in parts[1:4])
                packed=int(parts[4])
                if test not in ("stills","grid","fleet","tour","enduro","climate","cup","career","ui","school","guides","mastery","roadgrain","m5","paintwork","home") or pictures>=len(stills) or ids!=stills[pictures]:
                    raise ValueError("Unexpected still or wrong order")
                shot,h,aa=ids
                name=f"pose-{shot}-{h}p-{'aa' if aa else 'base'}.png"
                if test in ("grid","fleet","tour","enduro","climate","cup","career","ui","school","guides","mastery","roadgrain","m5","paintwork","home"): name=f"{test}-{shot}.png"
                write_picture(read_still(stream,packed,output),folder,name,True,output)
                outputs.append((name,h,*output))
                print(f"Saved {name}, scene {h}p, output {output[0]}x{output[1]}",flush=True)
                pictures+=1
                continue
            if raw.startswith(b"@pic "):
                if test!="preview" or not raw[5:].strip().isdigit():
                    raise ValueError("Unexpected image")
                write_picture(stream.read(320*180*4),folder)
                pictures+=1
                continue
            if len(raw)>=768 or not raw.endswith(b"\n"):raise ValueError("Incomplete frame record")
            values=[int(x) for x in raw.split(b",")]
            if len(values)!=len(keys):raise ValueError("Malformed frame record")
            row=dict(zip(keys,values))
            if row["frame_us"]<=0 or row["scenario"]!=TESTS[test]:
                raise ValueError("Invalid timing or unexpected test")
            if row["mark"]:
                marks.append(row["pass"])
            if last and (row["frame"]!=last["frame"]+1 or
                    abs(row["start_us"]-last["start_us"]-last["frame_us"])>1):
                raise ValueError("Non-contiguous frames")
            last=row
            out.write(",".join(map(str,values))+"\n")
            count+=1
            if not state or row["pass"]!=state[-1]["pass"]:
                start=row["start_us"]
                state.clear()
            state.append(row)
            if row["mark"] or row["start_us"]-start>=1000000:
                out.flush()
                mode={0:"handheld",1:"docked",-1:"Mac test"}.get(row["docked"],"?")
                if test in ("stills","grid","fleet","tour","enduro","climate","cup","career","ui","school","guides","mastery","roadgrain","m5","paintwork","home"):
                    print(f"{mode}   image comparison   lap {row['lap_ms']/1000:6.3f}s",flush=True)
                    state.clear()
                    continue
                print(f"{mode}   pass {row['pass']}   {row['height']}p   lap {row['lap_ms']/1000:6.3f}s   "
                      +summary(state)
                      +(f"   GPU {row['gpu_khz']/1000:.1f}  EMC {row['emc_khz']/1000:.1f} MHz"
                        f"   APM {row['apm_config']:#x} rc={row['apm_rc']}" if test in ("power","aa","drive","auto") else "")
                      +(f"   MARK {row['mark']} rc={row['capture_rc']}" if row["mark"] else ""),flush=True)
                state.clear()
    if not complete or not count:
        raise ValueError(f"Interrupted run. Retained {count} frames.")
    expected={"home":[1],"paintwork":[1],"showroom":[1,2,3,4],"m5":[1],"roadgrain":[1],"mastery":[1],"guides":[1],"school":[1],"ui":[1],"career":[1],"cup":[1],"climate":[1],"wet":[1],"enduro":[1],"tour":[1],"quality":[1],"fleet":[1],"race":[1], "grid":[1], "stills":[1], "aa":[1,2,3,4,5,6], "power":[1,2,3,4,5], "profile":[1,2,3,4,5,6],
              "suite":[1,2,3,4], "drive":[1,2,3,4], "auto":[1,2,3,4,5], "laps":[1,2], "save":[1,2], "preview":[1]}
    if outputs:
        with (folder/"screens.csv").open("x") as dst:
            dst.write("file,scene_height,output_width,output_height\n")
            for record in outputs:dst.write(",".join(map(str,record))+"\n")
    if test=="home" and (home is None or atlas is None):raise ValueError("Missing home entry and return record")
    if test=="paintwork" and appearance is None:raise ValueError("Missing cold appearance reload")
    if test=="m5" and m5 is None:raise ValueError("Missing M5 cold reload")
    if test=="ui":
        heights=[o[-1] for o in outputs]
        if not heights or heights!=[heights[0]]*12+[1800-heights[0]]*3+[heights[0]]:
            raise ValueError(f"Missing output transition or restoration: {heights}")
    if test=="mastery":
        if len(master)!=2:raise ValueError("Missing advanced course results")
        with (folder/"mastery.csv").open("x") as dst:
            dst.write("id,sky,gates,passed,lap,ms,rank,paid,gift,gold_gift,reloaded\n")
            for row in master:dst.write(",".join(map(str,row))+"\n")
    if test=="guides":
        if guide is None or len(personal)!=2:raise ValueError("Missing benchmark or personal ghost reload")
        with (folder/"personal.csv").open("x") as dst:
            dst.write("round,personal_ms,standard_ms,car,ordinary_clean,credits,verified\n")
            for row in personal:dst.write(",".join(map(str,row))+"\n")
        (folder/"guides.csv").write_text("track,level,ms,rank,prior_ms,saved_ms,garage_car,reloaded\n"+",".join(map(str,guide))+"\n")
    if test=="school":
        if len(school)!=4:raise ValueError("Missing demo, failed stop, first gold, or repeat")
        with (folder/"school.csv").open("x") as dst:
            dst.write("demo,verdict,medal,ms,station_mm,paid,credits,saved_medal,garage_car,reloaded\n")
            for row in school:dst.write(",".join(map(str,row))+"\n")
    if marks!=expected[test]:
        raise ValueError(f"Incomplete test. Markers received in passes {marks}")
    if test in ("stills","quality") and coverage!=(2,2):
        raise ValueError(f"2x MSAA unavailable, actual samples {coverage}")
    if test=="tour":
        if len(venues)!=17 or len(venues)!=pictures or venues[0][-2:]!=venues[-1][-2:]:
            raise ValueError("Incomplete circuit sequence or failed return to TC")
        with (folder/"circuits.csv").open("w") as dst:
            dst.write("id,course,metres,sector1,sector2,pit_in,pit_out,pit_box,ticks,elapsed_ms,load_us,geometry_bytes,capacity_bytes\n")
            for row in venues:dst.write(",".join(map(str,row))+"\n")
    if test=="fleet":
        if not inventory: raise ValueError("Missing or failed on-device inventory check")
        names={p.name.removesuffix("Field.sgmesh") for p in (ROOT/"Assets/Resources/Models").glob("*Field.sgmesh")}
        if {v[0] for v in fleet.values()}!=names or set(fleet)!=set(range(len(names))):
            raise ValueError("Incomplete vehicle check")
        with (folder/"fleet.csv").open("x") as f:
            f.write("model,key,steps\n")
            for i,(name,steps) in sorted(fleet.items()): f.write(f"{i},{name},{steps}\n")
        print(f"All {len(fleet)} models selected and driven.")
    if test=="climate":
        if len(weather)!=len(forecasts):raise ValueError("Missing weather scenarios")
        with (folder/"weather.csv").open("x") as results:
            results.write("sample,sky,period,local_min,lamps,tyre,rain_milli,film_milli,night_milli,elapsed_ms,ticks\n")
            for item in weather:results.write(",".join(map(str,item))+"\n")
    if test=="enduro":
        if len(stops)!=8: raise ValueError("Incomplete pit stop records")
        with (folder/"stops.csv").open("x") as results:
            results.write("driver,stops,missed_stops\n")
            for item in stops: results.write(",".join(map(str,item))+"\n")
    if test in ("race","grid","quality","enduro","wet","cup","career"):
        places=sorted(classification,key=lambda r:r[2])
        if [r[2] for r in places]!=list(range(1,field+1)) or any(a[5]>b[5] for a,b in zip(places,places[1:])):
            raise ValueError("Unclassified or inconsistent race results")
        if test in ("cup","career") and (season is None or season[1]!=classification[0][2]):raise ValueError("Cup reload mismatch")
        with (folder/"classification.csv").open("x") as results:
            results.write("driver,model,rank,laps,penalty_ms,total_ms\n")
            for item in places: results.write(",".join(map(str,item))+"\n")
        print(f"Classified all {field} cars. Player P%d, %.3f s."%(classification[0][2],classification[0][5]/1000))
    if test in ("stills","grid","fleet","tour","enduro","climate","cup","career","ui","school","guides","mastery","roadgrain","m5","paintwork","home") and pictures!=len(stills): raise ValueError("Incomplete image comparison")
    if test=="preview" and not pictures: raise ValueError("No preview frames received")
    print(f"Completed {count} frames, {pictures} previews. {path}",flush=True)
    return path


def run(address, test, rebuild=False, timeout=540):
    if test=="mastery":timeout=max(timeout,900)
    if rebuild:
        subprocess.run([str(ROOT/"Switch/build.sh"),"Drive-fast" if rebuild=="fast" else "Drive"],check=True,cwd=ROOT)
    subprocess.run([sys.executable,str(ROOT/"Switch/tools/check.py"),"Drive"],check=True)
    if not NX.is_file():raise FileNotFoundError(NX)
    folder=OUT/"live"/datetime.now().strftime("%Y%m%d-%H%M%S-%f")
    folder.mkdir(parents=True)
    reuse0711=os.environ.get("NX_REUSE_0711")=="1"
    reuse0713=os.environ.get("NX_REUSE_0713")=="1"
    quick=reuse0713 or reuse0711 or os.environ.get("NX_REUSE_060")=="1"
    if quick:
        from linked import make
        nro=make(reuse0711,reuse0713)
    else:nro=OUT/"SimGT-NX-Drive.nro"
    with nro.open("rb") as image:
        digest=hashlib.file_digest(image,"sha256").hexdigest()
    (folder/"SHA256SUMS").write_text(f"{digest}  {nro.name}\n")
    name=SLOT+("-Dev" if quick else "")
    cmd=[str(NX),"-a",address,"-s","-p",f"{name}/{name}.nro",str(nro),"sg-"+test]
    print(f"Sending {VERSION} with nxlink, {test}. Results in {folder}",flush=True)
    def expired(*_):
        raise TimeoutError("Timed out waiting for nxlink")
    old=signal.signal(signal.SIGALRM,expired)
    signal.alarm(max(900,timeout) if test in ("tour","profile","aa","enduro") else timeout)
    try:
        with subprocess.Popen(cmd,stdout=subprocess.PIPE) as proc:
            try:
                log=read_stream(proc.stdout,folder,test)
                if proc.wait(timeout=12)!=0: raise RuntimeError("nxlink reported an error")
            finally:
                if proc.poll() is None:
                    proc.terminate()
                    try: proc.wait(timeout=3)
                    except subprocess.TimeoutExpired: proc.kill()
    finally:
        signal.alarm(0)
        signal.signal(signal.SIGALRM,old)
    if test=="home":
        (folder/"report.txt").write_text("Original ported harbour and 11 stations, settings and driver cards, exit cancellation; normal A/B entry/return, unchanged VIN and balance, all 16 courses, 3 grouped regions, 5 mode entries, isolated 22 pictures.\n")
        return folder
    if test=="paintwork":
        (folder/"report.txt").write_text("Original atelier and body hardware, cancel/commit RGB and text decals, style library, plate, wheel and lower aero through normal isolated controls. Cold reload, 8 blocking pictures, untimed. Keyboard return is deterministic.\n")
        return folder
    if test=="m5":
        (folder/"report.txt").write_text("Isolated profile, Unicode fixture, driver gear, catalogue and tuner cancellation/delivery, workshop draft save and fresh DriverBook reload. 12 blocking images, untimed. System keyboard interactive operation is not tested.\n")
        return folder
    if test=="roadgrain":
        (folder/"report.txt").write_text("Eight fixed-camera road material comparison images. Blocking readback; exclude from timing.\n")
        return folder
    if test=="mastery":
        (folder/"report.txt").write_text("Isolated fixture earned physically on Mac through lesson 99. Replay of wet gated MA08 and first MS10 full lap, medals, both certificate cars, cold reload; no player records.\n")
        return folder
    if test=="guides":
        (folder/"report.txt").write_text("Garage → courses → benchmark levels and sectors → reference preferences → demonstration → manual takeover → genuine clear and independent best reload. Reference car sampled from separate original trace.\n")
        return folder
    if test=="school":
        (folder/"report.txt").write_text("Garage → weekend → academy, lock, real demonstration, overshoot, retry, first gold, repeat, cold reload and garage return. Isolated profile. Untimed.\n")
        return folder
    if test=="ui":
        (folder/"report.txt").write_text("Garage, cars, two tune pages, weekend, driver, calendar, standings, training, career, drive, pause. Opposite resolution and restoration verified. Isolated profile. Untimed.\n")
        return folder
    if test=="career":
        (folder/"report.txt").write_text("B-Spec first assignment, 6 cars, first objective and unlock reloaded. Not timed.\n")
        return folder
    if test=="cup":
        (folder/"report.txt").write_text("Club Cup round one. B-Spec, two laps, 8 classified. Isolated reload verified. Not timed.\n")
        return folder
    if test=="tour":
        (folder/"report.txt").write_text("16 track layouts and return to TC. Track changes and pictures exclude this run from FPS reporting.\n")
        return folder
    if test=="fleet":
        (folder/"report.txt").write_text("All models selected and entered a driving session. Exclude from timing.\n")
        return folder
    if test=="climate":
        (folder/"report.txt").write_text("7 forecasts, 6 times of day, 10 blocking pictures. Exclude from timing.\n")
        return folder
    if test=="enduro":
        (folder/"report.txt").write_text("4 laps, 8 classified, all mandatory stops completed. Four blocking HUD images. Exclude from timing.\n")
        return folder
    if test=="grid":
        (folder/"report.txt").write_text("Eight-car sprint. Five HUD images. Blocking readback, exclude from timing.\n")
        return folder
    if test=="stills":
        shutil.copyfile(ROOT/"Switch/tools/stills.html",folder/"compare.html")
        (folder/"report.txt").write_text("12 pre-HUD renders from 3 poses. Blocking readback. Exclude from timing.\n")
        return folder
    analysis=[sys.executable,str(ROOT/"Switch/tools/trace.py"),str(log),"--summary",str(folder/"summary.csv")]
    if test in ("profile","power","aa","drive","auto","race","quality","wet","showroom"):
        analysis.extend(["--perfetto",str(folder/"timeline.json")])
    report=subprocess.check_output(analysis,text=True)
    (folder/"report.txt").write_text(report)
    print(report,end="")
    return folder


if __name__=="__main__":
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("ip",type=private,help="Sphaira IPv4. Only the supplied device is addressed.")
    cli.add_argument("--test",choices=TESTS,default="laps",
                     help="laps = 540p/720p. save = request one system clip. suite = laps + save. preview = small pictures. profile = six passes including one video request. power = five APM comparison laps without video. aa = six laps with old/new filtering and two APM levels. stills = 12 full images without timing. drive = four laps using the driving presets, no video or GPU timing. auto = fixed 540p, adaptive, fixed 720p, adaptive, restored power 540p. race = timed one-lap sprint including classification. grid = same sprint with five images, no timing. fleet = select and drive each model briefly. quality = sprint with 2x MSAA. tour = run each layout for five seconds, then return to TC. enduro = 4 laps with all 8 cars, mandatory pit stops and four images. climate = daylight, rain, night and return to noon. wet = timed storm race at night. cup = first B-Spec Club Cup round and record reload. career = first B-Spec event and next unlock. ui = 12 interface screens plus four TV/handheld transition checks on an isolated profile. No video.")
    builds=cli.add_mutually_exclusive_group()
    builds.add_argument("--build",action="store_const",const="full",help="full build before sending")
    builds.add_argument("--fast",dest="build",action="store_const",const="fast",help="reuse verified assets and AOT if unchanged")
    args=cli.parse_args()
    try:
        run(args.ip,args.test,args.build)
    except (ValueError,OSError,RuntimeError,subprocess.SubprocessError) as exc:
        sys.exit(str(exc))
