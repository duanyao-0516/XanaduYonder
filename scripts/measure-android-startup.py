#!/usr/bin/env python3
"""Measure process-cold lobby readiness and first Sudoku frame on an isolated Android device."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import io
import json
import math
import re
import statistics
import subprocess
import threading
import time
from pathlib import Path

from PIL import Image, ImageChops, ImageStat

from android_game_foreground import require_game_foreground

PACKAGE = "com.duanyao.xanaduyonder"


def measure(serial, reference, runs, adb_port=5037, tap=(300, 837), board_reference=None, board_tap=None):
    def adb(*args):
        return subprocess.check_output(["adb", "-P", str(adb_port), "-s", serial, *args], timeout=15)

    def shell(*args):
        return adb("shell", *args).decode(errors="replace")

    selector_region = (4, 44, 153, 103)
    board_region = (8, 108, 152, 195)

    def get_screen(region):
        require_game_foreground(shell, PACKAGE)
        data = adb("exec-out", "screencap", "-p")
        require_game_foreground(shell, PACKAGE)
        with Image.open(io.BytesIO(data)) as screen:
            return crop(screen, region)

    def crop(screen, region):
        # Sudoku name, difficulty picker and Start button occupy this area in the default lobby layout.
        screen = screen.convert("RGB").resize((160, 350))
        return screen.crop(region)

    with Image.open(reference) as screen:
        target = crop(screen, selector_region)
    board_target = None
    if board_reference is not None:
        with Image.open(board_reference) as screen:
            board_target = crop(screen, board_region)

    def tap_until_frame(point, region, reference_image, label):
        def matches():
            delta = ImageChops.difference(get_screen(region), reference_image)
            return max(ImageStat.Stat(delta).mean) < 9

        if matches():
            raise RuntimeError(f"{label} frame is already present before tapping")
        require_game_foreground(shell, PACKAGE)
        began = time.monotonic()
        adb("shell", "input", "tap", *map(str, point))
        while time.monotonic() - began < 10:
            if matches():
                return round((time.monotonic() - began) * 1000)
        raise RuntimeError(f"{label} first frame differs from the reference")

    results = []
    for run in range(runs):
        if run:
            require_game_foreground(shell, PACKAGE)
        adb("shell", "am", "force-stop", PACKAGE)
        adb("logcat", "-c")
        adb("shell", "am", "start", "-n", PACKAGE + "/.XanaduLauncherActivity")
        samples = []
        stop = threading.Event()

        def sample_memory():
            while not stop.is_set():
                dump = adb("shell", "dumpsys", "meminfo", PACKAGE).decode()
                match = re.search(r"TOTAL PSS:\s*([\d,]+)", dump)
                if match:
                    samples.append(int(match[1].replace(",", "")))
                stop.wait(.25)

        executor = ThreadPoolExecutor(max_workers=1)
        worker = executor.submit(sample_memory)
        try:
            deadline = time.monotonic() + 30
            while time.monotonic() < deadline:
                logs = adb("logcat", "-d", "-v", "epoch", "-s", "Unity:I", "ActivityTaskManager:I").decode()
                launch = re.search(r"([\d.]+) +\d+ +\d+ I ActivityTaskManager: START [^\n]*\.XanaduLauncherActivity", logs)
                ready = re.search(r"([\d.]+) +\d+ +\d+ I Unity +: XanaduYonder splash dismissed", logs)
                if ready and launch:
                    break
                time.sleep(.1)
            else:
                raise RuntimeError("The interactive lobby did not report readiness")
            first = tap_until_frame(tap, selector_region, target, "selector")
        finally:
            stop.set()
            executor.shutdown(wait=True)
            worker.result()
        if not samples:
            raise RuntimeError("No PSS samples")
        results.append(dict(lobby_ms=round((float(ready[1])-float(launch[1]))*1000),
                            first_sudoku_frame_ms=first, sampled_peak_pss_kib=max(samples)))
        if board_target is not None:
            results[-1]["first_board_frame_ms"] = tap_until_frame(board_tap, board_region, board_target, "board")
        print(results[-1], flush=True)
    return dict(samples=results, statistics={k: {"median": statistics.median(r[k] for r in results),
                "p95":sorted(r[k] for r in results)[math.ceil(.95*runs)-1]} for k in results[0]})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--reference", type=Path, required=True, help="Known Sudoku selector screenshot from the same device and layout")
    parser.add_argument("--adb-port", type=int, default=5037, help="ADB server port")
    parser.add_argument("--tap", type=int, nargs=2, metavar=("X", "Y"), default=(300, 837),
                        help="Center of the Sudoku card in the device's default lobby")
    parser.add_argument("--board-reference", type=Path, help="Known board screenshot for the same level and orientation")
    parser.add_argument("--board-tap", type=int, nargs=2, metavar=("X", "Y"), help="Start/Continue button in the selector")
    parser.add_argument("--runs", type=int, default=7)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.runs < 1:
        parser.error("--runs must be positive")
    if (args.board_reference is None) != (args.board_tap is None):
        parser.error("--board-reference and --board-tap must be supplied together")
    report = measure(args.serial, args.reference, args.runs, args.adb_port, args.tap, args.board_reference, args.board_tap)
    args.output.write_text(json.dumps(report, indent=2) + "\n")
