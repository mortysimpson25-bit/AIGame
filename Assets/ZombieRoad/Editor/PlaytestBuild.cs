using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZombieRoad
{
    // Separate, non-production packages. Never invoke the existing release/signing scripts here.
    public static class PlaytestBuild
    {
        const string Scene = "Assets/Scenes/edited.unity";
        const string Icon = "Assets/ZombieRoad/Icons/app_icon.png";
        const string Package = "com.afterlight.shoreline.qa";
        const string Verification = "DAWN_DEVICE_VERIFICATION";

        [MenuItem("ZombieRoad/QA/Preflight")]
        public static void Validate()
        {
            CampaignBalanceCheck.Validate();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null)
                throw new BuildFailedException("Missing playtest scene: " + Scene);
            var identity = Resources.Load<DawnIdentity>("DawnIdentity");
            if (identity == null || identity.portrait == null ||
                identity.portrait != AssetDatabase.LoadAssetAtPath<Texture2D>(Icon))
                throw new BuildFailedException("Home portrait and app icon must refer to the same texture.");
            if (identity.portrait.width < 1024 || identity.portrait.width != identity.portrait.height)
                throw new BuildFailedException("A square icon of at least 1024 pixels is required.");
            if (Resources.Load<Font>("DawnInterface") == null)
                throw new BuildFailedException("Missing Chinese interface font.");
            foreach (var title in Enum.GetNames(typeof(Score))) CheckAudio(title, 10);
            foreach (var title in Enum.GetNames(typeof(Cue))) CheckAudio(title, .04f);
            foreach (var actor in new[] { "soldier_base", "zombie_normal", "zombie_runner", "zombie_tank", "zombie_boss" })
            {
                string path = "Models/" + (actor == "soldier_base" ? "" : "Chars/") + actor;
                if (Resources.Load<GameObject>(path) == null)
                    throw new BuildFailedException("Missing actor: " + path);
            }
            Debug.Log("DAWN PREFLIGHT PASS: campaign, portrait, font, audio, models.");
        }

        static void CheckAudio(string title, float min)
        {
            var clip = Resources.Load<AudioClip>("Afterlight/" + title);
            if (clip == null || clip.length < min) throw new BuildFailedException("Missing or short cue: " + title);
        }

        [MenuItem("ZombieRoad/QA/Export iOS Simulator project")]
        public static void IOSSimulator() => Export(BuildTarget.iOS, "Builds/Playtest/iOS");

        [MenuItem("ZombieRoad/QA/Build Android emulator APK")]
        public static void AndroidEmulator() => Export(BuildTarget.Android, "Builds/Playtest/Dawn-x86_64.apk");

        static void Export(BuildTarget target, string output)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new BuildFailedException("Switch to " + target + " before exporting. In batch mode add -buildTarget " + target);
            bool ios = target == BuildTarget.iOS;
            if (ios && Application.platform != RuntimePlatform.OSXEditor)
                throw new BuildFailedException("This simulator export requires Unity on macOS with iOS Build Support.");
            if (File.Exists(output) || Directory.Exists(output))
                throw new BuildFailedException("Output exists; move it aside before a new run: " + output);
            Validate();
            Directory.CreateDirectory("Builds/Playtest");
            var named = ios ? NamedBuildTarget.iOS : NamedBuildTarget.Android;
            var product = PlayerSettings.productName;
            var identifier = PlayerSettings.GetApplicationIdentifier(named);
            var backend = PlayerSettings.GetScriptingBackend(named);
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            var orientation = PlayerSettings.defaultInterfaceOrientation;
            var sdk = ios ? PlayerSettings.iOS.sdkVersion : default;
            var device = ios ? PlayerSettings.iOS.targetDevice : default;
            var simulator = ios ? PlayerSettings.iOS.simulatorSdkArchitecture : default;
            var arch = ios ? default : PlayerSettings.Android.targetArchitectures;
            bool customKey = !ios && PlayerSettings.Android.useCustomKeystore;
            bool bundle = !ios && EditorUserBuildSettings.buildAppBundle;
            try
            {
                PlayerSettings.productName = DawnIdentity.Title;
                PlayerSettings.SetApplicationIdentifier(named, Package);
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(Icon) }, IconKind.Any);
                if (ios)
                {
                    PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
                    PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.Universal;
                    PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
                }
                else
                {
                    EditorUserBuildSettings.buildAppBundle = false;
                    PlayerSettings.Android.useCustomKeystore = false;
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64;
                }
                var options = new BuildPlayerOptions {
                    scenes = new[] { Scene }, target = target,
                    locationPathName = output, options = BuildOptions.Development,
                    extraScriptingDefines = new[] { Verification }
                };
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("DAWN QA export failed: " + report.summary.result);
                Debug.Log("DAWN QA EXPORT PASS " + target + " " + output);
            }
            finally
            {
                if (ios)
                {
                    PlayerSettings.iOS.sdkVersion = sdk;
                    PlayerSettings.iOS.simulatorSdkArchitecture = simulator;
                    PlayerSettings.iOS.targetDevice = device;
                }
                else
                {
                    EditorUserBuildSettings.buildAppBundle = bundle;
                    PlayerSettings.Android.useCustomKeystore = customKey;
                    PlayerSettings.Android.targetArchitectures = arch;
                }
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, icons, IconKind.Any);
                PlayerSettings.defaultInterfaceOrientation = orientation;
                PlayerSettings.SetScriptingBackend(named, backend);
                PlayerSettings.SetApplicationIdentifier(named, identifier);
                PlayerSettings.productName = product;
            }
        }
    }
}
