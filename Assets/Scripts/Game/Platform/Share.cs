using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>Shares what is on screen (a record catch's card), or an invitation (<see cref="Text"/>), through the iPhone's share sheet, or Android's
    /// (ACTION_SEND). Elsewhere it saves the picture to the game's folder and says where.</summary>
    public static class Share
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void REShareImage(string path, string text);
#endif

        /// <summary>The share sheet with words only (Settings: Tell a friend).</summary>
        public static void Text(string text)
        {
#if UNITY_IOS && !UNITY_EDITOR
            REShareImage(null, text);
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                {
                    Chain(intent, "setType", "text/plain");
                    Chain(intent, "putExtra", "android.intent.extra.TEXT", text);
                    using (var intents = new AndroidJavaClass("android.content.Intent"))
                    using (var chooser = intents.CallStatic<AndroidJavaObject>("createChooser", intent, "Tell a friend"))
                        activity.Call("startActivity", chooser);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Share] " + e.Message); }
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        /// <summary>Waits for the frame to be drawn, saves it, then opens the share sheet with <paramref name="text"/>.</summary>
        public static IEnumerator Screen(string text, System.Action<string> done = null)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            string path = Path.Combine(Application.temporaryCachePath, "reel-empire-catch.png");
            var png = shot.EncodeToPNG();
            File.WriteAllBytes(path, png);
            Object.Destroy(shot);
#if UNITY_IOS && !UNITY_EDITOR
            REShareImage(path, text);
            done?.Invoke(null);
#elif UNITY_ANDROID && !UNITY_EDITOR
            try { AndroidShare(png, text); }
            catch (System.Exception e) { Debug.LogWarning("[Share] " + e.Message); }
            done?.Invoke(null);
#else
            done?.Invoke(path);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Android's share sheet. Other apps can't read the game's own files, so the picture goes into the phone's
        /// Pictures/Reel Empire through MediaStore (Android 10+, no permission needed), whose content:// address they may
        /// read; on older versions only the text is shared.</summary>
        static void AndroidShare(byte[] png, string text)
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
            {
                AndroidJavaObject uri = null;
                try { uri = SaveToPictures(activity, png); }
                catch (System.Exception e) { Debug.LogWarning("[Share] picture: " + e.Message); uri = null; }
                Chain(intent, "putExtra", "android.intent.extra.TEXT", text);
                if (uri != null)
                {
                    Chain(intent, "setType", "image/png");
                    Chain(intent, "putExtra", "android.intent.extra.STREAM", uri);
                    Chain(intent, "addFlags", 1);       // FLAG_GRANT_READ_URI_PERMISSION
                }
                else Chain(intent, "setType", "text/plain");
                using (var intents = new AndroidJavaClass("android.content.Intent"))
                using (var chooser = intents.CallStatic<AndroidJavaObject>("createChooser", intent, "Share your catch"))
                    activity.Call("startActivity", chooser);
                if (uri != null) uri.Dispose();
            }
        }

        /// <summary>Calls a builder-style method (one that returns the object itself) and lets go of what it returns.</summary>
        static void Chain(AndroidJavaObject o, string method, params object[] args) { using (o.Call<AndroidJavaObject>(method, args)) { } }

        static AndroidJavaObject SaveToPictures(AndroidJavaObject activity, byte[] png)
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                if (version.GetStatic<int>("SDK_INT") < 29) return null;
            var bytes = new sbyte[png.Length];
            System.Buffer.BlockCopy(png, 0, bytes, 0, png.Length);
            using (var values = new AndroidJavaObject("android.content.ContentValues"))
            using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
            using (var collection = media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
            using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            {
                values.Call("put", "_display_name", "reel-empire-catch-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                values.Call("put", "mime_type", "image/png");
                values.Call("put", "relative_path", "Pictures/Reel Empire");
                var uri = resolver.Call<AndroidJavaObject>("insert", collection, values);
                if (uri == null) return null;
                using (var stream = resolver.Call<AndroidJavaObject>("openOutputStream", uri))
                {
                    stream.Call("write", bytes);
                    stream.Call("close");
                }
                return uri;
            }
        }
#endif
    }
}
