using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_ANDROID && CATPANDA_LIVE_SERVICES
using System.Collections.Generic;
using AppLovinMax.ThirdParty.MiniJson;
using UnityEditor.Android;
#endif

namespace CatPanda.Editor
{
    // These packages also read build-time assets before their native SDKs see runtime settings.
    public sealed class PandaMobileBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => int.MinValue + 20;

        public void OnPreprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.Android && target != BuildTarget.iOS) return;
            var settings = Resources.Load<LabServiceSettings>("CatPanda/ServiceSettings");
            if (!settings) return;
            var group = target == BuildTarget.Android ? NamedBuildTarget.Android : NamedBuildTarget.iOS;
            string identifier = target == BuildTarget.Android ? settings.androidPackageName : settings.iosBundleId;
            if (!string.IsNullOrWhiteSpace(identifier) && PlayerSettings.GetApplicationIdentifier(group) != identifier)
                PlayerSettings.SetApplicationIdentifier(group, identifier);

            const string androidSample = "ca-app-pub-3940256099942544~3347511713";
            const string iosSample = "ca-app-pub-3940256099942544~1458002511";
            string androidId = string.IsNullOrWhiteSpace(settings.googleMobileAdsAppId) ? androidSample : settings.googleMobileAdsAppId;
            string iosId = string.IsNullOrWhiteSpace(settings.iosGoogleMobileAdsAppId) ? iosSample : settings.iosGoogleMobileAdsAppId;
            Set("Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset","adMobAndroidAppId",androidId,"adMobIOSAppId",iosId);
            Set("Assets/MaxSdk/Resources/AppLovinSettings.asset","adMobAndroidAppId",androidId,"adMobIosAppId",iosId,"sdkKey",settings.maxSdkKey ?? "");
        }

        static void Set(string path, params string[] pairs)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (!asset) return;
            var serialized = new SerializedObject(asset);
            for (int i = 0; i < pairs.Length; i += 2)
            {
                var field = serialized.FindProperty(pairs[i]);
                if (field != null && field.stringValue != pairs[i + 1]) field.stringValue = pairs[i + 1];
            }
            if (serialized.ApplyModifiedPropertiesWithoutUndo()) AssetDatabase.SaveAssetIfDirty(asset);
        }
    }

#if UNITY_ANDROID && CATPANDA_LIVE_SERVICES
    // MAX reads the Android raw resource, not the copy of the key in Unity's assets.
    public sealed class PandaAndroidMaxSettings : IPostGenerateGradleAndroidProject
    {
        // Run after AppLovinPostProcessAndroid, which writes the file near the end of the build.
        public int callbackOrder => int.MaxValue;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var settings = Resources.Load<LabServiceSettings>("CatPanda/ServiceSettings");
            if (!settings) throw new BuildFailedException("Missing Cat Panda service settings.");
            if (!settings.enableLiveServices) return;
            string key = settings.maxSdkKey;
            if (string.IsNullOrWhiteSpace(key) || key.Length != 86 || key.Trim() != key)
                throw new BuildFailedException("Invalid Android MAX SDK key in Cat Panda service settings.");

            string file = Path.Combine(path, "src/main/res/raw/applovin_settings.json");
            if (!File.Exists(file) || !(Json.Deserialize(File.ReadAllText(file)) is Dictionary<string, object> config))
                throw new BuildFailedException("MAX did not generate a valid applovin_settings.json.");
            if (config.TryGetValue("sdk_key", out var value) && key.Equals(value)) return;

            // Keep MAX's consent and rendering settings intact.
            config["sdk_key"] = key;
            File.WriteAllText(file, Json.Serialize(config) + "\n");
            Debug.Log("Restored the configured MAX SDK key in the Android resource.");
        }
    }
#endif
}
