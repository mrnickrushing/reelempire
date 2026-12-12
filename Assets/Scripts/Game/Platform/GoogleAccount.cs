using System;
using System.Collections;
using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>
    /// Sign in with Google on Android (optional), the Android answer to <see cref="AppleAccount"/>: purchases are
    /// kept under the player's Google Account so a new phone gets them back. Plugins/Android/HarbourGoogle.java
    /// shows Google's sheet; this asks it each frame whether the player has answered. Only Google's id for the
    /// account is stored, on the device.
    /// </summary>
    public static class GoogleAccount
    {
        /// <summary>The OAuth web client id of the game's Google Cloud project; empty hides the feature.</summary>
        public const string ClientId = "381932109500-4hgce5634efbod42v8p3pu77jj13nl00.apps.googleusercontent.com";

        const string UserKey = "google_user_id";
        const float GiveUpAfter = 180f;

        public static string UserId { get { return PlayerPrefs.GetString(UserKey, ""); } }
        public static bool SignedIn { get { return UserId.Length > 0; } }
        public static bool Supported { get { return Application.platform == RuntimePlatform.Android && ClientId.Length > 0; } }
        /// <summary>The id the store knows this account by.</summary>
        public static string StoreUser { get { return "google:" + UserId; } }
        public static event Action Changed;

        static bool _busy;

        /// <summary>Runs on <paramref name="host"/> (the GameRoot): shows the sheet and waits for the answer.</summary>
        public static void SignIn(MonoBehaviour host, Action<bool, string> done)
        {
            if (!Supported || host == null) { done(false, "Sign in with Google works on Android."); return; }
            if (_busy) return;
            host.StartCoroutine(Ask(done));
        }

        static IEnumerator Ask(Action<bool, string> done)
        {
            _busy = true;
            string answer = "!failed";
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJavaObject sheet = null;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    sheet = new AndroidJavaObject("com.rushingtech.reel.HarbourGoogle", activity);
                sheet.Call("begin", ClientId);
            }
            catch (Exception) { if (sheet != null) sheet.Dispose(); sheet = null; }
            if (sheet != null)
            {
                float waited = 0f;
                answer = "";
                while (answer.Length == 0 && waited < GiveUpAfter)
                {
                    yield return null;
                    waited += Time.unscaledDeltaTime;
                    try { answer = sheet.Call<string>("outcome") ?? ""; } catch (Exception) { answer = "!failed"; }
                }
                if (answer.Length == 0)
                {
                    answer = "!failed";
                    try { sheet.Call("giveUp"); } catch (Exception) { }
                }
                sheet.Dispose();
            }
#else
            yield return null;
#endif
            _busy = false;
            string id = answer.StartsWith("!", StringComparison.Ordinal) ? null : Subject(answer);
            if (id == null) { done(false, answer == "!cancelled" ? null : "Couldn't sign in with Google just now."); yield break; }
            PlayerPrefs.SetString(UserKey, id);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
            done(true, null);
        }

        public static void SignOut()
        {
            if (!SignedIn) return;
            PlayerPrefs.DeleteKey(UserKey);
            PlayerPrefs.Save();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var sheet = new AndroidJavaObject("com.rushingtech.reel.HarbourGoogle", activity))
                    sheet.Call("end");
            }
            catch (Exception) { }
#endif
            if (Changed != null) Changed();
        }

        /// <summary>Reads "sub" out of the ID token's claims (its second dot-separated part, base64url JSON).</summary>
        static string Subject(string jwt)
        {
            string[] piece = jwt.Split('.');
            if (piece.Length < 2) return null;
            try
            {
                string b64 = piece[1].Replace('-', '+').Replace('_', '/');
                switch (b64.Length % 4) { case 2: b64 += "=="; break; case 3: b64 += "="; break; case 1: return null; }
                var who = JsonUtility.FromJson<Who>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b64)));
                return string.IsNullOrEmpty(who.sub) ? null : who.sub;
            }
            catch (FormatException) { return null; }
            catch (ArgumentException) { return null; }
        }

        [Serializable] struct Who { public string sub; }
    }
}
