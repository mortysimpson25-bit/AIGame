#!/usr/bin/env python3
"""Compile game code against a matching Unity distribution. Does not start Unity or build a player.
Usage (from the project root): python Tools/Playtest/compile_refs.py /path/to/Editor/Data
Requires .NET SDK 8+ and a Unity 6000.0.60f1 installation (on macOS pass Unity.app/Contents).
"""
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess, sys

if len(sys.argv) != 2:
    raise SystemExit("Pass Unity's Editor/Data directory as the only argument")
unity = Path(sys.argv[1]).expanduser().resolve()
ugui = unity / "Resources/PackageManager/BuiltInPackages/com.unity.ugui/Runtime/UGUI"
net = unity / "NetStandard"
engine = unity / "Managed/UnityEngine"
sdk = subprocess.check_output(["dotnet", "--list-sdks"], text=True).strip().splitlines()[-1]
sdk_path = Path(sdk.split("[")[-1].split("]")[0]) / sdk.split(" ")[0]
compiler = sdk_path / "Roslyn/bincore/csc.dll"
references = [net / "ref/2.1.0/netstandard.dll"]
references += sorted((net / "compat/2.1.0/shims/netfx").glob("*.dll"))
references += sorted(engine.glob("UnityEngine*.dll"))
defines = ("UNITY_6000_0_OR_NEWER,UNITY_2023_2_OR_NEWER,UNITY_2022_3_OR_NEWER,UNITY_2022_2_OR_NEWER,"
           "UNITY_2021_3_OR_NEWER,UNITY_2021_2_OR_NEWER,UNITY_2020_3_OR_NEWER,UNITY_2019_4_OR_NEWER,"
           "ENABLE_LEGACY_INPUT_MANAGER,ENABLE_INPUT_SYSTEM,PACKAGE_PHYSICS,PACKAGE_PHYSICS2D,"
           "PACKAGE_TILEMAP,PACKAGE_ANIMATION,PACKAGE_UITOOLKIT,PACKAGE_INPUTSYSTEM,NET_STANDARD_2_1")
if not (ugui.is_dir() and compiler.is_file() and (engine / "UnityEngine.CoreModule.dll").is_file()):
    raise SystemExit("Missing Unity UGUI, engine assemblies or .NET SDK.")


def compile_lib(name, sources, extra="", depends=()):
    dll = staging / (name + ".dll")
    refs = ["-r:" + str(ref) for ref in [*references, *depends]]
    args = ["dotnet", str(compiler), "-nologo", "-noconfig", "-nostdlib+", "-langversion:9",
            "-target:library", "-out:" + str(dll), "-define:" + defines + extra]
    subprocess.run([*args, *refs, *map(str, sources)], check=True)
    print("COMPILE PASS", name, len(sources), "sources", flush=True)
    return dll


with TemporaryDirectory(prefix="dawn-compile-") as folder:
    staging = Path(folder)
    ui = compile_lib("UnityEngine.UI", sorted(ugui.rglob("*.cs")))
    game = [p for p in sorted(Path("Assets").rglob("*.cs")) if "Editor" not in p.parts]
    editor = [p for p in sorted(Path("Assets").rglob("*.cs")) if "Editor" in p.parts]
    play = compile_lib("Dawn", game, depends=[ui])
    compile_lib("Dawn.Verify", game, ",DAWN_DEVICE_VERIFICATION,UNITY_ANDROID", [ui])
    compile_lib("Dawn.VerifyIOS", game, ",DAWN_DEVICE_VERIFICATION,UNITY_IOS", [ui])
    compile_lib("Dawn.Editor", editor, ",UNITY_EDITOR,UNITY_EDITOR_LINUX",
                [ui, play, *sorted(engine.glob("UnityEditor*.dll"))])
