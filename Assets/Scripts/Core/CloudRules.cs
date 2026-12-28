using System.Globalization;

namespace ReelEmpire.Core
{
    /// <summary>What sits beside the save in iCloud: when it was saved, how many stars it has and which device wrote it.</summary>
    public sealed class CloudMeta
    {
        public double SavedAt;
        public int Stars;
        public string Device;

        public override string ToString()
        {
            return SavedAt.ToString("R", CultureInfo.InvariantCulture) + "|" + Stars + "|" + Device;
        }

        public static CloudMeta Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var p = s.Split('|');
            if (p.Length < 3) return null;
            double at; int lv;
            if (!double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out at)) return null;
            int.TryParse(p[1], out lv);
            return new CloudMeta { SavedAt = at, Stars = lv, Device = p[2] };
        }
    }

    public enum CloudStep
    {
        Upload,   // ours is the one to keep: write it to iCloud
        Adopt,    // nothing here yet: continue from the iCloud save at once (a new phone)
        Offer,    // another device saved since we last looked: ask before replacing either
    }

    /// <summary>
    /// When the iCloud copy of the save wins. A device never overwrites a save another device wrote after the last
    /// one this device took, kept or wrote itself ("seen"), so a new game started before iCloud has caught up can't
    /// wipe a long-running harbour: the player is asked instead.
    /// <para>On Android the cloud copy (Google Play Games) is read over the network after launch, so a reinstalled or
    /// new phone has already started a new game when it turns up: that game is <paramref name="fresh"/> (begun before
    /// the cloud copy was ever seen) and never overwrites one, whichever device wrote it.</para>
    /// </summary>
    public static class CloudRules
    {
        /// <param name="known">The copies this device took, was kept over or wrote itself (their meta text). Any other copy is
        /// somebody's progress, whatever its date: a clock that was wrong, or a harbour from before this phone, proves nothing.</param>
        public static CloudStep Decide(bool haveLocal, CloudMeta cloud, string me, double seen, bool fresh = false, System.Collections.Generic.ICollection<string> known = null)
        {
            if (cloud == null) return CloudStep.Upload;
            if (!haveLocal) return CloudStep.Adopt;
            if (fresh) return CloudStep.Offer;
            if (known != null && known.Count > 0) return cloud.Device == me || known.Contains(cloud.ToString()) ? CloudStep.Upload : CloudStep.Offer;
            if (cloud.Device != me && cloud.SavedAt > seen + 1) return CloudStep.Offer;
            return CloudStep.Upload;
        }

        /// <summary>"Seen" after the cloud has confirmed a write (iCloud at once, Google Play Games when it answers).
        /// Only a write that landed moves it: one sent but refused because another device saved first must not, or the
        /// next look would take that device's save for an older one and write over it.</summary>
        public static double SeenAfter(double seen, CloudMeta landed, string me)
        {
            return landed != null && landed.Device == me && landed.SavedAt > seen ? landed.SavedAt : seen;
        }

        /// <summary>A deletion asked for at <paramref name="askedAt"/> is done once the cloud holds no save, or only one
        /// written after it (the new game's).</summary>
        public static bool EraseLanded(double askedAt, bool hasSave, CloudMeta landed)
        {
            return !hasSave || landed != null && landed.SavedAt >= askedAt;
        }
    }
}
