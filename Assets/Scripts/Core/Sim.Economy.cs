using System;
using System.Collections.Generic;

namespace ReelEmpire.Core
{
    /// <summary>Multipliers, what the harbour earns by itself, the weakest stage, and earnings while away.</summary>
    public sealed partial class Sim
    {
        /// <summary>A named effect on a harbour (1 = none): "catch", "dock", "hall", "market", "levelcost", "berthcost".
        /// Crew, the logbook and trophies add to these.</summary>
        public double Fx(HarbourState h, string what)
        {
            if (what == "berthcost") return Logbook("yard") ? 0.85 : 1;
            if (what == "levelcost") return Logbook("trade") ? 0.9 : 1;
            if (what == "catch") return FocusFx(h, what) * DutyMult(Stage.Berth) * (1 + 0.15 * WorkLevel(h, "netloft")) * (Researched("hooks") ? 1.1 : 1);
            if (what == "dock") return FocusFx(h, what) * DutyMult(Stage.Dock) * (Researched("barrows") ? 1.15 : 1);
            if (what == "hall") return FocusFx(h, what) * DutyMult(Stage.Hall) * (Researched("knives") ? 1.15 : 1);
            if (what == "market") return FocusFx(h, what) * DutyMult(Stage.Market) * (Researched("coldchain") ? 1.15 : 1);
            return 1;
        }

        /// <summary>Everything that multiplies a sale.</summary>
        public double IncomeMult(HarbourState h)
        {
            double m = Math.Pow(2, h.renovations) * (1 + State.renown * RenownEach) * TrophyMult * (1 + State.achieved.Count * AwardEach);
            if (PageComplete(h.id)) m *= 1 + PageBonus;
            m *= 1 + 0.1 * WorkLevel(h, "auction");
            if (Owns("reelempire.ledger")) m *= 2;
            if (Boosted) m *= BoostMult;
            return m;
        }

        /// <summary>How much faster everything moves just now (boosts that speed the harbour up).</summary>
        public double SpeedMult(HarbourState h) { return 1; }

        /// <summary>Units a second the boats with skippers land.</summary>
        public double FleetRate(HarbourState h, bool all = false)
        {
            double n = 0;
            for (int i = 0; i < h.berths.Count; i++) if (all || h.berths[i].skipper) n += BerthRate(h, i);
            return n;
        }

        /// <summary>The stage holding the harbour back (as if every stage had its skipper).</summary>
        public Stage Bottleneck(HarbourState h)
        {
            double fleet = FleetRate(h, true), dock = DockRate(h), market = MarketRate(h);
            if (fleet <= dock && fleet <= market) return Stage.Berth;
            return dock <= market ? Stage.Dock : Stage.Market;
        }

        /// <summary>Units a second through the whole chain.</summary>
        public double Flow(HarbourState h, bool all = false)
        {
            double f = Math.Min(FleetRate(h, all), DockRate(h));
            return Math.Min(f, MarketRate(h));
        }

        /// <summary>Cash a second the harbour makes with nobody tapping: only what skippers run counts.</summary>
        public double IdleRate(HarbourState h)
        {
            if (!h.dockSkipper || !h.marketSkipper) return 0;
            // A skill is a burst while someone is playing: away earnings, time warps and the other harbours go by the steady pace.
            bool was = _steady; _steady = true;
            try { return ValueOf(h, Flow(h)) * IncomeMult(h); }
            finally { _steady = was; }
        }

        /// <summary>Cash a second if every stage ran flat out (what the HUD shows as the harbour's pace).</summary>
        public double FullRate(HarbourState h) { return ValueOf(h, Flow(h, true)) * IncomeMult(h); }

        /// <summary>The harbour's pace without any skill running: what rewards are sized by, so a skill can't inflate them.</summary>
        public double RewardRate(HarbourState h)
        {
            bool was = _steady; _steady = true;
            try { return FullRate(h); } finally { _steady = was; }
        }

        double ValueOf(HarbourState h, double flow)
        {
            if (h.goods == 0) return flow * GoodsValue(h, 0);
            double worked = Math.Min(flow, HallRate(h));
            return worked * GoodsValue(h, h.goods) + (flow - worked) * GoodsValue(h, 0);
        }

        // ---- away ----

        /// <summary>Each award claimed, and each water's finished page of the book, raise income for good.</summary>
        public const double AwardEach = 0.01, PageBonus = 0.10;
        public bool PageComplete(string harbour) { return CaughtIn(harbour) >= Book.In(harbour).Count; }

        /// <summary>Three hours to begin with; an hour more for every ten stars, to eight: a night's sleep by the second day.</summary>
        public const double AwayBase = 3 * 3600;
        double AwayStars { get { return Math.Min(5, Stars / 10) * 3600; } }
        public double AwayCap { get { return AwayBase + AwayStars + (Owns("reelempire.nightcrew") ? 4 * 3600 : 0) + LogbookAwayHours * 3600; } }

        /// <summary>What the harbour on screen made in <paramref name="seconds"/> away (nothing under a minute).</summary>
        public double AwayEarnings(double seconds)
        {
            if (seconds < 60) return 0;
            // With nobody to say otherwise the hall runs what pays best: a line left on for an order used to cost the whole night.
            int line = H.goods; H.goods = BestGoods;
            try { return AwayAt(seconds); } finally { H.goods = line; }
        }

        double AwayAt(double seconds)
        {
            double boost = Boosted ? BoostMult : 1, idle = IdleRate(H) / boost;      // the boost is for playing, not for sleeping
            if (idle > 0) return idle * Math.Min(seconds, AwayCap);
            // Skippers but not both managers yet: a neighbour sells some of the catch for you, half an hour's worth at most.
            // Whoever left in the first five minutes used to come back to nothing at all.
            return State.harbours.Count == 1 && H.berths.Exists(b => b.skipper) ? RewardRate(H) / boost * 0.25 * Math.Min(seconds, 1800) : 0;
        }

        // The welcome-back card's payout is worked out once, when the card is shown, and kept in the save until it is
        // collected: closing the game with the card open loses nothing, and the amount can't drift while the player
        // decides. A second time away before collecting adds to it (up to the same cap).

        public double AwayOwed { get { return State.awayOwed; } }
        public double AwayOwedSeconds { get { return State.awaySecs; } }
        /// <summary>Which payout the card is for: a button from an older card (or a second tap) pays nothing.</summary>
        public long AwayClaim { get { return State.awayClaim; } }

        /// <summary>Notes the time away as owed (nothing under a minute). Returns all that is owed now.</summary>
        public double NoteAway(double seconds)
        {
            if (seconds < 60) return State.awayOwed;
            double room = Math.Max(0, AwayCap - State.awaySecs);
            double add = AwayEarnings(Math.Min(seconds, room) < 60 ? 0 : Math.Min(seconds, room));
            MendAway(seconds);
            if (add <= 0) return State.awayOwed;
            if (State.awayOwed <= 0) { State.awayClaim++; State.awayHarbour = H.id; State.awaySecs = 0; }
            State.awayOwed += add; State.awaySecs += Math.Min(seconds, room);
            Touch();
            return State.awayOwed;
        }

        /// <summary>Pays what is owed, <paramref name="mult"/> times over, once. Returns what was paid (0: nothing owed,
        /// or a claim already settled).</summary>
        public double ClaimAway(long claim, double mult = 1)
        {
            if (claim != State.awayClaim || State.awayOwed <= 0) return 0;
            var h = State.harbours.Find(x => x.id == State.awayHarbour);
            if (h == null || State.harbours.IndexOf(h) != State.at) h = H;      // earned for the water on screen
            double got = State.awayOwed * mult;
            State.awayOwed = 0; State.awaySecs = 0; State.awayClaim++;
            Pay(h, got);
            Touch();
            return got;
        }

        /// <summary>"An hour's earnings" as a reward (the daily gift, the season, the advent calendar): the steady pace with
        /// nobody tapping, or a quarter of the full pace for a harbour still worked by hand. Never with the Tide Boost or a
        /// skill in it: a reward opened during a boost is worth what it is worth any other time.</summary>
        public double EarningsFor(double hours)
        {
            double unboost = Boosted ? BoostMult : 1;
            return Math.Max(IdleRate(H), RewardRate(H) * 0.25) / unboost * hours * 3600;
        }

        /// <summary>Pays the time away, <paramref name="mult"/> times over (the waters left behind are still).</summary>
        public double CollectAway(double seconds, double mult = 1)
        {
            double got = AwayEarnings(seconds) * mult;
            MendAway(seconds);       // paid at the wear the boats came home with; the rest did them good
            Pay(H, got);
            Touch();
            return got;
        }
    }
}
