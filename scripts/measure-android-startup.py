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

PACKAGE = "com.duanyao.xanaduyonder"


def measure(serial, reference, runs):
    def adb(*args):
        return subprocess.check_output(["adb", "-s", serial, *args], timeout=15)

    def get_screen():
        with Image.open(io.BytesIO(adb("exec-out", "screencap", "-p"))) as screen:
            return crop(screen)

    def crop(screen):
        # Sudoku name, difficulty picker and Start button occupy this area in the default lobby layout.
        screen = screen.convert("RGB").resize((160, 350))
        return screen.crop((4, 44, 153, 103))

    with Image.open(reference) as screen:
        target = crop(screen)
    results = []
    for _ in range(runs):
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
            if ImageStat.Stat(ImageChops.difference(get_screen(), target)).mean[1] < 9:
                raise RuntimeError("Lobby image matches first game before tapping")
            began = time.monotonic()
            adb("shell", "input", "tap", "300", "837")
            while time.monotonic() - began < 8:
                if max(ImageStat.Stat(ImageChops.difference(get_screen(), target)).mean) < 9:
                    break
            else:
                raise RuntimeError("Sudoku first frame differs from the reference")
            first = round((time.monotonic() - began) * 1000)
        finally:
            stop.set()
            executor.shutdown(wait=True)
            worker.result()
        if not samples:
            raise RuntimeError("No PSS samples")
        results.append(dict(lobby_ms=round((float(ready[1])-float(launch[1]))*1000),
                            first_sudoku_frame_ms=first, sampled_peak_pss_kib=max(samples)))
        print(results[-1], flush=True)
    return dict(samples=results, statistics={k: {"median": statistics.median(r[k] for r in results),
                "p95":sorted(r[k] for r in results)[math.ceil(.95*runs)-1]} for k in results[0]})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--reference", type=Path, required=True, help="Known Sudoku selector screenshot, 1080x2400 default text size")
    parser.add_argument("--runs", type=int, default=7)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.runs < 1:
        parser.error("--runs must be positive")
    args.output.write_text(json.dumps(measure(args.serial, args.reference, args.runs), indent=2) + "\n")
