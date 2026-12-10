using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace ReelEmpire.EditorTools
{
    /// <summary>
    /// Builds the Xcode project into ./ios: <c>ReelEmpire.EditorTools.BuildScript.BuildIos()</c> (needs the iOS Build
    /// Support module). The game makes its shaders' materials at runtime, so the shaders it finds by name are added
    /// to Always Included Shaders first, or a device build would draw pink. Google Play: <c>BuildAndroid</c> (an App
    /// Bundle in android/reelempire.aab, Tools/android-build.sh; docs/ANDROID.md).
    /// </summary>
    public static class BuildScript
    {
        // Only small shaders go here: an always-included shader is built in every variant it has (URP/Lit has over half
        // a million). The URP ones the game makes materials from at runtime ship through material assets instead
        // (EnsureMaterials), so only the variants those use are built.
        static readonly string[] Shaders = { "ReelEmpire/VertexLit", "Skybox/Cubemap" };

        /// <summary>Resources/Materials/Surface.mat (URP Lit with a normal map) and Weather.mat (transparent particles): the runtime copies these.</summary>
        [MenuItem("ReelEmpire/Ensure runtime materials")]
        public static void EnsureMaterials()
        {
            System.IO.Directory.CreateDirectory("Assets/Resources/Materials");
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Surface.mat") == null)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/ConcreteNormal.jpg"));
                m.EnableKeyword("_NORMALMAP");
                AssetDatabase.CreateAsset(m, "Assets/Resources/Materials/Surface.mat");
            }
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Weather.mat") == null)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.SetFloat("_Surface", 1); m.SetColor("_BaseColor", new Color(1, 1, 1, 0.55f));
                m.renderQueue = 3000; m.SetInt("_SrcBlend", 5); m.SetInt("_DstBlend", 10); m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                AssetDatabase.CreateAsset(m, "Assets/Resources/Materials/Weather.mat");
            }
            AssetDatabase.SaveAssets();
        }

        public static string BuildIos() { return BuildIos(null); }

        /// <summary>Tools/ios-export.sh passes its run id: the result line goes to Temp/ios-export-&lt;run&gt;.txt as well,
        /// so the script reads this run's result, never an older build's line in the Editor log.</summary>
        public static string BuildIos(string run)
        {
            Time.timeScale = 1f;
            UrpSetup.Run();
            EnsureMaterials();
            IncludeShaders();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = "ios", target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None });
            string result = "[ReelEmpire] iOS build " + report.summary.result + " in " + report.summary.totalTime + ", " + report.summary.totalErrors + " errors, " + (report.summary.totalSize / 1048576) + " MB";
            Debug.Log(result);
            if (!string.IsNullOrEmpty(run)) System.IO.File.WriteAllText("Temp/ios-export-" + run + ".txt", result + "\n");
            return result;
        }

        public const string AndroidOutput = "android/reelempire.aab";

        /// <summary>
        /// Google Play: a signed App Bundle in android/reelempire.aab. Tools/android-build.sh runs it in batch mode
        /// (-executeMethod takes only a method without arguments, and no overload of the same name). The upload key never
        /// lives in the repo: ANDROID_KEYSTORE (path), ANDROID_KEY_ALIAS and ANDROID_KEYSTORE_PASSWORD come from the
        /// environment (the script reads ~/.android-keys/reelempire-upload.properties). Play re-signs with the app
        /// signing key it keeps (Play App Signing). ANDROID_VERSION_CODE must grow with every upload; APP_VERSION sets
        /// the version name.
        /// </summary>
        [MenuItem("ReelEmpire/Build Android App Bundle")]
        public static void BuildAndroid()
        {
            Time.timeScale = 1f;
            ProjectSetup.ApplyAndroidSettings();
            UrpSetup.Run();
            EnsureMaterials();
            IncludeShaders();

            var code = Environment.GetEnvironmentVariable("ANDROID_VERSION_CODE");
            int vc;
            if (!string.IsNullOrEmpty(code) && int.TryParse(code, out vc)) PlayerSettings.Android.bundleVersionCode = vc;
            var version = Environment.GetEnvironmentVariable("APP_VERSION");
            if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;

            var keystore = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE");
            var pass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASSWORD");
            bool signed = !string.IsNullOrEmpty(keystore) && System.IO.File.Exists(keystore) && !string.IsNullOrEmpty(pass);
            PlayerSettings.Android.useCustomKeystore = signed;
            if (signed)
            {
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = pass;
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS") ?? "upload";
                PlayerSettings.Android.keyaliasPass = pass;
            }
            else Debug.LogWarning("[ReelEmpire] Android build is signed with the debug key: Google Play will refuse it");

            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;   // symbols.zip for Play's crash reports
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AndroidOutput));
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = AndroidOutput, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None });
            }
            finally
            {
                // The key stays out of ProjectSettings.asset (Unity would otherwise keep the last one it was given).
                PlayerSettings.Android.keystorePass = PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.keystoreName = PlayerSettings.Android.keyaliasName = "";
                PlayerSettings.Android.useCustomKeystore = false;
                AssetDatabase.SaveAssets();
            }
            string result = "[ReelEmpire] Android build " + report.summary.result + " in " + report.summary.totalTime + ", " + report.summary.totalErrors + " errors, versionCode " + PlayerSettings.Android.bundleVersionCode + ", " + (report.summary.totalSize / 1048576) + " MB";
            Debug.Log(result);
            bool ok = report.summary.result == BuildResult.Succeeded && report.summary.totalErrors == 0;
            if (!ok) Debug.LogError("[ReelEmpire] Android build failed");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void IncludeShaders()
        {
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var list = gs.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in Shaders)
            {
                var sh = Shader.Find(name);
                if (sh == null) { Debug.LogWarning("[ReelEmpire] shader not found: " + name); continue; }
                bool has = false;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (has) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
            }
            gs.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }
}
