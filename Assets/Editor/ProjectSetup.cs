using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ReelEmpire.EditorTools
{
    /// <summary>
    /// Google Play settings, applied before every Android build (<see cref="BuildScript.BuildAndroid()"/>) so they can't
    /// drift: the same package name as the iOS bundle id (it can never change once uploaded), 64-bit IL2CPP (Play rejects
    /// 32-bit-only and Mono builds), the API levels Play requires, the classic activity, the custom main manifest and the
    /// reminders' status-bar icon. The iOS settings are left alone.
    /// </summary>
    public static class ProjectSetup
    {
        public const string BundleId = "com.rushingtech.reel";
        public const int AndroidTargetApi = 36, AndroidMinApi = 24;

        [MenuItem("ReelEmpire/Apply Android settings")]
        public static void ApplyAndroidSettings()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            // Managed stripping stays at the project default, as on iOS (tested there).
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)AndroidMinApi;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)AndroidTargetApi;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.Android.startInFullscreen = true;     // "is a game" and the Game category are already set in ProjectSettings.asset
            // Rendering outside the safe area stays on: Ui keeps the interface inside Screen.safeArea, the harbour fills the screen.
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity; // AdMob and RevenueCat expect the classic activity
            // Assets/Plugins/Android/AndroidManifest.xml adds POST_NOTIFICATIONS (Reminders.cs).
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var custom = so.FindProperty("useCustomMainManifest");
            if (custom != null && !custom.boolValue) { custom.boolValue = true; so.ApplyModifiedProperties(); }
            RegisterNotificationIcon();
        }

        /// <summary>The white fish Android shows in the status bar for reminders (Reminders.cs: "icon_0").</summary>
        public const string NotificationIcon = "Assets/Icon/notification_small.png";

        static void RegisterNotificationIcon()
        {
            var imp = AssetImporter.GetAtPath(NotificationIcon) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[ReelEmpire] missing " + NotificationIcon); return; }
            if (!imp.isReadable || imp.textureCompression != TextureImporterCompression.Uncompressed || imp.mipmapEnabled)
            {
                imp.textureType = TextureImporterType.Default;
                imp.isReadable = true; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(NotificationIcon);
            Unity.Notifications.NotificationSettings.AndroidSettings.RemoveDrawableResource("icon_0");
            Unity.Notifications.NotificationSettings.AndroidSettings.AddDrawableResource("icon_0", tex, Unity.Notifications.NotificationIconType.Small);
        }
    }
}
