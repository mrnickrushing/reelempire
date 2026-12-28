using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using ReelEmpire.Core;
using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The save in the player's own iCloud (key-value storage, no server of ours): written beside the local file
    /// at most once a minute and when the game goes to the background, read at launch. A new phone continues the
    /// harbour at once; a newer save from another device is offered, never forced (<see cref="CloudRules"/>).
    /// Only on an iPhone signed in to iCloud. On Android the same save lives in the player's Google Play Games
    /// saved game (<see cref="PlayCloud"/>), which is read over the network after launch: see <see cref="Fresh"/>.
    /// Elsewhere every call does nothing.
    /// </summary>
    public static class CloudSave
    {
        const string SaveKey = "reelempire.save", MetaKey = "reelempire.meta", SeenPref = "cloud.seen", PushedPref = "cloud.pushed", FreshPref = "cloud.fresh";
        const string ErasePref = "cloud.erase";      // Delete account asked for the cloud copy to go (real time), until it has
        const string KnownPref = "cloud.known", WhosePref = "cloud.whose";
        const float Every = 60f;
        static float _next, _since = -1;      // when iCloud was first there to ask

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern bool CWCloudAvailable();
        [DllImport("__Internal")] static extern void CWCloudSet(string key, string value);
        [DllImport("__Internal")] static extern string CWCloudGet(string key);
        [DllImport("__Internal")] static extern void CWCloudRemove(string key);
        [DllImport("__Internal")] static extern void CWCloudSync();
        public static bool Available { get { try { return CWCloudAvailable(); } catch (Exception) { return false; } } }
        const bool LandsAtOnce = true;      // the key-value store takes a write there and then
        static void Commit(string note, bool force = false) { }
#elif UNITY_ANDROID && !UNITY_EDITOR
        // Android: the same calls on the Google Play Games saved game.
        static bool CWCloudAvailable() { return PlayCloud.Ready; }
        static void CWCloudSet(string key, string value) { PlayCloud.Set(key, value); }
        static string CWCloudGet(string key) { return PlayCloud.Get(key); }
        static void CWCloudRemove(string key) { PlayCloud.Remove(key); }
        static void CWCloudSync() { }
        static void Commit(string note, bool force = false) { PlayCloud.Commit(note, force); }
        public static bool Available { get { return PlayCloud.Ready; } }
        static CloudSave() { PlayCloud.Changed += Recheck; PlayCloud.Landed += OnLanded; }
        const bool LandsAtOnce = false;     // Play Games answers later (PlayCloud.Landed)
#else
        static bool CWCloudAvailable() { return false; }
        static void CWCloudSet(string key, string value) { }
        static string CWCloudGet(string key) { return null; }
        static void CWCloudRemove(string key) { }
        static void CWCloudSync() { }
        static void Commit(string note, bool force = false) { }
        public static bool Available { get { return false; } }
        const bool LandsAtOnce = true;
#endif

        /// <summary>This device, as the meta names it.</summary>
        public static string Me { get { return SystemInfo.deviceUniqueIdentifier; } }

        /// <summary>Saved-at of the newest iCloud save this device took, kept over or wrote itself.</summary>
        public static double Seen
        {
            get { double v; return double.TryParse(PlayerPrefs.GetString(SeenPref, "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }
            set { PlayerPrefs.SetString(SeenPref, value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); PlayerPrefs.DeleteKey(FreshPref); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// Android: this game was begun with nothing saved on the device, before the Google Play Games copy had been
        /// read (it arrives a few seconds after launch). Until the player has taken that copy, kept this game over it,
        /// or the copy turned out to be empty, this game never overwrites it (<see cref="CloudRules.Decide"/>).
        /// </summary>
        public static bool Fresh
        {
            get { return PlayerPrefs.GetInt(FreshPref, 0) != 0; }
            set { if (value) PlayerPrefs.SetInt(FreshPref, 1); else PlayerPrefs.DeleteKey(FreshPref); PlayerPrefs.Save(); }
        }

        /// <summary>The copies this device took, was kept over or wrote (the last dozen).</summary>
        static System.Collections.Generic.List<string> KnownCopies { get { return new System.Collections.Generic.List<string>(PlayerPrefs.GetString(KnownPref, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)); } }
        /// <summary>The player has answered for this copy, or this device wrote it.</summary>
        public static void Know(CloudMeta m)
        {
            if (m == null) return;
            var all = KnownCopies; all.Remove(m.ToString()); all.Add(m.ToString());
            while (all.Count > 12) all.RemoveAt(0);
            PlayerPrefs.SetString(KnownPref, string.Join("\n", all)); PlayerPrefs.SetString(WhosePref, PlayCloud.Supported ? PlayCloud.PlayerId ?? "" : ""); PlayerPrefs.DeleteKey(FreshPref); PlayerPrefs.Save();
        }

        /// <summary>What to do about the cloud copy now that there is a game on this device.</summary>
        public static CloudStep Step(CloudMeta meta)
        {
            if (meta == null) { if (Fresh) Fresh = false; return CloudStep.Upload; }   // nothing there to protect
            // Another Play Games player signed in on this phone: their saved game is theirs, even if this very phone wrote it.
            string whose = PlayerPrefs.GetString(WhosePref, "");
            if (PlayCloud.Supported && whose.Length > 0 && whose != PlayCloud.PlayerId) return CloudStep.Offer;
            return CloudRules.Decide(true, meta, Me, Seen, Fresh, KnownCopies);
        }

        /// <summary>Looks at the cloud copy again and raises <see cref="NewerElsewhere"/> if the player has to choose.
        /// Android calls it when the saved game has been read (after sign-in, and when the app comes back).</summary>
        public static void Recheck()
        {
            if (!Available) return;
            if (ErasePending) { TryErase(); if (EraseDue) return; }      // the copy being deleted is never offered back
            var meta = Meta();
            if (Step(meta) == CloudStep.Offer && NewerElsewhere != null) NewerElsewhere(meta);
        }

        /// <summary>Real time of this device's last upload (0 = never), for Settings.</summary>
        public static double LastPushed
        {
            get { double v; return double.TryParse(PlayerPrefs.GetString(PushedPref, "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }
        }

        /// <summary>Raised when a newer save from another device turns up mid-game (the HUD asks what to do).</summary>
        public static event Action<CloudMeta> NewerElsewhere;

        public static CloudMeta Meta()
        {
            if (!Available || EraseDue) return null;
            return CloudMeta.Parse(CWCloudGet(MetaKey));
        }

        /// <summary>The save in iCloud, or null (none, unreadable, or no iCloud). Call at launch.</summary>
        public static GameState Fetch()
        {
            if (!Available || EraseDue) return null;      // a deleted harbour never comes back from the cloud
            try
            {
                CWCloudSync();
                var packed = CWCloudGet(SaveKey);
                if (string.IsNullOrEmpty(packed)) return null;
                var s = JsonUtility.FromJson<GameState>(Unpack(packed));
                return s != null && s.harbours != null && s.harbours.Count > 0 ? s : null;
            }
            catch (Exception e) { Debug.LogWarning("iCloud save unreadable: " + e.Message); return null; }
        }

        /// <summary>Writes the save to iCloud (at most once a minute unless <paramref name="now"/>), unless another
        /// device has saved since: then <see cref="NewerElsewhere"/> fires and nothing is written.</summary>
        public static void Push(GameState s, int stars, bool now = false)
        {
            if (!now && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Every;
            if (!Available || s == null) return;
            try
            {
                if (EraseDue) DropCopy();      // the deletion still owed goes out with this write: the old harbours never stay
                var meta = Meta();
                // A new game on an iPhone: iCloud may need a moment to bring the old harbour. Nothing is written before it had time to.
                if (_since < 0) _since = Time.realtimeSinceStartup;
                if (Fresh && LandsAtOnce && meta == null && (Time.realtimeSinceStartup - _since < 120 || !string.IsNullOrEmpty(CWCloudGet(SaveKey)))) { CWCloudSync(); return; }
                if (Step(meta) == CloudStep.Offer) { NewerElsewhere?.Invoke(meta); return; }
                var mine = new CloudMeta { SavedAt = s.savedAt, Stars = stars, Device = Me };
                CWCloudSet(SaveKey, Pack(JsonUtility.ToJson(s)));
                CWCloudSet(MetaKey, mine.ToString());
                Commit(stars + (stars == 1 ? " star" : " stars"));
                if (LandsAtOnce) Landed(mine, true);       // Play Games confirms later, through OnLanded
            }
            catch (Exception e) { Debug.LogWarning("iCloud save failed: " + e.Message); }
        }

        /// <summary>A write of this device's is in the cloud: only now does it count as seen (and as the last upload).</summary>
        static void Landed(CloudMeta written, bool hasSave)
        {
            if (EraseDue && CloudRules.EraseLanded(EraseAskedAt, hasSave, written)) { PlayerPrefs.DeleteKey(ErasePref); PlayerPrefs.DeleteKey(EraseWhosePref); PlayerPrefs.Save(); }
            if (written == null || written.Device != Me) return;
            Know(written);
            double seen = CloudRules.SeenAfter(Seen, written, Me);
            if (seen != Seen) Seen = seen;
            PlayerPrefs.SetString(PushedPref, written.SavedAt.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        /// <summary>Android: the saved game as Play Games wrote it.</summary>
        static void OnLanded(string box)
        {
            var d = new System.Collections.Generic.Dictionary<string, string>();
            CloudBox.Read(box ?? "", d);
            string meta;
            d.TryGetValue(MetaKey, out meta);
            Landed(CloudMeta.Parse(meta), d.ContainsKey(SaveKey));
        }

        /// <summary>The player deleted their harbours and the cloud hasn't confirmed its copy gone yet (signed out of
        /// Play Games, offline, or still reading): it is never taken or offered, and goes as soon as it can.</summary>
        public static bool ErasePending { get { return PlayerPrefs.HasKey(ErasePref); } }
        const string EraseWhosePref = "cloud.erase.whose";
        /// <summary>The deletion owed belongs to the Play Games player signed in now (always so on iPhone, where the
        /// cloud is the phone's own iCloud). Someone else's harbours are never touched by it.</summary>
        static bool EraseDue
        {
            get
            {
                if (!ErasePending) return false;
                if (!PlayCloud.Supported) return true;
                if (!PlayerPrefs.HasKey(EraseWhosePref)) return true;      // asked for by a build that didn't note the player: as before
                string whose = PlayerPrefs.GetString(EraseWhosePref, "");
                return whose.Length > 0 && whose == PlayCloud.PlayerId;
            }
        }
        static double EraseAskedAt
        {
            get { double v; return double.TryParse(PlayerPrefs.GetString(ErasePref, "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }
        }

        /// <summary>Removes the save from the cloud (Delete account). Remembered until the cloud confirms it.</summary>
        public static void Erase()
        {
            PlayerPrefs.DeleteKey(FreshPref);
            PlayerPrefs.DeleteKey(SeenPref); PlayerPrefs.DeleteKey(KnownPref); PlayerPrefs.DeleteKey(WhosePref);
            PlayerPrefs.DeleteKey(PushedPref);
            PlayerPrefs.SetString(ErasePref, Math.Max(1, SaveSystem.Now).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.SetString(EraseWhosePref, PlayCloud.KnownPlayer);
            PlayerPrefs.Save();
            TryErase();
        }

        static void TryErase()
        {
            if (!ErasePending || !Available) return;
            if (PlayCloud.Supported && PlayerPrefs.HasKey(EraseWhosePref) && PlayerPrefs.GetString(EraseWhosePref, "").Length == 0)
            {
                // Deleted without ever having signed in to Play Games here: nothing of this player's was put there.
                PlayerPrefs.DeleteKey(ErasePref); PlayerPrefs.DeleteKey(EraseWhosePref); PlayerPrefs.Save(); return;
            }
            if (!EraseDue) return;      // another player is signed in: the deletion waits for its own
            try { DropCopy(); Commit("", true); if (LandsAtOnce) Landed(null, false); }
            catch (Exception e) { Debug.LogWarning("cloud deletion not sent: " + e.Message); }
        }

        static void DropCopy() { CWCloudRemove(SaveKey); CWCloudRemove(MetaKey); }

        static string Pack(string json)
        {
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionMode.Compress))
                {
                    var b = Encoding.UTF8.GetBytes(json);
                    gz.Write(b, 0, b.Length);
                }
                return Convert.ToBase64String(ms.ToArray());
            }
        }

        static string Unpack(string packed)
        {
            using (var ms = new MemoryStream(Convert.FromBase64String(packed)))
            using (var gz = new GZipStream(ms, CompressionMode.Decompress))
            using (var r = new StreamReader(gz, Encoding.UTF8))
                return r.ReadToEnd();
        }
    }
}
