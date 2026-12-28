using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    /// <summary>The flow of a new game: what waits, what is promised, what is said.</summary>
    public class FlowTests
    {
        [Test]
        public void TheFreeSkipperIsTheBoatsWhateverIsHiredFirst()
        {
            var s = TestGame.New();
            s.H.cash = 1e6;
            Assert.Greater(s.SkipperCost(s.H, Stage.Dock), 0, "Marta's gift is for the boat");
            Assert.IsTrue(s.HireSkipper(Stage.Dock));
            Assert.AreEqual(0, s.SkipperCost(s.H, Stage.Berth, 0));
            Assert.IsTrue(s.HireSkipper(Stage.Berth, 0));
            Assert.Greater(s.SkipperCost(s.H, Stage.Market), 0);
        }

        [Test]
        public void NothingNewOpensDuringTheFirstSteps()
        {
            var s = TestGame.New();
            s.State.trips = 3; s.State.notes = 1; s.State.sales = 1;
            for (int step = 0; step < 4; step++)
            {
                s.State.goalIndex = step;
                Assert.IsEmpty(Sim.Features.Where(s.Unlocked).Where(f => f != "christmas"), "step " + step);
                Assert.IsFalse(s.ErrandDue);
            }
            s.State.goalIndex = 12; s.State.notes = 3; s.State.firstDay = s.Today - 1;
            Assert.IsTrue(s.Unlocked("research"));
        }

        [Test]
        public void AnOrderThatFillsUnderTheQuestionIsNotTurnedDown()
        {
            var s = TestGame.New();
            s.State.orders.Add(new Order { need = 5, have = 5 });
            Assert.IsFalse(s.DismissOrder(s.State.orders.Count - 1));
            s.State.orders[s.State.orders.Count - 1].have = 2;
            Assert.IsTrue(s.DismissOrder(s.State.orders.Count - 1));
        }

        [Test]
        public void TheSecondReminderIsForTomorrow()
        {
            var s = TestGame.New();
            s.H.cash = 1e6; s.HireSkipper(Stage.Berth, 0); s.HireSkipper(Stage.Dock); s.HireSkipper(Stage.Market);
            var plan = s.ReminderPlan();
            Assert.LessOrEqual(plan.Count, 2);
            Assert.GreaterOrEqual(plan.Last().In, 20 * 3600);
            Assert.IsFalse(plan.Any(r => r.Title.Contains("derby")), "no word of a derby nobody can open");
        }

        [Test]
        public void SomeoneWhoLeftEarlyComesBackToSomething()
        {
            var s = TestGame.New();
            Assert.AreEqual(0, s.AwayEarnings(3600), "nobody works before the first skipper");
            s.HireSkipper(Stage.Berth, 0);
            Assert.AreEqual(0, s.IdleRate(s.H));
            double half = s.AwayEarnings(1800);
            Assert.Greater(half, 0);
            Assert.AreEqual(half, s.AwayEarnings(8 * 3600), 1e-6, "half an hour's worth at most");
        }

        [Test]
        public void TheLastDocksOpenOverTheDaysOfAWater()
        {
            var s = TestGame.New();
            double lake8 = 0; while (s.H.berths.Count < 8) { lake8 = s.BerthUnlockCost(s.H); s.H.cash = lake8; Assert.IsTrue(s.UnlockBerth()); }
            s.H.cash = s.SailCost(s.H); Assert.IsTrue(s.OpenNextHarbour());
            double last = 0;
            for (int n = 1; n < 8; n++) { double c = s.BerthUnlockCost(s.H); Assert.Greater(c, last); last = c; s.H.cash = c; Assert.IsTrue(s.UnlockBerth()); }
            Assert.That(last / s.SailCost(s.H), Is.InRange(0.005, 0.02), "the eighth is a hundredth of the way on");
        }

        // ---- a payment is delivered once, whatever happens ----

        const string Small = "reelempire.gems.small", Pass = "reelempire.season";

        [Test]
        public void TheListAndTheTillNameOnePaymentTwice()
        {
            double t = 1_700_000_000; var s = TestGame.New(); s.RealNow = () => t;
            string a = s.BeginPurchase(Small, new List<string>());
            s.Grant(Small, "till-1", attempt: a);
            Assert.AreEqual(100, s.State.gems);
            s.BeginPurchase(Small, new List<string>());      // another one is on its way when the list catches up
            t += 40;
            s.ReconcilePurchases(new[] { new StoreReceipt(Small, "list-1", 1_700_000_000), new StoreReceipt(Small, "list-2", t) });
            s.ReconcilePurchases(new[] { new StoreReceipt(Small, "list-1", 1_700_000_000), new StoreReceipt(Small, "list-2", t) });
            Assert.AreEqual(200, s.State.gems);
        }

        [Test]
        public void AFastClockLosesNoPayment()
        {
            double t = 1_700_000_000 + 9000; var s = TestGame.New(); s.RealNow = () => t;
            s.BeginPurchase(Small, new List<string> { "old" });
            Assert.AreEqual(1, s.ReconcilePurchases(new[] { new StoreReceipt(Small, "old", 1_600_000_000), new StoreReceipt(Small, "new", 1_700_000_000) }).Count);
            Assert.AreEqual(100, s.State.gems);
        }

        [Test]
        public void TheOtherHarbourBringsWhatWasPaidFor()
        {
            var here = TestGame.New(); here.Grant(Small, "x1"); here.Grant("reelempire.ledger", "x2"); here.BeginPurchase(Small, new List<string>());
            var cloud = TestGame.New();
            cloud.CarryPurchases(here.State, true); cloud.CarryPurchases(here.State, true);
            Assert.AreEqual(100, cloud.State.gems, "once");
            Assert.IsTrue(cloud.Owns("reelempire.ledger"));
            Assert.AreEqual(1, cloud.State.pending.Count);
            var fresh = TestGame.New(); fresh.CarryPurchases(here.State, false);
            Assert.AreEqual(0, fresh.State.gems, "deleted means deleted");
            Assert.AreEqual(1, fresh.State.pending.Count, "but what the store still owes arrives");
        }

        [Test]
        public void OnePassASeason()
        {
            double t = Sim.SeasonLength * 1000 + 86400; var s = TestGame.New(); s.RealNow = () => t;
            string a = s.BeginPurchase(Pass, new List<string>());
            Assert.IsNotNull(s.BuyRefused(Pass), "one is waiting for its answer");
            s.Grant(Pass, "p1", attempt: a);
            Assert.IsTrue(s.SeasonPremium); Assert.IsNotNull(s.BuyRefused(Pass));
            int gems = s.State.gems; s.Grant(Pass, "p2");
            Assert.AreEqual(gems + Sim.SecondPassGems, s.State.gems, "approved twice all the same: never for nothing");
            t = Sim.SeasonLength * 1002 - 3600;
            Assert.IsNotNull(s.BuyRefused(Pass), "an hour before it turns");
        }

        // ---- a clock that was wrong ----

        [Test]
        public void AClockThatRanAheadStopsNothingForLong()
        {
            double real = Sim.SeasonLength * 1000 + 5 * 86400, off = 0; var s = TestGame.New(); s.RealNow = () => real + off;
            s.State.goalIndex = 20; s.Tick(1); s.ClaimGift(); s.AddSeasonPoints(500); s.Grant(Pass, "p1");
            off = 60 * 86400; s.Tick(1); s.ClaimGift(); s.OpenChest(false);
            off = 0; s.Tick(1);
            Assert.LessOrEqual(s.State.chestAt, real + Sim.ChestEvery, "the chest at once");
            Assert.IsFalse(s.GiftReady, "the day's things not at once: that would be a way to win them twice");
            for (int i = 0; i < 30; i++) { real += 3600; s.Tick(1); }
            Assert.IsTrue(s.GiftReady);
            Assert.AreEqual(1000, s.SeasonIndex);
            Assert.IsTrue(s.SeasonPremium, "the pass that was paid for is open again");
        }

        [Test]
        public void WhatWasFinishedIsPaidWhenItsDayIsOver()
        {
            double t = 1_700_000_000; var s = TestGame.New(); s.RealNow = () => t;
            s.Tick(1); s.State.trips += 60;
            int gems = s.State.gems; t += 86400; s.Tick(1);
            Assert.AreEqual(gems + 5, s.State.gems);
            Assert.AreEqual(5, s.TakeSettled()); Assert.AreEqual(0, s.TakeSettled());
            t += 86400; s.Tick(1);
            Assert.AreEqual(gems + 5, s.State.gems, "once");
        }

        [Test]
        public void AnUnknownCloudCopyIsAlwaysAskedAbout()
        {
            var old = new CloudMeta { SavedAt = 50, Stars = 80, Device = "old phone" }; var mine = new CloudMeta { SavedAt = 100, Stars = 1, Device = "me" };
            Assert.AreEqual(CloudStep.Offer, CloudRules.Decide(true, old, "me", 100, false, new[] { mine.ToString() }), "older by the clock, and still somebody's harbour");
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, old, "me", 0, false, new[] { old.ToString() }), "answered for");
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, mine, "me", 0, false, new[] { old.ToString() }));
        }

        // ---- the middle of the game ----

        static Sim AtTheRiver(System.Func<double> now)
        {
            var s = TestGame.New(); s.RealNow = now;
            s.State.goalIndex = Sim.Goals.Count; s.State.tutorialStep = 2;
            while (s.H.berths.Count < 8) { s.H.cash = 1e15; s.UnlockBerth(); }
            return s;
        }

        [Test]
        public void SailingOnLeavesNoStepOrContractBehind()
        {
            double t = 1_700_000_000; var s = AtTheRiver(() => t);
            s.State.goalKind = 0; s.State.goalTarget = 250; s.State.goalBerth = 0;
            s.State.contract = new Contract { kind = (int)ContractKind.Hand, need = 5, harbour = s.H.id };
            s.H.cash = 1e15; Assert.IsTrue(s.OpenNextHarbour(), s.NextHarbourBlocked);
            Assert.IsNull(s.Contract);
            Assert.LessOrEqual(s.Goal.Need, 20, "something the first jetty can do: " + s.Goal.Text);
        }

        [Test]
        public void TheOrderBoardFillsWhileAway()
        {
            double t = 1_700_000_000; var s = AtTheRiver(() => t);
            s.Tick(1); int full = s.State.orders.Count; Assert.GreaterOrEqual(full, 2);
            s.State.ordersDone = 5; s.State.orders.Clear(); s.State.orderAt = t + Sim.OrderGap;
            t += 12 * 3600; s.Tick(1);
            Assert.AreEqual(full, s.State.orders.Count);
        }

        [Test]
        public void ALineLeftOnForAnOrderCostsNoNight()
        {
            double t = 1_700_000_000; var s = AtTheRiver(() => t);
            for (int i = 0; i < 8; i++) s.HireSkipper(Stage.Berth, i);
            s.HireSkipper(Stage.Dock); s.HireSkipper(Stage.Market); s.H.hall = 60; s.H.cash = 1e15; s.BuyGoods(1); s.BuyGoods(2);
            s.H.goods = s.BestGoods; double best = s.AwayEarnings(3600);
            s.H.goods = 0; Assert.AreEqual(best, s.AwayEarnings(3600), best * 1e-9);
            Assert.AreEqual(0, s.H.goods, "and the hall is as it was left");
        }
    }
}
