using System;
using System.Collections.Generic;

namespace ReelEmpire.Core
{
    /// <summary>Something sold for real money. Ids are the App Store product ids.</summary>
    public sealed class ProductDef
    {
        public string Id, Name, Blurb, FallbackPrice;
        public int Gems;
        public bool Once;               // non-consumable: bought once, restored on a new phone
        public bool Season;             // the premium track of the season running when it is bought
    }

    /// <summary>A purchase this device started and hasn't been paid out for yet.</summary>
    [Serializable]
    public sealed class PendingPurchase
    {
        public string id;               // this attempt (a retry of the same product is another attempt)
        public string product;
        public double since;            // real time it was started
        public long season = -1;        // a Season Pass: the season it was bought for
        public bool listed;             // whether the store's list had been read when BUY was tapped
        public List<string> known = new List<string>();      // and what it held for this product: anything else is this purchase, whatever the clock says
    }

    /// <summary>A payment delivered on this save.</summary>
    [Serializable]
    public sealed class PaidItem { public string product, transaction; public double at; public long season = -1; }

    /// <summary>One App Store transaction as the platform store reports it.</summary>
    public readonly struct StoreReceipt
    {
        public readonly string Product, Transaction;
        public readonly double At;      // real time of purchase, seconds
        public StoreReceipt(string product, string transaction, double at) { Product = product; Transaction = transaction; At = at; }
    }

    /// <summary>
    /// The shop. Purchases go through the platform (the game layer); this is what each one gives, granted once per
    /// transaction id so a retry or a restore never pays twice. Everything sold is a speed-up or a convenience:
    /// gems are also earned by playing, and nothing in the game needs a purchase.
    /// </summary>
    public sealed partial class Sim
    {
        public static readonly List<ProductDef> Products = new List<ProductDef>
        {
            new ProductDef { Id = "reelempire.gems.small", Name = "Handful of Gems", Blurb = "100 gems", Gems = 100, FallbackPrice = "$1.99" },
            new ProductDef { Id = "reelempire.gems.medium", Name = "Bucket of Gems", Blurb = "300 gems", Gems = 300, FallbackPrice = "$4.99" },
            new ProductDef { Id = "reelempire.gems.large", Name = "Crate of Gems", Blurb = "700 gems", Gems = 700, FallbackPrice = "$9.99" },
            new ProductDef { Id = "reelempire.gems.huge", Name = "Hold Full of Gems", Blurb = "1,600 gems: the best value", Gems = 1600, FallbackPrice = "$19.99" },
            new ProductDef { Id = "reelempire.starter", Name = "Deckhand's Pack", Blurb = "250 gems, plus an extra porter and an extra truck in every harbour, for good.", Gems = 250, Once = true, FallbackPrice = "$2.99" },
            new ProductDef { Id = "reelempire.ledger", Name = "Captain's Ledger", Blurb = "All income doubled, for good, in every harbour.", Once = true, FallbackPrice = "$7.99" },
            new ProductDef { Id = "reelempire.fleet", Name = "Second Boat Out", Blurb = "Send two voyages at once, for good.", Once = true, FallbackPrice = "$4.99" },
            new ProductDef { Id = "reelempire.season", Name = "Season Pass", Blurb = "The premium reward on every tier of this season.", Season = true, FallbackPrice = "$7.99" },
            new ProductDef { Id = "reelempire.nightcrew", Name = "Night Crew", Blurb = "The harbour earns for 4 more hours while you're away, and the welcome-back DOUBLE is always free. For good.", Once = true, FallbackPrice = "$4.99" },
        };

        public bool Owns(string product) { return State.owned.Contains(product); }

        /// <summary>Grants a purchase (idempotent per transaction). Returns false if this transaction was already granted.
        /// A restore (<paramref name="restored"/>) brings back what is kept for good (the ledger, the night crew) but not a
        /// pack's gems: those were paid out with the purchase itself, so erasing the game and restoring can't mint more.
        /// A pack that came back by a restore before its own receipt did still pays its gems once, when that receipt
        /// arrives (<see cref="GameState.packsUnpaid"/>). <paramref name="attempt"/> is the purchase attempt this
        /// settles (<see cref="BeginPurchase"/>); a Season Pass goes to the season that attempt was for (or, without
        /// one, the season of <paramref name="at"/>, the receipt's time).</summary>
        public bool Grant(string product, string transaction, bool restored = false, string attempt = null, double at = -1)
        {
            var p = Products.Find(x => x.Id == product);
            if (p == null) return false;
            if (!string.IsNullOrEmpty(transaction) && State.transactions.Contains(transaction)) return false;
            var pend = attempt == null ? null : State.pending.Find(x => x.id == attempt);
            bool packOwed = false;
            if (p.Once && State.owned.Contains(product))
            {
                packOwed = !restored && !string.IsNullOrEmpty(transaction) && State.packsUnpaid.Contains(product);
                if (!packOwed) return false;
            }
            if (!string.IsNullOrEmpty(transaction)) State.transactions.Add(transaction);
            if (packOwed) State.packsUnpaid.Remove(product);
            else if (p.Once) { State.owned.Add(product); if (restored && p.Gems > 0) State.packsUnpaid.Add(product); }
            if (!restored) State.gems += p.Gems;
            if (!restored) State.paid.Add(new PaidItem { product = product, transaction = transaction ?? "", at = at > 0 ? at : RealNow(), season = p.Season ? pend != null && pend.season >= 0 ? pend.season : SeasonIndex : -1 });
            if (p.Season && !restored) GrantSeasonPass(pend != null && pend.season >= 0 ? pend.season : at > 0 ? SeasonAt(at) : SeasonIndex);
            foreach (var h in State.harbours) FitCrew(h);
            if (attempt != null) EndAttempt(attempt);
            Changed?.Invoke();
            return true;
        }

        /// <summary>The till says this attempt was paid. Usually that pays it out; if the store's list got there first (the attempt
        /// is settled), the till's id is only noted. True when the player has what was bought.</summary>
        public bool GrantAnswered(string product, string transaction, string attempt)
        {
            if (State.pending.Exists(x => x.id == attempt) && Grant(product, transaction, attempt: attempt)) return true;
            if (!string.IsNullOrEmpty(transaction) && !State.transactions.Contains(transaction)) State.transactions.Add(transaction);
            var p = Product(product);
            if (p != null && p.Once) EndAttempt(attempt);
            return p != null && (!p.Once || State.owned.Contains(product));
        }

        /// <summary>The premium track of the season it was bought for: this one, or the one just closed when the
        /// purchase was approved after the rollover (its tiers are still claimable). A pass for an older season, or for
        /// a closed one where no tier was reached, opens this season instead, so it is never paid for nothing.</summary>
        void GrantSeasonPass(long season)
        {
            RollSeason();
            if (season != SeasonIndex && season == State.lastSeasonIndex && LastSeasonTier > 0) { if (State.lastSeasonPremium) State.gems += SecondPassGems; else State.lastSeasonPremium = true; }
            else if (State.seasonPremiumIndex == SeasonIndex) State.gems += SecondPassGems;      // approved twice: never paid for nothing
            else State.seasonPremiumIndex = SeasonIndex;
        }

        /// <summary>What a second pass for a season already open pays instead (as many as a pack of about the same price).</summary>
        public const int SecondPassGems = 700;
        /// <summary>A pass sold later than this before the season turns could hardly give anything back.</summary>
        public const double PassClosesAt = 2 * 86400;

        /// <summary>Why this shouldn't be bought now, or null. Asked before the store's sheet opens.</summary>
        public string BuyRefused(string product)
        {
            var p = Product(product);
            if (p == null) return "That isn't for sale";
            if (p.Once && Owns(p.Id)) return "You already own this";
            if (!p.Season) return null;
            RollSeason();
            if (State.seasonPremiumIndex == SeasonIndex) return "You already have this season's pass";
            if (State.pending.Exists(x => x.product == product && x.season == SeasonIndex && RealNow() - x.since < 86400)) return "A pass is already waiting for the store's answer";
            if (SeasonLeft < PassClosesAt) return "This season ends in " + Format.Time(SeasonLeft) + ": the next one's pass opens then";
            return null;
        }

        public static ProductDef Product(string id) { return Products.Find(x => x.Id == id); }

        /// <summary>How long a started purchase is watched for (Ask to Buy can take days).</summary>
        public const double PendingFor = 7 * 86400;
        /// <summary>A receipt may be stamped a little before our own clock said the purchase began.</summary>
        public const double ClockSlack = 900;

        public bool HasPendingPurchases { get { return State.pending.Count > 0; } }

        /// <summary>Notes that a purchase is starting, so it can be paid out later if the app dies before the store answers.</summary>
        /// <summary>Notes that a purchase is starting, so it can be paid out later if the app dies before the store
        /// answers. Returns the attempt's id (null: no such product).</summary>
        /// <param name="known">The transactions the store's list already holds for it (null: the list hasn't been read).</param>
        public string BeginPurchase(string product, List<string> known = null)
        {
            var p = Product(product);
            if (p == null) return null;
            string id = "a" + (++_attempts) + "-" + RealNow().ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            while (State.pending.Exists(x => x.id == id)) id += "x";
            State.pending.Add(new PendingPurchase { id = id, product = product, since = RealNow(), season = p.Season ? SeasonIndex : -1, listed = known != null, known = known ?? new List<string>() });
            return id;
        }
        int _attempts;

        /// <summary>This attempt was cancelled or has been paid out: stop watching for it (and only it: an older
        /// attempt for the same product may still be waiting for its receipt).</summary>
        public void EndAttempt(string attempt)
        {
            int i = State.pending.FindIndex(x => x.id == attempt);
            if (i >= 0) State.pending.RemoveAt(i);
        }

        /// <summary>
        /// Pays out purchases this device started that the store charged but never reported back (a crash, a lost
        /// connection, Ask to Buy approved later). Only transactions made after the purchase began count, so an old
        /// gem purchase from another phone is never paid twice. Returns the names of what arrived.
        /// </summary>
        public List<string> ReconcilePurchases(IEnumerable<StoreReceipt> receipts)
        {
            var got = new List<string>();
            if (receipts == null) return got;
            var list = new List<StoreReceipt>(receipts);
            list.Sort((a, b) => a.At.CompareTo(b.At));
            var used = new HashSet<string>();
            // The list and the till name one payment by different ids, and the list can lag behind the till. A payment already
            // delivered under the till's id takes its line in the list when that turns up: the one nearest to it in time, and
            // nearer to it than to any purchase still waiting for its own.
            foreach (var x in State.paid)
            {
                if (list.Exists(r => r.Transaction == x.transaction)) continue;
                StoreReceipt? mine = null; bool mineSure = false;
                foreach (var r in list)
                {
                    if (r.Product != x.product || string.IsNullOrEmpty(r.Transaction) || State.transactions.Contains(r.Transaction) || Math.Abs(r.At - x.at) > 86400) continue;
                    if (State.pending.Exists(m => m.product == x.product && !(m.listed && m.known.Contains(r.Transaction)) && Math.Abs(r.At - m.since) < Math.Abs(r.At - x.at))) continue;
                    // One that was already listed when a waiting purchase began can't be that one's: it goes first.
                    bool sure = State.pending.Exists(m => m.product == x.product && m.listed && m.known.Contains(r.Transaction));
                    if (mine == null || sure && !mineSure || sure == mineSure && Math.Abs(r.At - x.at) < Math.Abs(mine.Value.At - x.at)) { mine = r; mineSure = sure; }
                }
                if (mine == null) continue;
                State.transactions.Add(mine.Value.Transaction); x.transaction = mine.Value.Transaction;
            }
            var waiting = new List<PendingPurchase>(State.pending);
            waiting.Sort((a, b) => a.since.CompareTo(b.since));      // the oldest attempt takes the oldest receipt after it
            foreach (var pend in waiting)
            {
                foreach (var r in list)
                {
                    if (r.Product != pend.product || string.IsNullOrEmpty(r.Transaction) || used.Contains(r.Transaction)) continue;
                    if (State.transactions.Contains(r.Transaction)) continue;
                    if (pend.listed ? pend.known.Contains(r.Transaction) : r.At < pend.since - ClockSlack) continue;
                    used.Add(r.Transaction);
                    if (Grant(r.Product, r.Transaction, attempt: pend.id, at: r.At)) got.Add(Product(r.Product).Name);
                    else EndAttempt(pend.id);     // owned already
                    break;
                }
            }
            double now = RealNow();
            State.pending.RemoveAll(x => now - x.since > (x.listed ? 120 * 86400.0 : PendingFor));      // with its list noted an attempt can wait for months and still match nothing else
            return got;
        }

        /// <summary>
        /// This harbour takes another's place (a save from the cloud, or a new game after deleting the old). What was paid for on
        /// the other comes along: <paramref name="all"/> with everything bought, else (a new game) only what the store still has
        /// to deliver, so nothing already paid out is paid again.
        /// </summary>
        public void CarryPurchases(GameState old, bool all)
        {
            if (old == null || old == State) return;
            if (all && old.paid != null)
                foreach (var x in old.paid)
                {
                    var p = Product(x.product);
                    if (p == null || State.paid.Exists(y => y.product == x.product && (!string.IsNullOrEmpty(x.transaction) && y.transaction == x.transaction || Math.Abs(y.at - x.at) < 1))) continue;
                    if (!string.IsNullOrEmpty(x.transaction) && State.transactions.Contains(x.transaction)) continue;      // delivered here as well, before payments were noted
                    if (p.Once && State.owned.Contains(p.Id)) { if (State.packsUnpaid.Remove(p.Id)) State.gems += p.Gems; State.paid.Add(x); continue; }
                    State.gems += p.Gems;
                    if (p.Once) State.owned.Add(p.Id);
                    if (p.Season) { RollSeason(); if (x.season == SeasonIndex) GrantSeasonPass(x.season); }
                    State.paid.Add(x);
                }
            if (all && old.owned != null) foreach (var id in old.owned) if (!State.owned.Contains(id)) State.owned.Add(id);
            if (all && old.seasonPremiumIndex == SeasonIndex && State.seasonPremiumIndex < SeasonIndex) { RollSeason(); State.seasonPremiumIndex = SeasonIndex; }
            if (old.transactions != null) foreach (var t in old.transactions) if (!State.transactions.Contains(t)) State.transactions.Add(t);
            if (old.pending != null) foreach (var m in old.pending) if (!State.pending.Exists(x => x.id == m.id)) State.pending.Add(m);
            foreach (var h in State.harbours) FitCrew(h);
        }

        /// <summary>One-time purchases the App Store account owns come back on a new phone. Returns how many were added.</summary>
        public int RestoreOwned(IEnumerable<string> productIds)
        {
            int n = 0;
            if (productIds == null) return 0;
            foreach (var id in productIds)
            {
                var p = Product(id);
                if (p == null || !p.Once || State.owned.Contains(id)) continue;
                if (Grant(id, null, restored: true)) n++;
            }
            return n;
        }

        /// <summary>Restore on a phone whose harbour never knew of it: a Season Pass bought during the season now running
        /// opens its premium track again. A pass from a season that has closed opens nothing. Returns how many came back.</summary>
        public int RestoreSeasonPass(IEnumerable<StoreReceipt> receipts)
        {
            if (receipts == null) return 0;
            RollSeason();
            if (State.seasonPremiumIndex == SeasonIndex) return 0;
            foreach (var r in receipts)
            {
                var p = Product(r.Product);
                if (p == null || !p.Season || r.At <= 0 || SeasonAt(r.At) != SeasonIndex) continue;
                if (!string.IsNullOrEmpty(r.Transaction) && !State.transactions.Contains(r.Transaction)) State.transactions.Add(r.Transaction);
                State.seasonPremiumIndex = SeasonIndex;
                Changed?.Invoke();
                return 1;
            }
            return 0;
        }

        // ---- what gems buy ----

        public sealed class WarpDef { public string Name; public double Hours; public int Gems; }
        /// <summary>Time warps: the harbour's idle earnings for that long, at once.</summary>
        public static readonly WarpDef[] Warps =
        {
            new WarpDef { Name = "Fair Wind", Hours = 1, Gems = 40 },
            new WarpDef { Name = "Spring Tide", Hours = 4, Gems = 120 },
            new WarpDef { Name = "A Full Day's Catch", Hours = 24, Gems = 500 },
        };

        /// <summary>Warps a day. Bought back to back they compound (warp, buy docks, earn faster, warp again), so the
        /// first water could be left behind in minutes: they open in the second and are rationed.</summary>
        public const int WarpsPerDay = 3;
        public int WarpsLeft { get { return Today > State.warpDay ? WarpsPerDay : Math.Max(0, WarpsPerDay - State.warpCount); } }

        /// <summary>The steady pace without the Tide Boost (the boost is for playing, as with away earnings).</summary>
        public double WarpCash(WarpDef w) { return IdleRate(H) / (Boosted ? BoostMult : 1) * w.Hours * 3600; }

        /// <summary>Why a warp can't be bought now (gems aside), or null.</summary>
        public string WarpBlocked(WarpDef w)
        {
            if (!Unlocked("warps")) return "Opens at Alder River";
            if (WarpsLeft <= 0) return "No more today: " + WarpsPerDay + " a day";
            if (WarpCash(w) <= 0) return "Hire skippers for every stage first";
            return null;
        }

        public bool BuyWarp(int index)
        {
            if (index < 0 || index >= Warps.Length) return false;
            var w = Warps[index];
            double cash = WarpCash(w);
            if (State.gems < w.Gems || WarpBlocked(w) != null) return false;
            State.gems -= w.Gems;
            if (Today > State.warpDay) { State.warpDay = Today; State.warpCount = 0; }
            State.warpCount++;
            Pay(H, cash);
            Touch();
            return true;
        }
    }
}
