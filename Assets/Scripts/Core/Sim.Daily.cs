using System;

namespace ReelEmpire.Core
{
    public sealed class RodDef { public string Name; public int Gems; }

    /// <summary>
    /// Things to look forward to, all read off the real clock like the weather: the fish of the day (one kind per water,
    /// a small prize for the first one landed), tomorrow's favourite at the market, a storm seen coming, and the hand
    /// rod's five tiers (the only part of hand fishing that gets better).
    /// </summary>
    public sealed partial class Sim
    {
        // ---- Fish of the day
        public const int FishOfDayGems = 3, FishOfDayPoints = 15;

        /// <summary>The kind this water celebrates today: common to rare, and one that bites whatever the weather
        /// (never a storm or rain fish: the day might bring neither). Null before the book opens.</summary>
        public SpeciesDef FishOfTheDay { get { return Unlocked("book") ? FishOfDay(H, Today) : null; } }

        SpeciesDef FishOfDay(HarbourState h, long day)
        {
            var pool = Book.In(h.id).FindAll(s => (int)s.Rarity <= (int)Rarity.Rare && SureToBite(s.When));
            return pool.Count == 0 ? null : pool[(int)(Hash(day * 31 + State.harbours.IndexOf(h)) % (uint)pool.Count)];
        }

        bool SureToBite(Bite b)
        {
            switch (b)
            {
                case Bite.Any: case Bite.Day: case Bite.Night: return true;
                case Bite.Spring: return Season == 0; case Bite.Summer: return Season == 1;
                case Bite.Autumn: return Season == 2; case Bite.Winter: return Season == 3;
            }
            return false;
        }

        public bool FishOfDayDone { get { return State.fishDay >= Today; } }

        /// <summary>The first one landed each day, by boat or by hand, pays the prize.</summary>
        void FishOfDayCatch(HarbourState h, SpeciesDef sp)
        {
            if (FishOfDayDone || !Unlocked("book") || FishOfDay(h, Today) != sp) return;
            State.fishDay = Today; State.gems += FishOfDayGems; AddSeasonPoints(FishOfDayPoints);
        }

        // ---- Tomorrow's market
        /// <summary>The product the market will favour tomorrow: worth knowing before the hall's line is chosen tonight.</summary>
        public int GoodsOfTomorrow { get { return (int)((Today + 1) % Content.Goods.Length); } }

        // ---- A storm seen coming
        Weather WeatherAt(long slot)
        {
            uint r = Hash(slot) % 100;
            return r < 58 ? Weather.Clear : r < 80 ? Weather.Rain : r < 90 ? Weather.Fog : Weather.Storm;
        }

        /// <summary>Seconds until the next storm breaks: 0 while one blows, -1 when none comes within a day.</summary>
        public double StormIn
        {
            get
            {
                if (ForcedWeather >= 0) return ForcedWeather == (int)Weather.Storm ? 0 : -1;
                long now = (long)Math.Floor(RealNow() / WeatherEvery);
                for (int i = 0; i <= 8; i++)
                    if (WeatherAt(now + i) == Weather.Storm) return i == 0 ? 0 : (now + i) * WeatherEvery - RealNow();
                return -1;
            }
        }

        /// <summary>Whether this water still has a storm fish missing from the book (what makes a storm worth coming back for).</summary>
        public bool StormFishMissing { get { return Book.In(H.id).Exists(s => s.When == Bite.Storm && Entry(s.Id) == null); } }

        // ---- The hand rod
        public static readonly RodDef[] Rods =
        {
            new RodDef { Name = "Driftwood pole" },
            new RodDef { Name = "Ash rod", Gems = 25 },
            new RodDef { Name = "Split-cane rod", Gems = 50 },
            new RodDef { Name = "Greenheart rod", Gems = 90 },
            new RodDef { Name = "Glass rod", Gems = 150 },
            new RodDef { Name = "Skipper's rod", Gems = 250 },
        };

        public int Rod { get { return Math.Max(0, Math.Min(Rods.Length - 1, State.rod)); } }
        public RodDef NextRod { get { return Rod + 1 < Rods.Length ? Rods[Rod + 1] : null; } }

        /// <summary>How much wider the green band is with this rod, as a share of the plain one.</summary>
        public static int RodBandPercent(int rod) { return (int)Math.Round((Fight.HighOf(rod) - Fight.LowOf(rod)) / (Fight.BandHigh - Fight.BandLow) * 100 - 100); }

        /// <summary>The weight roll's exponent: lower means heavier fish (the plain rod's is 1.1).</summary>
        public static double RodWeightPower(int rod) { return 1.1 - 0.05 * rod; }

        public bool BuyRod()
        {
            var next = NextRod;
            if (next == null || State.gems < next.Gems) return false;
            State.gems -= next.Gems; State.rod = Rod + 1; Touch();
            return true;
        }
    }
}
