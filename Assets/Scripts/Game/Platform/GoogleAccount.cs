using System;
using System.Collections;
using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>
    /// Sign in with Google (optional), on Android and on iPhone, beside <see cref="AppleAccount"/>: purchases are kept
    /// under the player's Google Account so a new phone, either kind, gets them back. On Android
    /// Plugins/Android/HarbourGoogle.java shows Google's sheet; on iPhone Plugins/iOS/HarbourGoogleWindow.mm shows
    /// Google's page in the system's secure sign-in window for the iOS OAuth client, and the code it returns is traded
    /// here with PKCE (no secret on the phone). Either way this asks each frame whether the player has answered, and
    /// only Google's id for the account is stored, on the device.
    /// </summary>
    public static class GoogleAccount
    {
        /// <summary>The OAuth web client id of the game's Google Cloud project; empty hides the feature.</summary>
        public const string ClientId = "381932109500-4hgce5634efbod42v8p3pu77jj13nl00.apps.googleusercontent.com";

        /// <summary>The OAuth iOS client (bundle com.rushingtech.reel) of the same project.</summary>
        public const string PhoneClientId = "381932109500-q60lrei6hnishv523pjd46r51p3ucn6i.apps.googleusercontent.com";

        const string UserKey = "google_user_id";
        const float GiveUpAfter = 180f;

        public static string UserId { get { return PlayerPrefs.GetString(UserKey, ""); } }
        public static bool SignedIn { get { return UserId.Length > 0; } }
        public static bool Supported
        {
            get
            {
                if (Application.platform == RuntimePlatform.IPhonePlayer) return PhoneClientId.Length > 0;
                return Application.platform == RuntimePlatform.Android && ClientId.Length > 0;
            }
        }
        /// <summary>A sign-in is under way (also one whose caller was dropped by signing out).</summary>
        public static bool Busy { get { return _busy; } }
        /// <summary>The id the store knows this account by.</summary>
        public static string StoreUser { get { return "google:" + UserId; } }
        public static event Action Changed;

        static bool _busy;
        static int _round;      // moved on by signing out: an answer for an older round is dropped

        /// <summary>Runs on <paramref name="host"/> (the GameRoot): shows the sheet and waits for the answer.</summary>
        public static void SignIn(MonoBehaviour host, Action<bool, string> done)
        {
            if (!Supported || host == null) { done(false, "Sign in with Google works on phones and tablets."); return; }
            if (AppleAccount.SignedIn) { done(false, "Sign out of Apple first."); return; }
            if (_busy) return;
            AppleAccount.DropWaiting();     // an Apple sign-in still open in the browser is dropped
            host.StartCoroutine(Application.platform == RuntimePlatform.IPhonePlayer ? AskOnPhone(done) : Ask(done));
        }

        static IEnumerator Ask(Action<bool, string> done)
        {
            _busy = true;
            int round = _round;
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
            Finish(round, answer, done);
        }

        static void Finish(int round, string answer, Action<bool, string> done)
        {
            _busy = false;
            if (round != _round) return;     // signed out or the harbour was deleted while Google answered
            string id = answer.StartsWith("!", StringComparison.Ordinal) ? null : Subject(answer);
            if (id == null) { done(false, answer == "!cancelled" ? null : "Couldn't sign in with Google just now."); return; }
            if (AppleAccount.SignedIn) { done(false, null); return; }
            PlayerPrefs.SetString(UserKey, id);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
            done(true, null);
        }

        // ---- iPhone and iPad ----

        static IEnumerator AskOnPhone(Action<bool, string> done)
        {
            _busy = true;
            int round = _round;
            string verifier = Rand(48), state = Rand(24), challenge;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                challenge = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            string scheme = "com.googleusercontent.apps." + PhoneClientId.Substring(0, PhoneClientId.IndexOf(".apps.", StringComparison.Ordinal));
            string redirect = scheme + ":/oauth2redirect";
            string page = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&scope=openid&prompt=select_account"
                + "&client_id=" + PhoneClientId + "&redirect_uri=" + Uri.EscapeDataString(redirect)
                + "&code_challenge=" + challenge + "&code_challenge_method=S256&state=" + state;
            string answer = "!failed";
#if UNITY_IOS && !UNITY_EDITOR
            string back = "";
            if (HarbourGoogleWindowOpen(page, scheme))
            {
                float waited = 0f;
                while (back.Length == 0 && waited < GiveUpAfter)
                {
                    yield return null;
                    waited += Time.unscaledDeltaTime;
                    back = HarbourGoogleWindowAnswer() ?? "";
                }
                if (back.Length == 0) HarbourGoogleWindowClose();     // given up on: the window goes, and its answer with it
            }
            if (back == "!cancelled") answer = back;
            else if (back.StartsWith("com.googleusercontent.apps.", StringComparison.Ordinal))
            {
                string code = Field(back, "code");
                if (code != null && Field(back, "state") == state)
                {
                    string form = "grant_type=authorization_code&client_id=" + PhoneClientId + "&code=" + Uri.EscapeDataString(code)
                        + "&code_verifier=" + verifier + "&redirect_uri=" + Uri.EscapeDataString(redirect);
                    using (var post = new UnityEngine.Networking.UnityWebRequest("https://oauth2.googleapis.com/token", "POST"))
                    {
                        post.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(form));
                        post.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                        post.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
                        post.timeout = 20;
                        yield return post.SendWebRequest();
                        Tokens got = null;
                        if (post.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                            try { got = JsonUtility.FromJson<Tokens>(post.downloadHandler.text); } catch (Exception) { got = null; }
                        if (got != null && !string.IsNullOrEmpty(got.id_token)) answer = got.id_token;   // the other tokens are dropped
                    }
                }
                else if (Field(back, "error") == "access_denied") answer = "!cancelled";
            }
#else
            yield return null;
#endif
            Finish(round, answer, done);
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool HarbourGoogleWindowOpen(string page, string scheme);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string HarbourGoogleWindowAnswer();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void HarbourGoogleWindowClose();
#endif

        [Serializable] sealed class Tokens { public string id_token = ""; }

        static string Field(string url, string name)
        {
            int q = url.IndexOf('?');
            if (q < 0) return null;
            foreach (string pair in url.Substring(q + 1).Split('&'))
                if (pair.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(pair.Substring(name.Length + 1));
            return null;
        }

        static string Rand(int bytes)
        {
            var b = new byte[bytes];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(b);
            return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static void SignOut()
        {
            _round++;      // a sign-in still under way finishes unheard
            if (!SignedIn) return;
            PlayerPrefs.DeleteKey(UserKey);
            PlayerPrefs.Save();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Application.platform == RuntimePlatform.Android)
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
