#!/usr/bin/env python3
"""Sample Android-dispatched touch and the first changed pixels on a known game control."""
import argparse
import json
from pathlib import Path
import re
import shlex
import statistics
import subprocess

PACKAGE = "com.duanyao.xanaduyonder"


def present_times(shell, start_ns, stop_ns):
    layers = shell("dumpsys", "SurfaceFlinger", "--list").splitlines()
    layer = next((line for line in reversed(layers) if PACKAGE in line and "SurfaceView" in line
                  and "(BLAST)" in line and "Background" not in line), None)
    if not layer:
        return {}
    # Android releases expose either the raw layer name or a RequestedLayerState description.
    layer = layer.split("{", 1)[-1].split(" parentId=")[0].rstrip("}")
    dump = shell("dumpsys SurfaceFlinger --latency " + shlex.quote(layer))
    rows = [[int(n) for n in line.split()] for line in dump.splitlines() if re.fullmatch(r"[0-9\t ]+", line)]
    frames = sorted({row[1] for row in rows if len(row) == 3 and start_ns <= row[1] <= stop_ns})
    periods = [b-a for a, b in zip(frames, frames[1:]) if 0 < b-a < 1_000_000_000]
    return {"layer": layer, "panel_period_ns": rows[0][0] if rows else None, "gesture_present_times_ns": frames,
            "median_fps": round(1e9/statistics.median(periods), 2) if periods else None}


def sample(shell, x, y, cx, cy, radius, hold):
    command = ("am", "instrument", "-w", "-r", "-e", "x", x, "-e", "y", y,
                "-e", "cx", cx, "-e", "cy", cy, "-e", "radius", radius, "-e", "holdMs", hold,
                "net.xanadu.menureader/.InputProbe")
    raw = shell(*command)
    # A newly attached UiAutomation can see a transiently empty active window. The
    # instrument refuses before DOWN on this path. Retry only after rechecking focus.
    if "The foreground window must be the game" in raw:
        windows = shell("dumpsys", "window")
        current = next((line for line in windows.splitlines() if "mCurrentFocus=" in line), "")
        if PACKAGE + "/" in current:
            raw = shell(*command)
    fields = dict(re.findall(r"INSTRUMENTATION_RESULT: (\w+)=(.*)", raw))
    if "downBeforeNs" not in fields or "INSTRUMENTATION_CODE: -1" not in raw:
        raise RuntimeError(raw)
    down, up = int(fields["downBeforeNs"]), int(fields["upBeforeNs"])
    frames = [[int(n) for n in frame.split(",")] for frame in fields["frameSamples"].split("|") if frame]
    first_down = next((end for _, end, changed, released, _ in frames if not released and changed >= 15), None)
    held = [frame for frame in frames if not frame[3]]
    last_held_changed = bool(held and held[-1][2] >= 15)
    first_up = next((end for _, end, _, released, from_held in frames
                     if last_held_changed and released and from_held >= 15), None)
    stable = int(fields["preflightChanged"]) < 15
    def upper(first, event):
        return round((first-event)/1e6, 2) if first is not None and stable else None
    return {"point_px": [x, y], "sample_center_px": [cx, cy], "patch_radius_px": radius,
            "baseline_changed_of_256": int(fields["preflightChanged"]), "down_upper_ms": upper(first_down, down),
            "up_patch_change_upper_ms": upper(first_up, up),
            "display": present_times(shell, int(fields["downMonotonicNs"]), int(fields["upMonotonicNs"])),
            "instrumentation": raw}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--adb-port", type=int, default=5037)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--x", type=int, required=True)
    parser.add_argument("--y", type=int, required=True)
    parser.add_argument("--cx", type=int)
    parser.add_argument("--cy", type=int)
    parser.add_argument("--radius", type=int, default=18)
    parser.add_argument("--hold-ms", type=int, default=520)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.output.exists():
        parser.error("Choose a fresh result file")
    def shell(*cmd):
        prefix = ["adb", "-P", str(args.adb_port), "-s", args.serial, "shell"]
        return subprocess.check_output(prefix + list(map(str, cmd)), text=True, timeout=40).strip()
    result = sample(shell, args.x, args.y, args.x if args.cx is None else args.cx,
                    args.y if args.cy is None else args.cy, args.radius, args.hold_ms)
    apk = shell("pm", "path", PACKAGE).splitlines()[0].removeprefix("package:")
    result["apk_sha256"] = shell("sha256sum", apk).split()[0]
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2) + "\n")


if __name__ == "__main__":
    main()
