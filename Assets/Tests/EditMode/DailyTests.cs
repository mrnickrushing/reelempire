using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    /// <summary>The fish of the day, tomorrow's market, a storm seen coming and the hand rod's tiers.</summary>
    public class DailyTests
    {
        [Test]
        public void TheFishOfTheDayPaysOnceADayAndChangesWithTheDay()
        {
            var s = TestGame.New();
            Assert.IsNull(s.FishOfTheDay, "nothing before the book opens");
            s.State.trips = 1; s.State.goalIndex = 4;
            var sp = s.FishOfTheDay;
            Assert.NotNull(sp);
            Assert.That((int)sp.Rarity, Is.LessThanOrEqualTo((int)Rarity.Rare));
            Assert.That(sp.When, Is.EqualTo(Bite.Any).Or.EqualTo(Bite.Day).Or.EqualTo(Bite.Night), "one that bites all day, whatever the weather");
            Assert.AreSame(sp, s.FishOfTheDay, "the same all day");
            s.State.species.Add(new SpeciesEntry { id = sp.Id, count = 1, best = 9999 });      // already in the book: no first-catch gems
            int gems = s.State.gems;
            s.LandByHand(sp);
            Assert.AreEqual(gems + Sim.FishOfDayGems, s.State.gems);
            Assert.IsTrue(s.FishOfDayDone);
            s.LandByHand(sp);
            Assert.AreEqual(gems + Sim.FishOfDayGems, s.State.gems, "once a day");
            double t = 1_700_000_000 + 86400; s.RealNow = () => t;
            Assert.IsFalse(s.FishOfDayDone, "a new day, a new fish to land");
        }

        [Test]
        public void TomorrowsFavouriteIsWhatTheMarketFavoursTomorrow()
        {
            var s = TestGame.New();
            int told = s.GoodsOfTomorrow;
            double t = 1_700_000_000 + 86400; s.RealNow = () => t;
            Assert.AreEqual(told, s.GoodsOfTheDay);
        }

        [Test]
        public void AStormIsSeenComing()
        {
            var s = TestGame.New();
            s.ForcedWeather = (int)Weather.Storm; Assert.AreEqual(0, s.StormIn);
            s.ForcedWeather = (int)Weather.Clear; Assert.AreEqual(-1, s.StormIn);
            s.ForcedWeather = -1;
            // Walk the clock until a storm is forecast, then check it breaks when it was said to.
            double t = 1_700_000_000; s.RealNow = () => t;
            for (int i = 0; i < 400 && s.StormIn <= 0; i++) t += Sim.WeatherEvery;
            double wait = s.StormIn;
            Assert.That(wait, Is.GreaterThan(0));
            Assert.AreNotEqual(Weather.Storm, s.Weather);
            t += wait + 1;
            Assert.AreEqual(Weather.Storm, s.Weather);
            Assert.AreEqual(0, s.StormIn);
        }

        [Test]
        public void AStormInTheQuietHoursSendsNoReminder()
        {
            var s = TestGame.New(); s.State.trips = 1;
            double t = 1_700_000_000; s.RealNow = () => t;
            int told = 0, quiet = 0;
            for (int i = 0; i < 2000; i++, t += 1800)
            {
                double storm = s.StormIn; if (storm <= 600 || !s.StormFishMissing) continue;
                double at = (t + storm) % 86400; bool night = at < 8 * 3600 || at >= 22 * 3600;
                bool reminded = s.ReminderPlan().Exists(r => r.Title.StartsWith("A storm"));
                if (night) { quiet++; Assert.IsFalse(reminded, "a storm at night would be over by the morning's reminder"); }
                else if (reminded) told++;
            }
            Assert.That(quiet, Is.GreaterThan(0)); Assert.That(told, Is.GreaterThan(0));
        }

        [Test]
        public void ABetterRodWidensTheBandAndCostsGems()
        {
            var s = TestGame.New();
            Assert.AreEqual(0, s.Rod);
            Assert.AreEqual(0, Sim.RodBandPercent(0));
            s.State.gems = 0;
            Assert.IsFalse(s.BuyRod(), "no gems, no rod");
            s.State.gems = 10000;
            int before = s.State.gems;
            Assert.IsTrue(s.BuyRod());
            Assert.AreEqual(1, s.Rod);
            Assert.AreEqual(before - Sim.Rods[1].Gems, s.State.gems);
            while (s.BuyRod()) { }
            Assert.AreEqual(Sim.Rods.Length - 1, s.Rod);
            Assert.IsNull(s.NextRod);
            var plain = new Fight(Rarity.Rare, 5); var best = new Fight(Rarity.Rare, 5, FightStyle.Runner, s.Rod);
            Assert.AreEqual(Fight.BandLow, plain.Low); Assert.AreEqual(Fight.BandHigh, plain.High);
            Assert.That(best.Low, Is.LessThan(plain.Low)); Assert.That(best.High, Is.GreaterThan(plain.High).And.LessThan(0.92f), "still under the red");
            Assert.That(Sim.RodWeightPower(s.Rod), Is.LessThan(Sim.RodWeightPower(0)).And.GreaterThan(0.6), "heavier fish, but never the charter skipper's luck");
        }
    }
}
