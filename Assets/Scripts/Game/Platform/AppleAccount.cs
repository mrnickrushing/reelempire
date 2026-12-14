using System;
using ReelEmpire.Core;
using UnityEngine;
#if UNITY_IOS
using AppleAuth;
using AppleAuth.Enums;
using AppleAuth.Extensions;
using AppleAuth.Interfaces;
using AppleAuth.Native;
#endif

namespace ReelEmpire.Game
{
    /// <summary>
    /// The player's account: Sign in with Apple (optional), on iPhone through the system and on Android through Apple's
    /// own page in the browser (see the Android part below). Signing in creates the account the friends service knows
    /// (Apple's opaque user id goes to it over HTTPS and is stored there only as a hash), and names the manager from the first name Apple
    /// sends if none was chosen. The harbour itself travels through iCloud (<see cref="CloudSave"/>). In the Editor a
    /// stand-in account lets the whole flow be played without an iPhone.
    /// </summary>
    public static class AppleAccount
    {
        const string UserKey = "apple.user";
        public static string UserId { get { return PlayerPrefs.GetString(UserKey, ""); } }
        public static bool SignedIn { get { return UserId.Length > 0; } }
        public static event Action Changed;
        static int _round;      // moved on by every new try and by signing out: an answer for an older one is dropped

#if UNITY_IOS
        static IAppleAuthManager _auth;
        public static bool Supported { get { return Application.isEditor || (Application.platform == RuntimePlatform.IPhonePlayer && AppleAuthManager.IsCurrentPlatformSupported); } }

        /// <summary>Call once at startup: checks a saved sign-in is still valid.</summary>
        public static void Start()
        {
            if (Application.isEditor || !AppleAuthManager.IsCurrentPlatformSupported) return;
            _auth = new AppleAuthManager(new PayloadDeserializer());
            if (!SignedIn) return;
            string checking = UserId; int round = _round;
            _auth.GetCredentialState(checking, state =>
            {
                if (round == _round && UserId == checking && state != CredentialState.Authorized) SignOut();
            }, error => { });   // offline: keep the saved sign-in
        }

        /// <summary>Pumps the native callbacks (call every frame).</summary>
        public static void Update() { if (_auth != null) _auth.Update(); }

        public static void SignIn(Action<bool, string> done)
        {
            if (Application.isEditor) { EditorSignIn(done); return; }
            if (_auth == null) { done(false, "Sign in with Apple works on iPhone and iPad."); return; }
            if (GoogleAccount.SignedIn) { done(false, "Sign out of Google first."); return; }
            if (GoogleAccount.Busy) return;
            int round = ++_round;
            _auth.LoginWithAppleId(new AppleAuthLoginArgs(LoginOptions.IncludeFullName), credential =>
            {
                if (round != _round || GoogleAccount.SignedIn) { done(false, null); return; }   // signed out, deleted or Google meanwhile
                var apple = credential as IAppleIDCredential;
                PlayerPrefs.SetString(UserKey, credential.User);
                PlayerPrefs.Save();
                // Apple sends the name only on the very first sign-in.
                if (apple != null && apple.FullName != null && !string.IsNullOrEmpty(apple.FullName.GivenName)
                    && GameRoot.Sim != null && string.IsNullOrEmpty(GameRoot.Sim.State.playerName))
                    GameRoot.Sim.Rename(apple.FullName.GivenName);
                Changed?.Invoke();
                done(true, null);
            }, error =>
            {
                var cancelled = error.GetAuthorizationErrorCode() == AuthorizationErrorCode.Canceled;
                done(false, cancelled ? null : "Sign in with Apple failed. Please try again.");
            });
        }
#elif UNITY_ANDROID
        // Android has no Sign in with Apple of its own: the game opens Apple's page for the Services ID
        // com.rushingtech.reel.signin (grouped under the app, so Apple gives the same user id as on an iPhone, and the
        // same purchases follow). The phone keeps a random key; Apple sees only its SHA-256 hashes as state and nonce.
        // Apple's answer berths at the stats worker (/v1/apple/berth), the browser comes back through reelempire://berth,
        // and the game unloads the answer with the key (/v1/apple/unload). The key is kept in PlayerPrefs until then, so
        // an answer still waiting after Android closed the game is taken at the next launch.
        const string KeyPref = "apple.berth.key";          // "key|unix seconds"
        const string RefreshPref = "apple.web.refresh";    // Apple's refresh token: sent back only to end the sign-in
        const long KeySeconds = 600;
        static Action<bool, string> _waiting;
        static Dockhand _hand;
        static bool _unloading;     // a request to the worker is out: a second tap waits for it rather than start over
        static bool _again;         // the browser came back while it was out: ask again rather than start over

        public static bool Supported { get { return true; } }

        public static void Start()
        {
            if (Application.isEditor || _hand != null) return;
            var go = new GameObject("Apple sign-in");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _hand = go.AddComponent<Dockhand>();
            Application.deepLinkActivated += Returned;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) Returned(Application.absoluteURL);   // cold start from the browser
            else if (!SignedIn && !GoogleAccount.SignedIn) Unload(false, null);                      // one still waiting from before
        }

        public static void Update() { }

        public static void SignIn(Action<bool, string> done)
        {
            if (Application.isEditor) { EditorSignIn(done); return; }
            if (GoogleAccount.SignedIn) { done(false, "Sign out of Google first."); return; }
            if (GoogleAccount.Busy || _hand == null || _unloading) return;
            _waiting = done;
            // An answer may already be waiting from the last try: take it rather than start again and leave it behind.
            if (HeldKey() != null) Unload(true, OpenPage); else OpenPage();
        }

        static void OpenPage()
        {
            string key = NewKey();
            PlayerPrefs.SetString(KeyPref, key + "|" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            PlayerPrefs.Save();
            _round++;
            Application.OpenURL("https://appleid.apple.com/auth/authorize?response_type=code%20id_token&response_mode=form_post&scope=name"
                + "&client_id=com.rushingtech.reel.signin&redirect_uri=" + Uri.EscapeDataString(Telemetry.Base + "/v1/apple/berth")
                + "&state=" + Hash(key) + "&nonce=" + Hash("nonce:" + key));
        }

        static void Returned(string url)
        {
            if (url == null || !url.StartsWith("reelempire://berth?", StringComparison.Ordinal)) return;
            string key = HeldKey();
            if (key == null || Param(url, "state") != Hash(key)) return;      // not the sign-in this phone started
            string error = Param(url, "error");
            if (error != null)
            {
                // The key stays until it lapses: a link anyone can open must not be able to end the sign-in.
                var done = _waiting; _waiting = null;
                done?.Invoke(false, error == "cancelled" ? null : "Sign in with Apple didn't go through. Please try again.");
                return;
            }
            Unload(true, null);
        }

        /// <summary>Takes the answer. loud: the player is waiting and hears how it went; nothingYet runs when the server
        /// has nothing (instead of an error).</summary>
        static void Unload(bool loud, Action nothingYet)
        {
            string key = HeldKey();
            if (key == null || _hand == null) { nothingYet?.Invoke(); return; }
            if (_unloading) { _again = true; return; }
            int round = _round;
            _unloading = true;
            _hand.StartCoroutine(_hand.Fetch(key, (status, token, given, refresh) =>
            {
                _unloading = false;
                if (round != _round) return;
                if (_again && status == 404) { _again = false; Unload(true, null); return; }   // the answer may have just come in
                _again = false;
                var done = _waiting;
                if (status != 200 && status != 404)
                {
                    // Couldn't ask: the key is kept, so the answer can still be taken.
                    if (loud) { _waiting = null; done?.Invoke(false, "Couldn't reach the harbour office. Check your connection and try again."); }
                    return;
                }
                string user = status == 200 ? SubjectOf(token) : null;
                if (user == null)
                {
                    if (nothingYet != null) nothingYet();
                    else if (loud) { _waiting = null; done?.Invoke(false, "Sign in with Apple didn't go through. Please try again."); }
                    return;
                }
                if (SignedIn || GoogleAccount.SignedIn) { DropWaiting(); done?.Invoke(false, null); return; }
                PlayerPrefs.SetString(UserKey, user);
                if (!string.IsNullOrEmpty(refresh)) PlayerPrefs.SetString(RefreshPref, refresh);
                PlayerPrefs.Save();
                DropWaiting();       // only now: the sign-in is saved before the key that could fetch it again goes
                if (!string.IsNullOrEmpty(given) && GameRoot.Sim != null && string.IsNullOrEmpty(GameRoot.Sim.State.playerName)) GameRoot.Sim.Rename(given);
                Changed?.Invoke();
                if (done != null) done(true, null);
                else if (Hud.Instance != null) Hud.Instance.Toast("Signed in with Apple");
            }));
        }

        /// <summary>Ends a browser sign-in still open: an answer for it is no longer taken.</summary>
        public static void DropWaiting() { PlayerPrefs.DeleteKey(KeyPref); PlayerPrefs.Save(); _waiting = null; _round++; }

        static string HeldKey()
        {
            var parts = PlayerPrefs.GetString(KeyPref, "").Split('|');
            long made;
            if (parts.Length != 2 || parts[0].Length != 43 || !long.TryParse(parts[1], out made)) return null;
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - made <= KeySeconds ? parts[0] : null;
        }

        static string Param(string url, string name)
        {
            foreach (var pair in url.Substring(url.IndexOf('?') + 1).Split('&'))
                if (pair.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(pair.Substring(name.Length + 1));
            return null;
        }

        static string Hash(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static string NewKey()
        {
            var raw = new byte[32];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(raw);
            return Convert.ToBase64String(raw).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static string SubjectOf(string jwt)
        {
            var part = jwt != null ? jwt.Split('.') : new string[0];
            if (part.Length != 3) return null;
            try
            {
                string b = part[1].Replace('-', '+').Replace('_', '/');
                b = b.PadRight(b.Length + (4 - b.Length % 4) % 4, '=');
                var who = JsonUtility.FromJson<Sub>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b)));
                return string.IsNullOrEmpty(who.sub) ? null : who.sub;
            }
            catch (Exception) { return null; }
        }

        [Serializable] struct Sub { public string sub; }
        [Serializable] sealed class Cargo { public string token = ""; public string given = ""; public string refresh = ""; }
        [Serializable] sealed class KeyBody { public string key; }

        /// <summary>Runs the requests to the worker (the game's own objects come and go on Restart).</summary>
        sealed class Dockhand : MonoBehaviour
        {
            public System.Collections.IEnumerator Fetch(string key, Action<long, string, string, string> then)
            {
                using (var req = new UnityEngine.Networking.UnityWebRequest(Telemetry.Base + "/v1/apple/unload", "POST"))
                {
                    req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(new KeyBody { key = key })));
                    req.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 15;
                    yield return req.SendWebRequest();
                    Cargo c = null;
                    if (req.responseCode == 200) try { c = JsonUtility.FromJson<Cargo>(req.downloadHandler.text); } catch (Exception) { c = null; }
                    if (req.responseCode == 200 && (c == null || c.token.Length == 0)) { then(0, null, null, null); yield break; }
                    then(req.responseCode, c?.token, c?.given, c?.refresh);
                }
            }
        }
#else
        public static bool Supported { get { return Application.isEditor; } }
        public static void Start() { }
        public static void Update() { }
        public static void SignIn(Action<bool, string> done) { if (Application.isEditor) EditorSignIn(done); else done(false, "Sign in with Apple works on iPhone and iPad."); }
#endif
#if !UNITY_ANDROID
        public static void DropWaiting() { _round++; }
#endif

        static void EditorSignIn(Action<bool, string> done)
        {
            PlayerPrefs.SetString(UserKey, "editor-" + SystemInfo.deviceUniqueIdentifier);
            PlayerPrefs.Save();
            Changed?.Invoke();
            done(true, null);
        }

        /// <summary>Delete account: gets a one-time authorization code for the Apple ID signed in here and has the
        /// server revoke Sign in with Apple with it; this device is signed out at once either way. then(true) only when
        /// Apple confirmed the game was removed from the Apple ID.</summary>
        public static void RevokeAndSignOut(Action<bool> then)
        {
#if UNITY_IOS
            if (_auth != null && SignedIn)
            {
                string user = UserId;
                SignOut();      // on this device straight away; the revoke below only reports how it went
                _auth.QuickLogin(credential =>
                {
                    var apple = credential as IAppleIDCredential;
                    bool same = apple != null && apple.User == user && apple.AuthorizationCode != null && apple.AuthorizationCode.Length > 0;
                    Telemetry.RevokeApple(same ? System.Text.Encoding.UTF8.GetString(apple.AuthorizationCode) : null, then);
                }, error => then(false));
                return;
            }
#elif UNITY_ANDROID
            if (SignedIn && !Application.isEditor)
            {
                // The debt is written before the sign-in is forgotten, so closing the game in between loses neither.
                Telemetry.RevokeAppleWeb(PlayerPrefs.GetString(RefreshPref, ""), then);
                SignOut();
                return;
            }
#endif
            SignOut(); then(false);
        }

        /// <summary>Signed in through Apple's page in the browser (Android): it ends at account.apple.com.</summary>
        public static bool ThroughBrowser { get { return Application.platform == RuntimePlatform.Android; } }

        public static void SignOut()
        {
            DropWaiting();
            PlayerPrefs.DeleteKey("apple.web.refresh");
            PlayerPrefs.DeleteKey(UserKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
