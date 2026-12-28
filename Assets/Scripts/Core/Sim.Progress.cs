using System;
using System.Collections.Generic;

namespace ReelEmpire.Core
{
    /// <summary>
    /// The long game: six waters, one after another. A water is built up to all eight docks and enough cash, then the
    /// fleet sails on: the next water starts from one jetty and a rowboat, and the one left behind stops. What goes with
    /// the fleet is renown (a share of everything ever earned, +2% income per point), gems, crew, research, trophies,
    /// awards and the book. Renovating a water in place (the old prestige) is gone; a save that renovated keeps its bonus.
    /// </summary>
    public sealed partial class Sim
    {
        public const double RenownEach = 0.02;
        /// <summary>What sailing on from each water costs, in that water's own money before its scale. Each asks more than the
        /// last, so each takes longer: tuned with Tools/BalanceSim so a keen player leaves the Lake on day 1 and reaches
        /// Frostmere in three to four weeks. Static, not const: the simulator tries others.</summary>
        public static double[] SailCosts = { 1.5e13, 2e17, 2e18, 1.3e19, 1.2e20 };

        public int WaterIndex(HarbourState h) { return Content.HarbourIndex(h.id); }
        public bool LastWater(HarbourState h) { return WaterIndex(h) >= Content.Harbours.Length - 1; }

        /// <summary>The water after the one on screen, or null at the last.</summary>
        public HarbourDef NextHarbour { get { int i = WaterIndex(H) + 1; return i < Content.Harbours.Length ? Content.Harbours[i] : null; } }

        /// <summary>What sailing on from a water costs, in its own cash.</summary>
        public double SailCost(HarbourState h) { int i = WaterIndex(h); return i >= SailCosts.Length || LastWater(h) ? double.PositiveInfinity : SailCosts[i] * DefOf(h).Scale; }
        public double NextHarbourCost { get { return SailCost(H); } }

        /// <summary>Why the fleet can't sail on yet, or null.</summary>
        public string NextHarbourBlocked
        {
            get
            {
                var h = H;
                if (LastWater(h)) return "This is the last water";
                if (h.berths.Count < Content.Berths.Length) return "Open all eight docks first";
                if (h.cash < SailCost(h)) return "Needs " + Format.Money(SailCost(h));
                return null;
            }
        }

        /// <summary>Renown for sailing on from each water: a set amount, so the Skipper's Logbook opens page by page across
        /// the whole voyage (Night Watch at the River, Bulk Orders at Frostmere) and Frostmere earns x100. It is not counted
        /// from lifetime earnings: that made every bonus feed the next (the Captain's Ledger, x2 income, finished the game
        /// two and a half times sooner). Renown from renovations in older saves is kept.</summary>
        public static int[] SailRenown = { 30, 120, 400, 1200, 3250 };
        public int RenownWaiting { get { int i = WaterIndex(H); return i < SailRenown.Length && !LastWater(H) ? SailRenown[i] : 0; } }

        /// <summary>Leaves the water on screen for the next one: renown is paid, the next water starts from its first jetty.</summary>
        public bool OpenNextHarbour()
        {
            if (NextHarbourBlocked != null) return false;
            var old = H;
            int renown = RenownWaiting;
            State.renown += renown;
            State.orders.RemoveAll(o => o.harbour == old.id);      // the town left behind can't be served
            old.cash = 0;
            var fresh = GameState.NewHarbour(WaterIndex(old) + 1);
            fresh.spread = true;
            State.harbours.Add(fresh);
            FitCrew(fresh);
            State.at = State.harbours.Count - 1;
            LastSailRenown = renown;
            // A contract half done belonged to the town left behind, and a made-up step to its docks ("level 250" at level 1).
            if (Contract != null && !ContractDone) { State.contract = new Contract(); State.contractAt = RealNow() + 60; }
            if (State.goalIndex >= Goals.Count) PrepareGenerated();
            Touch();
            return true;
        }

        /// <summary>What sailing on leaves undone here: species of this water not yet in the book (they can still be
        /// caught by hand afterwards), and finished orders not yet handed over (they go with the town).</summary>
        public List<SpeciesDef> MissingHere { get { var h = H; return Book.In(h.id).FindAll(sp => Entry(sp.Id) == null); } }
        public int OrdersReadyHere { get { var h = H; return State.orders.FindAll(o => o.harbour == h.id && o.have >= o.need).Count; } }

        /// <summary>Renown the last sailing paid (the welcome card shows it).</summary>
        public int LastSailRenown;

        // ---- the Tide Boost ----

        // Double income for five minutes, only ever for a watched advert (BoostByAd) or from the paid season track:
        // nothing doubles for free. Adverts stack it to half an hour (it was an hour an advert, to eight hours).
        public const double BoostLasts = 300, BoostCap = 30 * 60, BoostMult = 2;

        public bool Boosted { get { return State.boostUntil > RealNow(); } }
        public double BoostLeft { get { return Math.Max(0, State.boostUntil - RealNow()); } }
    }
}
