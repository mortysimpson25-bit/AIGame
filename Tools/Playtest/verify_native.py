#!/usr/bin/env python3
"""Install *only* the dedicated QA package into a named, already booted simulator.
Never uploads, creates an emulator, boots a device, or touches production application data.
"""
import argparse
import hashlib
import json
from pathlib import Path
import plistlib
import re
import shutil
import subprocess
import sys
import time
import uuid

PACKAGE = "com.afterlight.shoreline.qa"
ROUTES = ("weak", "best", "resume", "late")
PNG = b"\x89PNG\r\n\x1a\n"


def command(*args, check=True, timeout=60):
    call = subprocess.run(list(map(str, args)), capture_output=True, timeout=timeout)
    if call.returncode and check:
        raise RuntimeError((call.stderr or call.stdout).decode(errors="replace")[:600])
    return call.stdout if call.returncode == 0 else None


def sha256_file(source):
    h = hashlib.sha256()
    with source.open("rb") as handle:
        while True:
            part = handle.read(1024 * 1024)
            if not part:
                return h.hexdigest()
            h.update(part)


class IOS:
    def __init__(self, args):
        self.device = args.device
        app = args.app.resolve()
        info = plistlib.loads((app / "Info.plist").read_bytes())
        if info.get("CFBundleIdentifier") != PACKAGE or "iPhoneSimulator" not in info.get("CFBundleSupportedPlatforms", []):
            raise ValueError("Select the QA .app built for iPhoneSimulator, not an iPhoneOS IPA.")
        devices = json.loads(command("xcrun", "simctl", "list", "devices", "booted", "-j"))["devices"]
        available = [d["udid"] for name, group in devices.items() if "iOS" in name for d in group if d["state"] == "Booted"]
        if self.device not in available:
            raise ValueError("Choose one explicit booted iOS Simulator UDID.")
        self.digest = sha256_file(app / info["CFBundleExecutable"])
        command("xcrun", "simctl", "install", self.device, app, timeout=180)

    def start(self, route, run):
        import os
        env = os.environ.copy()
        env.update(SIMCTL_CHILD_DAWN_PLAYTHROUGH="1", SIMCTL_CHILD_DAWN_TEST_ROUTE=route, SIMCTL_CHILD_DAWN_RUN=run)
        subprocess.run(["xcrun", "simctl", "launch", "--terminate-running-process", self.device, PACKAGE],
                       env=env, check=True, timeout=45)
        root = command("xcrun", "simctl", "get_app_container", self.device, PACKAGE, "data")
        self.folder = Path(root.decode().strip()) / "Documents" / "DawnProof" / run

    def get(self, name):
        file = self.folder / name
        return file.read_bytes() if file.is_file() else None


class Android:
    def adb(self, *args, **kwargs):
        return command("adb", "-s", self.device, *args, **kwargs)

    def __init__(self, args):
        self.device = args.device
        if not re.fullmatch(r"[a-zA-Z0-9:._-]+", self.device):
            raise ValueError("Expected an adb simulator serial.")
        if self.adb("shell", "getprop", "ro.kernel.qemu").strip() != b"1":
            raise ValueError("Refusing non-emulator Android device.")
        if b"x86_64" not in self.adb("shell", "getprop", "ro.product.cpu.abilist"):
            raise ValueError("This build needs an x86_64 Android AVD.")
        if shutil.which("apkanalyzer"):
            package = command("apkanalyzer", "manifest", "application-id", args.app).decode().strip()
        else:
            badging = command("aapt", "dump", "badging", args.app).decode()
            match = re.search(r"package: name='([^']+)'", badging)
            package = match[1] if match else ""
        if package != PACKAGE:
            raise ValueError("Refusing to install anything except the Dawn QA package.")
        self.digest = sha256_file(args.app)
        if b"Success" not in self.adb("install", "-r", args.app.resolve(), timeout=240):
            raise RuntimeError("adb install did not report success.")
        component = self.adb("shell", "cmd", "package", "resolve-activity", "--brief", PACKAGE).decode().splitlines()[-1]
        if not component.startswith(PACKAGE + "/") or not re.fullmatch(r"[A-Za-z0-9_.$/]+", component):
            raise ValueError("No QA launcher activity")
        self.component = component

    def start(self, route, run):
        self.folder = "/sdcard/Android/data/" + PACKAGE + "/files/DawnProof/" + run
        self.adb("shell", "am", "force-stop", PACKAGE)
        self.adb("shell", "am", "start", "-W", "-n", self.component,
                 "--es", "dawnVerify", "1", "--es", "dawnRoute", route, "--es", "dawnRun", run)

    def get(self, name):
        path = self.folder + "/" + name
        if self.adb("shell", "test", "-f", path, check=False) is not None:
            return self.adb("exec-out", "cat", path, check=False)
        if self.adb("shell", "run-as", PACKAGE, "test", "-f", path, check=False) is not None:
            return self.adb("exec-out", "run-as", PACKAGE, "cat", path, check=False)
        return None


def collect(driver, route, destination):
    run = route + "-" + uuid.uuid4().hex
    destination.mkdir()
    driver.start(route, run)
    deadline = time.monotonic() + 215
    proof = None
    while time.monotonic() < deadline:
        failure = driver.get("failed.txt")
        if failure:
            (destination / "failed.txt").write_bytes(failure)
            raise RuntimeError("Game reported an error. Inspect " + str(destination / "failed.txt"))
        proof = driver.get("proof.txt")
        if proof and ("COMPLETE " + route).encode() in proof:
            break
        time.sleep(1)
    else:
        raise TimeoutError("Missing native proof for " + route + ". Check the device, QA build and launch flags.")
    if ("run=" + run + " route=" + route + " build=").encode() not in proof:
        raise ValueError("Stale or mismatched test record")
    (destination / "proof.txt").write_bytes(proof)
    images = ["home", "management", "map", "briefing", "pause", "lane", "settlement", "next"]
    if route == "resume":
        images = ["resume-map"]
    if route == "best":
        images.append("combat")
    if route in ("late", "best"):
        images += ["supply", "boss"]
    for image in images:
        body = driver.get(image + ".png")
        if not body or not body.startswith(PNG) or b"IEND" not in body[-24:]:
            raise ValueError("Missing or incomplete native capture: " + route + " " + image)
        (destination / (image + ".png")).write_bytes(body)
    print("NATIVE FLOW PASS", route, len(images), "captures", flush=True)
    return {"route": route, "run": run, "captures": len(images)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("platform", choices=["ios", "android"])
    parser.add_argument("device", help="booted Simulator UDID or Android emulator serial")
    parser.add_argument("app", type=Path, help="QA .app folder or x86_64 APK")
    parser.add_argument("out", type=Path, help="a new directory, not an existing run")
    args = parser.parse_args()
    if not args.app.exists() or args.out.exists():
        parser.error("Provide an existing simulator build and a fresh evidence path.")
    args.out.mkdir(parents=True)
    driver = (IOS if args.platform == "ios" else Android)(args)
    results = [collect(driver, route, args.out / route) for route in ROUTES]
    summary = {"platform": args.platform, "package": PACKAGE, "binary_sha256": driver.digest, "automated_routes": results,
               "review": "Pending independent hands-on review. No quality score inferred."}
    (args.out / "summary.json").write_text(json.dumps(summary, indent=2) + "\n")
    print("4 native flows completed. Manual review and scoring are still required.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, RuntimeError, ValueError, subprocess.SubprocessError) as error:
        sys.exit("NATIVE FLOW NOT VERIFIED: " + str(error))
