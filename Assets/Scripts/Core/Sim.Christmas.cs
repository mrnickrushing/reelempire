using System;

namespace ReelEmpire.Core
{
    public sealed class AdventDef { public string Text; public int Gems, Chests, Wrenches, Tokens; public double WarpHours; }

    /// <summary>
    /// Christmas at the harbour, 1 to 26 December by the player's own date: snow and lights (the game layer reads
    /// <see cref="Sim.ChristmasSeason"/>), an advent calendar of 25 doors, five festive fish that bite in every water, the
    /// Christmas Derby on the December weekends, and the Christmas Catch collection. Nothing here is for sale: a missed
    /// door opens for a few gems. The fish and the calendar wait until Marta's lessons are done (<see cref="ChristmasActive"/>).
    /// </summary>
    public sealed partial class Sim
    {
        public const string Festive = "xmas";       // the festive fish's page of the book (not a water)
        public const int AdventDoors = 25, MissedDoorGems = 10, ChristmasLastDay = 26;
        /// <summary>Chances a catch is a festive fish: a boat's trip (common to rare only) and a cast by hand (any of the five).</summary>
        public const double FestiveBoatChance = 0.015, FestiveHandChance = 0.2;
        static readonly int[] FestiveBoatOdds = { 70, 25, 5, 0, 0 };
        static readonly int[] FestiveHandOdds = { 45, 25, 15, 10, 5 };

        public static readonly AdventDef[] Advent =
        {
            new AdventDef { Text = "15 gems", Gems = 15 },
            new AdventDef { Text = "2 wrenches", Wrenches = 2 },
            new AdventDef { Text = "Half an hour's earnings", WarpHours = 0.5 },
            new AdventDef { Text = "15 gems", Gems = 15 },
            new AdventDef { Text = "3 recruit tokens", Tokens = 3 },
            new AdventDef { Text = "A crew chest", Chests = 1 },
            new AdventDef { Text = "20 gems", Gems = 20 },
            new AdventDef { Text = "An hour's earnings", WarpHours = 1 },
            new AdventDef { Text = "3 wrenches", Wrenches = 3 },
            new AdventDef { Text = "20 gems", Gems = 20 },
            new AdventDef { Text = "5 recruit tokens", Tokens = 5 },
            new AdventDef { Text = "A crew chest", Chests = 1 },
            new AdventDef { Text = "25 gems", Gems = 25 },
            new AdventDef { Text = "An hour's earnings", WarpHours = 1 },
            new AdventDef { Text = "25 gems", Gems = 25 },
            new AdventDef { Text = "5 recruit tokens", Tokens = 5 },
            new AdventDef { Text = "3 wrenches", Wrenches = 3 },
            new AdventDef { Text = "A crew chest", Chests = 1 },
            new AdventDef { Text = "30 gems", Gems = 30 },
            new AdventDef { Text = "Two hours' earnings", WarpHours = 2 },
            new AdventDef { Text = "30 gems", Gems = 30 },
            new AdventDef { Text = "8 recruit tokens", Tokens = 8 },
            new AdventDef { Text = "A crew chest", Chests = 1 },
            new AdventDef { Text = "40 gems and two hours' earnings", Gems = 40, WarpHours = 2 },
            new AdventDef { Text = "100 gems and two crew chests", Gems = 100, Chests = 2 },
        };

        // ---- the date ----

        static DateTime DateAt(double localSeconds) { return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Math.Floor(localSeconds)); }
        /// <summary>1 to 26 December.</summary>
        public static bool InSeason(DateTime d) { return d.Month == 12 && d.Day <= ChristmasLastDay; }
        public DateTime LocalDate { get { return DateAt(LocalNow); } }
        /// <summary>The look of the season (snow, lights, music): everyone, from the first launch.</summary>
        public bool ChristmasSeason { get { return InSeason(LocalDate); } }
        /// <summary>The play of the season (calendar, festive fish, the welcome card): once Marta's lessons are done.</summary>
        public bool ChristmasActive { get { return ChristmasSeason && (State.goalIndex >= 12 || State.renovations > 0 || State.harbours.Count > 1); } }
        /// <summary>Days left including today (26 on the 1st, 1 on the 26th; 0 out of season).</summary>
        public int ChristmasDaysLeft { get { var d = LocalDate; return InSeason(d) ? ChristmasLastDay - d.Day + 1 : 0; } }

        /// <summary>A new year's season starts with a closed calendar. The festive fish stay in the book.</summary>
        void RollChristmas()
        {
            var d = LocalDate;
            if (!InSeason(d) || d.Year <= State.xmasYear) return;      // a later year only: winding the date on and back reopened every door
            State.xmasYear = d.Year; State.xmasDoors = 0;
        }

        // ---- the advent calendar ----

        /// <summary>Today's door (1-25), or 0 on the 26th and out of season.</summary>
        public int AdventToday { get { var d = LocalDate; return InSeason(d) && d.Day <= AdventDoors ? d.Day : 0; } }
        public bool AdventOpened(int door) { RollChristmas(); return door >= 1 && door <= AdventDoors && (State.xmasDoors & (1 << (door - 1))) != 0; }
        /// <summary>Gems to open a door: none for today's, a few for one missed; -1 if it can't be opened (not yet, already, or out of season).</summary>
        public int AdventCost(int door)
        {
            if (!ChristmasActive || door < 1 || door > AdventDoors || AdventOpened(door)) return -1;
            var d = LocalDate;
            if (door > d.Day) return -1;
            return door == d.Day ? 0 : MissedDoorGems;
        }
        public bool AdventWaiting { get { int t = AdventToday; return t > 0 && AdventCost(t) == 0; } }
        public int AdventOpenedCount { get { RollChristmas(); int n = 0; for (int i = 0; i < AdventDoors; i++) if ((State.xmasDoors & (1 << i)) != 0) n++; return n; } }

        /// <summary>Opens a door and gives what is behind it. Null if it can't be opened or the gems are short.</summary>
        public AdventDef OpenAdvent(int door)
        {
            int cost = AdventCost(door);
            if (cost < 0 || State.gems < cost) return null;
            State.gems -= cost;
            State.xmasDoors |= 1 << (door - 1);
            var a = Advent[door - 1];
            State.gems += a.Gems;
            if (a.Wrenches > 0) AddWrenches(a.Wrenches);
            State.tokens += a.Tokens;
            LastAdventCards.Clear();
            for (int i = 0; i < a.Chests; i++) LastAdventCards.Add(GiveChest());
            if (a.WarpHours > 0) Pay(H, EarningsFor(a.WarpHours));
            AddSeasonPoints(20);
            Touch();
            return a;
        }

        /// <summary>The cards the last door's chests held (the calendar shows them).</summary>
        public readonly System.Collections.Generic.List<CrewDef> LastAdventCards = new System.Collections.Generic.List<CrewDef>();

        // ---- the welcome card ----

        /// <summary>The Christmas card is shown once a day while the season is on.</summary>
        public bool ChristmasWelcomeDue { get { return ChristmasActive && State.xmasSeenDay != Today; } }
        public void ChristmasWelcomed() { State.xmasSeenDay = Today; Touch(); }

        // ---- the festive fish ----

        public static System.Collections.Generic.List<SpeciesDef> FestiveFish { get { return Book.In(Festive); } }
        public static bool IsFestive(SpeciesDef sp) { return sp != null && sp.Harbour == Festive; }
        public int FestiveCaught { get { return CaughtIn(Festive); } }

        /// <summary>Now and then in the season a catch is one of the festive fish instead (null: not this time).</summary>
        SpeciesDef FestiveBite(bool byHand)
        {
            // Through the whole of a Christmas Derby too, when its weekend runs past the 26th: its rules are about these fish.
            bool derby = DerbyOn && DerbyFormatNow == DerbyFormat.Christmas && (State.goalIndex >= 12 || State.harbours.Count > 1);
            if (!ChristmasActive && !derby || Roll() >= (byHand ? FestiveHandChance : FestiveBoatChance)) return null;
            var odds = byHand ? FestiveHandOdds : FestiveBoatOdds;
            int roll = (int)(Roll() * 100), r = 0, acc = 0;
            for (; r < odds.Length - 1; r++) { acc += odds[r]; if (roll < acc) break; }
            var pool = FestiveFish.FindAll(s => (int)s.Rarity == r);
            return pool.Count > 0 ? pool[0] : null;
        }
    }
}
