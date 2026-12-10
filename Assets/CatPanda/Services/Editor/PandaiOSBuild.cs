#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace CatPanda.Editor
{
    public static class PandaiOSBuild
    {
        // MAX writes AppLovin-Settings.plist at int.MaxValue - 10.
        [PostProcessBuild(int.MaxValue - 1)]
        public static void Configure(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var settings = Resources.Load<LabServiceSettings>("CatPanda/ServiceSettings");
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSUserTrackingUsageDescription", settings && !string.IsNullOrWhiteSpace(settings.iosTrackingUsageDescription)
                ? settings.iosTrackingUsageDescription : "Your permission helps measure ad performance.");
            // The native SDKs initialize before Unity can apply the saved choices.
            foreach (var key in new[] { "FIREBASE_ANALYTICS_COLLECTION_ENABLED", "FirebaseCrashlyticsCollectionEnabled",
                "GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE", "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_STORAGE",
                "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_USER_DATA", "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS" })
                plist.root.SetBoolean(key, false);
            plist.WriteToFile(plistPath);
            string maxPath = Path.Combine(path, "AppLovin-Settings.plist");
            if (File.Exists(maxPath))
            {
                var max = new PlistDocument(); max.ReadFromFile(maxPath);
                var consent = max.root.values.TryGetValue("ConsentFlowInfo", out var value) && value is PlistElementDict dictionary
                    ? dictionary : max.root.CreateDict("ConsentFlowInfo");
                consent.SetBoolean("ConsentFlowEnabled", false);
                max.WriteToFile(maxPath);
            }
            string projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject(); project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "AppTrackingTransparency.framework", true);
            project.WriteToFile(projectPath);
        }
    }
}
#endif
