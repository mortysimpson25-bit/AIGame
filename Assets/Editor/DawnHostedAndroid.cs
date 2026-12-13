// Opt-in staging source only. Unity Build Automation invokes this once on a disposable clone.
// Never call BuildPipeline.BuildPlayer from a pre-export hook. Signing is handled by UBA.
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieRoad;

public static class DawnHostedAndroid
{
    const string Package = "com.afterlight.shoreline.qa";
    const string Scene = "Assets/Scenes/edited.unity";
    const string Icon = "Assets/ZombieRoad/Icons/app_icon.png";

    static bool HasSymbol(string name)
    {
        // A dashboard symbol may be present in the target settings after Editor compilation.
#if UNITY_CLOUD_BUILD
        if (name == "UNITY_CLOUD_BUILD") return true;
#endif
#if DAWN_DEVICE_VERIFICATION
        if (name == "DAWN_DEVICE_VERIFICATION") return true;
#endif
        string symbols = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android) ?? "";
        foreach (string entry in symbols.Split(';', ',', ' '))
            if (string.Equals(entry, name, StringComparison.Ordinal)) return true;
        return false;
    }

    public static void PreExport()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android ||
            Application.unityVersion != "6000.0.60f1")
            throw new BuildFailedException("Dawn requires Android on Unity 6000.0.60f1.");
        if (!HasSymbol("UNITY_CLOUD_BUILD") || !HasSymbol("DAWN_DEVICE_VERIFICATION"))
            throw new BuildFailedException("Use a dedicated UBA configuration with DAWN_DEVICE_VERIFICATION.");

        PlaytestBuild.Validate();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        PlayerSettings.productName = DawnIdentity.Title;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, Package);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown,
            new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(Icon) }, IconKind.Any);

        EditorUserBuildSettings.development = true;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.Android.buildApkPerCpuArchitecture = false;
        PlayerSettings.Android.splitApplicationBinary = false;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64 | AndroidArchitecture.ARM64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

        // Do not touch the keystore. Select the auto-generated debug credential in UBA.
        Debug.Log("DAWN UBA CONFIGURED: QA APK, IL2CPP x86_64+arm64, GLES3, portrait; " + Package);
    }
}
