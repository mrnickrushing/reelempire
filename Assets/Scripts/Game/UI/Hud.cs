using System;
using System.Collections.Generic;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The interface, in cut paper and stickers: the cash and gem pills in the top corners, the harbour's name on a
    /// ribbon between them, the guide card on the left, the chain as four round badges along the bottom (the weakest
    /// one turns coral and wobbles), signs floating over each stage, and the upgrade sheet rising from the bottom.
    /// </summary>
    public sealed partial class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }
        Sim S { get { return GameRoot.Sim; } }
        HarbourState H { get { return S.H; } }

        RectTransform _root, _signs, _fx, _modal, _chain, _slowFlag;
        Text _cash, _rate, _gems, _harbourName, _conditions;
        readonly Text[] _chainRate = new Text[4];
        readonly Image[] _chainBox = new Image[4];
        double _shownCash;
        Image _boostImg; Text _boostText; RectTransform _boostRoot;

        static string Minutes(double seconds) { return (seconds / 60).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " minutes"; }

        /// <summary>The Tide Boost: five minutes of double income for a short ad, if the player wants one.</summary>
        void UseBoost()
        {
            if (S.AdOffered(AdReward.Boost) && Ads.Ready)
            {
                Ads.Offered(AdReward.Boost);
                Confirm("TIDE BOOST", "Watch a short ad for " + Minutes(S.BoostHour) + " of double income while you play?" + (S.Boosted ? " It adds to the boost already running." : "") + "\n\n(" + S.AdsLeft + " ads left today)", "WATCH", Ui.Green, () =>
                    Ads.Show(AdReward.Boost, ok =>
                    {
                        if (ok && S.BoostByAd()) { Sfx.Play("star", 0.7f); Haptics.Success(); Toast("Tide Boost! Double income for " + Minutes(S.BoostHour)); GameRoot.Instance.Save(); }
                        else if (!ok) Toast("The ad wasn't finished, so there's no boost.");
                    }), "NOT NOW");
            }
            else
            {
                if (S.AdsLeft <= 0) Ads.Missing(AdReward.Boost, "dailyLimit");
                else if (S.AdOffered(AdReward.Boost)) Ads.Missing(AdReward.Boost, "notLoaded");
                Sfx.Play("error", 0.5f);
                Toast(S.AdsLeft <= 0 ? "That's all the ads for today: the Tide Boost is back tomorrow"
                    : !S.AdOffered(AdReward.Boost) ? "The boost is full: " + Minutes(Sim.BoostCap) + " at most"
                    : "No ad is ready just now. Try again in a moment.");
            }
        }

        public static Hud Create()
        {
            var canvas = Ui.Canvas("HUD", null);
            var hud = canvas.gameObject.AddComponent<Hud>();
            Instance = hud;
            hud.Build(canvas);
            return hud;
        }

        void Build(RectTransform canvas)
        {
            var pad = Ui.Img("Pad", canvas, new Color(0, 0, 0, 0)); pad.raycastTarget = true; pad.rectTransform.Fill();
            pad.gameObject.AddComponent<DragPad>();
            _signs = Ui.Rect("Signs", canvas); _signs.Fill();
            _fx = Ui.Rect("Fx", canvas); _fx.Fill();
            _root = Ui.Rect("Safe", canvas); _root.Fill(); _root.gameObject.AddComponent<SafeArea>();

            // Cash: a paper pill with the coin sitting on its left end, and the pace on a green tab hanging below.
            var tab = Ui.ArtImg("Pace", _root, "tag", Ui.Green, 30);
            tab.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, -98), new Vector2(250, 62));
            _rate = Ui.Label("Rate", tab.transform, "", 30, Color.white); _rate.rectTransform.Fill(); _rate.rectTransform.offsetMin = new Vector2(0, 4); _rate.Stroke(2f);
            var money = Ui.ArtImg("Money", _root, "pill", Color.white, 62, 1.5f);
            money.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, -18), new Vector2(360, 92));
            _cash = Ui.Label("Cash", money.transform, "0", 54, Ui.Ink, TextAnchor.MiddleCenter); _cash.rectTransform.Fill(); _cash.rectTransform.offsetMin = new Vector2(62, 8); _cash.rectTransform.offsetMax = new Vector2(-18, 0);
            _cash.resizeTextForBestFit = true; _cash.resizeTextMinSize = 30; _cash.resizeTextMaxSize = 54;
            _cashPill = money.rectTransform;
            var coin = Ui.ArtImg("Coin", _root, "coin", Color.white, 0); coin.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -8), new Vector2(112, 116));

            // Gems.
            var gems = Ui.ArtImg("Gems", _root, "pill", Color.white, 62, 1.5f);
            gems.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -18), new Vector2(230, 92));
            _gemsPill = gems.gameObject;
            _gems = Ui.Label("N", gems.transform, "0", 50, Ui.Ink, TextAnchor.MiddleCenter); _gems.rectTransform.Fill(); _gems.rectTransform.offsetMin = new Vector2(60, 8); _gems.rectTransform.offsetMax = new Vector2(-16, 0);
            var gem = Ui.ArtImg("Gem", _root, "gem", Color.white, 0); _gemIcon = gem.gameObject; gem.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-190, -10), new Vector2(96, 100));

            // The Tide Boost: a round button under the gems; WATCH, or the time left.
            _boostRoot = Ui.Rect("BoostRoot", _root); _boostRoot.Fill();
            var boost = Ui.Button("Boost", _boostRoot, null, new Color(0, 0, 0, 0), UseBoost, 30);
            var brt = (RectTransform)boost.transform; brt.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -122), new Vector2(112, 120));
            _boostImg = boost.GetComponent<Image>(); _boostImg.sprite = Ui.Art("badge"); _boostImg.type = Image.Type.Simple; _boostImg.color = Ui.Blue;
            var bx = Ui.Label("X", brt, "x2", 46, Color.white); bx.rectTransform.Fill(); bx.rectTransform.offsetMin = new Vector2(0, 12); bx.Stroke(2.5f);
            var btag = Ui.ArtImg("Tag", _boostRoot, "tag", Color.white, 30); btag.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-150, -150), new Vector2(190, 58));
            _boostText = Ui.Label("T", btag.transform, "", 26, Ui.Ink); _boostText.rectTransform.Fill(); _boostText.rectTransform.offsetMin = new Vector2(0, 4);

            // The harbour's name on a ribbon, the conditions on a tag under it.
            var cond = Ui.ArtImg("Cond", _root, "tag", Color.white, 30);
            cond.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(430, 58));
            _conditions = Ui.Label("Cond", cond.transform, "", 26, Ui.Ink, TextAnchor.MiddleCenter, false); _conditions.rectTransform.Fill(); _conditions.rectTransform.offsetMin = new Vector2(0, 4);
            _condTag = cond.gameObject;
            BuildDaily();
            var ribbon = Ui.Ribbon("Ribbon", _root, Ui.Coral);
            ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(580, 104));
            ribbon.raycastTarget = true; ribbon.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (S.Unlocked("harbours")) Open(Page.Harbours); else Toast("Open seven docks here and this is where you sail on to new water"); });
            _harbourName = Ui.Label("Name", ribbon.transform, "", 44, Color.white); _harbourName.rectTransform.Fill(); _harbourName.rectTransform.offsetMin = new Vector2(40, 22); _harbourName.rectTransform.offsetMax = new Vector2(-40, 0); _harbourName.Stroke(2.5f);

            // The chain along the bottom: boats, dock, hall, market, joined by arrows.
            _chain = Ui.Rect("Chain", _root); _chain.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(760, 180));
            string[] names = { "BOATS", "PORTERS", "HALL", "MARKET" };
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                if (i > 0)
                {
                    var arrow = Ui.ArtImg("Arrow", _chain, "up", Color.white, 0); arrow.rectTransform.Place(new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(i * 190 + 0, 104), new Vector2(40, 40));
                    arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
                    var ao = arrow.gameObject.AddComponent<Outline>(); ao.effectColor = Ui.Ink; ao.effectDistance = new Vector2(3, -3);
                }
                var box = Ui.Button("Stage" + i, _chain, null, new Color(0, 0, 0, 0), () => OpenSheet((Stage)k, k == 0 ? Mathf.Max(0, _sheetBerth) : 0), 30);
                var rt = (RectTransform)box.transform; rt.Place(new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(95 + i * 190, 44), new Vector2(120, 128));
                var img = box.GetComponent<Image>(); img.sprite = Ui.Art("badge"); img.type = Image.Type.Simple; img.color = Color.white;
                _chainBox[i] = img;
                _chainRate[i] = Ui.Label("R", box.transform, "", 30, Ui.Ink); _chainRate[i].rectTransform.Fill(); _chainRate[i].rectTransform.offsetMin = new Vector2(10, 14); _chainRate[i].rectTransform.offsetMax = new Vector2(-10, -4);
                _chainRate[i].resizeTextForBestFit = true; _chainRate[i].resizeTextMinSize = 16; _chainRate[i].resizeTextMaxSize = 30; _chainRate[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                var n = Ui.Label("N", _chain, names[i], 26, Color.white); n.rectTransform.Place(new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(95 + i * 190, 6), new Vector2(180, 34)); n.Stroke(2f);
            }

            // Which one to fix: a flag over the slowest part.
            var flag = Ui.ArtImg("Slow", _chain, "tag", Ui.Coral, 30); _slowFlag = flag.rectTransform; _slowFlag.Place(new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(95, 168), new Vector2(170, 44));
            var fl = Ui.Label("T", flag.transform, "TOO SLOW", 24, Color.white); fl.rectTransform.Fill(); fl.rectTransform.offsetMin = new Vector2(0, 4); fl.Stroke(2f);

            BuildSkills();
            BuildGuide(); BuildTask();
            BuildTarget();
            BuildNav();
            BuildSheet();
            _modal = Ui.Rect("Modal", _root); _modal.Fill();
            S.Changed += OnChanged; S.Mended += OnMended; S.Caught += OnCaught; S.Sold += OnSold; S.MilestoneReached += OnMilestone; S.BonusAppeared += OnBonus;
            _shownCash = H.cash;
            OnChanged();
            if (GameRoot.Instance.AwaySeconds > 0 || S.AwayOwed > 0) OfferAway();      // owed and not collected before the game closed: shown again
            BuildTutorial();
            OfferCloud();
        }

        void OnDestroy()
        {
            if (S == null) return;
            S.Changed -= OnChanged; S.Mended -= OnMended; S.Caught -= OnCaught; S.Sold -= OnSold; S.MilestoneReached -= OnMilestone; S.BonusAppeared -= OnBonus;
        }

        bool _dirty;
        void OnChanged() { _dirty = true; }

        void Update()
        {
            var s = S; if (s == null) return;
            // Android's back button (Escape on a keyboard; the Input System reports it as the escape key). Keep
            // androidPredictiveBackSupport at 0: with it on, Android 13+ closes the game before Unity sees back.
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame) Back();
            var h = H;
            // The counter rolls toward the real figure rather than jumping.
            _shownCash = Math.Abs(h.cash - _shownCash) < Math.Max(1, h.cash * 0.001) ? h.cash : _shownCash + (h.cash - _shownCash) * (1 - Math.Exp(-10 * Time.unscaledDeltaTime));
            _cash.text = Format.Money(_shownCash);
            double idle = s.IdleRate(h);
            _rate.text = idle > 0 ? "+" + Format.Money(idle) + "/s" : "TAP TO WORK";
            ((Image)_rate.transform.parent.GetComponent<Image>()).color = idle > 0 ? Ui.Green : Ui.Gold;
            _gems.text = s.State.gems.ToString("N0");
            _harbourName.text = s.Def.Name.ToUpperInvariant() + (h.renovations > 0 ? "  x" + Format.Money(Math.Pow(2, h.renovations)) : "");      // renovations: older saves only
            _conditions.text = ConditionsText(s);
            UpdateDaily(s);

            bool watch = s.AdOffered(AdReward.Boost) && Ads.Ready;
            _boostText.text = s.Boosted ? Format.Time(s.BoostLeft) : watch ? "WATCH AD" : "TIDE BOOST";
            _boostImg.color = s.Boosted ? Ui.Green : watch ? Ui.Blue : Ui.Off;
            _boostImg.rectTransform.localScale = Vector3.one * (watch && !s.Boosted ? 1 + 0.05f * Mathf.Sin(Time.unscaledTime * 5) : 1);

            double fleet = s.FleetRate(h, true), dock = s.DockRate(h), hall = s.HallRate(h), market = s.MarketRate(h);
            _chainRate[0].text = Format.Money(fleet) + "\n/s"; _chainRate[1].text = Format.Money(dock) + "\n/s";
            _chainRate[2].text = h.goods == 0 ? "fresh" : Format.Money(hall) + "\n/s"; _chainRate[3].text = Format.Money(market) + "\n/s";
            var neck = s.Bottleneck(h);
            for (int i = 0; i < 4; i++)
            {
                // Not until the guide has got as far as the chain: before that it would only pull the eye from the step in hand.
                // The boats count too: a fleet that can't keep the porters busy is what holds the harbour back.
                bool weak = s.State.goalIndex >= 7 && ((Stage)i == neck || i == 2 && h.goods > 0 && hall < s.Flow(h, true) * 0.98);
                _chainBox[i].color = weak ? Ui.Coral : Color.white;
                _chainRate[i].color = weak ? Color.white : Ui.Ink;
                _chainBox[i].rectTransform.localRotation = Quaternion.Euler(0, 0, weak ? Mathf.Sin(Time.unscaledTime * 9) * 5 : 0);
            }
            int slow = -1;
            for (int i = 0; i < 4; i++) if (_chainBox[i].color == Ui.Coral) { slow = i; break; }
            _slow = slow;
            if (_slowFlag.gameObject.activeSelf != slow >= 0) _slowFlag.gameObject.SetActive(slow >= 0);
            if (slow >= 0) _slowFlag.anchoredPosition = new Vector2(95 + slow * 190, 172 + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4)) * 6);
            // The sheet takes the bottom of the screen: the chain steps aside while it is up.
            _chain.anchoredPosition = new Vector2(0, Mathf.Lerp(14, -220, 1 - Mathf.Clamp01(_sheetY / SheetHide)));

            UpdateSigns();
            UpdateSkills();
            UpdateAngling();
            UpdateGuide();
            UpdateActive();
            UpdateTarget();
            UpdateSheet();
            UpdateFx();
            UpdateFlyers();
            UpdateBonus();
            UpdateRate();
            if (s.State.settledGems > 0 && _toast == null && !ModalOpen && !ScreenOpen && !AnglingOpen) Toast("Finished but not collected: +" + s.TakeSettled() + " gems");
            UpdateNav();
            UpdateTutorial();
            UpdateCalm();
            if (_dirty) { _dirty = false; RefreshSheet(); }
        }

        public static string WeatherName(Weather w) { return w == Weather.Clear ? "Clear" : w == Weather.Rain ? "Rain" : w == Weather.Fog ? "Fog" : "Storm"; }

        /// <summary>Where a point in the world is on the canvas (false: behind the camera).</summary>
        bool Project(Vector3 world, out Vector2 canvasPos)
        {
            var cam = CameraRig.Instance.Cam;
            var sp = cam.WorldToScreenPoint(world);
            canvasPos = Vector2.zero;
            if (sp.z <= 0) return false;
            var c = (RectTransform)transform;
            canvasPos = new Vector2(sp.x / Screen.width * c.rect.width, sp.y / Screen.height * c.rect.height);
            return true;
        }

        /// <summary>A tap on the open view: the nearest boat, hauler or truck does its work; a sign opens its sheet.</summary>
        public void TapWorld(Vector2 screen)
        {
            if (TrophyHall.Open) { TapHall(screen); return; }
            if (AnglingOpen) return;
            var view = HarbourView.Instance; if (view == null) return;
            var cam = CameraRig.Instance.Cam; var h = H;
            float best = (From(3) ? 95f : 260f) * Screen.height / 940f; best *= best;      // the first steps: anywhere near will do
            Action act = null;
            Action<Vector3, Action> consider = (world, a) =>
            {
                var sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0) return;
                float d = ((Vector2)sp - screen).sqrMagnitude;
                if (d < best) { best = d; act = a; }
            };
            for (int i = 0; i < h.berths.Count; i++) { int k = i; consider(view.BoatAt(i) - Vector3.up * 1.5f, () => TapBerth(k)); }
            foreach (var b in _tapBubbles) if (b.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(b, screen)) { int k = _tapBubbles.IndexOf(b); best = 0; act = k < h.berths.Count ? (Action)(() => TapBerth(k)) : k == h.berths.Count ? TapDock : (Action)TapMarket; break; }
            for (int i = 0; i < h.haulers.Count; i++) consider(view.HaulerAt(i) - Vector3.up * 1.2f, TapDock);
            for (int i = 0; i < h.trucks.Count; i++) consider(view.TruckAt(i) - Vector3.up * 1.6f, TapMarket);
            if (S.BonusAfloat) consider(view.BonusAt, TakeBonus);
            if (From(3)) consider(view.TrophyHallAt, () => OpenHall());
            if (act != null) act(); else CloseSheet();
        }

        void TapBerth(int berth)
        {
            Haptics.Light();
            if (H.berths[berth].skipper) { OpenSheet(Stage.Berth, berth); return; }
            if (S.TapBerth(berth)) Sfx.Play("dispatch", 0.5f); else if (From(3)) OpenSheet(Stage.Berth, berth);
        }
        void TapDock() { if (H.dockSkipper) { OpenSheet(Stage.Dock, 0); return; } if (S.TapDock()) Sfx.Play("dispatch", 0.5f, 1.2f); else if (From(3)) OpenSheet(Stage.Dock, 0); }
        void TapMarket() { if (H.marketSkipper) { OpenSheet(Stage.Market, 0); return; } if (S.TapMarket()) Sfx.Play("dispatch", 0.5f, 0.85f); else if (From(3)) OpenSheet(Stage.Market, 0); }

        // ---- cards over everything ----

        /// <summary>A card in the middle of the screen over a dimmed game. Returns the card to fill.</summary>
        RectTransform Card(float width, float height, string title)
        {
            // News still on screen steps aside for the card and comes back when it has gone.
            if (_toast != null) { if (_toastAge < 1.6f) _toastHeld = _toastText; Destroy(_toast.gameObject); _toast = null; }
            Ui.Clear(_modal);
            var dim = Ui.Img("Dim", _modal, new Color(0.05f, 0.15f, 0.25f, 0.6f)); dim.raycastTarget = true; dim.rectTransform.Fill();
            var card = Ui.ArtImg("Card", _modal, "panel", Color.white, 60);
            card.raycastTarget = true;
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            var ribbon = Ui.Ribbon("Ribbon", card.transform, Ui.Coral);
            ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(Mathf.Min(width + 40, 640), 116));
            var t = Ui.Label("Title", ribbon.transform, title, 50, Color.white); t.rectTransform.Fill(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Stroke(2.5f);
            Sfx.Play("open", 0.5f);
            return card.rectTransform;
        }

        void CloseCard() { Ui.Clear(_modal); }

        /// <summary>Back (Android's back button): shuts the topmost thing that has a way out, as its own ✕ / CLOSE /
        /// CANCEL / BACK button would: a card, a page, the paint preview, the trophy hall, fishing, the
        /// upgrade sheet. Cards with no way out (Marta's welcome, the away earnings) stay until they are answered.</summary>
        public void Back()
        {
            if (ModalOpen) { PressWayOut(_modal); return; }
            if (ScreenOpen) { if (!PressWayOut(_screenRoot)) CloseScreen(); return; }
            if (_tryBar != null) { PressWayOut(_tryBar); return; }
            if (TrophyHall.Open && _hallBar != null) { CloseHall(); return; }
            if (AnglingOpen) { CloseAngling(); return; }
            if (SheetOpen) { CloseSheet(); return; }
            if (Application.platform == RuntimePlatform.Android || Application.isEditor) AskHeadAshore();   // iOS apps never quit themselves
        }

        /// <summary>Back with nothing open on the harbour: ask before going, so a stray press doesn't drop the player
        /// out. Going sends the game behind the home screen (Android's own back would close it).</summary>
        void AskHeadAshore()
        {
            Confirm("HEAD ASHORE?", "The boats keep fishing while you're away, and the harbour is saved.", "LEAVE", Ui.Coral, () =>
            {
                GameRoot.Instance.Save();
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                        if (act.Call<bool>("moveTaskToBack", true)) return;
                }
                catch (Exception e) { Debug.LogWarning("ashore: " + e.Message); }
#endif
                Application.Quit();
            }, "STAY");
        }

        static readonly string[] WayOut = { "X", "Close", "No", "Later", "Back", "Ok", "OK" };

        /// <summary>Presses the first live ✕ / Close / No / Back button under <paramref name="root"/>.</summary>
        static bool PressWayOut(Transform root)
        {
            var buttons = root.GetComponentsInChildren<Button>();
            foreach (var wanted in WayOut)
                foreach (var b in buttons)
                    if (b.name == wanted && b.interactable && b.isActiveAndEnabled) { b.onClick.Invoke(); return true; }
            return false;
        }

        void OnMended(int berth) { Toast("The Boat Shed mended the " + Content.Berths[berth].Boat + " by itself"); }
        public bool ModalOpen { get { return _modal != null && _modal.childCount > 0; } }
        RectTransform _awayCard;      // the welcome-back card while it is up

        /// <summary>The welcome-back card: what the harbour made while the app was closed.</summary>
        public void OfferAway()
        {
            // The payout is fixed now and kept in the save until collected (Sim.NoteAway): closing the game with this
            // card open, or an autosave while it is up, loses nothing.
            double secs = GameRoot.Instance.AwaySeconds;
            GameRoot.Instance.ClearAway();
            int missed = S.WelcomeHome(secs);
            double got = S.NoteAway(secs);
            GameRoot.Instance.Save();
            if (got <= 0) { if (missed > 0) Toast("Welcome back! " + missed + " gems to get going again."); return; }
            long claim = S.AwayClaim; double span = S.AwayOwedSeconds;
            var card = Card(860, 600, missed > 0 ? "WE MISSED YOU!" : "WELCOME BACK"); _awayCard = card;
            var a = Ui.Label("A", card, "Your crews kept working for " + Format.Time(span) + (secs > S.AwayCap ? " (the docks were full after that)" : "") + (missed > 0 ? ".\nHere are " + missed + " gems to get going again." : ""), 30, Ui.Dim, TextAnchor.UpperCenter, false);
            a.rectTransform.Band(true, -90, 110, 60);
            var rays = Ui.ArtImg("Rays", card, "rays", new Color(1f, 0.77f, 0.2f, 0.5f), 0); rays.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220, 20), new Vector2(300, 300));
            var coin = Ui.ArtImg("Coin", card, "coin", Color.white, 0); coin.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220, 20), new Vector2(130, 134));
            var n = Ui.Label("N", card, Format.Money(got), 110, Ui.Ink, TextAnchor.MiddleLeft); n.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-130, 20), new Vector2(520, 130));
            string buys = S.Affords(S.H.cash + got);
            if (buys != null) { var af = Ui.Label("Af", card, buys, 30, new Color(0.12f, 0.62f, 0.29f)); af.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 178), new Vector2(780, 40)); }
            var b = Ui.Button("Collect", card, "COLLECT", Ui.Blue, () =>
            {
                if (S.ClaimAway(claim) <= 0) { CloseCard(); return; }
                _awayCard = null; CloseCard(); Sfx.Play("coin", 0.8f); CoinBurst(8); GameRoot.Instance.Save();
                Reminders.AskOnce();        // the first time the harbour has earned by itself is the moment a reminder makes sense
            }, 44);
            bool free = S.DoubleFree;
            bool byAd = !free && S.AdOffered(AdReward.Double) && Ads.Ready;       // only for an ad (or the Night Crew, paid for)
            ((RectTransform)b.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(free || byAd ? -205 : 0, 44), new Vector2(380, 124));
            if (!free && !byAd) return;
            if (byAd) Ads.Offered(AdReward.Double);
            var d = Ui.Button("Double", card, null, Ui.Green, () =>
            {
                if (byAd)
                {
                    Ads.Show(AdReward.Double, ok =>
                    {
                        if (!ok) { Toast("The ad wasn't finished: collect, or try again."); return; }
                        if (!S.ClaimAwayByAd(claim)) return;
                        _awayCard = null; CloseCard(); Sfx.Play("star", 0.9f); Haptics.Success(); CoinBurst(16); Toast("Doubled: +" + Format.Money(got * 2)); GameRoot.Instance.Save();
                        Reminders.AskOnce();
                    });
                    return;
                }
                if (!S.ClaimAwayDoubled(claim)) { Sfx.Play("error", 0.5f); Toast("Watch an ad to double"); return; }
                _awayCard = null; CloseCard(); Sfx.Play("star", 0.9f); Haptics.Success(); CoinBurst(16); Toast("Doubled: +" + Format.Money(got * 2)); GameRoot.Instance.Save();
                Reminders.AskOnce();
            }, 44);
            ((RectTransform)d.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(205, 44), new Vector2(380, 124));
            var dl = Ui.Label("L", d.transform, "DOUBLE IT", 42, Color.white, TextAnchor.UpperCenter); dl.rectTransform.Fill(); dl.rectTransform.offsetMax = new Vector2(0, -14); dl.Stroke(2.5f);
            var dc = Ui.Label("C", d.transform, free ? "NIGHT CREW" : "WATCH AN AD", 28, Color.white, TextAnchor.LowerCenter); dc.rectTransform.Fill(); dc.rectTransform.offsetMin = new Vector2(0, 26); dc.Stroke(2f);
        }

        // ---- coins flying to the counter ----

        sealed class Flyer { public RectTransform Rt; public Vector2 From, Mid, To; public float Age, Life, Delay; }
        readonly List<Flyer> _flyers = new List<Flyer>();
        float _cashPunch;
        RectTransform _cashPill;

        /// <summary>Coins arc from a point on the canvas (the market, by default) to the cash counter, which jumps as they land.</summary>
        void CoinBurst(int count, Vector2? from = null)
        {
            var c = (RectTransform)transform;
            Vector2 start = from ?? new Vector2(c.rect.width * 0.5f, c.rect.height * 0.5f);
            Vector2 to = new Vector2(80, c.rect.height - 70);
            for (int i = 0; i < count && _flyers.Count < 40; i++)
            {
                var img = Ui.ArtImg("Coin", _fx, "coin", Color.white, 0);
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.sizeDelta = new Vector2(54, 56); rt.anchoredPosition = start; rt.localScale = Vector3.zero;
                var spread = new Vector2(UnityEngine.Random.Range(-90f, 90f), UnityEngine.Random.Range(-60f, 90f));
                _flyers.Add(new Flyer { Rt = rt, From = start, Mid = start + spread + new Vector2(0, 120), To = to, Life = UnityEngine.Random.Range(0.55f, 0.8f), Delay = i * 0.035f });
            }
        }

        void UpdateFlyers()
        {
            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                var f = _flyers[i];
                if (f.Delay > 0) { f.Delay -= Time.unscaledDeltaTime; continue; }
                f.Age += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(f.Age / f.Life), e = t * t * (3 - 2 * t);
                f.Rt.anchoredPosition = Vector2.Lerp(Vector2.Lerp(f.From, f.Mid, e), Vector2.Lerp(f.Mid, f.To, e), e);
                f.Rt.localScale = Vector3.one * (t < 0.15f ? t / 0.15f : Mathf.Lerp(1, 0.6f, (t - 0.15f) / 0.85f));
                if (t >= 1) { Destroy(f.Rt.gameObject); _flyers.RemoveAt(i); _cashPunch = 1; }
            }
            if (_cashPill != null)
            {
                _cashPunch = Mathf.MoveTowards(_cashPunch, 0, Time.unscaledDeltaTime * 5);
                _cashPill.localScale = Vector3.one * (1 + 0.07f * _cashPunch);
            }
        }

        RectTransform _cloud;

        /// <summary>iCloud holds a newer save from another device: ask which one to keep (never replaced unasked).
        /// On Android the save is in Google Play Games, and may be this phone's own from before a reinstall.</summary>
        public void OfferCloud()
        {
            var cloud = GameRoot.Instance.PendingCloud; var meta = GameRoot.Instance.PendingMeta;
            if (cloud == null || _cloud != null) return;
            _cloud = Ui.Img("Cloud", _root, new Color(0.05f, 0.15f, 0.25f, 0.7f)).rectTransform;
            _cloud.Fill(); _cloud.GetComponent<Image>().raycastTarget = true;
            var box = Ui.ArtImg("Box", _cloud, "panel", Color.white, 60).rectTransform;
            box.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 640));
            bool play = PlayCloud.Supported;
            Ui.Label("T", box, play ? "CONTINUE FROM YOUR SAVED GAME?" : "CONTINUE FROM YOUR OTHER DEVICE?", 48, Ui.Ink).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(860, 80));
            int theirs = meta != null ? meta.Stars : new Sim(cloud).Stars;
            Ui.Label("B", box, (play ? "Your Google Play Games account has a saved game: <color=#1A6B8C>" : "iCloud has a newer save from another device: <color=#1A6B8C>") + theirs + (theirs == 1 ? " star" : " stars") + "</color>, saved " + Format.Time(Math.Max(0, SaveSystem.Now - cloud.savedAt)) + " ago.\n\n"
                + "This device has <color=#1A6B8C>" + S.Stars + (S.Stars == 1 ? " star" : " stars") + "</color>.\n\nThe one you don't pick is replaced.", 34, Ui.Ink, TextAnchor.UpperCenter, false)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(820, 330));
            Telemetry.Log("Cloud.offered", ("Cloud.stars", theirs.ToString()), ("Cloud.localStars", S.Stars.ToString()));
            var yes = Ui.Button("Yes", box, play ? "USE SAVED GAME" : "USE ICLOUD", Ui.Blue, () => { Telemetry.Log("Cloud.choice", ("Cloud.kept", "cloud")); Destroy(_cloud.gameObject); _cloud = null; GameRoot.Instance.ResolveCloud(true); }, 42);
            ((RectTransform)yes.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(215, 46), new Vector2(400, 116));
            var no = Ui.Button("No", box, "KEEP THIS ONE", Ui.Off, () => { Telemetry.Log("Cloud.choice", ("Cloud.kept", "local")); Destroy(_cloud.gameObject); _cloud = null; GameRoot.Instance.ResolveCloud(false); }, 42);
            ((RectTransform)no.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-215, 46), new Vector2(400, 116));
        }
    }
}
