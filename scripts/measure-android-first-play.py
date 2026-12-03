#!/usr/bin/env python3
"""Measure process-cold navigation on a named Android device. Preserve existing game saves."""
import argparse
from collections import Counter
import datetime
import json
import math
import re
import statistics
import subprocess
import tempfile
import time
from pathlib import Path

from android_game_foreground import require_game_foreground

from PIL import Image

PACKAGE = "com.duanyao.xanaduyonder"
LAUNCHER = PACKAGE + "/.XanaduLauncherActivity"
GAMES = {"sudoku": "数独", "cut": "割绳子"}
START_LEVEL = ("开始·第", "继续·第", "重玩·第")
LOBBY_NEIGHBORS = ("推箱子", "军棋", "国际象棋", "跳一跳", "欢乐球球", "贪吃蛇", "割绳子",
                    "扫雷", "祖玛", "飞机大战", "飞花令", "数独", "连连看", "成语接龙", "只有一道门")


def normalize(text):
    return re.sub(r"[\s·•・.。]", "", text.lower()).replace("／", "/").replace("：", ":")


def find(rows, words, exact=False):
    for row in rows:
        value = normalize(row["text"])
        if any(value == normalize(word) if exact else normalize(word) in value for word in words):
            return row
    return None


def grid_page(rows):
    # Vision occasionally reads "2 / 10" as "21 10". Multiple visible level
    # numbers independently identify the displayed group of 50.
    levels = {int(row["text"]) for row in rows if re.fullmatch(r"[1-9]\d{0,2}", row["text"])}
    counts = Counter((level - 1) // 50 + 1 for level in levels if level <= 500)
    if counts:
        page, matches = counts.most_common(1)[0]
        if matches >= 8:
            return page
    return None


class Device:
    def __init__(self, args, ocr):
        self.adb = ["adb", "-P", str(args.adb_port), "-s", args.serial]
        self.ocr = ocr
        self.output = args.output
        self.folder = args.output
        self.width = self.height = 0

    def run(self, *args):
        command = [*self.adb, *map(str, args)]
        result = subprocess.run(command, capture_output=True, timeout=45)
        if result.returncode != 0:
            reason = result.stderr.decode(errors="replace")
            if "not found" in reason or "device offline" in reason or "no devices/emulators found" in reason:
                # The named transport was absent, so this command was never dispatched.
                subprocess.run([*self.adb, "wait-for-device"], check=True, timeout=35)
                if args[:2] in (("shell", "input"), ("exec-out", "screencap")):
                    require_game_foreground(self.shell, PACKAGE)
                return subprocess.check_output(command, timeout=45)
            raise RuntimeError(f"ADB failed ({result.returncode}): {reason.strip()}")
        return result.stdout

    def shell(self, *args):
        if args and args[0] == "input":
            require_game_foreground(self.shell, PACKAGE)
        return self.run("shell", *args).decode().strip()

    def tap(self, row):
        self.shell("input", "tap", row["x"], row["y"])

    def screen(self, name):
        require_game_foreground(self.shell, PACKAGE)
        path = self.folder / (name + ".png")
        data = self.run("exec-out", "screencap", "-p")
        # Record acquisition before decoding and recognizing this frame on the host.
        captured = time.monotonic()
        require_game_foreground(self.shell, PACKAGE)
        path.write_bytes(data)
        with Image.open(path) as image:
            self.width, self.height = image.size
        rows = json.loads(subprocess.check_output([self.ocr, path], timeout=90))
        return rows, captured

    def wait_text(self, name, words, exact=False):
        return self.wait_state(name, lambda rows: find(rows, words, exact), words)

    def wait_state(self, name, match, expected):
        deadline = time.monotonic() + 90
        while time.monotonic() < deadline:
            rows, captured = self.screen(name)
            value = match(rows)
            if value:
                return value, captured, rows
        raise RuntimeError(f"{name}: expected {expected}, last capture contained {rows}")

    def lobby(self, game):
        self.shell("am", "force-stop", PACKAGE)
        start_epoch = int(self.shell("date", "+%s%3N")) / 1000
        # OEM buffers can rotate before the splash ends. Keep both timestamps from
        # the same launch even if a later logcat snapshot no longer contains START.
        destination = self.folder / "lobby-logcat.txt"
        with destination.open("wb") as stream:
            listener = subprocess.Popen([*self.adb, "logcat", "-b", "all", "-T", f"{start_epoch:.3f}",
                                         "-v", "epoch", "-s", "Unity:I", "ActivityTaskManager:I"], stdout=stream)
            try:
                self.shell("am", "start", "-n", LAUNCHER)
                deadline = time.monotonic() + 45
                while time.monotonic() < deadline:
                    logs = destination.read_text(errors="replace")
                    starts = re.findall(r"([\d.]+)\s+\d+\s+\d+ I ActivityTaskManager: START [^\n]*\.XanaduLauncherActivity", logs)
                    ready = re.findall(r"([\d.]+)\s+\d+\s+\d+ I Unity\s*: XanaduYonder splash dismissed", logs)
                    if starts and ready and start_epoch <= float(starts[-1]) <= float(ready[-1]):
                        cold_ms = round((float(ready[-1]) - float(starts[-1])) * 1000)
                        break
                    time.sleep(.1)
                else:
                    raise RuntimeError(f"Missing system launch or Unity lobby-ready timestamp in {destination}")
            finally:
                listener.terminate()
                listener.wait(timeout=10)
                lines = destination.read_text(errors="replace").splitlines()
                markers = [line for line in lines if "XanaduYonder splash dismissed" in line or
                           ("ActivityTaskManager: START" in line and ".XanaduLauncherActivity" in line)]
                destination.write_text("\n".join(markers) + "\n")
        previous = None
        for _ in range(32):
            rows, _ = self.screen("lobby-card")
            card = find([r for r in rows if self.height * .10 < r["y"] < self.height * .94], [GAMES[game]])
            if card:
                if previous and abs(previous["y"] - card["y"]) <= 3 and abs(previous["x"] - card["x"]) <= 3:
                    return cold_ms, card
                previous = card
                continue
            previous = None
            self.shell("input", "swipe", self.width // 2, self.height * 8 // 10,
                       self.width // 2, self.height * 4 // 10, 500)
            time.sleep(.65)
        raise RuntimeError("Lobby card was not found: " + GAMES[game])

    def sample(self, game, ordinal):
        self.folder = self.output / f"{game}-{ordinal:02d}"
        self.folder.mkdir()
        cold_ms, card = self.lobby(game)
        marker = START_LEVEL if game == "sudoku" else ("Play",)
        name = "selector" if game == "sudoku" else "menu"
        start = time.monotonic()
        self.tap(card)
        deadline = start + 90
        retries = 0
        while time.monotonic() < deadline:
            rows, first = self.screen(name)
            entry = find(rows, marker, exact=game == "cut")
            if entry:
                break
            # A moving lobby may consume the first tap to stop inertia. Retry
            # only when the frame still contains the target and another lobby card.
            cards = [row for row in rows if self.height * .10 < row["y"] < self.height * .94]
            still_card = find(cards, [GAMES[game]])
            neighbors = [word for word in LOBBY_NEIGHBORS if word != GAMES[game]]
            other_card = find([row for row in cards if row is not still_card], neighbors)
            if retries < 2 and first - start > 4 and still_card and other_card:
                retries += 1
                start = time.monotonic()
                self.tap(still_card)
        else:
            raise RuntimeError(f"{name}: failed to enter {GAMES[game]}: {rows}")
        if game == "sudoku":
            width = self.width
            number = grid_page(rows)
            indicator = max((row for row in rows if self.height * .78 < row["y"]
                              and abs(row["x"] - width / 2) < width * .05
                              and re.fullmatch(r"[0-9 /／|Il]+", row["text"])), key=lambda row: row["y"], default=None)
            if not number or not indicator:
                raise RuntimeError(f"Cannot locate Sudoku pagination: {rows}")
            direction = -1 if number == 10 else 1
            # Page arrows come from the same 720-wide design frame as the indicator.
            offset = round(113 * min(width / 720, self.height / 1320)) * direction
            press = time.monotonic()
            self.tap({"x": indicator["x"] + offset, "y": indicator["y"]})
            _, activated, _ = self.wait_state("page-turn",
                lambda current: grid_page(current) == number + direction, f"page {number + direction}")
            self.tap({"x": indicator["x"] - offset, "y": indicator["y"]})
            self.wait_state("restored-page", lambda current: grid_page(current) == number, f"page {number}")
            # Open the progress-aware Start/Continue button, then the pause menu. Neither enters a digit.
            entry, _, _ = self.wait_text("board-entry", START_LEVEL)
            board_start = time.monotonic()
            self.tap(entry)
            _, board_frame, board = self.wait_text("board", ["错误", "剩余"])
            pause = find(board, ["暂停"])
            if not pause:
                # The board's compact pause icon is in the right-hand score row beside the timer.
                from_time = next((r for r in board if re.fullmatch(r"\d+:\d{2}", normalize(r["text"]))), None)
                if not from_time:
                    raise RuntimeError(f"Cannot locate board timer: {board}")
                pause = {"x": round(self.width * .90), "y":from_time["y"]}
            self.tap(pause)
            _, board_response, _ = self.wait_text("board-paused", ["继续游戏", "继续对局", "已暂停", "计时已停止"])
            extra = {
                "first_board_frame_ms": ms(board_start, board_frame),
                "first_board_action_confirmed_ms": ms(board_start, board_response),
            }
        else:
            press = time.monotonic()
            self.tap(entry)
            def playing(current):
                if find(current, ["Play"], exact=True):
                    return False
                tutorial = find(current, ["slide your finger", "to cut the rope", "deliver candy", "to Om Nom"])
                return tutorial or any(re.fullmatch(r"level\d+(?:[-–]\d+)?", normalize(row["text"])) for row in current)
            _, activated, _ = self.wait_state("gameplay", playing, "first level or tutorial")
            extra = {}
        return {
            "game": game, "run": ordinal, "lobby_cold_ms": cold_ms,
            "first_frame_ms": ms(start, first),
            "action_response_ms": ms(press, activated),
            "entry_to_confirmed_action_ms": ms(start, activated),
            **extra,
        }


def ms(start, finish):
    return round((finish - start) * 1000)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--adb-port", type=int, default=5037)
    parser.add_argument("--games", nargs="+", choices=list(GAMES), default=list(GAMES))
    parser.add_argument("--runs", type=int, default=5)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--ocr", type=Path, help="Precompiled android-screen-text executable")
    args = parser.parse_args()
    if args.runs < 1 or args.output.exists():
        parser.error("Supply a positive run count and a fresh output directory")
    args.output.mkdir(parents=True)
    with tempfile.TemporaryDirectory() as folder:
        ocr = args.ocr or Path(folder) / "android-screen-text"
        if not args.ocr:
            source = Path(__file__).with_name("android-screen-text.swift")
            subprocess.run(["xcrun", "swiftc", "-O", source, "-o", ocr], check=True)
        device = Device(args, ocr)
        installed_path = device.shell("pm", "path", PACKAGE).splitlines()[0].removeprefix("package:")
        metadata = {
            "serial": args.serial,
            "model": device.shell("getprop", "ro.product.model"),
            "apk_sha256": device.shell("sha256sum", installed_path).split()[0],
            "created": datetime.datetime.now().astimezone().isoformat(),
            "screen_size": device.shell("wm", "size"),
            "font_scale": device.shell("settings", "get", "system", "font_scale"),
        }
        rows = []
        try:
            for number in range(1, args.runs + 1):
                for game in args.games:
                    if rows:
                        require_game_foreground(device.shell, PACKAGE)
                    row = device.sample(game, number)
                    rows.append(row)
                    (args.output / "samples.json").write_text(json.dumps({**metadata, "samples": rows}, indent=2) + "\n")
                    print(row, flush=True)
        finally:
            device.shell("am", "force-stop", PACKAGE)

        summary = {}
        for game in args.games:
            samples = [row for row in rows if row["game"] == game]
            metrics = {}
            for key in samples[0]:
                if key.endswith("_ms"):
                    values = sorted(row[key] for row in samples)
                    metrics[key] = {"median": statistics.median(values), "p95": values[math.ceil(.95 * len(values)) - 1]}
            summary[game] = metrics
        (args.output / "summary.json").write_text(json.dumps({**metadata, "statistics": summary}, indent=2) + "\n")


if __name__ == "__main__":
    main()
