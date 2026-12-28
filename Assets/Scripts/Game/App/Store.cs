using System;
using System.Collections.Generic;
using System.Linq;
using ReelEmpire.Core;
using UnityEngine;

namespace ReelEmpire.Game
{
    public enum PurchaseOutcome { Paid, Cancelled, Failed }

    /// <summary>The real-money store as the game sees it.</summary>
    public interface IStore
    {
        /// <summary>Purchases can be made (in a release build: the App Store answered with the products).</summary>
        bool Ready { get; }
        /// <summary>The App Store's own price text ("$4.99", "4,99 €"), or null until it is known.</summary>
        string Price(string productId);
        /// <summary>Calls back with the outcome and the transaction id (Paid) or a message for the player.</summary>
        void Purchase(string productId, Action<PurchaseOutcome, string> done);
        /// <summary>Brings back the account's one-time purchases; calls back with how many were added, or -1 if it failed.</summary>
        void Restore(Action<int> done);
        /// <summary>The account's transactions, for <see cref="Sim.ReconcilePurchases"/> (null if they can't be read now).</summary>
        void Receipts(Action<List<StoreReceipt>> done);
        /// <summary>The transactions the store's list held for a product when it was last read (null: not read yet).</summary>
        List<string> Known(string productId);
        /// <summary>Ties purchases to the signed-in account (Sign in with Apple user id), or null to go anonymous.</summary>
        void Identify(string appUserId);
    }

    /// <summary>
    /// Buying things. On an iPhone or iPad (development builds too) purchases go through the App Store by way of
    /// RevenueCat, on Android through Google Play (docs/ANDROID.md) (the package defines REELEMPIRE_REVENUECAT; see docs/STORE.md; TestFlight uses the sandbox). In the
    /// Editor a test store grants at once so the shop can be tried; a device without a working store sells nothing,
    /// never gives for free.
    /// Every grant goes through <see cref="Sim.Grant"/>, once per App Store transaction, and a purchase is noted
    /// before it starts so one cut short by a crash is paid out at the next launch.
    /// </summary>
    public static class Store
    {
        static IStore _store;
        public static IStore Current
        {
            get
            {
                if (_store != null) return _store;
#if REELEMPIRE_REVENUECAT
                _store = RevenueCatStore.Configured && !Application.isEditor ? RevenueCatStore.Create() : (IStore)new TestStore();
#else
                _store = new TestStore();
#endif
                return _store;
            }
        }

        /// <summary>Call once the save is loaded: starts the store, so prices load and anything owed is delivered.</summary>
        public static void Start()
        {
            var s = Current;
            // Every launch, signed in or not: a log-out still owed when the game last closed is carried out now.
            s.Identify(Account());
            AppleAccount.Changed -= OnAccount; AppleAccount.Changed += OnAccount;
            GoogleAccount.Changed -= OnAccount; GoogleAccount.Changed += OnAccount;
        }

        /// <summary>The signed-in account purchases are kept under, Google's or Apple's on either platform (one at a
        /// time); null for none.</summary>
        static string Account()
        {
            if (GoogleAccount.SignedIn) return GoogleAccount.StoreUser;
            return AppleAccount.SignedIn ? AppleAccount.UserId : null;
        }

        static void OnAccount() { Current.Identify(Account()); }

        /// <summary>The test store is in use (the Editor): purchases are pretend.</summary>
        public static bool Testing { get { return Current is TestStore; } }

        /// <summary>The store the player buys from, for messages: Google Play on Android, else the App Store.</summary>
        public static string StoreName { get { return Application.platform == RuntimePlatform.Android ? "Google Play" : "the App Store"; } }
        public static bool Available { get { return Current.Ready; } }

        /// <summary>The store's price in the player's own currency; until it has loaded, "..." (the fallback US
        /// price only in the test store, where nothing is charged).</summary>
        public static string Price(ProductDef p) { var s = Current.Price(p.Id); return !string.IsNullOrEmpty(s) ? s : Testing ? p.FallbackPrice : "..."; }

        static string _buying;          // the attempt under way, or null
        static float _buyingSince;
        /// <summary>A purchase the store never answers stops holding the shop after this long. The attempt stays noted,
        /// so a receipt that turns up later is still paid out (<see cref="Reconcile"/>).</summary>
        const float BuyTimeout = 120;

        public static void Buy(ProductDef p, Action<bool, string> done)
        {
            if (!Available) { Telemetry.Log("Purchase.failed", ("Purchase.product", p.Id), ("Purchase.reason", "storeUnavailable")); done(false, "The shop can't reach " + StoreName + " right now. Check your connection and try again."); return; }
            if (_buying != null && Time.realtimeSinceStartup - _buyingSince < BuyTimeout) { done(false, "A purchase is already under way"); return; }
            if (_buying != null) Reconcile();      // the last one never answered: look for its receipt
            var sim = GameRoot.Sim;
            string no = sim.BuyRefused(p.Id);
            if (no != null) { done(false, no); return; }
            string attempt = sim.BeginPurchase(p.Id, Current.Known(p.Id));
            if (!GameRoot.Instance.Stow())
            {
                // The attempt isn't on disk, so a charge followed by a crash could never be made good: stop before the till.
                sim.EndAttempt(attempt);      // the till never opened: nothing may later be matched to it
                Telemetry.Log("Purchase.failed", ("Purchase.product", p.Id), ("Purchase.reason", "notSaved"));
                done(false, "The game couldn't save just now, so nothing was bought. Free up some storage and try again.");
                return;
            }
            _buying = attempt; _buyingSince = Time.realtimeSinceStartup;
            Telemetry.Log("Purchase.started", ("Purchase.product", p.Id));
            Current.Purchase(p.Id, (outcome, txOrMessage) =>
            {
                if (_buying == attempt) _buying = null;      // a late answer to an attempt given up on leaves the next one alone
                bool ok = false; string msg;
                switch (outcome)
                {
                    case PurchaseOutcome.Paid:
                        ok = GameRoot.Sim.GrantAnswered(p.Id, txOrMessage, attempt);
                        msg = ok ? p.Name + (Testing ? " added (test purchase)" : " added. Thank you!") : "Already delivered";
                        Telemetry.Log("Purchase.completed", ("Purchase.product", p.Id), ("Purchase.granted", ok ? "true" : "false"));
                        break;
                    case PurchaseOutcome.Cancelled:
                        GameRoot.Sim.EndAttempt(attempt);
                        msg = txOrMessage;
                        Telemetry.Log("Purchase.cancelled", ("Purchase.product", p.Id));
                        break;
                    default:        // the App Store may still have charged (a dropped connection, Ask to Buy): keep watching
                        msg = txOrMessage;
                        Telemetry.Log("Purchase.failed", ("Purchase.product", p.Id), ("Purchase.reason", string.IsNullOrEmpty(txOrMessage) ? "unknown" : Telemetry.Tidy(txOrMessage, 80)));
                        Reconcile();
                        break;
                }
                GameRoot.Instance.Save();
                done(ok, msg);
            });
        }

        public static void Restore(Action<string> done)
        {
            Telemetry.Log("Purchase.restorePressed");
            Current.Restore(n =>
            {
                Telemetry.Log("Purchase.restored", ("Purchase.count", n.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Purchase.reached", n >= 0 ? "true" : "false"));
                if (n > 0) GameRoot.Instance.Save();
                done(n < 0 ? "Couldn't reach " + StoreName + ". Try again in a moment." : n == 0 ? "Nothing to restore: one-time purchases you own are already here" : n == 1 ? "1 purchase restored" : n + " purchases restored");
            });
        }

        /// <summary>Delivers purchases this device started that never got their reward.</summary>
        public static void Reconcile()
        {
            if (GameRoot.Sim == null || !GameRoot.Sim.HasPendingPurchases) return;
            Current.Receipts(Deliver);
        }

        public static void Deliver(List<StoreReceipt> receipts)
        {
            var sim = GameRoot.Sim;
            if (sim == null || !sim.HasPendingPurchases || receipts == null) return;
            var got = sim.ReconcilePurchases(receipts);
            GameRoot.Instance.Save();
            if (got.Count > 0) Telemetry.Log("Purchase.reconciled", ("Purchase.count", got.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (got.Count > 0 && Hud.Instance != null) Hud.Instance.Toast("Your purchase arrived: " + string.Join(", ", got));
        }
    }

    /// <summary>Pretend purchases for the Editor and development builds. A release build never uses it to give anything.</summary>
    public sealed class TestStore : IStore
    {
        static bool Allowed { get { return Application.isEditor || Debug.isDebugBuild; } }
        public bool Ready { get { return Allowed; } }
        public string Price(string productId) { return null; }

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            if (!Allowed) { done(PurchaseOutcome.Cancelled, "The shop isn't open yet"); return; }
            done(PurchaseOutcome.Paid, "dev-" + Guid.NewGuid().ToString("N"));
        }

        public void Restore(Action<int> done) { done(0); }
        public void Receipts(Action<List<StoreReceipt>> done) { done(new List<StoreReceipt>()); }
        public List<string> Known(string productId) { return new List<string>(); }
        public void Identify(string appUserId) { }
    }

#if REELEMPIRE_REVENUECAT
    /// <summary>
    /// App Store purchases through RevenueCat. The product ids are <see cref="Sim.Products"/>; the game buys and
    /// restores by product id, so RevenueCat needs no entitlements or offerings.
    /// </summary>
    public sealed class RevenueCatStore : IStore
    {
        /// <summary>RevenueCat, project ReelEmpire, API keys: the Apple App Store (appl_...) and Google Play (goog_...)
        /// public SDK keys. Public by design (made to ship in the app).</summary>
        public const string AppleKey = "appl_xgyfoNiRryLtwIMorPomnMVRwDD", GoogleKey = "goog_RPsmaXdSjNnbbxrlYYOCFLdkpkd";
#if UNITY_ANDROID
        public const string ApiKey = GoogleKey;
#else
        public const string ApiKey = AppleKey;
#endif
        public static bool Configured { get { return (ApiKey.StartsWith("appl_") || ApiKey.StartsWith("goog_")) && !ApiKey.Contains("REPLACE"); } }

        Purchases _purchases;
        bool _booted;                               // Purchases configures itself in its Start(); calls before that fail
        string _pendingUser; bool _hasPendingUser;  // Identify() before boot
        float _pricesAskedAt = -999;
        readonly Dictionary<string, string> _prices = new Dictionary<string, string>();
        bool _loaded;

        /// <summary>Asks again for the products while they haven't arrived (the first try can be offline).</summary>
        public bool Ready { get { if (!_loaded && _booted && Time.realtimeSinceStartup - _pricesAskedAt > 15) LoadPrices(); return _loaded; } }

        sealed class Boot : MonoBehaviour
        {
            public RevenueCatStore Store;
            System.Collections.IEnumerator Start()
            {
                yield return null;
                Store._booted = true;
                if (Store._hasPendingUser) Store.Identify(Store._pendingUser);
                Store.Receipts(list => ReelEmpire.Game.Store.Deliver(list));      // reads the list at once: Known needs it, and so does anything owed
                Store.LoadPrices();
            }
        }

        /// <summary>Transactions the App Store delivers again at launch (after a crash mid-purchase) arrive here.</summary>
        sealed class Listener : Purchases.UpdatedCustomerInfoListener
        {
            public override void CustomerInfoReceived(Purchases.CustomerInfo info)
            {
                Listed = ToReceipts(info) ?? Listed;
                if (Switching) return;      // mid-switch it may still be the outgoing account's; the switch delivers
                if (GameRoot.Sim != null && GameRoot.Sim.HasPendingPurchases) ReelEmpire.Game.Store.Deliver(ToReceipts(info));
            }
        }

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        static List<StoreReceipt> ToReceipts(Purchases.CustomerInfo info)
        {
            if (info == null || info.NonSubscriptionTransactions == null) return null;
            return info.NonSubscriptionTransactions.Where(t => t != null)
                .Select(t => new StoreReceipt(t.ProductIdentifier, t.TransactionIdentifier, (t.PurchaseDate.ToUniversalTime() - Epoch).TotalSeconds)).ToList();
        }

        static List<StoreReceipt> Listed;      // the store's list as last read
        public List<string> Known(string productId) { return Listed == null ? null : Listed.Where(r => r.Product == productId).Select(r => r.Transaction).ToList(); }

        static string[] Ids { get { return Sim.Products.Select(p => p.Id).ToArray(); } }

        public static RevenueCatStore Create()
        {
            var s = new RevenueCatStore();
            var go = new GameObject("RevenueCat");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.SetActive(false);
            s._purchases = go.AddComponent<Purchases>();
            s._purchases.revenueCatAPIKeyApple = AppleKey;
            s._purchases.revenueCatAPIKeyGoogle = GoogleKey;   // the SDK picks the key for the platform it runs on
            s._purchases.useRuntimeSetup = false;
            s._purchases.productIdentifiers = Ids;
            s._purchases.listener = go.AddComponent<Listener>();
            go.AddComponent<Boot>().Store = s;      // prices load one frame after Purchases.Start has configured the SDK
            go.SetActive(true);
            return s;
        }

        void LoadPrices()
        {
            _pricesAskedAt = Time.realtimeSinceStartup;
            _purchases.GetProducts(Ids, (products, error) =>
            {
                if (error != null) { Debug.LogWarning("[RevenueCat] products: " + error.Message); return; }
                foreach (var p in products) _prices[p.Identifier] = p.PriceString;
                _loaded = products.Count > 0;
            }, "inapp");
        }

        public string Price(string productId) { string p; return _prices.TryGetValue(productId, out p) ? p : null; }

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            if (!_booted) { done(PurchaseOutcome.Cancelled, "The shop is still loading. Try again in a moment."); return; }
            var before = Known(productId);
            _purchases.PurchaseProduct(productId, result =>
            {
                if (result.UserCancelled) { done(PurchaseOutcome.Cancelled, "Purchase cancelled"); return; }
                if (result.Error != null) { done(PurchaseOutcome.Failed, result.Error.Message); return; }
                // RevenueCat keeps one answer slot: a late answer to an earlier purchase can land here. The list settles that one.
                if (!string.IsNullOrEmpty(result.ProductIdentifier) && result.ProductIdentifier != productId) { ReelEmpire.Game.Store.Deliver(ToReceipts(result.CustomerInfo)); done(PurchaseOutcome.Failed, "Still waiting for the store"); return; }
                // The list's id first: it is the one every later look at the list will show. The till has its own, and one payment
                // under two ids was paid out twice.
                var r = ToReceipts(result.CustomerInfo); Listed = r ?? Listed;
                string id = r == null ? null : r.Where(x => x.Product == productId).OrderByDescending(x => x.At).Select(x => x.Transaction).FirstOrDefault();
                var tx = result.StoreTransaction;
                bool stale = string.IsNullOrEmpty(id) || (before != null ? before.Contains(id) : GameRoot.Sim.State.transactions.Contains(id) && !GameRoot.Sim.State.paid.Exists(x => x.transaction == id && GameRoot.Sim.RealNow() - x.at < 600));
                if (stale && tx != null && !string.IsNullOrEmpty(tx.TransactionIdentifier)) id = tx.TransactionIdentifier;      // the list hasn't caught up
                if (string.IsNullOrEmpty(id)) id = "rc-" + Guid.NewGuid().ToString("N");
                done(PurchaseOutcome.Paid, id);
            }, "inapp");
        }

        public void Receipts(Action<List<StoreReceipt>> done)
        {
            if (!_booted || Switching) { done(null); return; }
            int era = _era;
            _purchases.GetCustomerInfo((info, error) =>
            {
                if (error != null) { Debug.LogWarning("[RevenueCat] customer info: " + error.Message); done(null); return; }
                if (era != _era || Switching) { done(null); return; }     // the account changed while RevenueCat answered
                done(ToReceipts(info));
            });
        }

        // RevenueCat keeps one answer slot per call: one switch at a time, and the newest wish is carried out after it.
        string _wanted; bool _switching;
        int _era;                   // moves on with every change of account: answers asked for before it are dropped
        static bool Switching;      // _switching, for the listener

        public void Identify(string appUserId)
        {
            if (!_booted) { _pendingUser = appUserId; _hasPendingUser = true; return; }
            _hasPendingUser = false;
            _wanted = appUserId;
            _era++;
            if (_switching) return;
            _switching = Switching = true;
            Action after = () => { _switching = Switching = false; if (_wanted != appUserId) Identify(_wanted); };
            if (!string.IsNullOrEmpty(appUserId))
                _purchases.LogIn(appUserId, (info, created, error) =>
                {
                    bool stale = _wanted != appUserId;     // signed out, switched or deleted while RevenueCat answered
                    after();
                    if (error != null) { Debug.LogWarning("[RevenueCat] log in: " + error.Message); return; }
                    if (stale) return;
                    // Receipts first: a pack bought here and still owed is paid in full before ownership comes back.
                    ReelEmpire.Game.Store.Deliver(ToReceipts(info));
                    if (GameRoot.Sim != null && GameRoot.Sim.RestoreOwned(info.AllPurchasedProductIdentifiers) > 0) GameRoot.Instance.Save();   // one-time purchases follow the account
                });
            else
            {
                // Logging out an anonymous user is an error in RevenueCat: only leave a named one (the current user,
                // not the original id, which stays anonymous after aliasing).
                if (_purchases.IsAnonymous()) { after(); return; }
                _purchases.LogOut((info, error) => { after(); if (error != null) Debug.LogWarning("[RevenueCat] log out: " + error.Message); });
            }
        }

        public void Restore(Action<int> done)
        {
            if (!_booted || Switching) { done(-1); return; }
            int era = _era;
            _purchases.RestorePurchases((info, error) =>
            {
                if (error != null) { Debug.LogWarning("[RevenueCat] restore: " + error.Message); done(-1); return; }
                if (era != _era || Switching || GameRoot.Sim == null) { done(-1); return; }   // signed out, switched or deleted meanwhile
                var receipts = ToReceipts(info);
                ReelEmpire.Game.Store.Deliver(receipts);      // purchases still owed are paid before ownership is restored
                done(GameRoot.Sim.RestoreOwned(info.AllPurchasedProductIdentifiers) + GameRoot.Sim.RestoreSeasonPass(receipts));
            });
        }
    }
#endif
}
