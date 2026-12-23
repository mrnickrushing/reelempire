using System;
using System.IO;
using ReelEmpire.Core;
using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>The save file: JSON in the app's own folder, kept by <see cref="SaveFiles"/> (a temp file that takes the
    /// save's place in one step, the last good save kept as a backup, and whichever copy is newest read back).</summary>
    public static class SaveSystem
    {
        static string Path { get { return System.IO.Path.Combine(Application.persistentDataPath, "reelempire_save.json"); } }

        public static double Now { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0; } }

        public static GameState Load()
        {
            try
            {
                var s = SaveFiles.Load(Path, Read);
                if (s != null) s.Repair();
                return s;
            }
            catch (Exception e) { Debug.LogWarning("[ReelEmpire] save unreadable: " + e.Message); return null; }
        }

        /// <summary>Writes the save; false when it didn't reach the disk (full storage, most likely).</summary>
        public static bool Save(GameState s)
        {
            try
            {
                s.savedAt = Now;
                SaveFiles.Write(Path, JsonUtility.ToJson(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[ReelEmpire] save failed: " + e.Message); return false; }
        }

        /// <summary>A copy that parses into a real save, or null.</summary>
        static GameState Read(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var s = JsonUtility.FromJson<GameState>(json);
            return s != null && s.savedAt > 0 ? s : null;
        }

        public static void Delete() { SaveFiles.Delete(Path); }
    }
}
