"""Report frames around optional markers without treating the swap call as GPU time."""
import argparse
import csv
import math
from pathlib import Path
from statistics import mean

STAGES = ("thread", "input", "sim", "draw", "audio", "swap")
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
    return rows


def fmt(us):
    return f"{us/1000:.2f}" if us >= 0 else "-"


def surrounding(rows, index):
    # Stop at a mode change, a new marker, session restart, or camera /
    # resolution switch. Never borrow frames from an adjacent run.
    mark = rows[index]
    config = ("mode", "view", "height")
    def same(row):
        return not row["mark"] and all(row[k] == mark[k] for k in config)

    start = stop = index
    while start > 0 and same(rows[start-1]) and rows[start-1]["lap_ms"] <= rows[start]["lap_ms"]:
        start -= 1
    while stop+1 < len(rows) and same(rows[stop+1]) and rows[stop+1]["lap_ms"] >= rows[stop]["lap_ms"]:
        stop += 1
    return [((row["start_us"] - mark["start_us"])/1e6, row) for row in rows[start:stop+1]]


def report(rows):
    markers = [i for i, row in enumerate(rows) if row["mark"]]
    if not markers:
        raise ValueError("no marks remaining in the trace buffer")
    print("All times in ms except windows (s). CPU thread time overlaps the wall-clock stages.")
    for i in markers:
        m = rows[i]
        print(f"\nMARK {m['mark']:02d}   {m['height']}p   mode {m['mode']}   view {m['view']}   "
              f"lap {m['lap_ms']/1000:.3f} s   station {m['station_dm']/10:.1f} m")
        nearby = surrounding(rows, i)
        notices = [f"{t:+.3f}s" for t, r in nearby if 0 <= t <= 30 and r["applet"] == 93]
        if notices:
            print("AlbumRecordingSaved message at " + ", ".join(notices))
        print("window   n  span_s    FPS    P99    max  >40ms  mean thread  input    sim   draw  audio   swap  gc0")
        for lo, hi in WINDOWS:
            sample = [r for t, r in nearby if lo <= t < hi]
            label = f"{lo:+d}..{hi:+d}"
            if not sample:
                print(f"{label:>7}  -")
                continue
            times = sorted(r["frame_us"] for r in sample)
            n = len(times)
            span = sum(times)/1e6
            p99 = times[math.ceil(n*.99)-1]
            parts = []
            for stage in STAGES:
                values = [r[stage+"_us"] for r in sample]
                parts.append(fmt(mean(values)) if min(values) >= 0 else "-")
            gc = sample[-1]["gc0"]-sample[0]["gc0"]
            short = " (partial)" if span < (hi-lo)*.90 else ""
            print(f"{label:>7} {n:4} {span:6.2f} {n/span:6.1f} {fmt(p99):>6} {fmt(times[-1]):>6} "
                  f"{sum(t>40000 for t in times):6}      " + "".join(f"{p:>7}" for p in parts) +
                  f" {gc:4}{short}")
        peak_t, peak = max(((t,r) for t,r in nearby if 0 <= t < 15), key=lambda item:item[1]["frame_us"])
        print(f"Peak +{peak_t:.3f}s  frame {peak['frame']}  {fmt(peak['frame_us'])} ms  "
              + "  ".join(f"{s} {fmt(peak[s+'_us'])}" for s in STAGES)
              + f"  steps {peak['steps']}  draws {peak['draws']}  used KiB {peak['used_kib']}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", type=Path, nargs="+")
    for path in parser.parse_args().logs:
        print(path.name)
        try:
            report(read_log(path))
        except (ValueError, TypeError, KeyError, OSError) as exc:
            parser.error(f"{path}: {exc}")
