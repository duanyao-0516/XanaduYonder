#!/usr/bin/env python3
"""Play packaged Mojiang offline and measure repeated lobby returns on a disposable Android emulator."""
import argparse
import json
import re
import statistics
import struct
import subprocess
import time
from pathlib import Path

from PIL import Image

PACKAGE = "com.duanyao.xanaduyonder"
ACTIVITY = "com.xanaduyonder.mojiang.MojiangActivity"
UNITY = "com.unity3d.player.UnityPlayerActivity"
START_LABEL = r"^(Start|开始)"


class Probe:
    def __init__(self, port, serial, ocr, output):
        self.device = ["adb", "-P", str(port), "-s", serial]
        self.ocr, self.output = ocr, output
        self.samples = []

    def adb(self, *args):
        return subprocess.check_output([*self.device, *map(str, args)], timeout=35)

    def shell(self, *args):
        return self.adb("shell", *args).decode().strip()

    def eventually(self, description, predicate, seconds=18):
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            value = predicate()
            if value:
                return value
            time.sleep(.25)
        raise RuntimeError(description)

    def is_front(self, activity):
        tasks = self.shell("dumpsys", "activity", "activities")
        return any(PACKAGE in row and activity in row for row in tasks.splitlines()
                   if "topResumedActivity" in row or "mResumedActivity" in row)

    def dimensions(self, frame):
        return struct.unpack(">II", frame[16:24])

    def screenshot(self, name):
        data = self.adb("exec-out", "screencap", "-p")
        path = self.output / (name + ".png")
        path.write_bytes(data)
        return path, self.dimensions(data)

    def words(self, name):
        path, size = self.screenshot(name)
        return json.loads(subprocess.check_output([self.ocr, path], timeout=30)), size

    def tap(self, point, activity):
        if not self.is_front(activity):
            raise RuntimeError(f"{activity} must be in the foreground before tapping")
        self.shell("input", "tap", *point)

    def open(self, ordinal):
        def select():
            rows, (width, height) = self.words(f"{ordinal:02}-entry")
            if not self.is_front(UNITY) or width >= height:
                return
            card = next((row for row in rows if re.sub(r"\s", "", row["text"]) in ("四川麻将", "川麻")
                         and height * .12 < row["y"] < height * .93), None)
            if card:
                return (card["x"], card["y"])
            self.shell("input", "swipe", width // 2, height * 4 // 5, width // 2, height * 9 // 20, 420)
            time.sleep(.35)

        point = self.eventually("The Sichuan Mahjong lobby card was not visible", select, seconds=25)
        self.tap(point, UNITY)
        self.eventually("Mojiang native Activity did not become foreground", lambda: self.is_front(ACTIVITY))
        def ready():
            rows, (width, height) = self.words(f"{ordinal:02}-setup")
            return width > height and any(re.search(START_LABEL, row["text"])
                                          and row["y"] > height * .65 for row in rows)
        self.eventually("Full-screen original setup did not appear", ready, seconds=30)

    def original_button(self, name, pattern, min_y=.50):
        rows, (_, height) = self.words(name)
        return next(((row["x"], row["y"]) for row in rows if row["y"] >= height * min_y
                     and re.search(pattern, row["text"])), None)

    def start_game(self, ordinal):
        if ordinal == 1:
            language = self.original_button("language", r"^中文$", min_y=.60)
            if language:
                self.tap(language, ACTIVITY)
        start = self.eventually("The original Start button was not hittable",
                                lambda: self.original_button(f"{ordinal:02}-start", START_LABEL, min_y=.65))
        self.tap(start, ACTIVITY)
        self.eventually("Original setup did not close after tapping Start",
                        lambda: not self.original_button(f"{ordinal:02}-table", START_LABEL, min_y=.65))
        return self.screenshot(f"{ordinal:02}-table")

    def play_turn(self, board_image, size):
        # During the first turn, the original page dims the illegal non-void tiles.
        # Detect an undimmed ivory card face in the bottom hand and send two actual taps.
        width, height = size
        with Image.open(board_image) as original:
            pixels = original.convert("RGB").load()
            low, high = round(height * .88), round(height * .98)
            positions = []
            run = None
            for x in range(width):
                ivory = sum(1 for y in range(low, high, 3) if min(pixels[x, y]) >= 180)
                if ivory >= 7:
                    if run is None:
                        run = x
                elif run is not None:
                    if x - run >= width * .018:
                        positions.append((run + x) // 2)
                    run = None
        if not positions:
            raise RuntimeError("No undimmed opening hand tile found")
        tile = (positions[0], round(height * .935))
        self.tap(tile, ACTIVITY)
        self.tap(tile, ACTIVITY)

        def cpu_turn():
            rows, _ = self.words("play-after-discard")
            return next((row for row in rows if re.search(
                r"(Left|Right|Across).*discard|[上下对]家打出|5[0-4]\s*(张|left)",
                row["text"], re.I)), None)

        return self.eventually("No AI turn appeared after real touch input", cpu_turn)

    def check_rules(self):
        def rules_button():
            rows, (_, height) = self.words("table-before-rules")
            return next(((row["x"], row["y"]) for row in rows
                         if row["y"] < height * .12 and re.match(r"^(Rules|规则)", row["text"])), None)

        self.tap(self.eventually("Original Rules entry is missing", rules_button), ACTIVITY)
        close_label = r"^(Got it|OK|知道了)"
        close = self.eventually("Original Rules panel did not appear", lambda: self.original_button(
            "original-rules", close_label, min_y=.45))
        self.tap(close, ACTIVITY)
        self.eventually("Original Rules panel did not return to the table", lambda: not self.original_button(
            "table-after-rules", close_label, min_y=.45))

    def return_to_lobby(self, ordinal):
        self.shell("input", "keyevent", 4)
        def button(label):
            return self.original_button("return-buttons", "^" + label + "$")
        close = self.eventually("Native return confirmation did not appear", lambda: button("返回大厅"))
        if ordinal == 1:
            _, (width, height) = self.screenshot("return-confirmation")
            self.tap((width // 10, height // 10), ACTIVITY)
            self.eventually("Tapping the native confirmation backdrop did not keep the game open",
                            lambda: self.is_front(ACTIVITY) and not button("返回大厅"))
            self.shell("input", "keyevent", 4)
            keep = self.eventually("Cancel is missing from the native confirmation", lambda: button("继续游戏"))
            self.tap(keep, ACTIVITY)
            self.eventually("Cancel did not return to the same Mahjong Activity", lambda: not button("返回大厅"))
            self.shell("input", "keyevent", 4)
            close = self.eventually("Native return confirmation did not reopen", lambda: button("返回大厅"))
        self.tap(close, ACTIVITY)
        self.eventually("Back did not return to the Unity lobby", lambda: self.is_front(UNITY))

    def processes(self):
        query = self.shell("dumpsys", "activity", "services", "org.chromium.content.app.SandboxedProcessService")
        rows = re.split(r"\n\s*\* ServiceRecord", "\n" + query)
        renderer = set()
        for row in rows:
            first = row.partition("\n")[0]
            if not first:
                first = row.lstrip().partition("\n")[0]
            if not re.search(re.escape(PACKAGE) + r"/org\.chromium|c:" + re.escape(PACKAGE) + r"\}", first):
                continue
            found = re.search(r"\bapp=ProcessRecord\{\S+ (\d+):", row)
            if found:
                renderer.add(int(found[1]))
        return renderer

    def measure(self, phase, ordinal, main):
        ids = self.processes()
        if int(self.shell("pidof", PACKAGE)) != main:
            raise RuntimeError("The Unity process restarted during the loop")

        def pss(pid):
            report = self.shell("dumpsys", "meminfo", pid)
            match = re.search(r"TOTAL PSS:\s*(\d+)", report)
            if match is None:
                raise RuntimeError(f"Could not read PSS for PID {pid}")
            return int(match[1])

        app = pss(main)
        web = {pid: pss(pid) for pid in sorted(ids)}
        result = dict(cycle=ordinal, phase=phase, app_pss_kib=app, renderer_pss_kib=web,
                      total_pss_kib=app + sum(web.values()))
        self.samples.append(result)
        with (self.output / "pss.jsonl").open("a") as log:
            print(json.dumps(result), file=log)
        print(json.dumps(result), flush=True)
        return result

    def run(self, cycles):
        model = self.shell("getprop", "ro.product.model")
        if self.shell("getprop", "ro.kernel.qemu") != "1":
            raise RuntimeError("This check requires a disposable emulator")
        if self.shell("settings", "get", "global", "airplane_mode_on") != "1":
            raise RuntimeError("Enable airplane mode on the test emulator first")
        network = self.shell("dumpsys", "connectivity")
        if "Active default network: none" not in network:
            raise RuntimeError("The emulator still has an active default network")
        (self.output / "network.txt").write_text(f"{model}\n" + next(
            line for line in network.splitlines() if "Active default network:" in line) + "\n")
        for name in ("pss.jsonl", "renderer-after-exit.jsonl"):
            (self.output / name).write_text("")
        self.shell("am", "force-stop", PACKAGE)
        self.shell("am", "start", "-W", "-n", PACKAGE + "/.XanaduLauncherActivity")
        self.eventually("Unity lobby did not become foreground", lambda: self.is_front(UNITY))
        time.sleep(4)
        main = int(self.shell("pidof", PACKAGE))
        initial = self.measure("cold_lobby", 0, main)
        if initial["renderer_pss_kib"]:
            raise RuntimeError("A WebView renderer was already bound before tapping Mahjong")
        for ordinal in range(1, cycles + 1):
            self.open(ordinal)
            board = self.start_game(ordinal)
            if ordinal == 1:
                cpu = self.play_turn(*board)
                (self.output / "ai-discard.json").write_text(json.dumps(cpu, ensure_ascii=False, indent=2))
                self.check_rules()
            current = self.measure("mahjong", ordinal, main)
            if not current["renderer_pss_kib"]:
                raise RuntimeError("The loaded game has no attributable WebView renderer")
            self.return_to_lobby(ordinal)
            self.eventually("The renderer remained bound after exit", lambda: not self.processes())
            time.sleep(5)
            closed = self.measure("returned", ordinal, main)
            if closed["renderer_pss_kib"]:
                raise RuntimeError("A WebView renderer was still bound after exit")
            live = {line.strip() for line in self.shell("ps", "-A", "-o", "PID").splitlines()[1:]}
            with (self.output / "renderer-after-exit.jsonl").open("a") as log:
                print(json.dumps({"cycle": ordinal, "old_renderer_pid_alive": [
                    pid for pid in current["renderer_pss_kib"] if str(pid) in live]}), file=log)
        self.screenshot("returned-lobby")
        results = [r["total_pss_kib"] for r in self.samples if r["phase"] == "returned"]
        comparison = min(3, (len(results) - 1) // 2)
        stabilized_delta = (statistics.median(results[-comparison:]) - statistics.median(results[1:1 + comparison])
                            if comparison else None)
        (self.output / "summary.json").write_text(json.dumps({
            "cycles": cycles, "app_pid": main, "cold_lobby_kib": initial["app_pss_kib"],
            "lobby_after_exit_kib": results, "median_lobby_after_first_exit_kib": statistics.median(results[1:]),
            "last_lobby_group_median_minus_early_group_kib": stabilized_delta,
            "max_sample_kib": max(r["total_pss_kib"] for r in self.samples)}, indent=2) + "\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--port", type=int, default=5037)
    parser.add_argument("--cycles", type=int, default=8)
    parser.add_argument("--ocr", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    if not re.fullmatch(r"emulator-\d+", args.serial) or args.cycles < 2:
        parser.error("Specify a disposable emulator and at least two cycles")
    args.output.mkdir(parents=True, exist_ok=True)
    Probe(args.port, args.serial, args.ocr.resolve(), args.output).run(args.cycles)


if __name__ == "__main__":
    main()
