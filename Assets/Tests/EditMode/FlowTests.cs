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
            s.State.goalIndex = 12;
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
    }
}
