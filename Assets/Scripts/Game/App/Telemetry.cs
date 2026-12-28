using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace ReelEmpire.Game
{
    /// <summary>
    /// Anonymous play statistics, sent to the game's own Cloudflare Worker (`Tools/stats-worker`, stored in D1), to see
    /// where players stop: sittings, each guide goal reached, stars gained, harbours opened, the welcome tour, the shop
    /// and its purchases (which product and how it ended; never a price or receipt), rewarded ads, Settings switches,
    /// sharing and rating, sign-in and the cloud save's choices, the reminder permission, unexpected errors (a short,
    /// cleaned message and where it happened), and a frame-rate sample every five minutes. The player is a random id made on this device, hashed before it leaves it; nothing about
    /// the person, no advertising id, no IP kept, no tracking. Off in the Editor and when the player turns it off in
    /// Settings. Events wait in a small queue (kept across launches) and go out in batches.
    /// </summary>
    public sealed class Telemetry : MonoBehaviour
    {
        /// <summary>Where the events go (the Worker in Tools/stats-worker). Empty: nothing is sent.</summary>
        public const string Endpoint = "https://reelempire-stats.mrnickrushing.workers.dev/v1/events";
        const string Salt = "reelempire-2b9e";     // fixed: the same player keeps the same hash across launches
        const string IdKey = "re_stats_id", OffKey = "re_stats_off", QueueKey = "re_stats_queue";
        const int QueueMax = 200, BatchMax = 50;
        const float SendEvery = 60f, SampleEvery = 300f;

        public static Telemetry Instance { get; private set; }

        /// <summary>Queues an event if statistics are running (safe to call from anywhere, any time).</summary>
        public static void Log(string type, params (string key, string value)[] extra) { if (Instance != null) Instance.Send(type, extra); }

        /// <summary>One of the Settings switches went on or off.</summary>
        public static void Toggled(string setting, bool nowOn) { Log("Settings.changed", ("Settings.name", setting), ("Settings.on", nowOn ? "true" : "false")); }

        // ---- unexpected errors ----
        // Exceptions nobody caught, as Unity logs them: the first 100 characters (cleaned) and the top stack line. A
        // message is sent once a sitting and no more than ErrorCap of them, so a fault in a loop can't flood the queue.
        const int ErrorCap = 10;
        readonly Dictionary<string, int> _errorsThisSitting = new Dictionary<string, int>();
        bool _reporting;

        void Heard(string condition, string stackTrace, LogType kind)
        {
            if (kind != LogType.Exception || _reporting) return;
            _reporting = true;
            try
            {
                string what = Tidy(condition, 100);
                if (_errorsThisSitting.Count >= ErrorCap || _errorsThisSitting.ContainsKey(what)) return;
                _errorsThisSitting[what] = 1;
                string top = "";
                using (var lines = new System.IO.StringReader(stackTrace ?? ""))
                    for (string l = lines.ReadLine(); l != null; l = lines.ReadLine())
                        if (l.Trim().Length > 0) { top = Tidy(l, 150); break; }
                Send("Error.caught", ("Error.message", what), ("Error.where", top));
            }
            catch (Exception) { }
            finally { _reporting = false; }
        }

        static readonly System.Text.RegularExpressions.Regex EmailLike = new System.Text.RegularExpressions.Regex(@"[^\s@]+@[^\s@]+"),
            TokenLike = new System.Text.RegularExpressions.Regex(@"\b(?=[\w\-+/=]*\d)[\w\-+/=]{24,}"),
            UserDir = new System.Text.RegularExpressions.Regex(@"/(Users|home|var/mobile/Containers/Data/Application|data/user/\d+)/[^/\s]+");

        /// <summary>Text fit for the statistics: one line, e-mail addresses, long ids or tokens and the folder after a
        /// home or app-container path blanked, cut to <paramref name="max"/> characters.</summary>
        public static string Tidy(string text, int max)
        {
            string t = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            t = EmailLike.Replace(t, "[email]");
            t = UserDir.Replace(t, m => "/" + m.Groups[1].Value + "/[dir]");
            t = TokenLike.Replace(t, "[id]");
            return t.Length > max ? t.Substring(0, max) : t;
        }

        void OnDestroy() { Application.logMessageReceived -= Heard; if (Instance == this) Instance = null; }

        /// <summary>The player's choice in Settings (on unless turned off).</summary>
        public static bool Sharing
        {
            get { return PlayerPrefs.GetInt(OffKey, 0) == 0; }
            set
            {
                PlayerPrefs.SetInt(OffKey, value ? 0 : 1);
                if (!value && Instance != null) { Instance._queue.Clear(); Instance._emptied++; }   // nothing more leaves, not even what waited
                PlayerPrefs.DeleteKey(QueueKey);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Delete account: the waiting events go, and the next ones come from a new anonymous id.</summary>
        public static void Forget()
        {
            if (Instance == null) return;
            // The server deletes what this install sent as well; the old id is kept (ForgetKey) until it says so.
            PlayerPrefs.SetString(ForgetKey, Instance._user);
            Instance.StartCoroutine(Instance.ForgetOnServer());
            Instance._queue.Clear();
            Instance._emptied++;
            PlayerPrefs.DeleteKey(QueueKey);
            PlayerPrefs.SetString(IdKey, Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
            Instance._user = Hash(PlayerPrefs.GetString(IdKey) + Salt);
            Instance._sessionId = Guid.NewGuid().ToString();
            Instance.Send("Account.deleted");       // under the new id only: how many delete, nothing tying it to the old one
        }

        const string ForgetKey = "telemetry.forget";
        /// <summary>The worker's address (Sign in with Apple on Android goes through it too).</summary>
        public static string Base { get { return Endpoint.Replace("/v1/events", ""); } }

        /// <summary>Asks the server to delete an earlier id's events (after Delete account; again at launch until done).</summary>
        IEnumerator ForgetOnServer()
        {
            string user = PlayerPrefs.GetString(ForgetKey, "");
            if (user.Length != 64 || Application.isEditor) yield break;
            using (var req = new UnityWebRequest(Base + "/v1/forget", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"user\":\"" + user + "\"}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 12;
                yield return req.SendWebRequest();
                bool settled = req.responseCode == 200 || req.responseCode == 422;
                if (settled && PlayerPrefs.GetString(ForgetKey, "") == user) { PlayerPrefs.DeleteKey(ForgetKey); PlayerPrefs.Save(); }
            }
        }

        /// <summary>Delete account: gives the server Apple's authorization code so it can end Sign in with Apple.
        /// then(true) when Apple confirmed.</summary>
        public static void RevokeApple(string authorizationCode, Action<bool> then)
        {
            if (Instance == null || Application.isEditor || string.IsNullOrEmpty(authorizationCode)) { then(false); return; }
            Instance.StartCoroutine(Instance.Revoke(authorizationCode, then));
        }

        [Serializable] sealed class RevokeBody { public string authorizationCode; }
        [Serializable] sealed class WebRevokeBody { public string refreshToken; }
        const string WebRevokeKey = "re_apple_web_revoke";      // owed until Apple confirms; one token a line
        bool _revokingWeb;

        /// <summary>Delete account for a player who signed in with Apple on Android: the worker ends the sign-in with the
        /// refresh token Apple gave for it. Kept until Apple confirms, and sent again at later launches. then(true) when
        /// Apple confirmed.</summary>
        public static void RevokeAppleWeb(string refreshToken, Action<bool> then)
        {
            if (string.IsNullOrEmpty(refreshToken)) { then(false); return; }
            string owed = PlayerPrefs.GetString(WebRevokeKey, "");
            if (Array.IndexOf(owed.Split('\n'), refreshToken) < 0) PlayerPrefs.SetString(WebRevokeKey, owed.Length > 0 ? owed + "\n" + refreshToken : refreshToken);
            PlayerPrefs.Save();
            if (Instance == null || Application.isEditor) { then(false); return; }
            Instance.StartCoroutine(Instance.RevokeWeb(then));
        }

        IEnumerator RevokeWeb(Action<bool> then)
        {
            if (_revokingWeb || Application.isEditor) { then?.Invoke(false); yield break; }    // the run under way sends them all
            _revokingWeb = true;
            var tried = new HashSet<string>();
            string token;
            // One at a time, reading the list afresh each time, so a token added while this runs is sent too.
            while ((token = Array.Find(PlayerPrefs.GetString(WebRevokeKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries), t => !tried.Contains(t))) != null)
            {
                tried.Add(token);
                using (var req = new UnityWebRequest(Base + "/v1/apple/revoke", "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new WebRevokeBody { refreshToken = token })));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 12;
                    yield return req.SendWebRequest();
                    if (req.responseCode == 200 || req.responseCode == 422)     // done, or a token the server can't use
                    {
                        var left = new List<string>(PlayerPrefs.GetString(WebRevokeKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
                        left.Remove(token);
                        if (left.Count > 0) PlayerPrefs.SetString(WebRevokeKey, string.Join("\n", left)); else PlayerPrefs.DeleteKey(WebRevokeKey);
                        PlayerPrefs.Save();
                    }
                }
            }
            _revokingWeb = false;
            then?.Invoke(PlayerPrefs.GetString(WebRevokeKey, "").Length == 0);
        }

        IEnumerator Revoke(string authorizationCode, Action<bool> then)
        {
            using (var req = new UnityWebRequest(Base + "/v1/apple/revoke", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new RevokeBody { authorizationCode = authorizationCode })));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 12;
                yield return req.SendWebRequest();
                then(req.responseCode == 200);
            }
        }

        static bool Active { get { return !Application.isEditor && Endpoint.Length > 0 && Sharing; } }

        /// <summary>The last events made, sent or not (the Editor and tests read these).</summary>
        public static readonly List<string> Recent = new List<string>();

        readonly List<string> _queue = new List<string>();
        /// <summary>Times the queue was emptied (statistics off, Delete account): a batch in flight across one of those
        /// must not take its count off the front of what is queued now.</summary>
        int _emptied;
        string _user, _sessionId;
        bool _firstLaunch, _started, _sending, _test;
        float _sendIn = 10f, _sampleIn = SampleEvery, _frameSum, _sittingStart;
        int _frames;
        Sim _sim;
        int _goal = -1, _stars = -1, _harbours = -1, _renovations = -1; bool _skipper;

        void Awake()
        {
            Instance = this;
            _firstLaunch = !PlayerPrefs.HasKey(IdKey);
            if (_firstLaunch) { PlayerPrefs.SetString(IdKey, Guid.NewGuid().ToString("N")); PlayerPrefs.Save(); }
            _user = Hash(PlayerPrefs.GetString(IdKey) + Salt);
            _sessionId = Guid.NewGuid().ToString();
            _test = TestBuild;
            var saved = PlayerPrefs.GetString(QueueKey, "");
            if (saved.Length > 0 && Sharing) _queue.AddRange(saved.Split('\n'));
            PlayerPrefs.DeleteKey(QueueKey);
            Application.logMessageReceived += Heard;
            StartCoroutine(ForgetOnServer());   // a Delete account the server hasn't confirmed yet
            StartCoroutine(RevokeWeb(null));    // and an Android Apple sign-in it hasn't ended yet
            _sittingStart = Time.realtimeSinceStartup;
        }

        void Update()
        {
            var s = GameRoot.Sim;
            if (s == null) return;
            if (s != _sim) { _sim = s; _goal = s.State.goalIndex; _stars = s.Stars; _harbours = s.State.harbours.Count; _renovations = s.State.renovations; _skipper = s.State.freeSkipperUsed; }
            if (!_started) { _started = true; Send("Session.started", ("Session.firstLaunch", _firstLaunch ? "true" : "false")); }
            if (s.State.goalIndex != _goal) { if (s.State.goalIndex > _goal) Send("Goal.reached"); _goal = s.State.goalIndex; }
            if (s.Stars != _stars) { if (s.Stars > _stars) Send("Stars.gained"); _stars = s.Stars; }
            if (s.State.freeSkipperUsed && !_skipper) { _skipper = true; Send("Skipper.first"); }
            if (s.State.renovations != _renovations) { _renovations = s.State.renovations; Send("Harbour.renovated"); }
            if (s.State.harbours.Count != _harbours) { _harbours = s.State.harbours.Count; Send("Harbour.opened"); }

            if (Time.unscaledDeltaTime < 1f) { _frameSum += Time.unscaledDeltaTime; _frames++; }
            if ((_sampleIn -= Time.unscaledDeltaTime) <= 0)
            {
                float fps = _frames / Mathf.Max(0.001f, _frameSum);
                Send("Performance.sample", fps, ("Performance.fps", Mathf.RoundToInt(fps).ToString(CultureInfo.InvariantCulture)), ("Performance.screen", Screen.width + "x" + Screen.height),
                    ("Performance.hz", Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value).ToString(CultureInfo.InvariantCulture)), ("Performance.renderScale", FrameBudget.Scale.ToString("0.00", CultureInfo.InvariantCulture)), ("Performance.batterySaver", FrameBudget.BatterySaver ? "true" : "false"));
                _sampleIn = SampleEvery; _frameSum = 0; _frames = 0;
            }
            if ((_sendIn -= Time.unscaledDeltaTime) <= 0 || _queue.Count >= BatchMax) { _sendIn = SendEvery; Flush(); }
        }

        /// <summary>Queues one event with where the game stands (step, level, island, day, minutes played).</summary>
        public void Send(string type, params (string key, string value)[] extra) { Send(type, float.NaN, extra); }

        public void Send(string type, float value, params (string key, string value)[] extra)
        {
            var s = GameRoot.Sim;
            var p = new List<(string, string)>
            {
                ("App.version", Application.version),
                ("Device.platform", Application.platform == RuntimePlatform.IPhonePlayer ? (SystemInfo.deviceModel.StartsWith("iPad") ? "iPadOS" : "iOS") : Application.platform.ToString()),
                ("Device.model", SystemInfo.deviceModel),
                ("Device.os", SystemInfo.operatingSystem),
                ("Device.locale", CultureInfo.CurrentCulture.Name),
                ("App.debug", Debug.isDebugBuild ? "true" : "false"),
            };
            if (s != null)
            {
                p.Add(("Game.goal", s.Goal != null ? s.Goal.Id : "end"));
                p.Add(("Game.goalIndex", s.State.goalIndex.ToString(CultureInfo.InvariantCulture)));
                p.Add(("Game.stars", s.Stars.ToString(CultureInfo.InvariantCulture)));
                p.Add(("Game.harbour", s.H.id));
                p.Add(("Game.harbours", s.State.harbours.Count.ToString(CultureInfo.InvariantCulture)));
                p.Add(("Game.berths", s.H.berths.Count.ToString(CultureInfo.InvariantCulture)));
                p.Add(("Game.minutesPlayed", Mathf.FloorToInt((float)(s.State.played / 60)).ToString(CultureInfo.InvariantCulture)));
            }
            p.Add(("Session.minutes", Mathf.FloorToInt((Time.realtimeSinceStartup - _sittingStart) / 60f).ToString(CultureInfo.InvariantCulture)));
            foreach (var e in extra) p.Add(e);

            var j = new StringBuilder(512);
            j.Append("{\"clientUser\":").Append(Str(_user))
             .Append(",\"sessionID\":").Append(Str(_sessionId)).Append(",\"type\":").Append(Str(type))
             .Append(",\"isTestMode\":").Append(_test ? "true" : "false")
             .Append(",\"receivedAt\":").Append(Str(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)));
            if (!float.IsNaN(value)) j.Append(",\"floatValue\":").Append(value.ToString("0.###", CultureInfo.InvariantCulture));
            j.Append(",\"payload\":{");
            for (int i = 0; i < p.Count; i++) j.Append(i > 0 ? "," : "").Append(Str(p[i].Item1)).Append(':').Append(Str(p[i].Item2 ?? ""));
            j.Append("}}");
            var json = j.ToString();

            Recent.Add(json);
            if (Recent.Count > 30) Recent.RemoveAt(0);
            if (!Active) return;
            _queue.Add(json);
            if (_queue.Count > QueueMax) _queue.RemoveRange(0, _queue.Count - QueueMax);   // the oldest go first
        }

        void Flush()
        {
            if (!Active || _sending || _queue.Count == 0 || Application.internetReachability == NetworkReachability.NotReachable) return;
            StartCoroutine(Post(Mathf.Min(BatchMax, _queue.Count)));
        }

        IEnumerator Post(int n)
        {
            _sending = true;
            int emptied = _emptied;
            var body = "[" + string.Join(",", _queue.GetRange(0, n)) + "]";
            using (var req = new UnityWebRequest(Endpoint, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                req.timeout = 15;
                yield return req.SendWebRequest();
                long code = req.responseCode;
                // Stored, or refused for good (bad input would fail again): either way they leave the queue. A full
                // server queue (503) or no connection keeps them for the next try.
                if ((code == 200 || code == 400 || code == 413 || code == 422) && emptied == _emptied) _queue.RemoveRange(0, Mathf.Min(n, _queue.Count));
                if (code == 503) _sendIn = 10f;
            }
            _sending = false;
        }

        bool _wasPaused;

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _wasPaused = true;
                Send("Session.paused");
                Keep();
                Flush();
            }
            else if (_wasPaused)      // the phone also says "not paused" once at launch: every sitting was counted twice
            {
                _wasPaused = false;
                _frameSum = 0; _frames = 0; _sampleIn = Mathf.Max(_sampleIn, 30);
                _sessionId = Guid.NewGuid().ToString();   // back after a while: a new sitting
                _sittingStart = Time.realtimeSinceStartup;
                _errorsThisSitting.Clear();
                Send("Session.started", ("Session.firstLaunch", "false"));
            }
        }

        void OnApplicationQuit() { Keep(); }

        /// <summary>What hasn't gone out yet waits for the next launch.</summary>
        void Keep()
        {
            if (!Active) return;
            if (_queue.Count > 0) PlayerPrefs.SetString(QueueKey, string.Join("\n", _queue)); else PlayerPrefs.DeleteKey(QueueKey);
            PlayerPrefs.Save();
        }

        static string Str(string s)
        {
            var b = new StringBuilder(s.Length + 2).Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        static string Hash(string s)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var b = new StringBuilder(64);
                foreach (var x in h) b.Append(x.ToString("x2"));
                return b.ToString();
            }
        }

/// <summary>A debug or TestFlight build: its statistics are marked test, and it shows test adverts only.</summary>
        public static bool TestBuild { get { return Debug.isDebugBuild || IsTestFlight(); } }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern bool CWIsTestFlight();
        static bool IsTestFlight() { try { return CWIsTestFlight(); } catch (Exception) { return false; } }
#else
        static bool IsTestFlight() { return false; }
#endif
    }
}
