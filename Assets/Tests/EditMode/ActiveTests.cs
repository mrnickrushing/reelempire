using System.Linq;
using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    /// <summary>Active play with a purpose: Marta's first errand, contracts, charters and the last water's goals.</summary>
    public sealed class ActiveTests
    {
        static double _t;
        static Sim Clocked() { _t = 1_700_000_000; var s = TestGame.New(_t); s.RealNow = () => _t; return s; }

        static void SailOn(Sim s)
        {
            while (s.H.berths.Count < Content.Berths.Length) { s.H.cash += 1e30; s.UnlockBerth(); }
            s.H.cash = s.SailCost(s.H);
            Assert.IsTrue(s.OpenNextHarbour());
        }

        // ---- Marta's errand ----

        [Test]
        public void TheFirstSaleSendsANewSkipperForANamedFishAndTheChowderStandTakesIt()
        {
            var s = Clocked();
            Assert.IsFalse(s.ErrandDue, "not before the first sale");
            s.State.sales = 1; s.State.goalIndex = 3;
            Assert.IsFalse(s.ErrandDue, "nor while the first dock is being learnt");
            s.State.goalIndex = 7;
            Assert.IsTrue(s.ErrandDue);
            var fish = s.StartErrand();
            Assert.AreEqual(Rarity.Common, fish.Rarity);
            Assert.IsNull(s.Entry(fish.Id), "a fish not yet in the book, so it goes in");
            Assert.IsTrue(s.Unlocked("angling") == false, "the rod is handed over by the errand itself");
            Assert.AreEqual(0, s.DeliverErrand(), "nothing to deliver before it's landed");
            var bite = s.HandBite(0);
            Assert.AreSame(fish, bite, "the first bite is the fish she asked for");
            var c = s.LandByHand(bite);
            Assert.IsTrue(c.First);
            Assert.AreEqual(2, s.ErrandStage);
            Assert.IsTrue(s.Unlocked("angling"), "and now the rod is yours");
            int gems = s.State.gems; double cash = s.H.cash;
            double paid = s.DeliverErrand();
            Assert.Greater(paid, 0);
            Assert.AreEqual(cash + paid, s.H.cash, 1e-6);
            Assert.AreEqual(gems + Sim.ErrandGems, s.State.gems);
            Assert.AreEqual(0, s.DeliverErrand(), "once");
            Assert.IsFalse(s.ErrandDue);
            Assert.Contains("angling", s.State.seenFeatures, "the errand was the lesson: no second card about fishing");
        }

        [Test]
        public void AnOldSaveFarAlongIsNeverSentOnTheErrand()
        {
            var s = Clocked();
            s.State.sales = 500; s.State.goalIndex = 20;
            Assert.IsFalse(s.ErrandDue);
            s.State.goalIndex = 4; s.State.handCaught = 3;
            Assert.IsFalse(s.ErrandDue, "already fishes by hand");
        }

        // ---- contracts ----

        static Sim WithContracts()
        {
            var s = Clocked();
            s.State.goalIndex = 20; s.State.renovations = 1;      // a veteran: everything open
            s.H.cash = 1e12;
            while (s.H.berths.Count < 4) s.UnlockBerth();
            foreach (var b in s.H.berths) { b.level = 25; b.skipper = true; }
            s.HireSkipper(Stage.Dock); s.HireSkipper(Stage.Market);
            s.H.dock = 220; s.H.hall = 220; s.H.market = 220;
            Assert.IsTrue(s.Unlocked("contracts"));
            return s;
        }

        static Contract Offer(Sim s, ContractKind kind)
        {
            for (int i = 0; i < 200; i++)
            {
                s.State.contract = new Contract(); s.State.contractAt = 1; s.State.lastContract = 0;
                s.Tick(0.01); _t += 61; s.Tick(0.01);
                var c = s.Contract;
                if (c != null && c.kind == (int)kind) return c;
            }
            Assert.Fail("no " + kind + " contract offered");
            return null;
        }

        [Test]
        public void ABaitContractCountsOnlyRareFishFromADockFishingWithSpinners()
        {
            var s = WithContracts();
            var c = Offer(s, ContractKind.Bait);
            Assert.GreaterOrEqual(c.need, 2);
            Assert.IsTrue(s.AcceptContract());
            int lure = System.Array.FindIndex(Sim.Baits, b => b.Id == "lure");
            Assert.IsTrue(s.SetBait(0, lure));
            int tokens = s.State.tokens;
            for (int i = 0; i < 4000 && !s.ContractDone && s.ContractLeft > 0; i++) { s.Tick(0.25); _t += 0.05; }
            Assert.IsTrue(s.ContractDone, "rare fish landed from the Spinners dock in time: " + c.have + "/" + c.need);
            Assert.IsNotNull(s.ClaimContract());
            Assert.AreEqual(tokens + 3, s.State.tokens);
            Assert.IsNull(s.Contract, "one at a time: the next comes later");
            Assert.Greater(s.ContractIn, 0);
        }

        [Test]
        public void ALineContractTeachesARecipe()
        {
            var s = WithContracts();
            s.H.goodsOwned |= 1 << 1; s.H.goodsOwned |= 1 << 2; s.H.goods = 1;
            var c = Offer(s, ContractKind.Line);
            Assert.AreNotEqual(s.H.goods, c.goods, "it asks for a switch");
            s.AcceptContract();
            s.H.goods = c.goods;
            for (int i = 0; i < 4000 && !s.ContractDone && s.ContractLeft > 0; i++) { s.Tick(0.25); _t += 0.06; }
            Assert.IsTrue(s.ContractDone, c.have + "/" + c.need);
            s.ClaimContract();
            Assert.Contains(s.H.id + ":" + c.goods, s.State.recipes);
        }

        [Test]
        public void ASkillContractPaysOnlyForTheMomentTheShoalIsIn()
        {
            var s = WithContracts();
            s.State.tokens = 50; while (s.State.crew.Count < 2) s.Recruit(Sim.Crew.First(d => d.Stage == Stage.Berth && s.Owned(d.Id) == null).Id);
            Assume.That(s.OnDuty(Stage.Berth), Is.Not.Null);
            var c = Offer(s, ContractKind.Skill);
            s.AcceptContract();
            Assert.Greater(s.ShoalComesIn, 0);
            Assert.IsFalse(s.ShoalIn);
            _t = c.shoalAt + 5;
            Assert.IsTrue(s.ShoalIn);
            Assert.IsTrue(s.UseSkill(Stage.Berth));
            Assert.IsTrue(s.ContractDone);
            int tickets = s.CharterTickets;
            s.ClaimContract();
            Assert.AreEqual(tickets + 1, s.CharterTickets);
        }

        [Test]
        public void ASkillUsedBeforeTheShoalIsWasted()
        {
            var s = WithContracts();
            s.State.tokens = 50; while (s.State.crew.Count < 2) s.Recruit(Sim.Crew.First(d => d.Stage == Stage.Berth && s.Owned(d.Id) == null).Id);
            Assume.That(s.OnDuty(Stage.Berth), Is.Not.Null);
            Offer(s, ContractKind.Skill);
            s.AcceptContract();
            Assert.IsTrue(s.UseSkill(Stage.Berth));
            Assert.IsFalse(s.ContractDone);
        }

        [Test]
        public void AContractRunOutCostsNothingButTheRewardAndTheNextComesSooner()
        {
            var s = WithContracts();
            Offer(s, ContractKind.Hand);
            s.AcceptContract();
            int gems = s.State.gems; double cash = s.H.cash;
            _t += Sim.ContractLength + 1; s.Tick(0.01);
            Assert.IsNull(s.Contract);
            Assert.AreEqual(gems, s.State.gems);
            Assert.LessOrEqual(s.ContractIn, Sim.ContractAfterMiss);
        }

        [Test]
        public void TwoContractsInARowAreNeverTheSameKind()
        {
            var s = WithContracts();
            s.H.goodsOwned |= 1 << 1; s.H.goods = 0;
            int last = -1;
            for (int i = 0; i < 20; i++)
            {
                s.State.contract = new Contract(); s.State.contractAt = 1; _t += 1; s.Tick(0.01);
                var c = s.Contract; Assert.IsNotNull(c);
                Assert.AreNotEqual(last, c.kind);
                s.AcceptContract(); last = c.kind;
            }
        }

        // ---- charters ----

        [Test]
        public void ACharterGoesBackForAMissingFishAndLandsItOften()
        {
            var s = Clocked();
            string lake = s.H.id;
            SailOn(s);
            var targets = s.CharterTargets(lake, CharterAim.Missing);
            Assert.IsNotEmpty(targets);
            var want = targets.OrderByDescending(x => x.Rarity).First();
            Assert.IsFalse(s.StartCharter(lake, want.Id, CharterAim.Missing, false), "a ticket or gems");
            s.State.charterTickets = 1;
            Assert.IsTrue(s.StartCharter(lake, want.Id, CharterAim.Missing, false));
            Assert.AreEqual(0, s.CharterTickets);
            int got = 0, casts = 0;
            while (s.Entry(want.Id) == null && casts < 40) { var sp = s.HandBite(0.6); casts++; Assert.AreEqual(lake, sp.Harbour, "every bite is of the charter's water"); s.LandByHand(sp); if (sp == want) got++; }
            Assert.AreEqual(1, got, "landed within a handful of casts (" + casts + ")");
            Assert.IsTrue(s.Charter.got);
            _t += Sim.CharterLength + 1;
            Assert.IsNull(s.Charter, "five minutes on the water");
        }

        [Test]
        public void ARecordCharterOnlyCountsAHeavierFish()
        {
            var s = Clocked();
            string lake = s.H.id;
            var sp = Book.In(lake)[0];
            s.LandByHand(sp);
            SailOn(s);
            s.Entry(sp.Id).best = sp.MaxKg;      // can't be beaten
            s.State.gems = 100;
            Assert.IsTrue(s.StartCharter(lake, sp.Id, CharterAim.Record, true));
            Assert.AreEqual(100 - Sim.CharterGems, s.State.gems);
            for (int i = 0; i < 20; i++) s.LandByHand(sp);
            Assert.IsFalse(s.Charter.got);
        }

        [Test]
        public void NoChartersFromTheFirstWater()
        {
            var s = Clocked();
            Assert.IsEmpty(s.CharterWaters());
            s.State.charterTickets = 1;
            Assert.IsFalse(s.StartCharter(s.H.id, Book.In(s.H.id)[0].Id, CharterAim.Missing, false), "you can't charter to where you are");
        }

        // ---- the last water ----

        [Test]
        public void TheLastWaterKeepsGivingGoalsThatUseTheRodAndTheTown()
        {
            var s = Clocked();
            while (!s.LastWater(s.H)) SailOn(s);
            s.State.goalIndex = Sim.Goals.Count + 1; s.State.goalTarget = 0;
            var seen = new System.Collections.Generic.HashSet<string>();
            string charterText = null;
            for (int i = 0; i < 12; i++) { var g = s.Goal; seen.Add(g.Id); if (g.Id == "g.charter") charterText = g.Text; s.State.goalIndex++; s.State.goalTarget = 0; }
            Assert.That(seen, Does.Contain("g.charter"));
            Assert.That(seen, Does.Contain("g.orders"));
            Assert.That(seen, Does.Contain("g.contract"));
            StringAssert.StartsWith("Charter back to", charterText);
        }

        // ---- gems ----

        [Test]
        public void AWarpSaysHowFarItGoesTowardTheNextStep()
        {
            var s = WithContracts();
            string toward;
            double share = s.WarpShare(Sim.Warps[0], out toward);
            Assert.AreEqual("the next dock", toward);
            Assert.That(share, Is.InRange(0.0, 1.0));
        }
    }
}
