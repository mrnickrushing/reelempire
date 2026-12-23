using System;
using System.Collections.Generic;
using System.IO;

namespace ReelEmpire.Core
{
    /// <summary>
    /// The save on disk, kept so no moment of a write can lose it. A write goes to <c>.tmp</c> (flushed to the disk),
    /// then takes the save's place in one step, the save before it kept as <c>.bak</c>. Loading takes the newest copy
    /// that reads: the save, a finished <c>.tmp</c> a write left behind, or the backup. Reading the JSON is the caller's
    /// (<paramref name="read"/> returns null for anything it can't use), so this has no Unity in it and is tested as is.
    /// </summary>
    public static class SaveFiles
    {
        public static string Temp(string path) { return path + ".tmp"; }
        public static string Backup(string path) { return path + ".bak"; }

        public static void Write(string path, string text)
        {
            string tmp = Temp(path), bak = Backup(path);
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var w = new StreamWriter(f))
            {
                w.Write(text);
                w.Flush();
                f.Flush(true);      // on the disk before it replaces anything
            }
            if (!File.Exists(path)) { File.Move(tmp, path); return; }
            try { File.Replace(tmp, path, bak, true); }      // one rename: the save is never missing
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException || e is UnauthorizedAccessException)
            {
                // Where Replace isn't there: keep the old save as the backup first, so a crash in between still
                // leaves a whole save (the backup) and the finished .tmp, both of which Load reads.
                File.Copy(path, bak, true);
                File.Delete(path);
                File.Move(tmp, path);
            }
        }

        /// <summary>The newest copy that reads, or null when there is none. Newest by the order they were written, not by
        /// the clock stamped inside them: a <c>.tmp</c> is only ever left by a write that finished after the save, and the
        /// backup is always the save before it. (By timestamp, a phone clock put back made the backup look newer.)</summary>
        public static GameState Load(string path, Func<string, GameState> read)
        {
            foreach (var p in new[] { Temp(path), path, Backup(path) })
            {
                GameState s = null;
                try { if (File.Exists(p)) s = read(File.ReadAllText(p)); }
                catch (Exception) { s = null; }
                if (s != null) return s;
            }
            return null;
        }

        public static void Delete(string path)
        {
            foreach (var p in new[] { path, Temp(path), Backup(path) })
                try { if (File.Exists(p)) File.Delete(p); } catch (Exception) { }
        }
    }
}
