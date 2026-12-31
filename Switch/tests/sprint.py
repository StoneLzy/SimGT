"""Drive an entire real Sprint through the native bridge and the nxlink protocol."""
import contextlib
import io
import os
from pathlib import Path
import socket
import subprocess
import sys
import tempfile
import csv
from PIL import Image,ImageStat

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
import live
import trace

root=Path(sys.argv[1]).resolve()
for case in sys.argv[2:] or ("ui","school","guides","mastery","fleet","grid","race","quality","enduro","climate","wet","cup","career"):
    with tempfile.TemporaryDirectory(dir=root) as folder:
        out=Path(folder)
        (out/"circuits.pack").symlink_to(root/"circuits.pack")
        parent,child=socket.socketpair()
        parent.settimeout(25)
        env=dict(os.environ,NX_LAB="sg-"+case,NX_LAB_FD=str(child.fileno()),NX_FRAMES="3200" if case=="home" else "55" if case=="paintwork" else "40" if case=="m5" else "25" if case=="ui" else "17000" if case=="mastery" else "9000" if case=="guides" else "495" if case=="fleet" else "3600" if case=="career" else "5600" if case=="cup" else "12000" if case=="enduro" else "4800" if case=="wet" else "1500" if case=="climate" else "2850")
        with parent,child,subprocess.Popen(["dotnet",str(root/"SimGTNX.dll")],cwd=out,env=env,
                                         pass_fds=[child.fileno()]) as game:
            child.close()
            try:
                with parent.makefile("rb") as stream,contextlib.redirect_stdout(io.StringIO()):
                    frames=live.read_stream(stream,out,case)
                assert game.wait(timeout=40)==0
            finally:
                if game.poll() is None: game.kill()
        backup,=(out/"traces").glob("*.csv")
        assert frames.read_bytes()==backup.read_bytes()
        rows=trace.read_log(frames)
        assert all(r["height"]==540 and r["capture_rc"]==-1 and r["variant"]==(3 if case=="quality" else 2) for r in rows)
        if case=="roadgrain":
            assert not list(out.glob("check-*")) and not list(out.glob("driver-*.zst"))
            for j in range(1,9):
                name=f"roadgrain-{j}.png";(root/name).write_bytes((out/name).read_bytes())
            print("Four frozen real-course camera pairs, identical 540p / AA, control and long circuit.")
            continue
        if case in ("school","guides","mastery"):
            assert not list(out.glob("check-*")) and not list(out.glob("driver-*.zst")) and not list(trace.measurements(rows))
            for i in range(1,7 if case=="mastery" else 10):
                path=out/f"{case}-{i}.png"
                with Image.open(path) as img:
                    assert img.size in [(1280,720),(1920,1080)] and min(ImageStat.Stat(img).stddev[:3])>8
                (root/path.name).write_bytes(path.read_bytes())
            tab=case+".csv";(root/tab).write_bytes((out/tab).read_bytes())
            if case=="mastery":print("Mastery: rain / gates and full final circuit; original medal and car deliveries reloaded.");continue
            if case=="guides":
                (root/"personal.csv").write_bytes((out/"personal.csv").read_bytes())
                print("Guides: 9 screens, official trial, original personal ghost saved and reloaded in free timing.");continue
            print("School: 9 screens including brake and inside-box HUD, 4 physics results, first gold +4900, no second payment, original garage restored.")
            continue
        if case=="home":
            assert not list(out.glob("driver-*.zst")) and not list(trace.measurements(rows))
            for i in range(1,23):
                name=f"home-{i}.png";(root/name).write_bytes((out/name).read_bytes())
            (root/"home.txt").write_bytes((out/"home.txt").read_bytes())
            (root/"atlas.txt").write_bytes((out/"atlas.txt").read_bytes())
            print("Home: 11 stations, world/3 regions/16 confirmed weekend choices and 5 modes, settings, profile, exit cancel, preserved focus and isolated balance.")
            continue
        if case=="paintwork":
            assert not list(out.glob("check-*")) and not list(out.glob("driver-*.zst")) and not list(trace.measurements(rows))
            for i in range(1,9):
                name=f"paintwork-{i}.png";(root/name).write_bytes((out/name).read_bytes())
            (root/"appearance.txt").write_bytes((out/"appearance.txt").read_bytes())
            print("Paintwork: real atelier, draft/commit, style, custom plate, original wheel and lower kits, cold reload.")
            continue
        if case=="m5":
            assert not list(out.glob("check-*")) and not list(out.glob("driver-*.zst")) and not list(trace.measurements(rows))
            for i in range(1,13):
                name=f"m5-{i}.png";(root/name).write_bytes((out/name).read_bytes())
            (root/"m5.txt").write_bytes((out/"m5.txt").read_bytes())
            print("M5 isolated actual profile, dealer/tuner flow and cold slot B reload: 12 pictures.")
            continue
        if case=="ui":
            assert len(rows)==22 and not list(trace.measurements(rows))
            assert not list(out.glob("check-*")) and not list(out.glob("driver-*.zst"))
            screens=set()
            tv=bool(os.environ.get("NX_TEST_TV"))
            for i in range(1,17):
                path=out/f"ui-{i}.png"
                with Image.open(path) as img:
                    expected=(1920,1080) if tv!=(13<=i<=15) else (1280,720)
                    assert img.size==expected and min(ImageStat.Stat(img).stddev[:3])>8
                if i<=12:screens.add(path.read_bytes())
                (root/path.name).write_bytes(path.read_bytes())
            assert len(screens)==12
            print("Interface OK. 12 screens, native 720p / 1080p transition and restoration over 540p. Isolated book.")
            continue
        if case in ("cup","career"):
            with (out/"classification.csv").open() as f: results=list(csv.DictReader(f))
            assert len(results)==(6 if case=="career" else 8) and all(int(r["laps"])==(1 if case=="career" else 2) for r in results)
            assert not list(out.glob("check-*")) and not list(out.glob("driver-*.zst"))
            assert not list(trace.measurements(rows))
            for i in range(1,4):
                path=out/f"{case}-{i}.png"
                with Image.open(path) as img:
                    assert img.size==(1280,720) and min(ImageStat.Stat(img).stddev[:3])>8
                (root/path.name).write_bytes(path.read_bytes())
            for name in ("season.csv","classification.csv"):
                (root/(case+"-"+name)).write_bytes((out/name).read_bytes())
            print(case,"OK. B-Spec field classified, scratch reload and cleanup.",len(rows))
            continue
        if case=="climate":
            with (out/"weather.csv").open() as f: samples=list(csv.DictReader(f))
            assert len(samples)==10 and not list(trace.measurements(rows))
            for i in range(1,11):
                path=out/f"climate-{i}.png"
                with Image.open(path) as image:
                    assert image.size==(1280,720) and min(ImageStat.Stat(image).stddev[:3])>8
                (root/path.name).write_bytes(path.read_bytes())
            (root/"weather.csv").write_bytes((out/"weather.csv").read_bytes())
            assert (out/"climate-1.png").read_bytes()==(out/"climate-10.png").read_bytes()
            with Image.open(out/"climate-1.png") as day,Image.open(out/"climate-4.png") as storm:
                assert ImageStat.Stat(storm).mean[1]<ImageStat.Stat(day).mean[1]*.7
            print("Climate OK. All skies, all hours and return to noon.",len(rows))
            continue
        if case=="wet":
            (root/"wet-frames.csv").write_bytes(frames.read_bytes())
            (root/"wet-classification.csv").write_bytes((out/"classification.csv").read_bytes())
            with (out/"classification.csv").open() as f: results=list(csv.DictReader(f))
            assert len(results)==8 and all(int(r["laps"])==1 for r in results)
            laps=[i for i in trace.measurements(rows) if i["window"]=="lap"]
            assert len(laps)==1 and laps[0]["frames"]>2000
            assert not rows[-1]["steps"] and rows[-2]["steps"]
            assert not [i for i in trace.measurements(rows[:-1]) if i["window"]=="lap"]
            print("Storm race OK. All eight cars classified in a night session.",len(rows))
            continue
        if case=="enduro":
            with (out/"classification.csv").open() as f: results=list(csv.DictReader(f))
            with (out/"stops.csv").open() as f: stops=list(csv.DictReader(f))
            assert len(stops)==8 and all(int(r["stops"])>=1 and not int(r["missed_stops"]) for r in stops)
            assert len(results)==8 and all(int(r["laps"])==4 for r in results)
            assert not list(trace.measurements(rows))
            for i in range(1,5):
                path=out/f"enduro-{i}.png"
                with Image.open(path) as image:
                    assert image.size==(1280,720) and min(ImageStat.Stat(image).stddev[:3])>10
                (root/path.name).write_bytes(path.read_bytes())
            for name in ("classification.csv","stops.csv"):
                (root/("enduro-"+name)).write_bytes((out/name).read_bytes())
            print("Endurance OK. Eight cars, four laps, mandatory stops, four stages and classification.",len(rows))
            continue
        if case=="fleet":
            with (out/"fleet.csv").open() as f: fleet=list(csv.DictReader(f))
            assert len(fleet)==67 and fleet[2]["key"]=="R34"
            assert len(rows)==1+7*len(fleet)
            assert sum(r["mode"]==2 and r["steps"]>0 for r in rows)>=67
            for i in range(1,6):
                path=out/f"fleet-{i}.png"
                (root/path.name).write_bytes(path.read_bytes())
            print("67 vehicles confirmed via picker, demo and return. No recording requested.")
            continue
        first=next(r for r in rows if r["steps"])
        assert first["frame"]==99 and rows[-1]["steps"]==0
        with (out/"classification.csv").open() as f:
            results=list(csv.DictReader(f))
        assert len(results)==8 and [int(r["driver"]) for r in results]==[2,4,1,3,0,5,6,7]
        assert [int(r["model"]) for r in results]==[25,57,9,26,2,56,39,4]
        assert abs(int(results[4]["total_ms"])-82089)<5
        laps=[i for i in trace.measurements(rows) if i["window"]=="lap"]
        if case in ("race","quality"):
            assert len(laps)==1 and abs(laps[0]["frames"]/30-78.224)<.04
            assert not (out/"grid-1.png").exists()
        else:
            assert not laps
            for i in range(1,6):
                path=out/f"grid-{i}.png"
                with Image.open(path) as image:
                    assert image.size==(1280,720) and min(ImageStat.Stat(image).stddev[:3])>10
                (root/path.name).write_bytes(path.read_bytes())
        print(case,len(rows),"frames. All 8 classified, P5, same order and elapsed time as original desktop simulation.")
