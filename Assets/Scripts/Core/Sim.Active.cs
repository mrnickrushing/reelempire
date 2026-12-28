using System;
using System.Collections.Generic;

namespace ReelEmpire.Core
{
    public enum ContractKind { None, Bait, Line, Skill, Hand }
    public enum CharterAim { Missing, Record, Trophy }

    /// <summary>A harbour contract: a few minutes, one decision (a bait, a line in the hall, the moment for a skill, a rod
    /// in hand), and a reward that lasts: recruit tokens, a recipe, a charter ticket. Offered one at a time.</summary>
    [Serializable]
    public sealed class Contract
    {
        public int kind;                    // ContractKind (None: no contract)
        public string who = "", harbour = "", species = "";
        public int goods, bait, rarity;
        public double need, have;
        public double until;                // 0: offered, not yet taken on
        public double shoalAt;              // Skill: when the shoal comes in
    }

    /// <summary>A charter back to a water sailed from: five minutes of hand fishing there, after one fish.</summary>
    [Serializable]
    public sealed class Charter
    {
        public string water = "", species = "";
        public int aim;                     // CharterAim
        public double until;
        public bool got;                    // the fish was landed
    }

    /// <summary>
    /// Active play with a purpose (the 1.0.1 audit: hand fishing earned 0.3% of a run's cash and nothing asked for it).
    /// Marta's first errand puts a rod in a new player's hands in the first minutes; contracts give each short sitting
    /// one decision that matters; charters take the rod back to the waters sailed from, so the book, the records and the
    /// trophy hall can always be worked on, the last water included.
    /// </summary>
    public sealed partial class Sim
    {
        // ---- Marta's errand: the first hand-caught fish, and the first chef's order ----

        public const string ErrandCustomer = "Marta's Chowder Stand";
        public const int ErrandGems = 5;

        /// <summary>After the first sale a new skipper is sent for one named fish (0 not yet, 1 sent, 2 landed, 3 delivered).</summary>
        public bool ErrandDue
        {
            get
            {
                return State.errand == 0 && State.handCaught == 0 && State.sales >= 1 && State.goalIndex >= 7 && State.goalIndex <= 11
                    && State.harbours.Count == 1 && State.renovations == 0;
            }
        }
        public int ErrandStage { get { return State.errand; } }
        public SpeciesDef ErrandFish { get { return string.IsNullOrEmpty(State.errandSpecies) ? null : Book.Get(State.errandSpecies); } }

        /// <summary>Sends the player for a fish: a common one from this water, not yet in the book, that bites now.</summary>
        public SpeciesDef StartErrand()
        {
            if (State.errand != 0) return ErrandFish;
            var here = Book.In(H.id);
            var pool = here.FindAll(sp => sp.Rarity == Rarity.Common && Entry(sp.Id) == null && Biting(sp));
            if (pool.Count == 0) pool = here.FindAll(sp => sp.Rarity == Rarity.Common && Biting(sp));
            if (pool.Count == 0) pool = here.FindAll(sp => sp.Rarity == Rarity.Common);
            var fish = pool[(int)(Roll() * pool.Count)];
            State.errand = 1; State.errandSpecies = fish.Id;
            Touch();
            return fish;
        }

        /// <summary>What the chowder stand pays: about two minutes of the harbour, never less than a good start.</summary>
        public double ErrandCash { get { return Math.Max(60 * Def.Scale, 120 * RewardRate(H)); } }

        /// <summary>Hands the fish over. Returns the cash (0 if it isn't landed yet, or already delivered).</summary>
        public double DeliverErrand()
        {
            if (State.errand != 2) return 0;
            double cash = ErrandCash;
            Pay(H, cash); State.gems += ErrandGems;
            State.errand = 3;
            if (!State.seenFeatures.Contains("angling")) State.seenFeatures.Add("angling");      // the errand was the lesson
            TieNews = Deliver(ErrandCustomer) ?? TieNews;
            Touch();
            return cash;
        }

        // ---- contracts ----

        public const double ContractLength = 240, ContractEvery = 1800, ContractAfterMiss = 900, ShoalLength = 40;
        public const int CharterGems = 30;
        static readonly string[] ContractWho = { "The Gull & Anchor", "Lakeside Smokery", "Saturday Market", "Captain Brannock", "The Heron Inn", "The harbour master" };

        public Contract Contract { get { return State.contract != null && State.contract.kind != (int)ContractKind.None ? State.contract : null; } }
        public bool ContractOn { get { var c = Contract; return c != null && c.until > 0; } }
        public double ContractLeft { get { var c = Contract; return c == null || c.until <= 0 ? 0 : Math.Max(0, c.until - RealNow()); } }
        public bool ContractDone { get { var c = Contract; return c != null && c.until > 0 && c.have >= c.need; } }
        public double ContractIn { get { return Contract != null ? 0 : Math.Max(0, State.contractAt - RealNow()); } }

        /// <summary>The shoal of a Skill contract: in now (the boats land half as much again).</summary>
        public bool ShoalIn { get { var c = Contract; double t = RealNow(); return c != null && c.kind == (int)ContractKind.Skill && c.until > 0 && t >= c.shoalAt && t < c.shoalAt + ShoalLength; } }
        public double ShoalComesIn { get { var c = Contract; return c == null || c.kind != (int)ContractKind.Skill || c.until <= 0 ? 0 : Math.Max(0, c.shoalAt - RealNow()); } }

        void TickContracts()
        {
            if (!Unlocked("contracts")) return;
            var c = Contract;
            if (c != null)
            {
                // Run out without being finished: nothing is lost but the reward, and another comes sooner.
                if (c.until > 0 && RealNow() > c.until && c.have < c.need) { State.contract = new Contract(); State.contractAt = RealNow() + ContractAfterMiss; State.contractsMissed++; Touch(); }
                return;
            }
            if (State.contractAt <= 0) State.contractAt = RealNow() + 60;      // the first a minute after they open
            if (RealNow() < State.contractAt) return;
            var n = NewContract();
            if (n == null) { State.contractAt = RealNow() + 300; return; }
            State.contract = n;
            Touch();
        }

        /// <summary>Makes the next contract from what the harbour can do now (never the same kind twice running).</summary>
        Contract NewContract()
        {
            var h = H;
            var kinds = new List<ContractKind>();
            if (SpinnerDock(h) >= 0 && SpinnerRares(h) >= 3) kinds.Add(ContractKind.Bait);      // only when it can be met
            if (LineToSwitch(h) > 0) kinds.Add(ContractKind.Line);
            if (OnDuty(Stage.Berth) != null || OnDuty(Stage.Dock) != null || OnDuty(Stage.Hall) != null || OnDuty(Stage.Market) != null) kinds.Add(ContractKind.Skill);
            if (Unlocked("angling")) kinds.Add(ContractKind.Hand);
            if (kinds.Count > 1) kinds.Remove((ContractKind)State.lastContract);
            if (kinds.Count == 0) return null;
            var k = kinds[(int)(Roll() * kinds.Count)];
            var c = new Contract { kind = (int)k, harbour = h.id, who = ContractWho[(int)(Roll() * ContractWho.Length)] };
            switch (k)
            {
                case ContractKind.Bait:
                {
                    c.bait = Array.FindIndex(Baits, x => x.Id == "lure"); c.rarity = (int)Rarity.Rare;
                    c.need = Math.Max(2, Math.Min(6, Math.Round(SpinnerRares(h) * 0.5)));
                    break;
                }
                case ContractKind.Line:
                {
                    c.goods = LineToSwitch(h);
                    double rate = Math.Min(Flow(h, true), StageOut(Content.HallBase, h.hall) * DefOf(h).Scale * Content.Goods[c.goods].Speed * Fx(h, "hall"));
                    c.need = Math.Max(10, Math.Round(rate * ContractLength * 0.45));
                    break;
                }
                case ContractKind.Skill: c.need = 1; break;
                default: c.need = 3; break;
            }
            return c;
        }

        /// <summary>The dock to put Spinners on: the busiest that can take them and isn't fishing with them (-1: none).</summary>
        int SpinnerDock(HarbourState h)
        {
            int lure = Array.FindIndex(Baits, x => x.Id == "lure"), best = -1;
            for (int i = 0; i < h.berths.Count; i++)
                if (BaitUnlocked(h, i, lure) && h.berths[i].bait != lure && h.berths[i].skipper && (best < 0 || h.berths[i].level > h.berths[best].level)) best = i;
            return best;
        }

        /// <summary>The rare fish a Spinners dock can expect in a contract's time, at the pace the rest of the chain lets
        /// the boats sail (a full crate waits for the porters).</summary>
        double SpinnerRares(HarbourState h)
        {
            int b = SpinnerDock(h);
            if (b < 0) return 0;
            double fleet = FleetRate(h, true), sailing = fleet > 0 ? Math.Min(1, Flow(h, true) / fleet) : 1;
            double trips = ContractLength / Math.Max(0.5, TripOf(h, b) / SpeedMult(h)) * sailing;
            return trips * 0.16;
        }

        /// <summary>A worked line the hall owns and isn't running now (0: none to switch to).</summary>
        int LineToSwitch(HarbourState h)
        {
            for (int g = Content.Goods.Length - 1; g >= 1; g--) if (OwnsGoods(h, g) && h.goods != g) return g;
            return 0;
        }

        /// <summary>What a contract asks, in a line.</summary>
        public string ContractText(Contract c)
        {
            switch ((ContractKind)c.kind)
            {
                case ContractKind.Bait: return "Land " + Format.Money(c.need) + " rare fish or better from a dock fishing with Spinners";
                case ContractKind.Line: return "Sell " + Format.Money(c.need) + " " + Content.Goods[c.goods].Name.ToLowerInvariant() + " fish";
                case ContractKind.Skill: return "A shoal is passing: set off a crew skill while it's in";
                default: return "Land " + Format.Money(c.need) + " fish by hand";
            }
        }

        /// <summary>The decision it turns on.</summary>
        public string ContractHint(Contract c)
        {
            switch ((ContractKind)c.kind)
            {
                case ContractKind.Bait: { int b = SpinnerDock(H); return "Put Spinners on a dock: fewer fish, three times the rare ones" + (b >= 0 ? " (" + Content.Berths[b].Name + " can take them)" : "") + "."; }
                case ContractKind.Line: return "Switch the hall to the " + Content.Goods[c.goods].Line + " for these four minutes.";
                case ContractKind.Skill: return "The shoal comes in a minute or two after you start, for 40 seconds. A skill used too soon is wasted.";
                default: return "Tap FISH. Any fish counts; a good cast brings better ones.";
            }
        }

        /// <summary>What it pays, in a line.</summary>
        public string ContractRewardText(Contract c)
        {
            switch ((ContractKind)c.kind)
            {
                case ContractKind.Line: return KnowsRecipe(c.harbour, c.goods) ? "3 recruit tokens" : "The " + Content.Goods[c.goods].Name.ToLowerInvariant() + " recipe: +10% on that line here, for good";
                case ContractKind.Hand: return "A charter ticket: a trip back to a water you've left";
                case ContractKind.Skill: return "2 recruit tokens and a charter ticket";
                default: return "3 recruit tokens";
            }
        }

        bool KnowsRecipe(string harbour, int goods) { return State.recipes.Contains(harbour + ":" + goods); }

        public bool AcceptContract()
        {
            var c = Contract;
            if (c == null || c.until > 0) return false;
            double t = RealNow();
            c.until = t + ContractLength;
            if (c.kind == (int)ContractKind.Skill) { c.shoalAt = t + 45 + Roll() * 75; c.until = c.shoalAt + ShoalLength + 20; }
            State.lastContract = c.kind;
            Touch();
            return true;
        }

        public bool DismissContract()
        {
            if (Contract == null) return false;
            State.contract = new Contract(); State.contractAt = RealNow() + ContractEvery;
            Touch();
            return true;
        }

        /// <summary>Takes a finished contract's reward. Returns the reward's text (null if it isn't finished).</summary>
        public string ClaimContract()
        {
            var c = Contract;
            if (c == null || !ContractDone) return null;
            string text = ContractRewardText(c);
            switch ((ContractKind)c.kind)
            {
                case ContractKind.Line:
                    if (KnowsRecipe(c.harbour, c.goods)) State.tokens += 3;
                    else { State.recipes.Add(c.harbour + ":" + c.goods); RecipeLearned = Content.Goods[c.goods].Name + " recipe from " + c.who + ": that line is worth 10% more here."; }
                    break;
                case ContractKind.Hand: State.charterTickets++; break;
                case ContractKind.Skill: State.tokens += 2; State.charterTickets++; break;
                default: State.tokens += 3; break;
            }
            State.contract = new Contract(); State.contractAt = RealNow() + ContractEvery; State.contractsDone++;
            AddSeasonPoints(40);
            Touch();
            return text;
        }

        void ContractCatch(HarbourState h, int berth, SpeciesDef sp)
        {
            var c = Contract;
            if (c == null || c.until <= 0 || c.have >= c.need || c.harbour != h.id || RealNow() > c.until) return;
            if (c.kind == (int)ContractKind.Bait && berth >= 0 && h.berths[berth].bait == c.bait && (int)sp.Rarity >= c.rarity) c.have++;
            if (c.kind == (int)ContractKind.Hand && berth < 0) c.have++;
        }

        void ContractSold(HarbourState h, int goods, double units)
        {
            var c = Contract;
            if (c == null || c.until <= 0 || c.kind != (int)ContractKind.Line || c.goods != goods || c.harbour != h.id || RealNow() > c.until) return;
            c.have = Math.Min(c.need, c.have + units);
        }

        void ContractSkill()
        {
            var c = Contract;
            if (c != null && ShoalIn) c.have = c.need;
        }

        // ---- charters ----

        public const double CharterLength = 300, CharterTargetChance = 0.45;
        public int CharterTickets { get { return State.charterTickets; } }
        public Charter Charter { get { return State.charter != null && !string.IsNullOrEmpty(State.charter.water) && RealNow() < State.charter.until ? State.charter : null; } }
        public double CharterLeft { get { var c = Charter; return c == null ? 0 : c.until - RealNow(); } }

        /// <summary>The waters a charter can go to: every one sailed from.</summary>
        public List<HarbourDef> CharterWaters()
        {
            var list = new List<HarbourDef>();
            for (int i = 0; i < State.harbours.Count; i++) if (i != State.at) list.Add(DefOf(State.harbours[i]));
            return list;
        }

        /// <summary>The fish a charter to that water could be after.</summary>
        public List<SpeciesDef> CharterTargets(string water, CharterAim aim)
        {
            var all = Book.In(water);
            switch (aim)
            {
                case CharterAim.Missing: return all.FindAll(sp => Entry(sp.Id) == null);
                case CharterAim.Trophy: return all.FindAll(sp => sp.Rarity >= Rarity.Rare && !Mounted(sp.Id));
                default: return all.FindAll(sp => Entry(sp.Id) != null);
            }
        }

        /// <summary>Sets out: a ticket, else <see cref="CharterGems"/> gems. False if it can't go.</summary>
        public bool StartCharter(string water, string species, CharterAim aim, bool gems)
        {
            var sp = Book.Get(species);
            if (Charter != null || sp == null || sp.Harbour != water || !CharterWaters().Exists(d => d.Id == water)) return false;
            if (!CharterTargets(water, aim).Contains(sp)) return false;
            if (gems) { if (State.gems < CharterGems) return false; State.gems -= CharterGems; }
            else { if (State.charterTickets <= 0) return false; State.charterTickets--; }
            State.charter = new Charter { water = water, species = species, aim = (int)aim, until = RealNow() + CharterLength };
            State.chartersTaken++;
            Touch();
            return true;
        }

        /// <summary>A bite on a charter: the fish it's after nearly half the time (a good cast helps), else another of that water.
        /// The skipper knows the water: its fish take at any hour on a charter.</summary>
        SpeciesDef CharterBite(double quality)
        {
            var c = Charter;
            if (c == null) return null;
            if (!c.got && Roll() < CharterTargetChance + quality * 0.15) return Book.Get(c.species);
            var all = Book.In(c.water);
            int roll = (int)(Roll() * 1000), r = 0, acc = 0;
            for (; r < HandPoor.Length - 1; r++) { acc += (int)Math.Round(HandPoor[r] + (HandBest[r] - HandPoor[r]) * quality); if (roll < acc) break; }
            for (int want = r; want >= 0; want--) { var pool = all.FindAll(s => (int)s.Rarity == want); if (pool.Count > 0) return pool[(int)(Roll() * pool.Count)]; }
            return all[0];
        }

        /// <summary>The charter's fish came aboard: whether that met its aim (a record has to beat the best so far).</summary>
        void CharterLanded(SpeciesDef sp, bool first, bool record)
        {
            var c = Charter;
            if (c == null || c.got || sp.Id != c.species) return;
            if ((CharterAim)c.aim == CharterAim.Record && !record) return;
            c.got = true;
        }

        public bool EndCharter()
        {
            if (State.charter == null || string.IsNullOrEmpty(State.charter.water)) return false;
            State.charter = new Charter();
            Touch();
            return true;
        }

        // ---- spending gems: what it buys now against what it buys for good ----

        /// <summary>What a Rare hand on duty at the slowest stage adds in a day at the present steady pace (a chest's
        /// lasting worth, set beside a warp's cash now).</summary>
        public double CardDayValue { get { return IdleRate(H) / (Boosted ? BoostMult : 1) * 0.20 * 86400; } }

        /// <summary>How far a warp takes the harbour toward its next big step, as a share (the next dock, else sailing on).</summary>
        public double WarpShare(WarpDef w, out string toward)
        {
            var h = H; double cost;
            if (h.berths.Count < Content.Berths.Length) { cost = BerthUnlockCost(h); toward = "the next dock"; }
            else { cost = SailCost(h); toward = "sailing on"; }
            if (double.IsInfinity(cost) || cost <= 0) { toward = null; return 0; }
            return Math.Min(1, WarpCash(w) / Math.Max(1, cost - Math.Min(h.cash, cost)));
        }
    }
}
