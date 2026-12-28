"""Compare physical SGG1 references. Run Tests/School/run atlas first."""
import argparse
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCHOOL = ROOT / "Assets/Resources/School"
SAMPLE = struct.Struct("<HhBBBf")
HEADER = struct.Struct("<4sii")


def read(path):
    payload = path.read_bytes()
    magic, course, length = HEADER.unpack_from(payload)
    count = 1 + (length + 1) // 2
    if magic != b"SGG1" or length <= 0 or len(payload) != HEADER.size + count * 3 * SAMPLE.size:
        raise ValueError(f"invalid physical trace {path}")
    return course, length, [payload[HEADER.size + i * count * SAMPLE.size:
                                    HEADER.size + (i + 1) * count * SAMPLE.size] for i in range(3)]


def audit(base, result):
    tracks = sorted(p.stem for p in SCHOOL.glob("*.bytes") if p.stem != "ProLines")
    if not tracks:
        raise ValueError("no reference laps installed")
    updates = 0
    seen = set()
    for code in tracks:
        course, length, before = read(base / (code + ".bytes"))
        other, metres, after = read(result / (code + ".bytes"))
        if (course, length) != (other, metres) or course in seen:
            raise ValueError(f"wrong venue or distance for {code}")
        seen.add(course)
        for level, (a, b) in enumerate(zip(before, after), 1):
            if a == b:
                continue
            updates += 1
            old = list(SAMPLE.iter_unpack(a))
            new = list(SAMPLE.iter_unpack(b))
            indices = [i for i in range(len(old))
                       if a[i*SAMPLE.size:(i+1)*SAMPLE.size] != b[i*SAMPLE.size:(i+1)*SAMPLE.size]]
            def peak(column):
                return max(abs(old[i][column] - new[i][column]) for i in indices)
            print(f"{code} L{level} first {min(indices[0]*2, length)}m, {len(indices)} samples, "
                  f"lap {new[-1][5]-old[-1][5]:+.4f}s, peak clock {peak(5):.4f}s, "
                  f"speed {peak(0)*3.6/128:.3f} km/h, offset {peak(1)/1024:.3f}m, "
                  f"throttle {peak(2)*100/255:.1f}pp, brake {peak(3)*100/255:.1f}pp, "
                  f"gear {peak(4)}")
    if seen != set(range(len(tracks))):
        raise ValueError("incomplete course index")
    print(f"{updates} of {len(tracks)*3} physical traces differ.")
    return updates


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--base", type=Path, default=SCHOOL)
    cli.add_argument("--actual", type=Path, default=ROOT / ".work/SCHOOL/rebuilt")
    cli.add_argument("--allow-changes", action="store_true",
                     help="report a deliberate trajectory update, still checking data structure")
    args = cli.parse_args()
    changed = audit(args.base, args.actual)
    raise SystemExit(1 if changed and not args.allow_changes else 0)
