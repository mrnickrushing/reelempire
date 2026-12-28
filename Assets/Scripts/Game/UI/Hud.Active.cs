using System;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// Active play on screen (Sim.Active): Marta's first errand (the card that hands over the rod, the strip that
    /// keeps it in mind, the order ticket when the fish is landed), the contract strip under the goal card with its
    /// timer and the shoal, the tag over the water while fishing on an errand, a charter or a contract, and the
    /// charter pages: where to go back to, and for which fish.
    /// </summary>
    public sealed partial class Hud
    {
        RectTransform _task; Image _taskTag, _taskBar; Text _taskTagText, _taskText, _taskTime; Button _taskButton; Text _taskButtonText;
        Text _angTag; Image _angTagBack;
        string _charterWater; CharterAim _charterAim;

        void BuildTask()
        {
            // The strip under the goal card: Marta's errand, or a contract under way.
            var plate = Ui.ArtImg("Task", _root, "plate", Color.white, 36); plate.raycastTarget = true;
            _task = plate.rectTransform; _task.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -362), new Vector2(410, 132));
            plate.gameObject.AddComponent<Button>().onClick.AddListener(TapTask);
            _taskTag = Ui.ArtImg("Tag", _task, "tag", Ui.Blue, 30); _taskTag.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(20, -4), new Vector2(170, 46));
            _taskTagText = Ui.Label("T", _taskTag.transform, "", 24, Color.white); _taskTagText.rectTransform.Fill(); _taskTagText.rectTransform.offsetMin = new Vector2(0, 4); _taskTagText.Stroke(2f);
            _taskTime = Ui.Label("Time", _task, "", 26, Ui.Dim, TextAnchor.UpperRight); _taskTime.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -10), new Vector2(200, 30));
            _taskText = Ui.Label("Text", _task, "", 24, Ui.Ink, TextAnchor.UpperLeft, false); _taskText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -36), new Vector2(370, 66));
            _taskText.resizeTextForBestFit = true; _taskText.resizeTextMinSize = 16; _taskText.resizeTextMaxSize = 24; _taskText.verticalOverflow = VerticalWrapMode.Truncate;
            var back = Ui.Img("BarBack", _task, Ui.Faint, true); back.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 18), new Vector2(366, 14));
            _taskBar = Ui.Img("Bar", back.transform, Ui.Blue, true); _taskBar.rectTransform.anchorMin = Vector2.zero; _taskBar.rectTransform.anchorMax = new Vector2(0, 1); _taskBar.rectTransform.offsetMin = _taskBar.rectTransform.offsetMax = Vector2.zero;
            _taskButton = Ui.Button("Do", _task, "", Ui.Green, TapTask, 28);
            ((RectTransform)_taskButton.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 12), new Vector2(150, 62));
            _taskButtonText = _taskButton.GetComponentInChildren<Text>();
            _task.gameObject.SetActive(false);
        }

        void TapTask()
        {
            var s = S;
            if (s.ErrandStage == 1) { OpenAngling(); return; }
            if (s.ErrandStage == 2) { ShowErrandDone(); return; }
            if (s.ContractDone) { ClaimContract(); return; }
            Open(Page.Today);
        }

        void ClaimContract()
        {
            string got = S.ClaimContract();
            if (got == null) return;
            Sfx.Play("claim", 0.9f); Haptics.Success(); CoinBurst(10, new Vector2(230, ((RectTransform)transform).rect.height - 420));
            Toast("Contract done: " + got.Substring(0, 1).ToLowerInvariant() + got.Substring(1));
            GameRoot.Instance.Save();
            if (_screen == Page.Today) ShowToday();
        }

        void UpdateActive()
        {
            var s = S;
            // Marta's errand: after the first sale, once nothing else is on screen.
            if (s.ErrandDue && s.State.tutorialStep != 0 && !ModalOpen && !ScreenOpen && !SheetOpen && !AnglingOpen && _toast == null && !s.GoalDone) ShowErrand();
            UpdateTask(s);
            UpdateAngTag(s);
        }

        void UpdateTask(Sim s)
        {
            if (_task == null) return;
            bool errand = s.ErrandStage == 1 || s.ErrandStage == 2;
            var c = s.Contract; bool contract = c != null && s.ContractOn;
            bool on = (errand || contract) && !ScreenOpen;
            if (_task.gameObject.activeSelf != on) _task.gameObject.SetActive(on);
            // The seasonal button sits where the strip ends: while the strip or the target card is up it steps across beside FISH.
            RectTransform xmas;
            if (_nav.TryGetValue("christmas", out xmas) && xmas != null) { RectTransform fish; bool rod = _nav.TryGetValue("angling", out fish) && fish != null && fish.gameObject.activeSelf; xmas.anchoredPosition = !on && !(_targetCard != null && _targetCard.gameObject.activeSelf) ? new Vector2(84, 370) : new Vector2(rod ? 214 : 84, 210); }      // NavButton lifts every button 34 for its label: left out here, XMAS sat on top of FISH
            if (!on) return;
            float t = Time.unscaledTime;
            bool button = errand || s.ContractDone;
            _taskText.rectTransform.sizeDelta = new Vector2(button ? 222 : 370, 66);
            if (errand)
            {
                var fish = s.ErrandFish; string name = fish != null ? fish.Name : "fish";
                _taskTagText.text = "ERRAND"; _taskTag.color = Ui.Coral; _taskTime.text = "";
                _taskText.text = s.ErrandStage == 1 ? "Marta wants a <color=#1A6B8C>" + name + "</color>, caught by hand." : "Deliver the " + name + " to Marta.";
                _taskBar.rectTransform.anchorMax = new Vector2(s.ErrandStage == 1 ? 0 : 1, 1); _taskBar.color = Ui.Coral;
                _taskButtonText.text = s.ErrandStage == 1 ? "FISH" : "DELIVER"; _taskButton.gameObject.SetActive(true);
                _taskButton.transform.localScale = Vector3.one * (1 + 0.05f * Mathf.Sin(t * 5));
                return;
            }
            bool done = s.ContractDone, shoal = s.ShoalIn;
            _taskTagText.text = done ? "DONE!" : shoal ? "SHOAL IN!" : "CONTRACT";
            _taskTag.color = done ? Ui.Green : shoal ? Ui.Green : Ui.Blue;
            _taskTag.rectTransform.localScale = Vector3.one * (shoal ? 1 + 0.06f * Mathf.Sin(t * 9) : 1);
            double comes = s.ShoalComesIn;
            _taskTime.text = done ? "" : shoal ? "" : comes > 0 ? "shoal in " + Clock(comes) : Clock(s.ContractLeft);
            _taskText.text = shoal ? "Set off a crew skill <color=#1A6B8C>now</color>: the shoal is in!" : s.ContractText(c);
            _taskBar.color = done ? Ui.Green : Ui.Blue;
            _taskBar.rectTransform.anchorMax = new Vector2((float)Math.Min(1, c.have / Math.Max(1, c.need)), 1);
            _taskButton.gameObject.SetActive(done);
            if (done) { _taskButtonText.text = "CLAIM"; _taskButton.transform.localScale = Vector3.one * (1 + 0.05f * Mathf.Sin(t * 5)); }
        }

        static string Clock(double seconds) { int s = (int)Math.Ceiling(seconds); return (s / 60) + ":" + (s % 60).ToString("00"); }

        // ---- Marta's errand ----

        void ShowErrand()
        {
            var s = S;
            var fish = s.StartErrand();
            var card = Card(1060, 640, "A CUSTOMER!");
            var p = Portrait(card, 200); p.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -86), p.rectTransform.sizeDelta);
            var t = Ui.Label("T", card, "That sale got noticed! My chowder stand wants a fresh <color=#1A6B8C>" + fish.Name + "</color>, and the boats won't do: it has to be <color=#1A6B8C>caught by hand</color>.\n\nHere's my old rod. Cast for the gold water, strike when the float dips, then do what the button says.", 29, Ui.Ink, TextAnchor.UpperLeft, false);
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(290, -88), new Vector2(720, 250));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 29;
            OrderTicket(card, fish, false, new Vector2(0, -98));
            var go = Ui.Button("Go", card, "TAKE THE ROD", Ui.Green, () => { CloseCard(); GameRoot.Instance.Save(); OpenAngling(); }, 40);
            ((RectTransform)go.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(150, 34), new Vector2(460, 112));
            var later = Ui.Button("Later", card, "LATER", Ui.Off, () => { CloseCard(); GameRoot.Instance.Save(); }, 30);
            ((RectTransform)later.transform).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 46), new Vector2(200, 86));
            Telemetry.Log("Errand.offered", ("Errand.species", fish.Id));
        }

        /// <summary>The chowder stand's order, written on a ticket: the fish, what it pays, and a tick once it's landed.</summary>
        void OrderTicket(RectTransform card, SpeciesDef fish, bool filled, Vector2 at)
        {
            var ticket = Ui.ArtImg("Ticket", card, "card", filled ? new Color(0.78f, 0.95f, 0.8f) : Ui.Card, 26);
            ticket.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, new Vector2(900, 128));
            var pic = Ui.Img("Fish", ticket.transform, Color.white); pic.sprite = SpeciesPicture(fish); pic.preserveAspect = true;
            pic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(170, 104));
            var who = Ui.Label("Who", ticket.transform, "ORDER  ·  " + Sim.ErrandCustomer.ToUpperInvariant(), 24, Ui.Dim, TextAnchor.UpperLeft);
            who.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(210, -14), new Vector2(560, 30));
            var what = Ui.Label("What", ticket.transform, "1 " + fish.Name + ", caught by hand", 32, Ui.Ink, TextAnchor.UpperLeft);
            what.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(210, -48), new Vector2(520, 42));
            var pays = Ui.Label("Pays", ticket.transform, "+" + Format.Money(S.ErrandCash) + "  +" + Sim.ErrandGems + " gems", 26, new Color(0.12f, 0.55f, 0.27f), TextAnchor.UpperLeft);
            pays.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(210, -88), new Vector2(520, 34));
            var box = Ui.ArtImg("Box", ticket.transform, "badge", filled ? Ui.Green : Ui.Off, 0);
            box.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(84, 88));
            if (filled) { var tick = Ui.Label("Tick", box.transform, "✓", 54, Color.white); tick.rectTransform.Fill(); tick.rectTransform.offsetMin = new Vector2(0, 8); tick.Stroke(2.5f); }
        }

        /// <summary>The fish is landed: the order is filled, and it's in the book.</summary>
        void ShowErrandDone()
        {
            var s = S; var fish = s.ErrandFish; if (fish == null) return;
            var e = s.Entry(fish.Id);
            var card = Card(1060, 640, "ORDER FILLED!");
            var p = Portrait(card, 180); p.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -90), p.rectTransform.sizeDelta);
            int caught = s.CaughtIn(s.H.id), all = Book.In(s.H.id).Count;
            var t = Ui.Label("T", card, "That's the one! " + (e != null ? e.best.ToString(e.best < 10 ? "0.0" : "0") + " kg, " : "") + "and it's in your <color=#1A6B8C>Species Book</color> now: " + caught + " of " + all + " at " + s.Def.Name + ".\n\nThe rod's yours. Tap <color=#1A6B8C>FISH</color> whenever you like: fish caught by hand are bigger and rarer.", 29, Ui.Ink, TextAnchor.UpperLeft, false);
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(270, -90), new Vector2(740, 230));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 29;
            OrderTicket(card, fish, true, new Vector2(0, -98));
            var go = Ui.Button("Deliver", card, "DELIVER", Ui.Green, () =>
            {
                double cash = S.DeliverErrand();
                CloseCard();
                if (AnglingOpen) CloseAngling();
                if (cash <= 0) return;
                Sfx.Play("coin", 0.9f); Sfx.Play("star", 0.8f); Haptics.Success(); CoinBurst(14);
                Toast("+" + Format.Money(cash) + "  +" + Sim.ErrandGems + " gems from Marta's Chowder Stand");
                Telemetry.Log("Errand.delivered", ("Errand.species", fish.Id));
                GameRoot.Instance.Save();
            }, 44);
            ((RectTransform)go.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(460, 112));
        }

        // ---- the tag over the water while fishing for a purpose ----

        void BuildAngTag(RectTransform root)
        {
            _angTagBack = Ui.ArtImg("Purpose", root, "tag", Ui.Coral, 30); _angTagBack.raycastTarget = false;
            _angTagBack.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(900, 64));
            _angTag = Ui.Label("T", _angTagBack.transform, "", 28, Color.white); _angTag.raycastTarget = false; _angTag.rectTransform.Fill(); _angTag.rectTransform.offsetMin = new Vector2(20, 5); _angTag.rectTransform.offsetMax = new Vector2(-20, 0); _angTag.Stroke(2f);
            _angTagBack.gameObject.SetActive(false);
        }

        void UpdateAngTag(Sim s)
        {
            if (_angTagBack == null || !AnglingOpen) return;
            string text = null; Color col = Ui.Coral;
            var ch = s.Charter; var c = s.Contract;
            if (s.ErrandStage == 1 && s.ErrandFish != null) text = "MARTA'S ERRAND: A " + s.ErrandFish.Name.ToUpperInvariant();
            else if (ch != null)
            {
                var sp = Book.Get(ch.species); var water = Content.Harbour(ch.water);
                text = "CHARTER  ·  " + water.Name.ToUpperInvariant() + "  ·  " + Clock(s.CharterLeft) + "  ·  " + (ch.got ? sp.Name.ToUpperInvariant() + " ✓" : AimWord((CharterAim)ch.aim) + sp.Name.ToUpperInvariant());
                col = ch.got ? Ui.Green : Ui.Grape;
            }
            else if (c != null && s.ContractOn && c.kind == (int)ContractKind.Hand) { text = "CONTRACT  ·  " + (int)c.have + " / " + (int)c.need + " BY HAND  ·  " + Clock(s.ContractLeft); col = s.ContractDone ? Ui.Green : Ui.Blue; }
            bool on = text != null;
            if (_angTagBack.gameObject.activeSelf != on) _angTagBack.gameObject.SetActive(on);
            if (on) { _angTag.text = text; _angTagBack.color = col; }
        }

        static string AimWord(CharterAim a) { return a == CharterAim.Record ? "A RECORD " : a == CharterAim.Trophy ? "A TROPHY " : "AFTER A "; }

        // ---- charters ----

        void ShowCharters()
        {
            var s = S;
            Frame("CHARTERS");
            float y = 0;
            int tickets = s.CharterTickets;
            y = Entry(y, Ui.Pic("charter"), Color.white, "Charter tickets: " + tickets,
                "Five minutes of hand fishing back in a water you've sailed from, after one fish: the skipper knows where it lies, and its fish bite at any hour. Contracts pay tickets; or go for " + Sim.CharterGems + " gems.", null, Ui.Off, null, null);
            var waters = s.CharterWaters();
            if (waters.Count == 0) y = Entry(y, Ui.Ic("lock"), Ui.Dim, "Sail on first", "Charters go back to the waters you've left. Sail on to Alder River and the lake is a charter away.", null, Ui.Off, null, "LATER");
            if (s.Charter != null)
            {
                var ch = s.Charter; var sp = Book.Get(ch.species);
                y = Entry(y, SpeciesPicture(sp), Color.white, "On a charter now: " + Content.Harbour(ch.water).Name, (ch.got ? "Landed the " + sp.Name + "! " : "After a " + sp.Name + ". ") + Format.Time(s.CharterLeft) + " left on the water.",
                    "FISH", Ui.Green, () => { CloseScreen(); OpenAngling(); }, null, true);
            }
            foreach (var d in waters)
            {
                var water = d;
                int missing = s.CharterTargets(d.Id, CharterAim.Missing).Count, records = s.CharterTargets(d.Id, CharterAim.Record).Count, trophies = s.CharterTargets(d.Id, CharterAim.Trophy).Count;
                y = Heading(y, d.Name.ToUpperInvariant() + "  ·  " + s.CaughtIn(d.Id) + " of " + Book.In(d.Id).Count + " in the book");
                y = Entry(y, Ui.Ic("target"), Ui.Ink, "A fish still missing", missing > 0 ? missing + " kinds from " + d.Name + " still aren't in your book." : "Every fish from here is in your book.",
                    missing > 0 ? "CHOOSE" : null, Ui.Blue, missing > 0 ? (Action)(() => PickCharter(water.Id, CharterAim.Missing)) : null, missing > 0 ? null : "DONE", missing > 0);
                y = Entry(y, Ui.Ic("medal"), Ui.Ink, "A personal record", records > 0 ? "Go after a heavier one of a kind you've landed: the skipper knows where the big ones lie." : "Land a fish here first.",
                    records > 0 ? "CHOOSE" : null, Ui.Blue, records > 0 ? (Action)(() => PickCharter(water.Id, CharterAim.Record)) : null, records > 0 ? null : "LATER");
                y = Entry(y, Ui.Ic("trophy"), Ui.Ink, "A trophy for the hall", trophies > 0 ? trophies + " rare fish from here aren't on your wall yet." : "Every rare fish from here is mounted.",
                    trophies > 0 ? "CHOOSE" : null, Ui.Blue, trophies > 0 ? (Action)(() => PickCharter(water.Id, CharterAim.Trophy)) : null, trophies > 0 ? null : "DONE");
            }
            EndList(-y);
        }

        void PickCharter(string water, CharterAim aim)
        {
            _charterWater = water; _charterAim = aim;
            var s = S; var d = Content.Harbour(water);
            Frame(aim == CharterAim.Missing ? "A MISSING FISH" : aim == CharterAim.Record ? "A RECORD" : "A TROPHY");
            float y = 0;
            y = Heading(y, "CHARTER TO " + d.Name.ToUpperInvariant() + ": choose the fish  ·  " + (s.CharterTickets > 0 ? s.CharterTickets + " ticket" + (s.CharterTickets > 1 ? "s" : "") : Sim.CharterGems + " gems"));
            foreach (var sp in s.CharterTargets(water, aim))
            {
                var fish = sp; var e = s.Entry(sp.Id);
                string blurb = RarityName(sp.Rarity) + "  ·  " + (aim == CharterAim.Record && e != null ? "your best " + e.best.ToString(e.best < 10 ? "0.0" : "0") + " kg of up to " + sp.MaxKg.ToString("0") + " kg" : aim == CharterAim.Trophy ? (e != null ? "in your book: land one and mount it" : "not in your book yet") : "bites " + Sim.BiteText(sp.When).ToLowerInvariant() + " (any hour on a charter)");
                bool ticket = s.CharterTickets > 0, can = s.Charter == null && (ticket || s.State.gems >= Sim.CharterGems);
                y = Entry(y, SpeciesPicture(sp), Color.white, e == null && aim == CharterAim.Missing ? sp.Name + "  <size=22><color=#5A6E82>(missing)</color></size>" : sp.Name, blurb,
                    s.Charter != null ? null : ticket ? "GO  ·  TICKET" : Sim.CharterGems + " GEMS", ticket ? Ui.Green : Ui.Grape,
                    can ? (Action)(() => { if (S.StartCharter(water, fish.Id, aim, !ticket)) { Sfx.Play("dispatch", 0.8f); Haptics.Medium(); Telemetry.Log("Charter.started", ("Charter.water", water), ("Charter.aim", aim.ToString())); GameRoot.Instance.Save(); CloseScreen(); OpenAngling(); } }) : null,
                    s.Charter != null ? "ON ONE" : null);
            }
            EndList(-y);
        }
    }
}
