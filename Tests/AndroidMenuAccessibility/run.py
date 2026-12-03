#!/usr/bin/env python3
"""Build a spoken-feedback service and exercise an installed candidate in an isolated emulator."""
import argparse
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
import zipfile
import uuid

from PIL import Image

HERE = Path(__file__).resolve().parent
PACKAGE = "net.xanadu.menureader"
SERVICE = PACKAGE + "/.Reader"


def run(*command, timeout=None):
    return subprocess.check_output(list(map(str, command)), text=True, timeout=timeout).strip()


def latest(directory, pattern):
    matches = [(tuple(map(int, m.groups())), p) for p in directory.iterdir() if (m := re.fullmatch(pattern, p.name))]
    return max(matches)[1]


def build(apk, sdk):
    platform = latest(sdk / "platforms", r"android-(\d+)") / "android.jar"
    tools = latest(sdk / "build-tools", r"(\d+)\.(\d+)\.(\d+)")
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        classes, dex = tmp / "classes", tmp / "dex"
        classes.mkdir()
        dex.mkdir()
        run(tools / "aapt2", "compile", "--dir", HERE / "res", "-o", tmp / "res.zip")
        run(tools / "aapt2", "link", "-o", tmp / "unsigned.apk", "--manifest", HERE / "AndroidManifest.xml",
            "-I", platform, tmp / "res.zip")
        run("javac", "-source", "8", "-target", "8", "-Xlint:-options", "-encoding", "UTF-8", "-cp", platform,
            "-d", classes, HERE / "Reader.java", HERE / "ToolbarReader.java", HERE / "InputProbe.java")
        run("jar", "cf", tmp / "reader.jar", "-C", classes, ".")
        run(tools / "d8", "--lib", platform, "--min-api", "26", "--output", dex, tmp / "reader.jar")
        with zipfile.ZipFile(tmp / "unsigned.apk", "a") as archive:
            archive.write(dex / "classes.dex", "classes.dex")
        run(tools / "zipalign", "-f", "-p", "4", tmp / "unsigned.apk", tmp / "aligned.apk")
        run("keytool", "-genkeypair", "-noprompt", "-alias", "reader", "-keystore", tmp / "reader.p12",
            "-storepass", "validation", "-keyalg", "RSA", "-validity", "2", "-dname", "CN=Menu reader validation")
        run(tools / "apksigner", "sign", "--ks", tmp / "reader.p12", "--ks-pass", "pass:validation",
            "--out", apk, tmp / "aligned.apk")


def verify(adb, serial, apk, folder, font_scale=None):
    if not re.fullmatch(r"(?:emulator-\d+|127\.0\.0\.1:\d+)", serial):
        raise ValueError("Provide a disposable emulator serial")
    def device(*args):
        return run(adb, "-s", serial, *args, timeout=20)
    def settings(action, name, *values):
        return device("shell", "settings", action, "secure", name, *values)
    if device("shell", "getprop", "ro.kernel.qemu") != "1" or device("shell", "pm", "list", "packages", PACKAGE):
        raise ValueError("Use a clean emulator without the test service installed")
    keys = ["enabled_accessibility_services", "accessibility_enabled"]
    old = {key: settings("get", key) for key in keys}
    previous_font_scale = device("shell", "settings", "get", "system", "font_scale")
    stamp = device("shell", "date", "'+%m-%d %H:%M:%S.000'")
    screen = folder / "settings.png"
    screen.unlink(missing_ok=True)
    service_session = None
    capture_id = uuid.uuid4().hex
    sound_status = "unchanged; screen capture was never acknowledged"
    log_file = folder / "android-reader.log"
    log_file.write_text("")
    def reader_log():
        return device("logcat", "-d", "-T", stamp, "-s", "MenuReaderQA:I")
    def broadcast(action, *extra):
        device("shell", "am", "broadcast", "--receiver-foreground", "-a", PACKAGE + "." + action,
               "-p", PACKAGE, "--es", "session", service_session, *extra)
    try:
        device("install", apk)
        if font_scale is not None and font_scale != previous_font_scale:
            device("shell", "settings", "put", "system", "font_scale", font_scale)
            time.sleep(2)
        applied = device("shell", "settings", "get", "system", "font_scale")
        if font_scale is not None and applied != font_scale:
            raise RuntimeError("The emulator did not apply the requested system font scale")
        services = [entry for entry in old[keys[0]].split(":") if entry and entry != "null"]
        settings("put", keys[0], ":".join([*services, SERVICE]))
        settings("put", keys[1], "1")
        deadline = time.monotonic() + 85
        while time.monotonic() < deadline:
            log = reader_log()
            announced = re.findall(r"SCREEN_READY ([0-9a-f-]{36}) checked=(true|false)", log)
            if announced and announced[-1][0] != service_session:
                service_session, original_checked = announced[-1]
                data = subprocess.check_output([adb, "-s", serial, "exec-out", "screencap", "-p"], timeout=15)
                with Image.open(io.BytesIO(data)) as image:
                    if image.format != "PNG":
                        raise RuntimeError("The emulator did not produce a PNG of the settings sheet")
                    image.load()
                screen.write_bytes(data)
                sound_status = "unverified"
                broadcast("CAPTURED", "--es", "capture", capture_id)
            if service_session and f"ALL_PASS {service_session} {capture_id} checked={original_checked}" in log:
                if not screen.is_file():
                    raise RuntimeError("The current settings screenshot is missing")
                log_file.write_text(log + "\n")
                sound_status = "verified checked=" + original_checked
                return
            if "FAIL step=" in log:
                break
            time.sleep(.3)
        raise RuntimeError("System accessibility check failed. See " + str(log_file))
    except BaseException:
        if sound_status == "unverified":
            try:
                broadcast("RESTORE")
                deadline = time.monotonic() + 10
                while time.monotonic() < deadline:
                    if f"RESTORED {service_session} checked={original_checked}" in reader_log():
                        sound_status = "verified after failure checked=" + original_checked
                        break
                    time.sleep(.3)
            except Exception as error:
                print("Could not contact the reader for sound recovery:", error)
        try:
            log_file.write_text(reader_log() + "\n")
        except Exception as error:
            print("Could not save the reader failure log:", error, file=sys.stderr)
        print("Game sound after failed check:", sound_status)
        raise
    finally:
        original_failure = sys.exc_info()[1]
        errors = []
        def attempt(description, operation):
            try:
                return operation()
            except Exception as error:
                errors.append(description + ": " + str(error))
                return None

        for key, value in old.items():
            if value == "null":
                attempt("delete " + key, lambda: settings("delete", key))
            else:
                attempt("restore " + key, lambda: settings("put", key, value))
        attempt("uninstall test service", lambda: device("uninstall", PACKAGE))
        if font_scale is not None and font_scale != previous_font_scale:
            if previous_font_scale == "null":
                attempt("remove font scale override", lambda: device("shell", "settings", "delete", "system", "font_scale"))
            else:
                attempt("restore font scale", lambda: device("shell", "settings", "put", "system", "font_scale", previous_font_scale))

        restored = attempt("read restored font scale", lambda: device("shell", "settings", "get", "system", "font_scale"))
        restored_services = {key: attempt("read restored " + key, lambda: settings("get", key)) for key in keys}
        installed = attempt("check test service uninstall", lambda: device("shell", "pm", "list", "packages", PACKAGE))
        if restored != previous_font_scale or restored_services != old or installed != "":
            errors.append("Original settings or test-service removal could not be verified")
        state = {"originalFontScale": previous_font_scale, "requestedFontScale": font_scale,
                 "restoredFontScale": restored, "servicesAfter": restored_services,
                 "testServiceAfter": installed, "cleanupErrors": errors}
        attempt("save app sound evidence", lambda: (folder / "game-sound.json").write_text(
            json.dumps({"restoration": sound_status}, indent=2) + "\n"))
        attempt("save system restoration evidence", lambda: (folder / "restored-settings.json").write_text(
            json.dumps(state, indent=2) + "\n"))
        if errors:
            message = "Restoration or its evidence is incomplete: " + " | ".join(errors)
            print(message, file=sys.stderr)
            if original_failure is None:
                raise RuntimeError(message)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--serial", help="build and verify against this emulator's foreground game lobby")
    parser.add_argument("--font-scale", choices=("1.0", "1.6"), help="exercise and then restore this actual Android system text size")
    args = parser.parse_args()
    if args.font_scale and not args.serial:
        parser.error("--font-scale requires --serial")
    args.output.mkdir(parents=True, exist_ok=True)
    adb = shutil.which("adb")
    sdk = Path(os.environ.get("ANDROID_SDK_ROOT") or os.environ.get("ANDROID_HOME") or Path(adb).resolve().parents[1])
    apk = args.output / "menu-reader-service.apk"
    build(apk, sdk)
    if args.serial:
        verify(adb, args.serial, apk, args.output, args.font_scale)
    print("Android system accessibility " + ("passed" if args.serial else "service built") + " in " + str(args.output))
