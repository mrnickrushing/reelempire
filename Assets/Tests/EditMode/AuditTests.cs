using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    /// <summary>The fixes from the 1.0.1 audit: saves that survive any moment of a write, paid purchases that always
    /// arrive, season passes for the season they were bought in, and the rest that follow.</summary>
    public class AuditTests
    {
        // ---- the save on disk ----

        static string _dir;
        [SetUp] public void MakeDir() { _dir = Path.Combine(Path.GetTempPath(), "reel-audit-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void DropDir() { try { Directory.Delete(_dir, true); } catch (Exception) { } }

        static string Save(double at) { return "save:" + at.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        static GameState Read(string text)
        {
            if (!text.StartsWith("save:")) return null;
            return new GameState { savedAt = double.Parse(text.Substring(5), System.Globalization.CultureInfo.InvariantCulture) };
        }

        [Test]
        public void AClockPutBackDoesNotMakeTheBackupWin()
        {
            string p = Path.Combine(_dir, "s.json");
            SaveFiles.Write(p, Save(500));      // saved while the phone's clock ran ahead
            SaveFiles.Write(p, Save(100));      // the clock corrected: the newer save carries the earlier time
            Assert.AreEqual(100, SaveFiles.Load(p, Read).savedAt);
        }

        [Test]
        public void EachWriteKeepsTheSaveBeforeItAsABackup()
        {
            string p = Path.Combine(_dir, "s.json");
            SaveFiles.Write(p, Save(1));
            SaveFiles.Write(p, Save(2));
            Assert.AreEqual(2, SaveFiles.Load(p, Read).savedAt);
            Assert.AreEqual(Save(1), File.ReadAllText(SaveFiles.Backup(p)));
            Assert.IsFalse(File.Exists(SaveFiles.Temp(p)));
        }

        [TestCase("tmp half written")]
        [TestCase("tmp finished, not yet in place")]
        [TestCase("save gone, tmp finished")]
        [TestCase("save gone, tmp half written")]
        [TestCase("save broken")]
        public void AWriteCutShortAtAnyStepLeavesASaveToLoad(string moment)
        {
            string p = Path.Combine(_dir, "s.json"), tmp = SaveFiles.Temp(p), bak = SaveFiles.Backup(p);
            File.WriteAllText(bak, Save(1));
            File.WriteAllText(p, Save(2));
            double expect = 2;
            switch (moment)
            {
                case "tmp half written": File.WriteAllText(tmp, "sav"); break;
                case "tmp finished, not yet in place": File.WriteAllText(tmp, Save(3)); expect = 3; break;
                case "save gone, tmp finished": File.Delete(p); File.WriteAllText(tmp, Save(3)); expect = 3; break;
                case "save gone, tmp half written": File.Delete(p); File.WriteAllText(tmp, "sa"); expect = 1; break;
                case "save broken": File.WriteAllText(p, "{\"cash\":"); expect = 1; break;
            }
            var s = SaveFiles.Load(p, Read);
            Assert.IsNotNull(s, moment);
            Assert.AreEqual(expect, s.savedAt, moment);
            SaveFiles.Write(p, Save(4));      // and the next write goes through from there
            Assert.AreEqual(4, SaveFiles.Load(p, Read).savedAt);
        }

        [Test]
        public void DeleteTakesEveryCopy()
        {
            string p = Path.Combine(_dir, "s.json");
            SaveFiles.Write(p, Save(1)); SaveFiles.Write(p, Save(2)); File.WriteAllText(SaveFiles.Temp(p), Save(3));
            SaveFiles.Delete(p);
            Assert.IsNull(SaveFiles.Load(p, Read));
        }

        // ---- purchases ----

        const string Small = "reelempire.gems.small", Pack = "reelempire.starter", Pass = "reelempire.season";

        [Test]
        public void ACancelledRetryLeavesTheFirstAttemptWaitingForItsReceipt()
        {
            var s = TestGame.New();
            string first = s.BeginPurchase(Small);       // charged, but the answer never came back
            string retry = s.BeginPurchase(Small);
            s.EndAttempt(retry);                          // the retry is cancelled
            Assert.IsTrue(s.HasPendingPurchases);
            var got = s.ReconcilePurchases(new[] { new StoreReceipt(Small, "late-1", 1_700_000_010) });
            Assert.AreEqual(1, got.Count);
            Assert.AreEqual(100, s.State.gems);
            Assert.IsFalse(s.State.pending.Exists(x => x.id == first));
        }

        [Test]
        public void TwoAttemptsAndTwoReceiptsPayTwice()
        {
            var s = TestGame.New();
            s.BeginPurchase(Small); s.BeginPurchase(Small);
            s.ReconcilePurchases(new[] { new StoreReceipt(Small, "a", 1_700_000_010), new StoreReceipt(Small, "b", 1_700_000_020) });
            Assert.AreEqual(200, s.State.gems);
            Assert.IsFalse(s.HasPendingPurchases);
        }

        [Test]
        public void ARestoreBeforeThePacksReceiptStillPaysItsGems()
        {
            var s = TestGame.New();
            s.BeginPurchase(Pack);
            Assert.AreEqual(1, s.RestoreOwned(new[] { Pack }));      // ownership arrived first (sign in, restore)
            Assert.AreEqual(0, s.State.gems);
            Assert.IsTrue(s.Owns(Pack));
            s.ReconcilePurchases(new[] { new StoreReceipt(Pack, "p1", 1_700_000_005) });
            Assert.AreEqual(250, s.State.gems, "the pack's gems, once");
            s.ReconcilePurchases(new[] { new StoreReceipt(Pack, "p1", 1_700_000_005) });
            Assert.AreEqual(250, s.State.gems);
            Assert.IsFalse(s.HasPendingPurchases);
        }

        [Test]
        public void RestoreReopensThisSeasonsPassAndNoOlderOne()
        {
            var s = TestGame.New();
            double now = Sim.SeasonLength * (s.SeasonIndex + 0.5);
            Assert.AreEqual(0, s.RestoreSeasonPass(new[] { new StoreReceipt("reelempire.season", "old", now - Sim.SeasonLength) }));
            Assert.IsFalse(s.SeasonPremium);
            Assert.AreEqual(1, s.RestoreSeasonPass(new[] { new StoreReceipt("reelempire.season", "cur", now) }));
            Assert.IsTrue(s.SeasonPremium);
            Assert.AreEqual(0, s.RestoreSeasonPass(new[] { new StoreReceipt("reelempire.season", "cur", now) }));
        }

        [Test]
        public void EraseAndRestoreStillMintsNothing()
        {
            var s = TestGame.New();
            s.RestoreOwned(new[] { Pack });
            s.ReconcilePurchases(new[] { new StoreReceipt(Pack, "old", 1_600_000_000) });     // no attempt waiting for it
            Assert.AreEqual(0, s.State.gems);
            s.BeginPurchase(Small);
            s.ReconcilePurchases(new[] { new StoreReceipt(Pack, "old", 1_600_000_000) });
            Assert.AreEqual(0, s.State.gems, "a pack receipt from before can't pay against a different attempt");
        }

        [Test]
        public void ASeasonPassApprovedAfterTheRolloverOpensTheSeasonItWasBoughtIn()
        {
            double t = Sim.SeasonLength * 742 + Sim.SeasonLength - 3600;      // the last hour of season 742
            var s = TestGame.New(t); s.RealNow = () => t;
            s.AddSeasonPoints(Sim.TierNeed(0) + Sim.TierNeed(1) + Sim.TierNeed(2));
            Assert.AreEqual(3, s.SeasonTier);
            s.BeginPurchase(Pass);
            t += 7200;                                                        // approved in season 743
            Assert.AreEqual(743, s.SeasonIndex);
            s.ReconcilePurchases(new[] { new StoreReceipt(Pass, "pass", t) });
            Assert.IsFalse(s.SeasonPremium, "743's premium track isn't what was bought");
            Assert.IsTrue(s.LastSeasonPremium, "742's is");
            Assert.AreEqual(3, s.LastSeasonTier);
            int gems = s.State.gems;
            Assert.IsNotNull(s.ClaimLastSeason(0, true));
            Assert.Greater(s.State.gems, gems);
        }

        [Test]
        public void TiersEarnedAndNotClaimedOutliveTheRollover()
        {
            double t = Sim.SeasonLength * 100 + 10;
            var s = TestGame.New(t); s.RealNow = () => t;
            s.AddSeasonPoints(100_000);
            int earned = s.SeasonTier;
            Assert.AreEqual(Sim.SeasonTiers, earned);
            s.ClaimSeason(0, false);
            t += Sim.SeasonLength;
            Assert.AreEqual(0, s.SeasonTier, "a new season starts from nothing");
            Assert.AreEqual(earned - 1, s.SeasonWaiting, "the closed season's other free rewards are still there");
            int gems = s.State.gems;
            for (int i = 1; i < earned; i++) Assert.IsNotNull(s.ClaimLastSeason(i, false), "tier " + i);
            Assert.Greater(s.State.gems, gems);
            Assert.AreEqual(0, s.SeasonWaiting);
        }

        [Test]
        public void TwoRolloversPayWhatTheOlderSeasonStillOwed()
        {
            double t = Sim.SeasonLength * 100 + 10;
            var s = TestGame.New(t); s.RealNow = () => t;
            s.AddSeasonPoints(Sim.TierNeed(0) + 1);          // tier 0's 5 gems, never claimed
            t += Sim.SeasonLength; Assert.AreEqual(1, s.SeasonWaiting);
            t += Sim.SeasonLength;
            int gems = s.State.gems;
            Assert.AreEqual(0, s.SeasonWaiting);
            Assert.AreEqual(gems + 5, s.State.gems, "paid out on the way, not lost");
        }

        // ---- the cloud copy ----

        [Test]
        public void ARefusedWriteDoesNotHideAnotherDevicesNewerSave()
        {
            const string me = "phone", other = "tablet";
            double seen = 100;
            // This phone sends a save stamped 200, but the tablet saved at 150 first: Play Games refuses the write.
            // Nothing landed, so nothing moves.
            seen = CloudRules.SeenAfter(seen, null, me);
            var tablet = new CloudMeta { SavedAt = 150, Device = other };
            Assert.AreEqual(CloudStep.Offer, CloudRules.Decide(true, tablet, me, seen), "the tablet's save is offered, not written over");
            // Had "seen" moved when the write was queued (the old way), the retry would have written over it.
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, tablet, me, 200));
            // A write that did land moves it.
            Assert.AreEqual(200, CloudRules.SeenAfter(seen, new CloudMeta { SavedAt = 200, Device = me }, me));
            Assert.AreEqual(100, CloudRules.SeenAfter(seen, new CloudMeta { SavedAt = 300, Device = other }, me), "another device's write is never ours");
        }

        [Test]
        public void ADeletionIsDoneOnlyWhenTheCloudNoLongerHoldsTheOldSave()
        {
            const double asked = 1000;
            Assert.IsTrue(CloudRules.EraseLanded(asked, false, null), "the copy is gone");
            Assert.IsTrue(CloudRules.EraseLanded(asked, true, new CloudMeta { SavedAt = 1005, Device = "phone" }), "the new game's save replaced it");
            Assert.IsFalse(CloudRules.EraseLanded(asked, true, new CloudMeta { SavedAt = 900, Device = "phone" }), "the old save is still there");
            Assert.IsFalse(CloudRules.EraseLanded(asked, true, null));
        }

        // ---- the book after sailing on ----

        static void SailOn(Sim s)
        {
            while (s.H.berths.Count < Content.Berths.Length) { s.H.cash += 1e30; s.UnlockBerth(); }
            s.H.cash = s.SailCost(s.H);
            Assert.IsTrue(s.OpenNextHarbour());
        }

        [Test]
        public void AWaterSailedFromStillGivesItsFishToAHandLine()
        {
            var s = TestGame.New();
            string lake = s.H.id;
            SailOn(s);
            var missing = s.OldWaterMissing();
            Assert.AreEqual(Book.In(lake).Count, missing.Count, "the whole lake page is still to find");
            int old = 0;
            for (int i = 0; i < 10000; i++) { var sp = s.HandBite(0.6); if (sp.Harbour == lake) old++; }
            Assert.Greater(old, 300, "strays from the lake take the hand line");
            Assert.Less(old, 2000, "but the water on screen is still where most bites come from");
        }

        [Test]
        public void TheTargetFromAnOldWaterComesFarMoreOften()
        {
            var s = TestGame.New();
            string lake = s.H.id;
            SailOn(s);
            var target = s.OldWaterMissing().FindAll(s.Biting).First();
            s.Pin(target.Id);
            int hits = 0;
            for (int i = 0; i < 2000; i++) if (s.HandBite(0.6) == target) hits++;
            Assert.Greater(hits, 500);
            s.LandByHand(target);
            Assert.IsNotNull(s.Entry(target.Id), "in the book");
            Assert.IsFalse(s.OldWaterMissing().Contains(target));
        }

        [Test]
        public void TheSailOnPromptKnowsWhatIsLeftUndone()
        {
            var s = TestGame.New();
            Assert.AreEqual(Book.In(s.H.id).Count, s.MissingHere.Count);
            s.State.species.Add(new SpeciesEntry { id = Book.In(s.H.id)[0].Id, count = 1 });
            Assert.AreEqual(Book.In(s.H.id).Count - 1, s.MissingHere.Count);
        }

        // ---- product orders ----

        [Test]
        public void ATruckCountsTheProductItCarriedAndOnlyOnceSold()
        {
            var s = TestGame.New();
            var h = s.H;
            h.goodsOwned |= (1 << 1) | (1 << 2);
            var cleaned = new Order { kind = (int)OrderKind.Product, harbour = h.id, goods = 1, need = 100 };
            var fillets = new Order { kind = (int)OrderKind.Product, harbour = h.id, goods = 2, need = 100 };
            s.State.orders.Clear(); s.State.orders.Add(cleaned); s.State.orders.Add(fillets);
            Assert.IsTrue(s.SetGoods(1));
            h.raw = 2.5;
            for (int i = 0; i < 2000 && h.raw > 1e-9; i++) s.Tick(0.1);
            Assert.AreEqual(2.5, h.done, 1e-6, "2.5 units of cleaned fish made");
            Assert.IsTrue(s.SetGoods(2));                    // switch to fillets before the truck comes
            Assert.IsTrue(s.TapMarket());
            Assert.AreEqual(0, cleaned.have, 1e-9, "nothing counts until the truck has sold");
            for (int i = 0; i < 400; i++) s.Tick(0.1);
            Assert.AreEqual(2.5, cleaned.have, 1e-6, "the cleaned fish fill the cleaned order");
            Assert.AreEqual(0, fillets.have, 1e-9, "and not the fillet order");
        }

        // ---- the welcome-back payout ----

        static Sim Earning()
        {
            var s = TestGame.New(); s.H.cash = 1e7;
            s.HireSkipper(Stage.Berth, 0); s.HireSkipper(Stage.Dock); s.HireSkipper(Stage.Market);
            Assert.Greater(s.IdleRate(s.H), 0);
            return s;
        }

        [Test]
        public void TheWelcomeBackPayoutSurvivesTheGameClosingBeforeItIsCollected()
        {
            var s = Earning();
            double owed = s.NoteAway(3600);
            Assert.Greater(owed, 0);
            // An autosave with the card open, then the game is closed and opened a minute later.
            var reloaded = new Sim(s.State); double t = 1_700_000_060; reloaded.RealNow = () => t;
            Assert.AreEqual(owed, reloaded.AwayOwed, 1e-9, "still owed, at the same amount");
            Assert.AreEqual(owed, reloaded.NoteAway(30), 1e-9, "half a minute more adds nothing");
            double cash = reloaded.H.cash;
            Assert.AreEqual(owed, reloaded.ClaimAway(reloaded.AwayClaim), 1e-9);
            Assert.AreEqual(cash + owed, reloaded.H.cash, 1e-6);
            Assert.AreEqual(0, reloaded.AwayOwed);
        }

        [Test]
        public void AWelcomeBackPayoutIsPaidOnce()
        {
            var s = Earning();
            s.NoteAway(3600);
            long claim = s.AwayClaim;
            Assert.Greater(s.ClaimAway(claim), 0);
            Assert.AreEqual(0, s.ClaimAway(claim), "a second tap pays nothing");
            s.NoteAway(3600);
            Assert.AreEqual(0, s.ClaimAway(claim), "an old card's button can't take the new payout");
            Assert.Greater(s.ClaimAway(s.AwayClaim), 0);
        }

        [Test]
        public void TimeAwayTwiceBeforeCollectingAddsUpToTheCap()
        {
            var s = Earning();
            double one = s.AwayEarnings(3600);
            s.NoteAway(3600); s.NoteAway(3600);
            Assert.AreEqual(2 * one, s.AwayOwed, one * 1e-9);
            s.NoteAway(1e7);
            Assert.AreEqual(s.AwayEarnings(s.AwayCap), s.AwayOwed, one * 1e-6, "never past the cap in all");
        }

        // ---- voyages and previews ----

        [Test]
        public void AVoyageBringsHomeWhatItWasQuotedWhenItSetOut()
        {
            var s = Earning();
            s.State.renovations = 1; s.State.voyages.Clear();
            double quote = s.VoyageCash(Sim.Voyages[0]);
            Assert.IsTrue(s.StartVoyage(0));
            s.H.berths[0].level += 50;                      // the harbour grows while the boat is out
            Assert.AreEqual(quote, s.VoyageWorth(s.State.voyages[0]), quote * 1e-9, "the quote holds");
            double t = 1_700_000_000 + 4000; s.RealNow = () => t;
            Assert.AreEqual(quote, s.CollectVoyage(0), quote * 1e-9);
        }

        [Test]
        public void TheLedgerPreviewCountsOnlyTheWaterThatEarns()
        {
            var s = TestGame.New();
            SailOn(s);
            s.State.harbours[0].cash = 0;
            string text = s.PurchaseBenefit("reelempire.ledger");
            double pace = s.RewardRate(s.H);
            if (pace > 0) StringAssert.Contains(Format.Money(pace * 60), text);
            else Assert.IsNull(text, "nothing earns yet in the new water, so the preview promises nothing");
        }

        // ---- the Variety Derby ----

        static Sim AtVarietyDerby(string water)
        {
            var s = TestGame.New();
            for (long d = 0; d < 200; d++)
                if (Sim.FormatOf(d) == DerbyFormat.Variety)
                {
                    double t = 86400 + d * 7 * 86400 + 3600; s.RealNow = () => t;
                    if (water != null) { s.State.harbours[0] = GameState.NewHarbour(Content.HarbourIndex(water)); }
                    Assert.IsTrue(s.DerbyOn);
                    return s;
                }
            Assert.Fail("no Variety Derby");
            return null;
        }

        [TestCase("lake")]
        [TestCase("arctic")]
        public void EveryVarietyGoalCanBeReachedFromTheWaterYouAreIn(string water)
        {
            var s = AtVarietyDerby(water);
            long all = 0; foreach (var sp in Book.In(s.H.id)) all += s.DerbyPointsFor(sp, true);
            Assert.AreEqual(s.VarietyReach, all);
            Assert.LessOrEqual(s.DerbyGoal(Sim.DerbyGoals.Length - 1), all, "the last goal is within every kind once");
            for (int i = 0; i < Sim.DerbyRivals; i++) Assert.LessOrEqual(s.RivalScore(s.DerbyIndex, i, 1), all, "no rival beats every kind once");
        }

        [Test]
        public void AVarietyRepeatCountsOnlyAsANewPersonalRecord()
        {
            var s = AtVarietyDerby(null);
            var sp = Book.In(s.H.id)[0];
            var first = s.LandByHand(sp);
            long after = s.DerbyScore;
            Assert.AreEqual(Sim.DerbyPoints[(int)sp.Rarity] * 20, after);
            s.Entry(sp.Id).best = float.MaxValue;                // a repeat that can't beat the record
            s.LandByHand(sp);
            Assert.AreEqual(after, s.DerbyScore);
            s.Entry(sp.Id).best = 0;                             // one that does
            s.LandByHand(sp);
            Assert.AreEqual(after + Sim.DerbyPoints[(int)sp.Rarity] * 2, s.DerbyScore);
        }

        // ---- the guide at the caps ----

        [Test]
        public void TheGuideNeverAsksForALevelPastTheCap()
        {
            var s = TestGame.New();
            var h = s.H;
            while (h.berths.Count < Content.Berths.Length) { h.cash += 1e30; s.UnlockBerth(); }
            h.dock = Content.MaxLevel; h.market = Content.MaxLevel;
            foreach (var b in h.berths) b.level = Content.MaxLevel;
            s.State.goalIndex = Sim.Goals.Count + 1; s.State.goalKind = 1; s.State.goalTarget = Content.MaxLevel + 10;      // saved by the old rule
            for (int step = 0; step < 30; step++)
            {
                var g = s.Goal;
                Assert.IsNotNull(g);
                StringAssert.DoesNotContain("level " + (Content.MaxLevel + 10), g.Text);
                Assert.That(new[] { "g.trips", "g.species", "g.orders", "g.contract", "g.charter" }, Does.Contain(g.Id), "at the caps, a goal that can be met: " + g.Text);
                s.State.goalIndex++; s.State.goalTarget = 0;
            }
        }

        // ---- the smaller ones ----

        [Test]
        public void TheWholeBookNeedsTheSixWatersAndNotTheFestivePage()
        {
            Assert.AreEqual(96, Sim.RegularSpecies);
            var s = TestGame.New();
            foreach (var sp in Book.Species) if (Sim.IsFestive(sp)) s.State.species.Add(new SpeciesEntry { id = sp.Id, count = 1 });
            int n = 0;
            foreach (var sp in Book.Species) if (!Sim.IsFestive(sp) && n++ < 91) s.State.species.Add(new SpeciesEntry { id = sp.Id, count = 1 });
            var whole = Sim.Achievements.Find(a => a.Id == "species96");
            Assert.AreEqual(91, whole.Have(s), "91 of the regular kind, whatever the festive page holds");
            Assert.Less(whole.Have(s), whole.Need);
        }

        [Test]
        public void AnHoursEarningsIsTheSameDuringATideBoost()
        {
            var s = Earning();
            double plain = s.EarningsFor(1);
            Assert.Greater(plain, 0);
            s.State.boostUntil = s.RealNow() + 3600;
            Assume.That(s.Boosted);
            Assert.AreEqual(plain, s.EarningsFor(1), plain * 1e-9);
            var hand = TestGame.New(); hand.H.cash = 1e7; hand.HireSkipper(Stage.Berth, 0);      // worked by hand: the quarter-pace floor
            double floor = hand.EarningsFor(1);
            hand.State.boostUntil = hand.RealNow() + 3600;
            Assert.AreEqual(floor, hand.EarningsFor(1), Math.Max(floor, 1) * 1e-9);
        }

        [Test]
        public void TakeAllEmptiesLastSeason()
        {
            var s = TestGame.New();
            s.AddSeasonPoints(0);      // the season on now is set
            s.State.lastSeasonIndex = s.State.seasonIndex - 1; s.State.lastSeasonPoints = long.MaxValue / 4; s.State.lastSeasonPremium = true;
            int waiting = s.LastSeasonWaiting;
            Assert.AreEqual(2 * Sim.SeasonTiers, waiting);
            Assert.AreEqual(waiting, s.ClaimLastSeasonAll());
            Assert.IsFalse(s.LastSeasonOpen);
            Assert.AreEqual(0, s.ClaimLastSeasonAll());
        }
    }
}
