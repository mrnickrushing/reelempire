using System.Collections.Generic;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.SocialPlatforms;
#if UNITY_IOS
using UnityEngine.SocialPlatforms.GameCenter;
#endif

namespace ReelEmpire.Game
{
    /// <summary>
    /// Apple's Game Center: five leaderboards and the game's achievements, mirrored. The player signs in with their
    /// own Game Center account (iOS asks once); nothing goes through our servers. Ids must match the ones created in
    /// App Store Connect by Tools/appstore/gamecenter.py: leaderboards <c>reelempire.board.*</c>, achievements
    /// <c>reelempire.ach.&lt;achievement id&gt;</c>. On Android the same boards and achievements go to Google Play Games
    /// (created to match, ids in docs/play/games.json) through <see cref="PlayCloud"/>, once the player is signed in
    /// there; what was sent is remembered per Play player. Does nothing in the Editor.
    /// </summary>
    public static class GameCenter
    {
        public const string Earnings = "reelempire.board.earnings", Species = "reelempire.board.species", Stars = "reelempire.board.stars", Heaviest = "reelempire.board.heaviest", Derby = "reelempire.board.derby";
        public const string AchievementPrefix = "reelempire.ach.";
        const string SentKey = "gc.sent";

        static bool Device { get { return Application.platform == RuntimePlatform.IPhonePlayer; } }
        static bool Play { get { return PlayCloud.Supported; } }
        public static bool SignedIn
        {
            get { return Device ? Social.localUser.authenticated : Play && PlayCloud.SignedIn && !PlayCloud.Checking && PlayCloud.PlayerId.Length > 0; }
        }
        /// <summary>Why the boards can't be opened, or null.</summary>
        public static string Blocked
        {
            get
            {
                if (Play) return SignedIn ? null : "Sign in to Google Play Games first";
                return !Device ? "On iPhone and iPad" : SignedIn ? null : "Sign in to Game Center in Settings";
            }
        }

        // Google Play Games' ids for the same boards and achievements (docs/play/games.json).
        static readonly Dictionary<string, string> PlayBoards = new Dictionary<string, string>
        {
            { "reelempire.board.earnings", "CgkIvP21544LEAIQAQ" },
            { "reelempire.board.species", "CgkIvP21544LEAIQAg" },
            { "reelempire.board.stars", "CgkIvP21544LEAIQAw" },
            { "reelempire.board.heaviest", "CgkIvP21544LEAIQBA" },
            { "reelempire.board.derby", "CgkIvP21544LEAIQBQ" }
        };
        static readonly Dictionary<string, string> PlayAchievements = new Dictionary<string, string>
        {
            { "firstcatch", "CgkIvP21544LEAIQBg" },
            { "trips1k", "CgkIvP21544LEAIQBw" },
            { "trips25k", "CgkIvP21544LEAIQCA" },
            { "berths4", "CgkIvP21544LEAIQCQ" },
            { "berths8", "CgkIvP21544LEAIQCg" },
            { "skippers", "CgkIvP21544LEAIQCw" },
            { "level100", "CgkIvP21544LEAIQDA" },
            { "level400", "CgkIvP21544LEAIQDQ" },
            { "smokehouse", "CgkIvP21544LEAIQDg" },
            { "cannery", "CgkIvP21544LEAIQDw" },
            { "species10", "CgkIvP21544LEAIQEA" },
            { "species40", "CgkIvP21544LEAIQEQ" },
            { "species96", "CgkIvP21544LEAIQEg" },
            { "legend", "CgkIvP21544LEAIQEw" },
            { "million", "CgkIvP21544LEAIQFA" },
            { "trillion", "CgkIvP21544LEAIQFQ" },
            { "trophy5", "CgkIvP21544LEAIQFg" },
            { "derbytop3", "CgkIvP21544LEAIQFw" },
            { "crew6", "CgkIvP21544LEAIQGA" },
            { "crew12", "CgkIvP21544LEAIQGQ" },
            { "voyages10", "CgkIvP21544LEAIQGg" },
            { "renovate1", "CgkIvP21544LEAIQGw" },
            { "renovate5", "CgkIvP21544LEAIQHA" },
            { "harbour2", "CgkIvP21544LEAIQHQ" },
            { "harbour6", "CgkIvP21544LEAIQHg" }
        };

        // Requests out to Play Games by ticket: the answer's handler, which board/achievement (one at a time each), when.
        sealed class Pending { public System.Action<bool> Done; public string What; public float At; }
        static readonly Dictionary<string, Pending> _pending = new Dictionary<string, Pending>();
        static int _ticket;
        static bool _hooked;
        static string _sentFor;     // the player the sent-set and score cache belong to ("" = Game Center)

        static string SentPref { get { return Device ? SentKey : SentKey + ".play." + Hash(PlayCloud.PlayerId); } }

        static void Hook()
        {
            if (_hooked || !Play) return;
            _hooked = true;
            PlayCloud.Posted += (ticket, ok) =>
            {
                Pending p;
                if (_pending.TryGetValue(ticket, out p)) { _pending.Remove(ticket); p.Done(ok); }
            };
            PlayCloud.Changed += () => { _next = 0; };
        }

        static void FailAll()
        {
            var all = new List<Pending>(_pending.Values);
            _pending.Clear();
            foreach (var p in all) p.Done(false);
        }

        static bool Send(string what, System.Action<bool> done, System.Func<string, bool> go)
        {
            foreach (var p in _pending.Values) if (p.What == what) return false;
            string ticket = (++_ticket).ToString();
            _pending[ticket] = new Pending { Done = done, What = what, At = Time.unscaledTime };
            if (go(ticket)) return true;
            _pending.Remove(ticket);
            return false;
        }

        static bool ReportAchievement(string id, System.Action<bool> done)
        {
            if (Device) { Social.ReportProgress(AchievementPrefix + id, 100.0, done); return true; }
            string play;
            return PlayAchievements.TryGetValue(id, out play) && Send("ach:" + id, done, t => PlayCloud.Unlock(play, t));
        }

        static bool ReportBoard(string board, long value, System.Action<bool> done)
        {
            if (Device) { Social.ReportScore(value, board, done); return true; }
            string play;
            return PlayBoards.TryGetValue(board, out play) && Send("board:" + board, done, t => PlayCloud.PostScore(play, value, t));
        }

        static string Hash(string id)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(id ?? ""))).Replace("-", "").Substring(0, 16);
        }

        static readonly Dictionary<string, long> _scores = new Dictionary<string, long>();
        static HashSet<string> _sent;
        static float _next;

        /// <summary>Call once at launch: iOS signs the player in quietly, or shows its own sheet the first time.</summary>
        public static void Start()
        {
            Hook();
            if (!Device) return;
#if UNITY_IOS
            GameCenterPlatform.ShowDefaultAchievementCompletionBanner(true);
#endif
            Social.localUser.Authenticate(ok => { _next = 0; });
        }

        /// <summary>Sends what changed since last time (call often; it looks at most every 20 seconds).</summary>
        public static void Sync(Sim s)
        {
            if (Play)
            {
                List<string> old = null;    // no answer within 30 s: counts as not taken
                foreach (var kv in _pending) if (Time.unscaledTime - kv.Value.At > 30f) (old ?? (old = new List<string>())).Add(kv.Key);
                if (old != null) foreach (var t in old) { var p = _pending[t]; _pending.Remove(t); p.Done(false); }
            }
            if (s == null || !SignedIn || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 20;
            string who = Device ? "" : PlayCloud.PlayerId;
            if (who != _sentFor) { _sentFor = who; _sent = null; _scores.Clear(); FailAll(); }
            // Lifetime earnings as its power of ten in hundredths (1.00M = 600): the sums outgrow what a board can hold.
            Score(Earnings, s.State.lifetime > 1 ? (long)(System.Math.Log10(s.State.lifetime) * 100) : 0);
            Score(Species, s.SpeciesCaught);
            Score(Stars, s.Stars);
            Score(Heaviest, (long)s.HeaviestKg);
            Score(Derby, System.Math.Max(s.State.derbyScore, s.State.derbyLastScore));
            string pref = SentPref;
            if (_sent == null) _sent = new HashSet<string>(PlayerPrefs.GetString(pref, "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            var sent = _sent;
            foreach (var a in Sim.Achievements)
            {
                if (sent.Contains(a.Id) || !s.AchievementDone(a)) continue;
                var id = a.Id;
                sent.Add(id);           // not asked again this session; kept for good once the store has it
                if (!ReportAchievement(id, ok =>
                {
                    if (!ok) { sent.Remove(id); return; }
                    if (sent != _sent) return;
                    // Only what the store confirmed is kept: others still on their way are not written down yet.
                    var kept = new HashSet<string>(PlayerPrefs.GetString(pref, "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
                    if (kept.Add(id)) { PlayerPrefs.SetString(pref, string.Join(",", kept)); PlayerPrefs.Save(); }
                })) sent.Remove(id);
            }
        }

        static void Score(string board, long value)
        {
            long had;
            if (value <= 0 || (_scores.TryGetValue(board, out had) && had >= value)) return;
            _scores[board] = value;
            if (!ReportBoard(board, value, ok => { long now; if (!ok && _scores.TryGetValue(board, out now) && now == value) _scores.Remove(board); }))
                _scores.Remove(board);
        }

        public static void ShowBoards() { if (!SignedIn) return; if (Play) PlayCloud.ShowBoards(); else Social.ShowLeaderboardUI(); }
        public static void ShowAchievements() { if (!SignedIn) return; if (Play) PlayCloud.ShowFeats(); else Social.ShowAchievementsUI(); }

        /// <summary>Erase everything: this device forgets what it sent (Game Center keeps the player's own record).</summary>
        public static void Forget()
        {
            PlayerPrefs.DeleteKey(SentKey);
            if (Play && PlayCloud.PlayerId.Length > 0) PlayerPrefs.DeleteKey(SentPref);
            _sent = null; _scores.Clear(); FailAll();
        }
    }
}
