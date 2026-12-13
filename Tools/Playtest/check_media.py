#!/usr/bin/env python3
"""Regenerate the static Chinese UI subset or audit tracked media. Never downloads assets.
Usage: python Tools/Playtest/check_media.py [--subset /path/to/NotoSansSC-variable.ttf]
Requires fonttools, numpy, ffmpeg. OFL notice is included under Assets/StreamingAssets.
"""
import argparse
import hashlib
from pathlib import Path
import re
import struct
import subprocess
import numpy as np
from fontTools.ttLib import TTFont

ROOT = Path("Assets/ZombieRoad")
RES = ROOT / "Resources"
FONT = RES / "DawnInterface.ttf"
SOURCE_SHA = "a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da"
SOURCES = list((ROOT / "Scripts").glob("*.cs"))


def require(value, message):
    if not value:
        raise ValueError(message)


def alphabet():
    chars = {chr(code) for code in range(32, 127)}
    for path in SOURCES:
        for match in re.finditer(r'"([^"\\\n]|\\.)*"', path.read_text(encoding="utf-8-sig")):
            chars.update(c for c in match.group() if ord(c) > 126 and not c.isspace())
    return chars


def subset(source, chars):
    from fontTools import subset as ft
    from fontTools.varLib.instancer import instantiateVariableFont
    require(hashlib.sha256(source.read_bytes()).hexdigest() == SOURCE_SHA, "Unrecognised Noto Sans SC source")
    font = TTFont(source, recalcTimestamp=False)
    options = ft.Options()
    options.layout_features = ["kern", "liga", "locl"]
    options.name_IDs += [13, 14]
    options.recalc_timestamp = False
    shrink = ft.Subsetter(options=options)
    shrink.populate(unicodes=[ord(c) for c in chars])
    shrink.subset(font)
    instantiateVariableFont(font, {"wght": 550}, inplace=True, optimize=True)
    font.recalcTimestamp = False
    # The upstream variable default is named Thin, but this static subset is a custom 550 weight.
    names = {1: "Dawn Shore UI", 2: "Regular", 3: "Dawn Shore UI 1.0", 4: "Dawn Shore UI",
             6: "DawnShoreUI-Regular", 16: "Dawn Shore UI", 17: "Regular"}
    for record in list(font["name"].names):
        if record.nameID in names:
            font["name"].setName(names[record.nameID], record.nameID, record.platformID,
                                 record.platEncID, record.langID)
    require(all(ord(c) in font.getBestCmap() for c in chars), "Incomplete font")
    font.save(FONT)


def check_audio():
    data = (ROOT / "Scripts/DawnAudio.cs").read_text(encoding="utf-8")
    count = 0
    for enum, ext, channels in [("Score", "ogg", 2), ("Cue", "wav", 1)]:
        entries = re.search(r"enum " + enum + r" \{([^}]+)\}", data).group(1)
        for name in (v.strip() for v in entries.split(",")):
            file = RES / "Afterlight" / (name + "." + ext)
            require(file.is_file(), "Missing cue " + name)
            decoded = subprocess.check_output(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(file),
                "-f", "f32le", "-ar", "32000", "-ac", str(channels), "-"])
            arr = np.frombuffer(decoded, dtype="<f4").reshape((-1, channels))
            seconds = len(arr) / 32000
            rms = np.sqrt(np.mean(arr * arr))
            peak = np.max(np.abs(arr))
            jump = np.max(np.abs(arr[0] - arr[-1]))
            require(.015 <= rms <= .30 and .05 < peak < .996, "Clipping or inaudible " + name)
            if channels == 2:
                require(12 < seconds < 55 and jump < .06, "Invalid loop length or seam: " + name)
                require(np.max(np.abs(arr[:, 0] - arr[:, 1])) > .015, "Unexpected mono score: " + name)
            else:
                require(.04 < seconds < 2, "Invalid cue duration: " + name)
            print(f"{name:15} duration={seconds:6.3f}s rms={rms:.4f} peak={peak:.4f} edge={jump:.4f}")
            count += 1
    require(count == 15, "Expected 3 themes and 12 cues")


def check_meta():
    guids = set()
    for meta in Path("Assets").rglob("*.meta"):
        raw = meta.read_text(encoding="utf-8-sig")
        guid = re.search(r"^guid: ([a-f0-9]{32})", raw, re.M)
        require(guid is not None and guid[1] not in guids, "Missing or duplicate GUID: " + str(meta))
        guids.add(guid[1])
    for node in ROOT.rglob("*"):
        if node.suffix != ".meta" and not node.name.startswith("."):
            require(Path(str(node) + ".meta").is_file(), "Missing .meta for " + str(node))
    identity = (RES / "DawnIdentity.asset").read_text(encoding="utf-8")
    for meta in [ROOT / "Scripts/DawnIdentity.cs.meta", ROOT / "Icons/app_icon.png.meta"]:
        key = re.search(r"guid: ([a-f0-9]{32})", meta.read_text())[1]
        require(key in identity, "Broken identity reference: " + str(meta))
    print("Unique Unity GUIDs:", len(guids))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--subset", type=Path)
    args = p.parse_args()
    chars = alphabet()
    if args.subset:
        subset(args.subset, chars)
    face = TTFont(FONT)
    missing = [c for c in chars if ord(c) not in face.getBestCmap()]
    require(not missing, "Missing UI glyphs: " + str(missing))
    require(Path("Assets/StreamingAssets/NotoSansSC-OFL.txt").is_file(), "OFL notice required")
    print("UI glyphs:", len(chars), "missing: 0")
    png = (ROOT / "Icons/app_icon.png").read_bytes()
    require(png[:8] == b"\x89PNG\r\n\x1a\n", "Invalid icon")
    width, height, depth, fmt = struct.unpack(">IIBB", png[16:26])
    require(width == height and width >= 1024 and depth == 8 and fmt == 2, "Use square RGB artwork")
    print("Icon: %dx%d RGB" % (width, height))
    check_meta()
    check_audio()
    print("MEDIA PASS: shared icon, UI glyphs, Unity GUIDs, 3 stereo themes, 12 cues")
