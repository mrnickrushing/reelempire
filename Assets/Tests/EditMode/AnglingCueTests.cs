using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    /// <summary>The reel's main cue has to be enough on its own: a player who only does what the button says (hold for
    /// REEL and HOLD STEADY, let go for RELEASE) lands every kind of fish, at 30 and at 60 frames a second.</summary>
    public sealed class AnglingCueTests
    {
        /// <summary>Plays a fight by the cue at a frame rate. Returns the seconds it took, or -1 if lost or past a minute.</summary>
        static float PlayByCue(Rarity rarity, FightStyle style, uint seed, int fps, float react = 0.12f)
        {
            var f = new Fight(rarity, seed, style);
            float dt = 1f / fps, t = 0, lag = 0; bool hold = true; FightCue seen = f.Cue;
            while (t < 60 && f.State == FightState.Fighting)
            {
                // A person reacts a moment after the cue changes.
                if (f.Cue != seen) { lag += dt; if (lag >= react) { seen = f.Cue; lag = 0; } } else lag = 0;
                hold = seen != FightCue.Release;
                for (float left = dt; left > 0; left -= 1f / 60) f.Step(System.Math.Min(left, 1f / 60), hold);
                t += dt;
            }
            return f.State == FightState.Landed ? t : -1;
        }

        [TestCase(30, 0.12f)]
        [TestCase(60, 0.12f)]
        [TestCase(30, 0.25f)]
        [TestCase(60, 0.25f)]
        public void FollowingTheCueAloneLandsEveryKind(int fps, float react)
        {
            foreach (FightStyle style in System.Enum.GetValues(typeof(FightStyle)))
                for (int r = 0; r <= (int)Rarity.Legendary; r++)
                {
                    int landed = 0; float total = 0;
                    for (uint seed = 1; seed <= 30; seed++) { float t = PlayByCue((Rarity)r, style, seed * 7919, fps, react); if (t >= 0) { landed++; total += t; } }
                    TestContext.Out.WriteLine(style + " " + (Rarity)r + " @" + fps + ": " + landed + "/30, mean " + (landed > 0 ? total / landed : 0).ToString("0.0") + "s");
                    // A slow hand (a quarter second) still lands everything up to rare nearly every time; epics and legends run
                    // hard enough that they want quicker hands, or the warning creak before a run.
                    Assert.GreaterOrEqual(landed, react < 0.2f ? 29 : r >= (int)Rarity.Epic ? 14 : 25, style + " " + (Rarity)r + " at " + fps + " fps, reacting in " + react + " s");
                }
        }

        [Test]
        public void HoldingThroughTheReleaseCueLosesTheBigOnes()
        {
            // The cue matters: holding without a break snaps a legendary line every time.
            int landed = 0;
            for (uint seed = 1; seed <= 30; seed++)
            {
                var f = new Fight(Rarity.Legendary, seed * 7919, FightStyle.Stayer);
                for (int i = 0; i < 3600 && f.State == FightState.Fighting; i++) f.Step(1f / 60, true);
                if (f.State == FightState.Landed) landed++;
            }
            Assert.AreEqual(0, landed);
        }
    }
}
