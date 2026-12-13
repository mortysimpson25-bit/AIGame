#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace ZombieRoad
{
    static class IPhoneSceneManifest
    {
        [PostProcessBuild(100)]
        static void Configure(BuildTarget target, string output)
        {
            if (target != BuildTarget.iOS) return;
            var path = Path.Combine(output, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(path);
            var manifest = plist.root.CreateDict("UIApplicationSceneManifest");
            manifest.SetBoolean("UIApplicationSupportsMultipleScenes", false);
            var roles = manifest.CreateDict("UISceneConfigurations");
            var scene = roles.CreateArray("UIWindowSceneSessionRoleApplication").AddDict();
            scene.SetString("UISceneConfigurationName", "Dawn");
            scene.SetString("UISceneDelegateClassName", "DawnSceneDelegate");
            plist.WriteToFile(path);
        }
    }
}
#endif
