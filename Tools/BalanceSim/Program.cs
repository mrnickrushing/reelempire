// Reel Empire's balance simulator: a keen free player on the game's own rules (Assets/Scripts/Core).
//
//   ~/.dotnet8/dotnet run -c Release --project Tools/BalanceSim -- [days] [flags]
//
// Five sessions a day (07:30 15 min, 12:30 15, 17:30 20, 20:30 30, 22:30 10: an hour and a half), the welcome-back
// money collected between them. Every session it takes everything free: the gift, the chest, voyages, the season's free
// track, tasks, derby milestones, awards, the guide, collections, trophies, research, crates as they drift in, orders,
// crew skills when ready, six hand casts; it watches the six adverts a day (a DOUBLE on every hour or more away, any
// left over on Tide Boosts in the last session) and spends gems on time warps once they open. It buys the cheapest useful upgrade, the next dock,
// the next line, works, and sails on the moment it can. A very engaged player: compare runs, don't read them as typical.
//
// SIM_TRACE=1 prints every session and what multiplies income at each sail-on.
// Flags: seed=N (another run of the dice), casual (three sessions: 10, 10 and 20 minutes), noads, nowarps (gems go on crew chests), ledger (owns the
// Captain's Ledger), daily (a line a day), noxmas (start in March instead of mid-November: no Christmas in the first six weeks).
// By default day 17 is 1 December: the bot opens each day's advent door and catches the festive fish as they come.
using System;
using System.Collections.Generic;
using System.Linq;
using ReelEmpire.Core;

static class BalanceSim
{
    static Sim s;
    static double now;
    static readonly Dictionary<string, double> Cash = new Dictionary<string, double>();
    static readonly Dictionary<string, int> Gems = new Dictionary<string, int>();
    static double played;

    /// <summary>Runs an action and books what it added to lifetime earnings and gems under a name.</summary>
    static T Track<T>(string what, Func<T> act)
    {
        double l = s.State.lifetime; int g = s.State.gems;
        var r = act();
        Cash[what] = (Cash.TryGetValue(what, out var c) ? c : 0) + s.State.lifetime - l;
        if (s.State.gems > g) Gems[what] = (Gems.TryGetValue(what, out var n) ? n : 0) + s.State.gems - g;
        return r;
    }
    static void Track(string what, Action act) { Track(what, () => { act(); return 0; }); }

    static string Clock(double sec) { return ((int)(sec / 3600)) + "h" + ((int)sec % 3600 / 60).ToString("00"); }

    /// <summary>One upgrade decision (the pacing bot's): skippers, the next dock, the next line, the weakest stage, the best berth.</summary>
    static bool Act()
    {
        var h = s.H;
        // Saving up: with every dock open and the next water within two days of the steady pace (about a day of play and
        // doubled time away), spend nothing: that close, levels hardly bring it nearer.
        bool saving = h.berths.Count == Content.Berths.Length && !s.LastWater(h) && s.SailCost(h) < h.cash + s.IdleRate(h) * 48 * 3600;
        if (saving) return false;
        for (int i = 0; i < h.berths.Count; i++) if (!h.berths[i].skipper && s.HireSkipper(Stage.Berth, i)) return true;
        if (!h.dockSkipper && s.HireSkipper(Stage.Dock)) return true;
        if (!h.marketSkipper && s.HireSkipper(Stage.Market)) return true;
        if (h.berths.Count < Content.Berths.Length && s.UnlockBerth()) return true;
        for (int g = 1; g < Content.Goods.Length; g++) if (!s.OwnsGoods(h, g) && s.BuyGoods(g)) return true;
        foreach (var w in Sim.Works) if (s.WorkCost(h, w.Id) < h.cash * 0.3 && s.BuildWork(w.Id)) return true;
        var neck = s.Bottleneck(h);
        if (neck == Stage.Dock) return s.Upgrade(Stage.Dock);
        if (neck == Stage.Market) return s.Upgrade(Stage.Market);
        if (h.goods > 0 && s.HallRate(h) < s.Flow(h, true) && s.LevelCost(h, Stage.Hall) < h.cash * 0.5 && s.Upgrade(Stage.Hall)) return true;
        int best = -1; double bw = 0;
        for (int i = 0; i < h.berths.Count; i++)
        {
            if (h.berths[i].level >= Content.MaxLevel) continue;
            double w = s.BerthRate(h, i) / h.berths[i].level / s.LevelCost(h, Stage.Berth, i);
            if (w > bw) { bw = w; best = i; }
        }
        return best >= 0 && s.Upgrade(Stage.Berth, best);
    }

    static void Tidy()
    {
        var h = s.H;
        Track("guide", () => { while (s.GoalDone && s.ClaimGoal()) { } });
        Track("awards", () => { foreach (var a in Sim.Achievements) s.ClaimAchievement(a.Id); });
        Track("orders", () => { for (int i = s.State.orders.Count - 1; i >= 0; i--) s.ClaimOrder(i); });
        for (int i = 0; i < h.berths.Count; i++) if (s.BaitUnlocked(h, i, 1) && s.BaitOf(h, i).Id == "worm") s.SetBait(i, 1);
        for (int i = 0; i < h.berths.Count; i++) if (s.Worn(h, i)) { s.RepairAll(); break; }
        foreach (Stage st in Enum.GetValues(typeof(Stage))) if (s.SkillReady(st)) s.UseSkill(st);
        if (s.NextHarbourBlocked == null)
        {
            string from = s.Def.Name; double day = (now - T0) / 86400;
            int renown = s.RenownWaiting;
            s.OpenNextHarbour();
            Console.WriteLine($"  day {day,5:0.0}  played {Clock(played),6}  SAIL ON {from} -> {s.Def.Name}   renown +{renown} = {s.State.renown} (x{1 + s.State.renown * Sim.RenownEach:0.00})  gems {s.State.gems}");
            s.SetFocus("collect");
            if (Environment.GetEnvironmentVariable("SIM_TRACE") != null) { var hh = s.H; Console.WriteLine("     trophies x" + s.TrophyMult.ToString("0.00") + " awards " + s.State.achieved.Count + " crew: berth x" + s.Fx(hh, "catch").ToString("0.00") + " dock x" + s.Fx(hh, "dock").ToString("0.00") + " hall x" + s.Fx(hh, "hall").ToString("0.00") + " market x" + s.Fx(hh, "market").ToString("0.00") + " income x" + s.IncomeMult(hh).ToString("0.0")); }
            if (Environment.GetEnvironmentVariable("SIM_TRACE") != null) Console.WriteLine("     so far: " + string.Join(", ", Cash.Where(x => x.Value > 0).OrderByDescending(x => x.Value).Select(x => x.Key + " " + Format.Money(x.Value))));
        }
    }

    static void StartOfSession(bool firstOfDay, bool lastOfDay, int sessionsToday, bool ads, bool warps)
    {
        Track("gift", () => s.ClaimGift());
        Track("advent", () => { if (s.AdventToday > 0) s.OpenAdvent(s.AdventToday); });
        Track("chest", () => s.OpenChest());
        Track("voyages", () => { for (int i = s.State.voyages.Count - 1; i >= 0; i--) s.CollectVoyage(i); });
        while (s.State.voyages.Count < s.VoyageSlots) s.StartVoyage(lastOfDay ? 2 : 1);
        Track("season", () => { for (int t = 0; t < Sim.SeasonTiers; t++) s.ClaimSeason(t, false); });
        Track("tasks", () => { for (int i = 0; i < Sim.Tasks.Length; i++) s.ClaimTask(i); });
        Track("derby", () => { for (int i = 0; i < Sim.DerbyGoals.Length; i++) s.ClaimDerbyGoal(i); s.ClaimDerbyPrize(); });
        Track("collections", () => { foreach (var c in Sim.Collections) s.ClaimCollection(c.Id); });
        foreach (var e in s.State.species.ToList()) { var sp = ReelEmpire.Core.Book.Get(e.id); if (sp != null && s.CanMount(sp)) s.Mount(sp.Id); }
        foreach (var r in Sim.Research.OrderBy(x => x.Notes)) s.DoResearch(r.Id);
        foreach (Stage st in Enum.GetValues(typeof(Stage)))
        {
            CrewDef best = null; double bb = 0;
            foreach (var c in Sim.Crew) { var o = s.Owned(c.Id); if (o == null || c.Stage != st) continue; double b = Sim.CrewBonus(c, o.level); if (b > bb) { bb = b; best = c; } }
            if (best != null) s.Assign(st, best.Id);
        }
        // Tokens: Captain Brannock first (the only fishing card above Rare), then copies for whoever is on duty.
        if (s.Owned("brannock") == null) s.Recruit("brannock");
        else foreach (Stage st in new[] { Stage.Berth, Stage.Hall, Stage.Market, Stage.Dock }) { var d = s.OnDuty(st); if (d != null) while (s.Recruit(d.Id)) { } }
        if (s.FocusOpen(s.H) && string.IsNullOrEmpty(s.FocusOf(s.H))) s.SetFocus("collect");
        if (warps) { for (int k = Sim.Warps.Length - 1; k >= 0; k--) while (Track("warps", () => s.BuyWarp(k))) { } }
        else while (s.State.gems >= Sim.ChestGems + 60) s.OpenChest(true);
        if (ads && lastOfDay) while (s.AdOffered(AdReward.Boost) && s.AdsLeft > 0 && s.BoostByAd()) { }      // adverts left at the end of the day
    }

    static double T0 = 19676.0 * 86400;      // a local midnight (UtcOffset 0): Wednesday 15 November 2023 (noxmas: Wednesday 13 March 2024)

    static void Main(string[] a)
    {
        int days = a.Length > 0 && int.TryParse(a[0], out var d) ? d : 30;
        var flags = new HashSet<string>(a.Skip(1));
        uint seed = 0;
        foreach (var f in flags)       // tuning: costs=1e15,1e16,1e17,1e18,1e19 renown=30,120,400,1200,3250
        {
            var kv = f.Split('='); if (kv.Length != 2) continue;
            if (kv[0] == "costs") { Sim.SailCosts = kv[1].Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); continue; }
            if (kv[0] == "seed") { seed = uint.Parse(kv[1]); continue; }
            if (kv[0] == "renown") Sim.SailRenown = kv[1].Split(',').Select(int.Parse).ToArray();
        }
        if (flags.Contains("noxmas")) T0 = 19795.0 * 86400;
        bool ads = !flags.Contains("noads"), warps = !flags.Contains("nowarps"), daily = flags.Contains("daily");
        var sessions = flags.Contains("casual")
            ? new[] { (8.0, 10.0), (13.0, 10.0), (21.0, 20.0) }
            : new[] { (7.5, 15.0), (12.5, 15.0), (17.5, 20.0), (20.5, 30.0), (22.5, 10.0) };

        now = T0 + sessions[0].Item1 * 3600;
        var st = GameState.New(); if (seed != 0) st.seed = seed;
        s = new Sim(st) { UtcOffset = 0 };
        s.RealNow = () => now;
        s.StartAtMorning();
        if (flags.Contains("ledger")) s.Grant("reelempire.ledger", "sim");
        Console.WriteLine($"Reel Empire balance: {days} days, {(flags.Contains("casual") ? "casual" : "keen")}, ads {(ads ? "on" : "off")}, warps {(warps ? "on" : "off")}");
        double lastEnd = -1;
        for (int day = 0; day < days; day++)
        {
            for (int si = 0; si < sessions.Length; si++)
            {
                double start = T0 + day * 86400 + sessions[si].Item1 * 3600;
                if (lastEnd > 0)
                {
                    now = start; double away = start - lastEnd;
                    if (Environment.GetEnvironmentVariable("SIM_TRACE") != null) Console.WriteLine($"   session day {day} #{si}: away {Clock(away)} idle {Format.Money(s.IdleRate(s.H))}/s full {Format.Money(s.FullRate(s.H))}/s cap {Clock(s.AwayCap)} cash {Format.Money(s.H.cash)} / {Format.Money(s.SailCost(s.H))} wrenches {s.State.wrenches} docks {s.H.berths.Count} best {s.BestBerthLevel} mult {s.IncomeMult(s.H):0.0}");
                    Track("away", () => { if (ads && away >= 3600 && s.AdOffered(AdReward.Double)) s.CollectAwayByAd(away); else s.CollectAway(away); });
                    if (ads && s.State.wrenches < 3) s.WrenchByAd();
                }
                StartOfSession(si == 0, si == sessions.Length - 1, sessions.Length, ads, warps);
                for (int c = 0; c < 6; c++) { Track("hand", () => s.LandByHand(s.HandBite(0.7))); Track("play", () => s.Tick(15)); now += 15; played += 15; }
                double end = start + sessions[si].Item2 * 60;
                while (now < end)
                {
                    var h = s.H;
                    for (int i = 0; i < h.berths.Count; i++) if (!h.berths[i].skipper) s.TapBerth(i);
                    if (!h.dockSkipper) s.TapDock();
                    if (!h.marketSkipper) s.TapMarket();
                    for (int n = 0; n < 30 && Act(); n++) { }
                    if (s.BonusAfloat) Track("crates", () => s.ClaimBonus());
                    if ((int)now % 10 == 0) Tidy();
                    Track("play", () => s.Tick(1)); now += 1; played += 1;
                }
                Tidy();
                lastEnd = now;
            }
            if (daily || day == days - 1)
            {
                var h = s.H;
                Console.WriteLine($"day {day + 1,3}  {s.Def.Name,-15} docks {h.berths.Count}  best lv {s.BestBerthLevel,3}  line {Content.Goods[h.goods].Name,-8}  renown {s.State.renown,5}  gems {s.State.gems,5}  sail-on {(s.NextHarbourBlocked ?? "ready")}");
            }
        }
        double total = Cash.Values.Sum();
        Console.WriteLine("\nwhere the money came from (share of lifetime earnings):");
        foreach (var kv in Cash.Where(x => x.Value > 0).OrderByDescending(x => x.Value)) Console.WriteLine($"  {kv.Key,-12} {kv.Value / total * 100,5:0.0}%");
        Console.WriteLine("gems earned: " + Gems.Values.Sum() + "  (" + string.Join(", ", Gems.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value)) + ")");
    }
}
