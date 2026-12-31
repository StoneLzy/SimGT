"""Report frames around optional markers without treating the swap call as GPU time."""
import argparse
import csv
import json
from itertools import groupby
import math
from pathlib import Path
from statistics import mean

STAGES = ("thread", "input", "sim", "draw", "audio", "swap", "stream", "capture")
DRAW_STAGES = ("setup", "sky", "track", "car", "resolve", "hud")
CLOCKS = ("cpu_khz", "gpu_khz", "emc_khz")
WINDOWS = ((-5, 0), (0, 2), (2, 5), (5, 10), (10, 15))


def read_log(path):
    with path.open(newline="") as f:
        rows = []
        for record in csv.DictReader(f):
            row = {k: int(v) for k, v in record.items()}
            if row["frame_us"] <= 0:
                raise ValueError("invalid frame duration")
            if rows:
                prev = rows[-1]
                if (row["frame"] != prev["frame"] + 1 or
                        abs(row["start_us"] - prev["start_us"] - prev["frame_us"]) > 1):
                    raise ValueError(f"discontinuous trace at frame {row['frame']}")
            rows.append(row)
    if not rows:
        raise ValueError("empty trace")
    # GL timer results arrive a few frames late. Attach each measurement to
    # the frame that submitted it, including results across pass transitions.
    for row in rows:
        origin = row.get("gpu_frame", -1)
        if origin < 0:
            continue
        if origin >= row["frame"] or row["gpu_us"] < 0:
            raise ValueError(f"invalid GPU sample at frame {row['frame']}")
        if origin >= rows[0]["frame"]:
            submitted = rows[origin - rows[0]["frame"]]
            if "gpu_elapsed_us" in submitted:
                raise ValueError(f"duplicate GPU sample for frame {origin}")
            submitted["gpu_elapsed_us"] = row["gpu_us"]
    return rows


def fmt(us):
    return f"{us/1000:.2f}" if us >= 0 else "-"


def adaptive(row):
    return row.get("scenario")==10 and row.get("pass") in (2,4)


def surrounding(rows, index):
    # Stop at a mode change, a new marker, session restart, or camera /
    # resolution switch. Never borrow frames from an adjacent run.
    mark = rows[index]
    config = ("mode", "view", "docked", "pass", "scenario", "variant")
    heights = (540,720) if adaptive(mark) else (mark["height"],)
    if mark["height"] not in heights:
        raise ValueError("invalid adaptive render height")
    def same(row):
        return not row["mark"] and row["height"] in heights and all(row.get(k) == mark.get(k) for k in config)

    start = stop = index
    while start > 0 and same(rows[start-1]) and rows[start-1]["lap_ms"] <= rows[start]["lap_ms"]:
        start -= 1
    while stop+1 < len(rows) and same(rows[stop+1]) and rows[stop+1]["lap_ms"] >= rows[stop]["lap_ms"]:
        stop += 1
    return [((row["start_us"] - mark["start_us"])/1e6, row) for row in rows[start:stop+1]]


def slowest_second(sample):
    """For each frame start take the shortest whole-frame window spanning >= 1 s."""
    end = span = 0
    worst = None
    for start, frame in enumerate(sample):
        while end < len(sample) and span < 1000000:
            span += sample[end]["frame_us"]
            end += 1
        if span < 1000000:
            break
        fps = (end-start)*1000000/span
        if worst is None or fps < worst[0]:
            worst = (fps, frame["lap_ms"], span)
        span -= frame["frame_us"]
    return worst


def statistics(sample):
    times = sorted(r["frame_us"] for r in sample)
    span = sum(times)/1e6
    n = len(times)
    result = dict(frames=n, span_s=round(span, 6), fps=round(n/span, 3),
                  p50_ms=times[(n-1)//2]/1000, p99_ms=times[math.ceil(n*.99)-1]/1000,
                  max_ms=times[-1]/1000, over_20ms=sum(t>20000 for t in times),
                  over_40ms=sum(t>40000 for t in times),
                  over_120ms=sum(t>120000 for t in times),
                  gc0=sample[-1]["gc0"]-sample[0]["gc0"])
    worst = slowest_second(sample)
    result.update(slowest_fps=round(worst[0],3) if worst else None,
                  slowest_lap_ms=worst[1] if worst else None,
                  slowest_span_us=worst[2] if worst else None)
    if sample[0].get("scenario")==10:
        native = sum(r["height"]==720 for r in sample)
        changes = [r for prev,r in zip(sample,sample[1:]) if prev["height"]!=r["height"]]
        result.update(frames_720p=native, native_frame_pct=round(100*native/n,2),
                      resolution_changes=len(changes),
                      transition_over_20ms=sum(r["frame_us"]>20000 for r in changes))
    for stage in STAGES:
        values = [r.get(stage+"_us", -1) for r in sample]
        result[stage+"_ms"] = round(mean(values)/1000, 4) if min(values) >= 0 else None
    if "variant" in sample[0]:
        result["variant"] = sample[0]["variant"]
        result["mean_tris"] = round(mean(r["tris"] for r in sample))
        for stage in (*DRAW_STAGES, "probe"):
            result[stage+"_ms"] = (round(mean(r[stage+"_us"] for r in sample)/1000, 4)
                                  if sample[0]["scenario"] and (sample[0]["scenario"] not in (9,11,12,14,18) or stage=="probe") else None)
        gpu = [r["gpu_elapsed_us"] for r in sample if "gpu_elapsed_us" in r]
        result["gpu_samples"] = len(gpu)
        result["gpu_elapsed_ms"] = round(mean(gpu)/1000, 4) if gpu else None
        for field in CLOCKS:
            readings = [r[field] for r in sample if r[field] > 0]
            result["min_"+field] = min(readings, default=None)
            result["max_"+field] = max(readings, default=None)
    if "audio_blocks" in sample[0]:
        result["audio_blocks_end"] = sample[-1]["audio_blocks"]
        result["audio_empty_end"] = sample[-1]["audio_empty"]
        result["audio_gap_max_us"] = max(r["audio_gap_us"] for r in sample)
        result["audio_mix_max_us"] = max(r["audio_mix_us"] for r in sample)
    if "apm_config" in sample[0]:
        # HOS 23.6 returned an unusable pair (6, 5000) in the two
        # libnx PSM extended limit fields. Keep the raw capture intact, but
        # do not propagate these fields or infer watts from a charge limit.
        for field in ("apm_mode", "apm_config", "apm_rc", "charger"):
            values = {r[field] for r in sample}
            result[field] = values.pop() if len(values)==1 else None
        for field in ("battery_pct", "soc_mc"):
            readings = [r[field] for r in sample if r[field] >= 0]
            result["min_"+field] = min(readings, default=None)
            result["max_"+field] = max(readings, default=None)
        result["clock_samples"] = sum(r["clock_age_ms"] == 0 for r in sample)
        # An invalid reading cannot be hidden by a later successful one.
        result["clock_missing_frames"] = sum(
            r["clock_age_ms"] < 0 or any(r[k] <= 0 for k in CLOCKS) for r in sample)
    return result


def verified_power(lap):
    """Check both mode and sampled clocks. This cannot measure wattage."""
    targets = {
        # height, variant, handheld configuration, handheld APM rc
        6: ((720,1,0x20003,-1), (720,1,0x92220008,0), (720,1,0x92220007,0),
            (540,1,0x92220007,0), (720,1,0x20003,0)),
        7: ((540,1,0x20003,-1), (540,2,0x20003,-1), (720,1,0x92220007,0),
            (720,2,0x92220007,0), (540,2,0x92220007,0), (720,2,0x20003,0)),
        9: ((540,2,0x20003,-1), (540,2,0x92220007,0), (720,2,0x92220007,0),
            (540,2,0x20003,0)),
        10: ((540,2,0x92220007,0), (0,2,0x92220007,0), (720,2,0x92220007,0),
             (0,2,0x92220007,0), (540,2,0x20003,0))
    }.get(lap["scenario"])
    if (not targets or lap["window"] != "lap" or not 1 <= lap["pass"] <= len(targets)
            or lap["clock_samples"] < 2 or lap["clock_missing_frames"]):
        return False
    h, variant, config, rc = targets[lap["pass"]-1]
    if (lap["height"],lap["variant"]) != (h,variant):
        return False
    if lap["docked"] == 1 and lap["apm_mode"] == 1:
        # A docked run never requests a handheld performance configuration.
        # -1 = no request, -2 = intentionally skipped by Power::pass.
        if lap["apm_rc"] not in (-1,-2):
            return False
        config = 0x10001
    elif lap["docked"] != 0 or lap["apm_mode"] != 0 or lap["apm_rc"] != rc:
        return False
    clocks = {0x20003:(1020000,307200,1331200), 0x92220008:(1020000,460800,1331200),
              0x92220007:(1020000,460800,1600000), 0x10001:(1020000,768000,1600000)}
    return lap["apm_config"] == config and all(
        lap["min_"+k] == lap["max_"+k] == v for k,v in zip(CLOCKS,clocks[config]))


def measurements(rows):
    """Keep each event independent, even for multiple tests in one SD backup."""
    for index, mark in enumerate(rows):
        if not mark["mark"] or mark.get("scenario") in (8,12,13,15,16,17,19,20,21,22,23,24,25,26,28,29):
            continue
        nearby = surrounding(rows, index)
        notices = [t for t, r in nearby if t >= 0 and r["applet"] == 93]
        info = {k:mark.get(k) for k in ("scenario", "pass", "docked", "mode", "view", "height",
                                      "mark", "lap_ms", "station_dm", "capture_rc")}
        info["saved_message_s"] = round(notices[0], 6) if notices else None
        if adaptive(mark):
            info["height"] = 0  # Variable height, preserved per frame in the raw log.
        if mark.get("scenario")==27:
            sample=[r for t,r in nearby if 0<=t<5]
            if len(sample)>20 and sum(r["frame_us"] for r in sample)>4900000:
                yield dict(info,window="showroom",**statistics(sample))
            continue
        # The crossing frame already carries the NEXT lap time. Exclude it
        # and the standing start. A partial lap must not be reported as full.
        last = nearby[-1][1]["frame"]-rows[0]["frame"]
        if mark.get("scenario") in (11,14,18):
            # This finite sprint stops at the flag. No extra timed lap follows.
            # Require the scored tail of the run and start at the timing line.
            lap=[r for _,r in nearby if r["steps"]>0 and r["lap_ms"]>0]
            if (lap and nearby[0][1]["simulation_ms"]==0 and last==len(rows)-1
                    and not rows[last]["steps"] and rows[last]["lap_ms"]==lap[-1]["lap_ms"]):
                yield dict(info, window="lap", **statistics(lap))
        elif (mark.get("scenario") and nearby[0][1]["lap_ms"] == 0 and last+1 < len(rows)
                and rows[last+1]["pass"] == mark["pass"] and rows[last+1]["lap_ms"] < rows[last]["lap_ms"]):
            lap = [r for t,r in nearby if r["lap_ms"] > 0]
            if lap:
                yield dict(info, window="lap", **statistics(lap))
        for lo, hi in WINDOWS:
            sample = [r for t,r in nearby if lo <= t < hi]
            if sample:
                yield dict(info, window=f"{lo:+d}..{hi:+d}", **statistics(sample))


def write_summary(rows, path):
    data = list(measurements(rows))
    if not data:
        raise ValueError("no marks remaining in the trace buffer")
    with path.open("x", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=list(dict.fromkeys(k for row in data for k in row)), lineterminator="\n")
        writer.writeheader()
        writer.writerows(data)


def longest_stall(nearby):
    """Whole consecutive frames starting in the first 15s after the mark."""
    samples = [(t, r) for t, r in nearby if 0 <= t < 15]
    slow = [list(group) for bad,group in groupby(samples, key=lambda p:p[1]["frame_us"] > 40000) if bad]
    return max(slow, key=lambda group:sum(r["frame_us"] for _,r in group), default=[])


def write_perfetto(rows, path):
    """Chrome Trace Event format. Do not invent GPU slices from CPU stage durations."""
    def events():
        yield dict(ph="M", pid=1, tid=1, name="thread_name", args=dict(name="SimGT NX frames"))
        origin = rows[0]["start_us"]
        for i, row in enumerate(rows):
            info = dict(pid=1, tid=1, ts=row["start_us"]-origin, cat="SimGT")
            # Flooring start and elapsed separately can create 1-us overlaps.
            duration = rows[i+1]["start_us"]-row["start_us"] if i+1 < len(rows) else row["frame_us"]
            yield dict(info, ph="X", name=f"Pass {row.get('pass',0)} / {row['height']}p",
                       dur=duration, args=row)
            if row["mark"] or row["applet"]:
                label = f"MARK {row['mark']}" if row["mark"] else f"Applet {row['applet']}"
                yield dict(info, ph="i", s="t", name=label, args=row)
            for field in ("frame_us", "thread_us", "sim_us", "draw_us", "swap_us", "probe_us",
                          "stream_us", "capture_us", "tris", "steps", "gpu_elapsed_us",
                          *CLOCKS, *(s+"_us" for s in DRAW_STAGES)):
                if row.get(field, -1) >= 0:
                    yield dict(info, ph="C", name=field, args={"value":row[field]})

    with path.open("x") as out:
        out.write('{"traceEvents":[')
        for index, event in enumerate(events()):
            if index:
                out.write(",\n")
            out.write(json.dumps(event, separators=(",", ":")))
        out.write("]}\n")


def report(rows):
    markers = [i for i, row in enumerate(rows) if row["mark"] and row.get("scenario") not in (8,12,13,15,16,17,19,20,21,22,23,24,25,26,28,29)]
    if not markers and any(r.get("scenario") in (8,12,13,15,16,17,19,20,21,22,23,24,25,26,28,29) for r in rows):
        print("Image run with blocking readback. Excluded from performance reports.")
        return
    if not markers:
        raise ValueError("no marks remaining in the trace buffer")
    print("All times in ms except windows (s). CPU thread time overlaps the wall-clock stages.")
    for run in measurements(rows):
        if run["window"] not in ("lap","showroom"):
            continue
        device = {0:"handheld", 1:"docked", -1:"Mac synthetic"}.get(run["docked"], "?")
        variant = {0:" A",1:" B",2:" B+AA",3:" B+2x MSAA"}.get(run.get("variant"),"")
        height = "AUTO" if adaptive(run) else f"{run['height']}p"
        print(f"{device}, pass {run['pass']}{variant}, {height}, {run['frames']} timed frames, "
              f"{run['fps']:.2f} FPS, P99 {run['p99_ms']:.2f}, max {run['max_ms']:.2f}, "
              f"{run['over_20ms']} over 20 ms, {run['over_40ms']} over 40 ms")
        if run["slowest_fps"] is not None:
            print(f"  Slowest rolling second: {run['slowest_fps']:.2f} FPS from "
                  f"lap {run['slowest_lap_ms']/1000:.3f} s over {run['slowest_span_us']/1e6:.4f} s")
        if adaptive(run):
            print(f"  720p {run['native_frame_pct']:.2f}% of frames, {run['resolution_changes']} changes, "
                  f"{run['transition_over_20ms']} change frames over 20 ms")
        if run["scenario"] in (5,6,7,10,27):
            avg = run["gpu_elapsed_ms"]
            elapsed = f"{avg:.3f} ms" if avg is not None else "unavailable"
            print(f"  {run['mean_tris']} triangles/frame, GL time {elapsed} "
                  f"({run['gpu_samples']} samples), mean probe cost {run['probe_ms']:.3f} ms")
        if run["scenario"] in (6,7,9,10,27):
            print(f"  APM mode {run['apm_mode']}, config {run['apm_config']}, rc {run['apm_rc']}, "
                  f"GPU {run['min_gpu_khz']}..{run['max_gpu_khz']} kHz, "
                  f"EMC {run['min_emc_khz']}..{run['max_emc_khz']} kHz, "
                  f"{run['clock_samples']} clock samples, charger {run['charger']}, "
                  + device + (" target verified" if verified_power(run) else " target unverified"))
    for i in markers:
        m = rows[i]
        print(f"\nMARK {m['mark']:02d}   {m['height']}p   mode {m['mode']}   view {m['view']}   "
              f"lap {m['lap_ms']/1000:.3f} s   station {m['station_dm']/10:.1f} m")
        nearby = surrounding(rows, i)
        rc = m.get("capture_rc", -1)
        if rc != -1:
            status = ("request accepted, verify the Album" if rc == 0 else
                      "Mac test, no save" if rc == -2 else f"request failed 0x{rc & 0xffffffff:08x}")
            print(f"Video: {status}, call {fmt(m['capture_us'])} ms")
        notices = [f"{t:+.3f}s" for t, r in nearby if 0 <= t <= 30 and r["applet"] == 93]
        if notices:
            print("AlbumRecordingSaved message at " + ", ".join(notices))
        group = longest_stall(nearby)
        if group:
            s = statistics([r for _,r in group])
            print(f"Longest run over 40 ms at +{group[0][0]:.3f}s, {s['frames']} frames in "
                  f"{s['span_s']:.3f}s ({s['fps']:.2f} FPS), mean draw {s['draw_ms']:.2f} ms")
        print("window   n  span_s    FPS    P99    max  >40ms  mean thread  input    sim   draw  audio   swap stream capture gc0")
        for lo, hi in WINDOWS:
            sample = [r for t, r in nearby if lo <= t < hi]
            label = f"{lo:+d}..{hi:+d}"
            if not sample:
                print(f"{label:>7}  -")
                continue
            s = statistics(sample)
            parts = [s[stage+"_ms"] for stage in STAGES]
            short = " (partial)" if s["span_s"] < (hi-lo)*.90 else ""
            print(f"{label:>7} {s['frames']:4} {s['span_s']:6.2f} {s['fps']:6.1f} {s['p99_ms']:6.2f} "
                  f"{s['max_ms']:6.2f} {s['over_40ms']:6}      " +
                  "".join(f"{p:7.2f}" if p is not None else "      -" for p in parts) +
                  f" {s['gc0']:4}{short}")
        peak_t, peak = max(((t,r) for t,r in nearby if 0 <= t < 15), key=lambda item:item[1]["frame_us"])
        print(f"Peak +{peak_t:.3f}s  frame {peak['frame']}  {fmt(peak['frame_us'])} ms  "
              + "  ".join(f"{s} {fmt(peak.get(s+'_us',-1))}" for s in STAGES)
              + f"  steps {peak['steps']}  draws {peak['draws']}  used KiB {peak['used_kib']}")
        if peak.get("scenario") and peak["scenario"] not in (9,11,12,14,18) and "setup_us" in peak:
            print("  Draw breakdown: " + "  ".join(f"{s} {fmt(peak[s+'_us'])}" for s in DRAW_STAGES))
        if peak.get("scenario") in (5,6,7,10,27):
            clocks = "  ".join(f"{k} {peak[k] if peak[k]>0 else '-'}" for k in CLOCKS)
            print(f"  GL elapsed {fmt(peak.get('gpu_elapsed_us',-1))} ms  {clocks}  "
                  f"clock age {peak['clock_age_ms']} ms")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", type=Path, nargs="+")
    parser.add_argument("--summary", type=Path, help="write a new CSV for one input log")
    parser.add_argument("--perfetto", type=Path, help="write a new Perfetto-compatible trace JSON")
    args = parser.parse_args()
    if (args.summary or args.perfetto) and len(args.logs) != 1:
        parser.error("export needs exactly one log")
    for path in args.logs:
        print(path.name)
        try:
            rows = read_log(path)
            report(rows)
            if args.summary:
                write_summary(rows, args.summary)
            if args.perfetto:
                write_perfetto(rows, args.perfetto)
        except (ValueError, TypeError, KeyError, OSError) as exc:
            parser.error(f"{path}: {exc}")
