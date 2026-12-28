using System;
using System.Collections.Generic;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The first run, in Marta's voice: a speech bubble by her portrait, beside what it is about, that says what the
    /// guide's current step is about (the hand points at it), until the third berth is open. It can be skipped, it
    /// keeps its place in <see cref="GameState.tutorialStep"/> (0 new, 1 under way, 2 done), and a save already past
    /// those steps never sees it.
    /// </summary>
    public sealed partial class Hud
    {
        static readonly Dictionary<string, string> Coach = new Dictionary<string, string>
        {
            { "cast", "I'm Marta. This jetty is yours now! <color=#1A6B8C>Tap the boat</color> to go fishing." },
            { "haul", "Fish on the quay! <color=#1A6B8C>Tap the porter</color> to carry the crate up to the hall." },
            { "sell", "Now <color=#1A6B8C>tap the truck</color>. It takes the fish to market, and that's money." },
            { "level5", "Tap the <color=#1A6B8C>number over the jetty</color>, then UPGRADE. Every level catches more." },
            { "skipper", "Tired of tapping? In the same panel, <color=#1A6B8C>hire a skipper</color> for the jetty. The first one's on me." },
            { "level10", "Keep going to <color=#1A6B8C>level 10</color>: the catch doubles. Milestones at 10, 25, 50 and 100 are worth chasing." },
            { "berth2", "Save up and tap <color=#1A6B8C>+ DOCK</color> out on the next pier. A new dock lands far more than the old one." },
            { "dock5", "The four circles at the bottom are your harbour: boats, porters, hall, market. The <color=#1A6B8C>red one is too slow</color>. Tap it and upgrade the porters." },
            { "dockskipper", "A <color=#1A6B8C>head porter</color> keeps them moving without a tap. Hire one in the porters' panel." },
            { "clean", "Cleaned fish sell for half as much again. Buy the <color=#1A6B8C>Cleaning Line</color> in the hall." },
            { "marketskipper", "One more: a <color=#1A6B8C>market manager</color> for the trucks. Then the harbour earns while you're away." },
            { "berth3", "You're running a real harbour now. Open the <color=#1A6B8C>third dock</color> and I'll leave you to it." },
        };
        const string LastCoached = "berth3";

        RectTransform _coach; bool _coachNew; Text _coachText; string _coachFor, _coachCounted;

        void BuildTutorial()
        {
            var st = S.State;
            int last = Sim.Goals.FindIndex(g => g.Id == LastCoached);
            if (st.tutorialStep < 2 && st.goalIndex > last) st.tutorialStep = 2;
            if (st.tutorialStep == 0)
            {
                st.tutorialStep = 1; Telemetry.Log("Tutorial.started");
                if (HarbourView.Instance != null) CameraRig.Instance.StartAt(Beside(HarbourView.Instance.BoatAt(0)));
            }
        }

        const float FaceUp = 0.02f;
        Image Portrait(Transform parent, float size)
        {
            var disc = Ui.ArtImg("Portrait", parent, "badge", Ui.Blue, 0); disc.rectTransform.sizeDelta = new Vector2(size, size * 1.06f);
            var mask = Ui.Img("Mask", disc.transform, Color.white); mask.sprite = Ui.Circle; mask.rectTransform.Fill(size * 0.09f); mask.rectTransform.offsetMin = new Vector2(size * 0.09f, size * 0.15f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var face = Ui.Img("Face", mask.transform, Color.white); face.sprite = Resources.Load<Sprite>("UI/Faces/marta"); face.preserveAspect = true;
            face.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, FaceUp * size), new Vector2(size * 1.9f, size * 1.9f));
            return disc;
        }

        GameObject _gemsPill, _gemIcon, _condTag; RectTransform _shopNav;

        /// <summary>The guide has got to this step (or Marta's lessons are over). Until then the screen keeps to what the step needs.</summary>
        bool From(int step) { return S.State.tutorialStep == 2 || S.State.goalIndex >= step || S.State.harbours.Count > 1; }

        /// <summary>The first steps have the harbour nearly to themselves: a boat, a porter, a truck. Half the players used to
        /// leave a first screen with a card over it, four badges, five signs and a shop, before they had caught a fish.</summary>
        void UpdateCalm()
        {
            void Show(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
            bool gems = From(4) || S.State.gems > 0 && From(3);
            Show(_gemsPill, gems); Show(_gemIcon, gems);
            Show(_condTag, From(5));
            Show(_chain.gameObject, From(5));
            Show(_shopNav.gameObject, From(6));
            if (!From(12) && CameraRig.Instance != null && !AnglingOpen && !TrophyHall.Open && _tryBar == null && HarbourView.Instance != null)
            {
                // Close to what the step is about; by the jetty while it is being built up; then the whole harbour.
                if (From(6)) CameraRig.Instance.Steer(null);
                else if (From(3)) CameraRig.Instance.Steer(Beside(HarbourView.Instance.BerthSign(0)) + new Vector3(2, 0, -9), 0.78f);
                else { if (_pointing) _steer = Beside(_pointAt); if (_steer.HasValue) CameraRig.Instance.Steer(_steer); }
            }
        }
        Vector3? _steer;
        /// <summary>The view's middle for something to tap: it stands left of the centre, Marta's words to the right of it.</summary>
        static Vector3 Beside(Vector3 at) { return at + new Vector3(9f, 0, -3f); }

        void ShowCoach(string text)
        {
            if (_coach == null)
            {
                _coach = Ui.Rect("Coach", _root); _coach.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 196), new Vector2(700, 170));      // bottom right: clear of the boats, the quay and the goal card
                var bubble = Ui.ArtImg("Bubble", _coach, "plate", Color.white, 36); bubble.rectTransform.Fill(); bubble.rectTransform.offsetMin = new Vector2(110, 0);
                _coachText = Ui.Label("T", bubble.transform, "", 29, Ui.Ink, TextAnchor.MiddleLeft, false); _coachText.rectTransform.Fill(); _coachText.rectTransform.offsetMin = new Vector2(66, 16); _coachText.rectTransform.offsetMax = new Vector2(-62, -8);
                var p = Portrait(_coach, 164); p.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), p.rectTransform.sizeDelta);
                var x = Ui.Button("X", bubble.transform, "✕", Ui.Off, () => { Telemetry.Log("Tutorial.skipped", ("Tutorial.at", _coachFor ?? "coach")); S.State.tutorialStep = 2; GameRoot.Instance.Save(); }, 24);
                ((RectTransform)x.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -6), new Vector2(54, 54));
            }
            _coachText.text = text; _coachNew = true;
            _coach.localScale = Vector3.one * 0.8f;      // pops in
            Sfx.Play("open", 0.35f);
        }

        void UpdateTutorial()
        {
            var st = S.State;
            bool on = st.tutorialStep == 1 && !ModalOpen && !ScreenOpen && !AnglingOpen;
            var g = S.Goal;
            if (st.tutorialStep == 1 && (g == null || !Coach.ContainsKey(g.Id)))
            {
                // Past the last coached step: a goodbye, and that is the tutorial done.
                st.tutorialStep = 2; on = false;
                Telemetry.Log("Tutorial.finished");
                if (!ModalOpen)
                {
                    var card = Card(880, 470, "YOU'VE GOT IT!");
                    var p = Portrait(card, 190); p.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 10), p.rectTransform.sizeDelta);
                    var t = Ui.Label("T", card, "Three docks, crews on every stage and money coming in by itself.\n\nThe GOAL card will always tell you what's next. Fair winds, skipper!", 32, Ui.Ink, TextAnchor.UpperLeft, false);
                    t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(266, -90), new Vector2(570, 230));
                    var ok = Ui.Button("Ok", card, "AYE AYE!", Ui.Green, CloseCard, 44); ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(100, 36), new Vector2(380, 110));
                    Sfx.Play("star", 0.8f);
                }
                GameRoot.Instance.Save();
            }
            if (on && g != null)
            {
                string line = S.GoalDone ? "Nicely done! <color=#1A6B8C>Tap CLAIM</color> on the goal card for your reward." : Coach[g.Id];
                string key = g.Id + (S.GoalDone ? "!" : "");
                if (_coachFor != key)
                {
                    _coachFor = key; ShowCoach(line);
                    if (!S.GoalDone && g.Id != _coachCounted) { _coachCounted = g.Id; Telemetry.Log("Tutorial.step", ("Tutorial.step", g.Id)); }
                }
            }
            if (_coach == null) return;
            if (_coach.gameObject.activeSelf != on) _coach.gameObject.SetActive(on);
            if (!on) { if (st.tutorialStep != 1) _coachFor = null; return; }
            _coach.localScale = Vector3.Lerp(_coach.localScale, Vector3.one, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime));
            // The upgrade sheet takes the bottom of the screen: step up out of its way.
            float y = Mathf.Lerp(196, 384, 1 - Mathf.Clamp01(_sheetY / SheetHide));
            var place = new Vector2(-16, y);
            Vector2 at;
            if (!From(3) && _pointing && Project(_pointAt, out at))
            {
                // Beside the boat, the porter or the truck itself, not in the far corner.
                var c = ((RectTransform)transform).rect;
                float inset = (Screen.width - SafeArea.Area.xMax) / Screen.width * c.width;      // she hangs from the safe area's corner
                place = new Vector2(Mathf.Clamp(at.x + 90 + 700 - c.width + inset, 700 - c.width + 20 + inset, -16), Mathf.Clamp(at.y - 60, 30, c.height - 200));
            }
            _coach.anchoredPosition = _coachNew ? place : Vector2.Lerp(_coach.anchoredPosition, place, 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime));
            _coachNew = false;
        }

        // ---- lessons: the bigger parts of the game, each introduced once by Marta when it opens ----

        sealed class Lesson { public string Feature, Title, Short, Text, Go, Opens; public Action<Hud> Do; }

        static readonly Lesson[] Lessons =
        {
            new Lesson { Feature = "crew", Short = "Hands from chests speed up a stage and have a skill to set off.", Title = "THE CREW", Opens = "With your third dock", Go = "OPEN CREW", Do = h => h.Open(Page.Crew),
                Text = "Hands come out of <color=#1A6B8C>chests</color>, and there's a free one waiting.\n\nPut a hand <color=#1A6B8C>on duty</color> and their part of the harbour runs faster. Each has a <color=#1A6B8C>skill</color> too: the round buttons on the right set it off for a short burst." },
            new Lesson { Feature = "angling", Short = "Cast, strike and reel for bigger, rarer fish. As often as you like.", Title = "FISH BY HAND", Opens = "With your second dock, once Marta has shown you round", Go = "LET'S FISH", Do = h => h.OpenAngling(),
                Text = "Fancy a go yourself? <color=#1A6B8C>Cast</color> for the gold water, <color=#1A6B8C>strike</color> when the float dips, then <color=#1A6B8C>hold to reel</color> and ease off when the fish runs.\n\nFish caught by hand are bigger and rarer, and you can fish as often as you like." },
            new Lesson { Feature = "works", Short = "Buildings on the plots that help the whole harbour.", Title = "HARBOUR WORKS", Opens = "With your third dock, once Marta has shown you round", Go = "SHOW ME", Do = h => h.ShowWork(0),
                Text = "See the <color=#1A6B8C>hammer signs</color> on the empty plots? Each is a building that helps the whole harbour: a net loft for bigger catches, a boat shed for faster trips, an ice house for better prices.\n\nThree levels each. They stay with this harbour when you sail on." },
            new Lesson { Feature = "bait", Short = "A level 10 dock chooses what it fishes with.", Title = "BAIT", Opens = "When a dock reaches level 10", Go = "CHOOSE BAIT", Do = h => h.ShowBaits(h.BestBerth()),
                Text = "A dock at <color=#1A6B8C>level 10</color> can choose what it fishes with.\n\n<color=#1A6B8C>Groundbait</color> lands half as much again but nothing rare; later baits go after the rare fish and the giants. Change it any time from the dock's panel." },
            new Lesson { Feature = "wear", Short = "Hulls wear as boats sail. A wrench makes one good as new.", Title = "WEAR AND WRENCHES", Opens = "With your third dock, once Marta has shown you round", Go = "SHOW ME", Do = h => h.ShowRepair(0),
                Text = "Boats <color=#1A6B8C>wear</color> as they sail. Past half worn a boat lands less, though it never stops. A dock's sign turns red when its boat needs you.\n\nA <color=#1A6B8C>wrench</color> makes a hull good as new. Here are three. More come with the day's gift and every order. Time away mends hulls too, and the Boat Shed makes them last longer." },
            new Lesson { Feature = "orders", Short = "The board by the market: fill an order for cash, gems and a note.", Title = "TOWN ORDERS", Opens = "With your fourth dock", Go = "SEE THE BOARD", Do = h => h.Open(Page.Orders),
                Text = "The town wants fish. Look at the <color=#1A6B8C>board by the market</color>: fill an order and it pays cash and gems <color=#1A6B8C>on top of</color> what the fish sold for, and a <color=#1A6B8C>note</color> for the chart room.\n\nOrders never run out of time. Bait helps you land the right fish." },
            new Lesson { Feature = "research", Short = "Spend notes on improvements you keep for good.", Title = "THE CHART ROOM", Opens = "With your first note, from an order or a new species", Go = "OPEN IT", Do = h => h.Open(Page.Research),
                Text = "You've earned a <color=#1A6B8C>note</color>. Every filled order and every new species gives one.\n\nSpend them in the chart room on things you keep <color=#1A6B8C>for good</color>: in every water you sail on to." },
            new Lesson { Feature = "voyages", Short = "Send a spare boat away for cash and gems.", Title = "VOYAGES", Opens = "With your fourth dock", Go = "OPEN TODAY", Do = h => h.Open(Page.Today),
                Text = "You've a boat to spare. Send it away from <color=#1A6B8C>TODAY</color> for half an hour, two hours or eight.\n\nThe longer the voyage, the more cash and gems it brings home, and it sails whether the game is open or not." },
            new Lesson { Feature = "harbours", Short = "Sail on to new water: bigger fish, bigger money, renown.", Title = "NEW WATERS", Opens = "With your seventh dock", Go = "SHOW ME", Do = h => h.Open(Page.Harbours),
                Text = "Tap the <color=#1A6B8C>harbour's name</color> at the top. Once all eight docks are open, save up to <color=#1A6B8C>sail on</color> to the next water: six in all, each with sixteen fish of its own and money worth far more.\n\nThe water you leave stays behind, but you gain <color=#1A6B8C>renown</color> (more income for good) and keep your gems, crew and book." },
        };

        static Lesson LessonFor(string feature) { foreach (var l in Lessons) if (l.Feature == feature) return l; return null; }
        int BestBerth() { var h = H; int best = 0; for (int i = 1; i < h.berths.Count; i++) if (h.berths[i].level > h.berths[best].level) best = i; return best; }

        /// <summary>Marta's card for a part of the game that has just opened (or is being read again from How it works).</summary>
        void ShowLesson(Lesson l, bool news)
        {
            var card = Card(1020, 620, l.Title);
            var p = Portrait(card, 210); p.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 30), p.rectTransform.sizeDelta);
            if (news)
            {
                var tag = Ui.ArtImg("New", card, "tag", Ui.Gold, 30); tag.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(76, -112), new Vector2(150, 50));
                var tl = Ui.Label("T", tag.transform, "NEW!", 28, Ui.Ink); tl.rectTransform.Fill(); tl.rectTransform.offsetMin = new Vector2(0, 4);
            }
            var t = Ui.Label("T", card, l.Text, 31, Ui.Ink, TextAnchor.UpperLeft, false);
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(290, -92), new Vector2(660, 340));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = 31;
            var go = Ui.Button("Go", card, l.Go, Ui.Green, () => { CloseCard(); l.Do(this); }, 42);
            ((RectTransform)go.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(150, 40), new Vector2(440, 112));
            var later = Ui.Button("Later", card, news ? "LATER" : "CLOSE", Ui.Off, CloseCard, 32);
            ((RectTransform)later.transform).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(60, 52), new Vector2(220, 86));
        }

        /// <summary>How it works: every lesson again, and what opens the ones still to come.</summary>
        void ShowGuide()
        {
            var s = S;
            Frame("HOW IT WORKS");
            float y = 0;
            y = Heading(y, "THE HARBOUR");
            y = Entry(y, Ui.Ic("compass"), Ui.Ink, "Boats, porters, hall, market", "Boats land fish, porters carry it up, the hall cleans it, the trucks sell it. The slowest of the four sets what you earn: it shows red.", null, Ui.Off, null);
            y = Entry(y, Ui.Ic("target"), Ui.Ink, "Levels and milestones", "Every level catches more. At 10, 25, 50, 100 and each hundred after, a dock doubles or its boat speeds up.", null, Ui.Off, null);
            y = Entry(y, Ui.Ic("user"), Ui.Ink, "Skippers and managers", "Hire one for each stage and it runs without a tap, and goes on earning while the game is closed.", null, Ui.Off, null);
            y = Heading(y, "MORE TO DO");
            foreach (var l in Lessons)
            {
                var lesson = l; bool open = s.Unlocked(l.Feature);
                y = Entry(y, Ui.Ic(open ? "medal" : "lock"), Ui.Ink, Title(l.Title), open ? l.Short : "Opens: " + l.Opens.Substring(0, 1).ToLowerInvariant() + l.Opens.Substring(1) + ".", open ? "READ" : null, Ui.Blue, open ? (Action)(() => { CloseScreen(); ShowLesson(lesson, false); }) : null, open ? null : "LATER");
            }
            EndList(-y);
        }

        static string Title(string caps) { return caps.Substring(0, 1) + caps.Substring(1).ToLowerInvariant(); }
    }
}
