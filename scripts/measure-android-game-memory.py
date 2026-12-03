#!/usr/bin/env python3
"""Sample one Android Unity process across three games and repeated poetry entry.

On macOS, compile android-screen-text.swift with swiftc, or pass an existing OCR
executable emitting JSON rows with text and pixel-center x/y coordinates.
"""
import argparse
import json
import re
import statistics
import struct
import subprocess
import tempfile
import time
from pathlib import Path

from android_game_foreground import require_game_foreground

PACKAGE = "com.duanyao.xanaduyonder"
CARDS = ("数独", "推箱子", "国际象棋", "飞机大战", "贪吃蛇", "连连看", "飞花令", "中国象棋",
         "俄罗斯方块", "跳一跳", "抓大鹅", "扫雷", "祖玛", "欢乐球球", "割绳子", "成语接龙", "只有一道门")


def find_row(rows, words):
    for word in words:
        for row in rows:
            if word in "".join(row["text"].split()):
                return row
    return None


class MemoryRoute:
    def __init__(self, args, ocr):
        self.adb = ["adb", "-P", str(args.adb_port), "-s", args.serial]
        self.ocr = ocr
        self.folder = args.output
        self.report = {"package": PACKAGE, "serial": args.serial, "samples": {}, "states": {}}

    def shell(self, *args):
        if args and args[0] == "input":
            require_game_foreground(self.shell, PACKAGE)
        return subprocess.check_output([*self.adb, "shell", *map(str, args)], timeout=30).decode().strip()

    def screen(self, name):
        require_game_foreground(self.shell, PACKAGE)
        path = self.folder / (name + ".png")
        data = subprocess.check_output([*self.adb, "exec-out", "screencap", "-p"], timeout=30)
        self.width, self.height = struct.unpack(">II", data[16:24])
        require_game_foreground(self.shell, PACKAGE)
        path.write_bytes(data)
        return json.loads(subprocess.check_output([self.ocr, path], timeout=30))

    def wait(self, name, expected):
        deadline = time.monotonic() + 55
        while time.monotonic() < deadline:
            rows = self.screen(name)
            if expected(rows):
                return
            time.sleep(.3)
        raise RuntimeError(f"{name} was not visible: {rows}")

    @staticmethod
    def has_cards(rows):
        return find_row(rows, ("全部游戏",)) or sum(bool(find_row(rows, [card])) for card in CARDS) >= 2

    def lobby(self, name):
        self.wait(name, self.has_cards)

    def enter(self, game, name, ready):
        direction = 1
        previous = None
        swipes = 0
        for _ in range(40):
            rows = self.screen(name + "-card")
            row = find_row([r for r in rows if self.height*.07 < r["y"] < self.height*.91], [game])
            if row:
                if not previous or abs(row["y"] - previous["y"]) > 3 or abs(row["x"] - previous["x"]) > 3:
                    previous = row
                    time.sleep(.25)
                    continue
                # A flinging ScrollRect consumes the first tap to stop scrolling. Retry only
                # on a recognized lobby with the same card still visible.
                self.shell("input", "tap", row["x"], row["y"])
                time.sleep(.7)
                current = self.screen(name)
                if self.has_cards(current):
                    previous = None
                    continue
                self.wait(name, lambda visible: not self.has_cards(visible) and find_row(visible, ready))
                return
            previous = None
            top, bottom = round(self.height*.25), round(self.height*.83)
            start, end = (bottom, top) if direction > 0 else (top, bottom)
            self.shell("input", "swipe", self.width//2, start, self.width//2, end, 360)
            time.sleep(.55)
            swipes += 1
            if swipes in (5, 10):
                direction *= -1
        raise RuntimeError(f"Missing lobby card {game}: {rows}")

    def saves(self):
        # Only Unity root JSON saves and their backups. Omit caches and installed IL2CPP data.
        command = (f"cd /sdcard/Android/data/{PACKAGE}/files || exit 1; "
                   "for f in *.json *.json.bak; do [ -f \"$f\" ] || continue; "
                   "stat -c '%n %Y' \"$f\" && sha256sum \"$f\" || exit 1; done")
        values = self.shell(command).splitlines()
        result = {}
        for attrs, digest in zip(values[::2], values[1::2]):
            name, mtime = attrs.rsplit(" ", 1)
            result[name] = {"mtime_seconds": int(mtime), "sha256": digest.split()[0]}
        return result

    def sample(self, name):
        samples = []
        for i in range(3):
            if self.shell("pidof", PACKAGE) != self.report["pid"]:
                raise RuntimeError("Unity process restarted during the route")
            dump = self.shell("dumpsys", "meminfo", self.report["pid"])
            (self.folder / f"{name}-mem-{i+1}.txt").write_text(dump + "\n")
            match = re.search(r"TOTAL PSS:\s*(\d+)", dump)
            if not match:
                raise RuntimeError(f"{name}: dumpsys did not report total PSS")
            samples.append(int(match[1]))
            time.sleep(.4)
        audio = self.shell("dumpsys", "audio")
        audio_rows = [line.strip() for line in audio.splitlines() if "AudioPlaybackConfiguration piid:" in line
                      and re.search(rf"u/pid:\d+/{self.report['pid']}\b", line)]
        self.report["samples"][name] = samples
        self.report["states"][name] = {"median_pss_kib": statistics.median(samples),
                                       "audio_tracks": audio_rows, "saves": self.saves()}
        (self.folder / "samples.json").write_text(json.dumps(self.report, ensure_ascii=False, indent=2) + "\n")
        print(f"{name}  {samples} KiB", flush=True)

    def run(self):
        self.shell("am", "force-stop", PACKAGE)
        self.shell("am", "start", "-W", "-n", PACKAGE + "/.XanaduLauncherActivity")
        self.wait("01-cold-lobby", lambda rows: find_row(rows, ["全部游戏"]))
        apk = self.shell("pm", "path", PACKAGE).splitlines()[0].removeprefix("package:")
        self.report.update(pid=self.shell("pidof", PACKAGE), device=self.shell("getprop", "ro.product.model"),
                           apk_sha256=self.shell("sha256sum", apk).split()[0], size=[self.width, self.height])
        self.sample("01-cold-lobby")
        for game, stage, ready, back, back_count in [
            ("数独", "02-sudoku", ("基础九宫", "选择难度"), "03-sudoku-back", 2),
            ("飞机大战", "04-aircraft", ("普通模式", "历史成绩", "经典模式", "经典无尽"), "05-aircraft-back", 2),
            ("飞花令", "06-poetry", ("单字令", "双字令", "开始练习"), "07-poetry-back", 1),
            ("飞花令", "08-poetry-reenter", ("单字令", "双字令", "开始练习"), "09-poetry2-back", 1),
        ]:
            self.enter(game, stage, ready)
            self.sample(stage)
            for _ in range(back_count):
                self.shell("input", "keyevent", 4)
                time.sleep(.32)
            self.lobby(back)
            self.sample(back)
        time.sleep(12)
        self.lobby("10-settled-lobby")
        self.sample("10-settled-lobby")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--adb-port", type=int, default=5037)
    parser.add_argument("--output", type=Path, required=True, help="New or empty result directory.")
    parser.add_argument("--ocr", type=Path, help="Precompiled screen text recognizer.")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    if any(args.output.iterdir()):
        parser.error("Choose an empty output directory so evidence from two APKs cannot be mixed.")
    with tempfile.TemporaryDirectory() as temp:
        ocr = args.ocr
        if not ocr:
            ocr = Path(temp) / "screen-text"
            subprocess.run(["swiftc", str(Path(__file__).with_name("android-screen-text.swift")), "-o", ocr], check=True)
        MemoryRoute(args, ocr).run()


if __name__ == "__main__":
    main()
