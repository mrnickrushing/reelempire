using System;
using System.Collections.Generic;

namespace ReelEmpire.Core
{
    public enum BonusKind { Cash, Gems }
    public struct BonusPrize { public BonusKind Kind; public double Cash; public int Gems; }

    /// <summary>
    /// What keeps a sitting going and brings the next one: a guide that never runs out of steps, a crate drifting in
    /// the harbour every couple of minutes, the DOUBLE on the welcome-back card (for an ad), and a welcome for someone who
    /// has been away for days.
    /// </summary>
    public sealed partial class Sim
    {
        // ---- goals without end ----

        /// <summary>The step after the written ones: made from where the harbour stands, so there is always a next thing.</summary>
        GoalDef Generated()
        {
            var h = H;
            if (State.goalTarget <= 0 || !GoalReachable(State.goalKind, State.goalTarget)) PrepareGenerated();      // a goal saved past a cap is replaced
            int kind = State.goalKind; double target = State.goalTarget; int berth = Math.Min(State.goalBerth, h.berths.Count - 1);
            switch (kind)
            {
                case 0: return new GoalDef { Id = "g.berth", Text = "Take " + Content.Berths[berth].Name + " to level " + (int)target, Have = s => s.H.berths[Math.Min(berth, s.H.berths.Count - 1)].level, Need = target, Gems = 3, CashSeconds = 60, Point = Stage.Berth, PointBerth = berth };
                case 1: return new GoalDef { Id = "g.dock", Text = "Upgrade the porters to level " + (int)target, Have = s => s.H.dock, Need = target, Gems = 3, CashSeconds = 60, Point = Stage.Dock };
                case 2: return new GoalDef { Id = "g.market", Text = "Upgrade the market to level " + (int)target, Have = s => s.H.market, Need = target, Gems = 3, CashSeconds = 60, Point = Stage.Market };
                case 3: return new GoalDef { Id = "g.trips", Text = "Bring " + Format.Money(target - State.goalFrom) + " more trips home", Have = s => s.State.trips - s.State.goalFrom, Need = target - State.goalFrom, Gems = 4, CashSeconds = 90 };
                case 4: return new GoalDef { Id = "g.species", Text = "Catch " + (int)target + " different species", Have = s => s.SpeciesCaught, Need = target, Gems = 8, CashSeconds = 60 };
                case 6: { var sp = Book.Get(State.goalSpecies); var water = sp != null ? Content.Harbour(sp.Harbour) : null;
                    return new GoalDef { Id = "g.charter", Text = "Charter back to " + (water != null ? water.Name : "an old water") + " and land a " + (sp != null ? sp.Name : "missing fish"), Have = s => s.Entry(s.State.goalSpecies) != null ? 1 : 0, Need = 1, Gems = 12, CashSeconds = 120 }; }
                case 7: return new GoalDef { Id = "g.orders", Text = "Fill " + (int)(target - State.goalFrom) + " town orders", Have = s => s.State.ordersDone - s.State.goalFrom, Need = target - State.goalFrom, Gems = 6, CashSeconds = 90 };
                case 8: return new GoalDef { Id = "g.contract", Text = "Finish a harbour contract (TODAY)", Have = s => s.State.contractsDone - s.State.goalFrom, Need = 1, Gems = 8, CashSeconds = 90 };
                default: return new GoalDef { Id = "g.open", Text = "Open the next berth", Have = s => s.H.berths.Count, Need = target, Gems = 5, CashSeconds = 120, Point = Stage.Berth, PointBerth = (int)target - 1 };
            }
        }

        /// <summary>Chooses the next made-up step: the next berth if there is one to open, else round the stages in turn.</summary>
        void PrepareGenerated()
        {
            var h = H;
            int n = State.goalIndex - Goals.Count;
            if (h.berths.Count < Content.Berths.Length && n % 3 == 0) { State.goalKind = 5; State.goalTarget = h.berths.Count + 1; return; }
            // In the last water, or with every level at the cap, the repeatable goals are the ones that use the rod and the
            // town: a charter back for a fish still missing, chef's and town orders, contracts, and trips.
            if (LastWater(h) || Capped(h))
            {
                var missing = MissingFromSailed();
                int[] cycle = missing.Count > 0 ? new[] { 6, 7, 8, 3 } : new[] { 7, 8, 3 };
                int pick = cycle[n % cycle.Length];
                if (pick == 8 && !Unlocked("contracts")) pick = 7;
                State.goalKind = pick;
                switch (pick)
                {
                    case 6: { var sp = missing[(int)(Roll() * missing.Count)]; State.goalSpecies = sp.Id; State.goalTarget = 1; return; }
                    case 7: State.goalFrom = State.ordersDone; State.goalTarget = State.ordersDone + 2; return;
                    case 8: State.goalFrom = State.contractsDone; State.goalTarget = 1; return;
                    default: State.goalFrom = State.trips; State.goalTarget = State.trips + 200 * Math.Max(1, h.berths.Count); return;
                }
            }
            int kind = n % 5;
            if (kind == 4 && CaughtIn(h.id) > Book.In(h.id).Count - 5) kind = 3;       // the last few (a legend, a storm fish) can take weeks: not a step on the way
            State.goalKind = kind;
            switch (kind)
            {
                case 0:
                    int low = 0; for (int i = 1; i < h.berths.Count; i++) if (h.berths[i].level < h.berths[low].level) low = i;
                    if (h.berths[low].level >= Content.MaxLevel) { State.goalKind = 3; goto case 3; }
                    State.goalBerth = low; State.goalTarget = Math.Min(Content.MaxLevel, Math.Min(h.berths[low].level + 10, Math.Max(Content.NextMilestone(h.berths[low].level), h.berths[low].level + 5))); break;      // a milestone 50 levels off stood for weeks
                case 1:
                    if (h.dock >= Content.MaxLevel) { State.goalKind = 3; goto case 3; }
                    State.goalTarget = Math.Min(Content.MaxLevel, h.dock + 10 - h.dock % 10); break;
                case 2:
                    if (h.market >= Content.MaxLevel) { State.goalKind = 3; goto case 3; }
                    State.goalTarget = Math.Min(Content.MaxLevel, h.market + 10 - h.market % 10); break;
                case 3: State.goalFrom = State.trips; State.goalTarget = State.trips + 200 * Math.Max(1, h.berths.Count); break;
                case 4: State.goalTarget = SpeciesCaught + 2; break;
            }
        }

        /// <summary>Whether a made-up goal can still be met in the water on screen (levels stop at the cap, the book
        /// at the kinds that live here). Trips can always be made: the fallback at the top of every stage.</summary>
        bool GoalReachable(int kind, double target)
        {
            var h = H;
            switch (kind)
            {
                case 0: return target <= Content.MaxLevel;
                case 1: return target <= Content.MaxLevel;
                case 2: return target <= Content.MaxLevel;
                case 4: return target <= SpeciesCaught + (Book.In(h.id).Count - CaughtIn(h.id));
                case 5: return target <= Content.Berths.Length;
                case 6: return Book.Get(State.goalSpecies) != null;
                default: return true;
            }
        }

        /// <summary>Every level in the harbour at the cap: nothing left to buy.</summary>
        bool Capped(HarbourState h)
        {
            if (h.berths.Count < Content.Berths.Length || h.dock < Content.MaxLevel || h.market < Content.MaxLevel) return false;
            foreach (var b in h.berths) if (b.level < Content.MaxLevel) return false;
            return true;
        }

        /// <summary>Fish missing from the waters sailed from (any hour: a charter's skipper knows when they bite).</summary>
        List<SpeciesDef> MissingFromSailed()
        {
            var list = new List<SpeciesDef>();
            foreach (var d in CharterWaters()) foreach (var sp in Book.In(d.Id)) if (Entry(sp.Id) == null) list.Add(sp);
            return list;
        }

        // ---- the drifting crate ----

        public const double BonusFirst = 75, BonusEveryMin = 110, BonusEveryMax = 230, BonusStays = 45;

        /// <summary>A crate is afloat in the harbour, waiting for a tap (it drifts away after a while).</summary>
        public bool BonusAfloat { get { return State.bonusLeft > 0; } }
        public float BonusLeft { get { return (float)State.bonusLeft; } }

        void TickBonus(double dt)
        {
            if (State.bonusLeft > 0) { State.bonusLeft -= dt; if (State.bonusLeft <= 0) State.bonusIn = NextBonusIn(); return; }
            if (State.goalIndex < 6 && State.harbours.Count == 1) return;      // not while the first steps are being learnt: it pulled the eye from the boat
            if (State.bonusIn <= 0) State.bonusIn = BonusFirst;
            State.bonusIn -= dt;
            if (State.bonusIn <= 0) { State.bonusLeft = BonusStays; State.bonusSeed = (int)(Roll() * 1000000); BonusAppeared?.Invoke(); }
        }

        public event Action BonusAppeared;
        /// <summary>Seconds of play until the next crate (half as long with the Lookout's page of the logbook).</summary>
        double NextBonusIn() { return (BonusEveryMin + Roll() * (BonusEveryMax - BonusEveryMin)) * (Logbook("lookout") ? 0.5 : 1); }

        /// <summary>Takes the crate: mostly a minute or so of the harbour's earnings, now and then a few gems. (It was three to
        /// eight minutes, every three minutes of play: two and a half times the income while playing, and the first water
        /// was done in a quarter of an hour.)</summary>
        public BonusPrize? ClaimBonus()
        {
            if (!BonusAfloat) return null;
            State.bonusLeft = 0; State.bonusIn = NextBonusIn(); State.bonusTaken++;
            double r = Roll();
            var p = new BonusPrize();
            if (r < 0.9)
            {
                p.Kind = BonusKind.Cash;
                p.Cash = Math.Max(RewardRate(H) / (Boosted ? BoostMult : 1) * (30 + Roll() * 60), 20 * Def.Scale);
                Pay(H, p.Cash);
            }
            else { p.Kind = BonusKind.Gems; p.Gems = 1 + (int)(Roll() * 3); State.gems += p.Gems; }
            Touch();
            return p;
        }

        // ---- the welcome back ----

        public const int MissedGems = 30;
        public const double MissedAfter = 3 * 86400;

        /// <summary>The DOUBLE on the welcome-back card needs nothing watched only with the Night Crew, which is paid
        /// for. Everyone else doubles for a watched ad (CollectAwayByAd); there is no free double of the day.</summary>
        public bool DoubleFree { get { return Owns("reelempire.nightcrew"); } }

        /// <summary>Collects the time away twice over for a Night Crew owner. False for anyone else (they watch an ad).</summary>
        public bool CollectAwayDoubled(double seconds)
        {
            if (!DoubleFree) return false;
            CollectAway(seconds, 2);
            return true;
        }

        /// <summary>The welcome-back payout twice over for a Night Crew owner, once.</summary>
        public bool ClaimAwayDoubled(long claim) { return DoubleFree && ClaimAway(claim, 2) > 0; }

        /// <summary>Someone back after three days or more gets a welcome: gems.</summary>
        public int WelcomeHome(double seconds)
        {
            if (seconds < MissedAfter) return 0;
            State.gems += MissedGems;
            Touch();
            return MissedGems;
        }

        // ---- one new thing at a time ----

        /// <summary>
        /// The game opens up as the harbour grows, so a new player meets one thing at a time: the book with the first
        /// catch, TODAY (the gift, tasks) once a skipper is aboard, the crew at the third berth, voyages at the fourth,
        /// the derby at the fifth, the season at the sixth, the next water at the seventh.
        /// Anything already used stays open (an older save, or a player in a later water).
        /// </summary>
        public bool Unlocked(string feature)
        {
            int berths = MostBerths; bool veteran = State.renovations > 0 || State.harbours.Count > 1;
            // The second day has something new to it: fourteen systems used to open in the first quarter of an hour.
            bool later = State.firstDay >= 0 && Today > State.firstDay || berths >= 6;
            bool coached = State.goalIndex >= 12;       // Marta's twelve steps come first: nothing new is thrown in while she is teaching
            switch (feature)
            {
                case "book": return State.trips > 0 && State.goalIndex >= 4 || veteran;
                case "christmas": return ChristmasActive;
                case "awards": return State.goalIndex >= 6 || veteran;
                case "today": return State.goalIndex >= 5 || veteran;
                case "boost": return State.goalIndex >= 7 || State.boostUsedAt.Count > 0 || veteran;
                case "crew": return berths >= 3 || State.crew.Count > 0 || veteran;
                case "voyages": return berths >= 4 || State.voyagesDone > 0 || State.voyages.Count > 0 || veteran;
                case "derby": return berths >= 5 || veteran;
                case "season": return berths >= 6 || veteran;
                case "harbours": return berths >= 7 || veteran;
                case "bait": return BestBerthLevel >= 10 && coached || veteran;
                case "works": return berths >= 3 && coached && later || veteran || H.works.Exists(l => l > 0);
                case "angling": return berths >= 2 && coached || veteran || State.errand >= 2;      // Marta's errand hands over the rod early
                case "contracts": return berths >= 4 && coached && later || veteran || State.contract != null && State.contract.need > 0;
                case "wear": return berths >= 3 && coached && later || veteran;
                case "research": return State.notes >= 3 && coached && later || State.research.Count > 0 || veteran;
                case "orders": return berths >= 4 || State.ordersDone > 0 || State.orders.Count > 0 || veteran;
                case "warps": return veteran;      // not in Features: no news card, the shop says when they open
            }
            return true;
        }
        public static readonly string[] Features = { "book", "awards", "today", "boost", "crew", "voyages", "derby", "season", "harbours", "bait", "orders", "works", "research", "angling", "wear", "contracts" };
        public static string FeatureNews(string feature)
        {
            switch (feature)
            {
                case "book": return "NEW: the Species Book. Every fish you land goes in.";
                case "awards": return "NEW: Awards. Each one pays gems and +1% income for good.";
                case "today": return "NEW: Today. A gift every day, and three tasks.";
                case "boost": return "NEW: the Tide Boost. Double income for five minutes, for a short advert.";
                case "crew": return "NEW: the Crew. Open your free chest, then use their skills!";
                case "voyages": return "NEW: Voyages. Send a spare boat out from TODAY.";
                case "derby": return "NEW: the Weekend Derby. See TODAY.";
                case "season": return "NEW: the Season. Thirty tiers of rewards, in TODAY.";
                case "harbours": return "NEW: New waters. Tap the harbour's name to see the next.";
                case "angling": return "NEW: Fish by hand! Tap FISH for bigger, rarer catches.";
                case "works": return "NEW: Works. Build on the plots round the harbour.";
                case "research": return "NEW: Research. Spend your notes at the chart room.";
                case "wear": return "NEW: Wear. Boats wear as they sail: mend them with a wrench.";
                case "bait": return "NEW: Bait. A level 10 dock can choose what it fishes with.";
                case "orders": return "NEW: Orders. The town wants fish: see the board at the market.";
                case "contracts": return "NEW: Contracts. A few minutes, one smart move, a reward that lasts. See TODAY.";
            }
            return null;
        }

        /// <summary>The Deckhand's Pack is offered once, and not on the first day: only to someone who came back.</summary>
        public bool StarterOfferDue
        {
            get
            {
                if (State.starterOffered || Owns("reelempire.starter") || State.firstDay < 0 || State.played < 1200) return false;
                // Two ways under test (StarterVariant): a later day, or once the chain is understood and an order filled.
                return StarterVariant == "chain" ? StarterMilestone : Today > State.firstDay;
            }
        }

        /// <summary>What the cash would buy right now: the nudge on the welcome-back card and under the counter.</summary>
        public string Affords(double cash)
        {
            var h = H;
            if (h.berths.Count < Content.Berths.Length && cash >= BerthUnlockCost(h)) return "Enough to open " + Content.Berths[h.berths.Count].Name + "!";
            var neck = Bottleneck(h);
            double keep = h.cash; h.cash = cash;
            int n; string what;
            if (neck == Stage.Berth) { int best = 0; for (int i = 1; i < h.berths.Count; i++) if (h.berths[i].level < h.berths[best].level) best = i; n = Affordable(h, Stage.Berth, best); what = Content.Berths[best].Name; }
            else { n = Affordable(h, neck); what = neck == Stage.Dock ? "the porters" : "the market"; }
            h.cash = keep;
            return n > 0 ? "Enough to upgrade " + what + (n > 1 ? " " + n + " times." : ".") : null;
        }
    }
}
