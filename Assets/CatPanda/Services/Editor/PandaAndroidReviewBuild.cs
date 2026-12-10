#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

namespace CatPanda.Editor
{
    public sealed class PandaAndroidReviewBuild : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // Google Play Review and Task are accessed through JNI by NativeStoreReview.
            const string marker = "# Cat Panda native review JNI";
            string rules = Path.Combine(path, "proguard-unity.txt");
            if (File.Exists(rules) && File.ReadAllText(rules).Contains(marker)) return;
            File.AppendAllText(rules, "\n" + marker +
                "\n-keep class com.google.android.play.core.review.** { *; }" +
                "\n-keep class com.google.android.gms.tasks.** { *; }\n");
        }
    }
}
#endif
