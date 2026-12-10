using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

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
}
