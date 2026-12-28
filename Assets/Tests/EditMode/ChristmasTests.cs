using System;
using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    public class ChristmasTests
    {
        static double At(int month, int day, int hour = 12, int year = 2026) { return new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(); }

        /// <summary>A game past Marta's lessons, its clock movable through <paramref name="clock"/>.</summary>
        static Sim Game(double[] clock)
        {
            var s = new Sim(GameState.New()); s.RealNow = () => clock[0];
            s.State.goalIndex = 12; s.State.tutorialStep = 2;
            return s;
        }

        [Test]
        public void TheSeasonRunsFromTheFirstToTheTwentySixthOfDecemberByThePlayersOwnDate()
        {
            var t = new[] { At(11, 30, 23) }; var s = Game(t);
            Assert.IsFalse(s.ChristmasSeason);
            t[0] = At(12, 1, 0); Assert.IsTrue(s.ChristmasSeason); Assert.AreEqual(26, s.ChristmasDaysLeft); Assert.AreEqual(1, s.AdventToday);
            t[0] = At(12, 26, 23); Assert.IsTrue(s.ChristmasSeason); Assert.AreEqual(1, s.ChristmasDaysLeft); Assert.AreEqual(0, s.AdventToday, "no door on the 26th");
            t[0] = At(12, 27, 0); Assert.IsFalse(s.ChristmasSeason); Assert.AreEqual(0, s.ChristmasDaysLeft);
            // 11 pm on 30 November in London is already the 1st in Tokyo.
            t[0] = At(11, 30, 23); s.UtcOffset = 9 * 3600; Assert.IsTrue(s.ChristmasSeason);
        }

        [Test]
        public void ANewPlayerSeesTheSnowButTheFishAndCalendarWaitForMartasLessons()
        {
            var t = new[] { At(12, 5) }; var s = new Sim(GameState.New()); s.RealNow = () => t[0];
            Assert.IsTrue(s.ChristmasSeason);
            Assert.IsFalse(s.ChristmasActive);
            Assert.AreEqual(-1, s.AdventCost(5));
            Assert.IsFalse(s.ChristmasWelcomeDue);
            for (int i = 0; i < 400; i++) Assert.IsFalse(Sim.IsFestive(s.HandBite(1)), "no festive fish while Marta is teaching");
            s.State.goalIndex = 12;
            Assert.IsTrue(s.ChristmasActive);
            Assert.IsTrue(s.ChristmasWelcomeDue);
            s.ChristmasWelcomed(); Assert.IsFalse(s.ChristmasWelcomeDue, "once a day");
            t[0] += 86400; Assert.IsTrue(s.ChristmasWelcomeDue);
        }

        [Test]
        public void TodaysDoorIsFreeAMissedOneCostsGemsAndTomorrowsStaysShut()
        {
            var t = new[] { At(12, 6) }; var s = Game(t);
            Assert.AreEqual(25, Sim.Advent.Length);
            Assert.IsTrue(s.AdventWaiting);
            Assert.AreEqual(0, s.AdventCost(6));
            Assert.AreEqual(Sim.MissedDoorGems, s.AdventCost(2));
            Assert.AreEqual(-1, s.AdventCost(7), "not yet");
            Assert.IsNull(s.OpenAdvent(7));
            int gems = s.State.gems;
            var a = s.OpenAdvent(6);
            Assert.IsNotNull(a); Assert.AreEqual(Sim.Advent[5], a);
            Assert.AreEqual(1, s.LastAdventCards.Count, "door 6 is a crew chest");
            Assert.AreEqual(1, s.State.crew.Count);
            Assert.AreEqual(gems, s.State.gems);
            Assert.IsTrue(s.AdventOpened(6)); Assert.IsFalse(s.AdventWaiting);
            Assert.IsNull(s.OpenAdvent(6), "once");
            s.State.gems = 5; Assert.IsNull(s.OpenAdvent(1), "a missed door needs its gems");
            s.State.gems = 50; Assert.IsNotNull(s.OpenAdvent(1));
            Assert.AreEqual(50 - Sim.MissedDoorGems + Sim.Advent[0].Gems, s.State.gems);
            Assert.AreEqual(2, s.AdventOpenedCount);
            // Missed doors still open on the 26th; after it, nothing does.
            t[0] = At(12, 26); Assert.AreEqual(Sim.MissedDoorGems, s.AdventCost(25));
            t[0] = At(12, 27); Assert.AreEqual(-1, s.AdventCost(25));
            // Next year's calendar starts shut.
            t[0] = At(12, 1, 12, 2027); Assert.AreEqual(0, s.AdventOpenedCount); Assert.IsTrue(s.AdventWaiting);
        }

        [Test]
        public void EveryDoorPaysWhatItSays()
        {
            var t = new[] { At(12, 25) }; var s = Game(t);
            s.State.gems = 1000; s.State.wrenches = 0;
            int tokens = s.State.tokens, gems = s.State.gems, cards = 0, chests = 0, wrenches = 0, tok = 0, gemsIn = 0;
            for (int d = 1; d <= 25; d++)
            {
                var a = s.OpenAdvent(d); Assert.IsNotNull(a, "door " + d);
                Assert.IsNotEmpty(a.Text);
                Assert.IsTrue(a.Gems + a.Chests + a.Wrenches + a.Tokens > 0 || a.WarpHours > 0, "door " + d + " holds something");
                cards += s.LastAdventCards.Count; chests += a.Chests; wrenches += a.Wrenches; tok += a.Tokens; gemsIn += a.Gems;
            }
            Assert.AreEqual(chests, cards);
            Assert.AreEqual(gems - 24 * Sim.MissedDoorGems + gemsIn, s.State.gems);
            Assert.AreEqual(tokens + tok + chests, s.State.tokens, "a token with every chest too");
            Assert.AreEqual(Math.Min(Sim.WrenchesHeld, wrenches), s.State.wrenches);
        }

        [Test]
        public void FestiveFishBiteInEveryWaterOnlyInTheSeasonAndOnlyAHandLineBringsTheBigOnes()
        {
            var t = new[] { At(12, 10) }; var s = Game(t);
            Assert.AreEqual(5, Sim.FestiveFish.Count);
            for (int r = 0; r < 5; r++) Assert.AreEqual(1, Sim.FestiveFish.FindAll(f => (int)f.Rarity == r).Count);
            int hand = 0, festive = 0; var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 20000; i++) { var sp = s.HandBite(0.5); hand++; if (Sim.IsFestive(sp)) { festive++; seen.Add(sp.Id); } }
            Assert.That(festive / (double)hand, Is.EqualTo(Sim.FestiveHandChance).Within(0.02));
            Assert.AreEqual(5, seen.Count, "all five come to a hand line");
            // Out of season nothing festive bites.
            // (Sunday the 27th still belongs to the Christmas Derby, whose rules are about these fish.)
            t[0] = At(12, 28); var s2 = Game(t);
            for (int i = 0; i < 3000; i++) Assert.IsFalse(Sim.IsFestive(s2.HandBite(1)));
        }

        [Test]
        public void BoatsNeverBringTheFestiveEpicOrLegend()
        {
            var t = new[] { At(12, 10) }; var s = Game(t);
            var m = typeof(Sim).GetMethod("FestiveBite", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int n = 0;
            for (int i = 0; i < 50000; i++) { var sp = (SpeciesDef)m.Invoke(s, new object[] { false }); if (sp != null) { n++; Assert.Less((int)sp.Rarity, (int)Rarity.Epic); } }
            Assert.That(n / 50000.0, Is.EqualTo(Sim.FestiveBoatChance).Within(0.004), "a boat brings one in now and then");
        }

        [Test]
        public void TheChristmasCatchPutsASnowmanOnTheQuayEveryChristmas()
        {
            var t = new[] { At(12, 10) }; var s = Game(t);
            var c = Array.Find(Sim.Collections, x => x.Id == "christmas");
            Assert.IsTrue(s.CollectionShown(c));
            foreach (var f in Sim.FestiveFish) { Assert.IsFalse(s.CollectionDone(c)); s.State.species.Add(new SpeciesEntry { id = f.Id, count = 1, best = f.MinKg }); }
            Assert.AreEqual(5, s.FestiveCaught);
            int gems = s.State.gems;
            Assert.IsTrue(s.ClaimCollection("christmas"));
            Assert.AreEqual(gems + c.Gems, s.State.gems);
            Assert.Contains("snowman", s.Decor);
            t[0] = At(3, 1, 12, 2027);
            Assert.IsFalse(s.Decor.Contains("snowman"), "packed away until December");
            Assert.IsTrue(s.CollectionShown(c), "still listed once done");
            var fresh = Game(t); Assert.IsFalse(fresh.CollectionShown(c), "not listed out of season before it is started");
        }

        [Test]
        public void TheDecemberWeekendsAreTheChristmasDerbyAndFestiveFishCountTenTimes()
        {
            var t = new[] { At(12, 5) }; var s = Game(t);       // Saturday 5 December 2026
            Assert.IsTrue(s.DerbyOn);
            Assert.AreEqual(DerbyFormat.Christmas, s.DerbyFormatNow);
            var holly = Sim.FestiveFish[0]; var bream = Book.In("lake")[4];
            Assert.AreEqual(Sim.DerbyPoints[0] * 10, s.DerbyPointsFor(holly, false));
            Assert.AreEqual(Sim.DerbyPoints[0], s.DerbyPointsFor(bream, false));
            t[0] = At(11, 28); Assert.IsTrue(s.DerbyOn); Assert.AreNotEqual(DerbyFormat.Christmas, s.DerbyFormatNow, "November is an ordinary weekend");
            t[0] = At(12, 26); Assert.AreEqual(DerbyFormat.Christmas, s.DerbyFormatNow, "the 25th-27th is the last Christmas Derby");
            t[0] = At(1, 2, 12, 2027); Assert.AreNotEqual(DerbyFormat.Christmas, s.DerbyFormatNow);
            Assert.AreEqual(Sim.FormatNames.Length, Sim.FormatRules.Length);
        }

        [Test]
        public void AFestiveFishHasAPlanAndARecordNoteWithoutAWater()
        {
            var t = new[] { At(12, 10) }; var s = Game(t);
            foreach (var f in Sim.FestiveFish)
            {
                var p = s.Plan(f);
                Assert.IsNotEmpty(p.Next); Assert.IsFalse(p.CanApply);
                s.State.species.Add(new SpeciesEntry { id = f.Id, count = 1, best = f.MaxKg });
                Assert.DoesNotThrow(() => s.RecordNote(f));
                Assert.IsTrue(s.Pin(f.Id));
            }
            StringAssert.Contains("hand", s.Plan(Sim.FestiveFish[4]).Next);
            t[0] = At(6, 1, 12, 2027); StringAssert.Contains("December", s.Plan(Sim.FestiveFish[0]).Next);
            Assert.AreEqual(16, Book.In("lake").Count, "the waters' pages are untouched");
        }
    }
}
