using System;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// Christmas (1-26 December, Sim.Christmas): the XMAS button above FISH, the Christmas page (the advent calendar, the
    /// five festive fish, the Christmas Derby, the Christmas Catch) and the card that greets the player once a day.
    /// Nothing here is for sale: a missed door opens for a few gems.
    /// </summary>
    public sealed partial class Hud
    {
        static readonly Color Holly = new Color(0.16f, 0.52f, 0.3f), Berry = new Color(0.85f, 0.22f, 0.2f);
        Image _xmasDot;

        void BuildChristmasNav()
        {
            var b = NavButton(new Vector2(0, 0), new Vector2(84, 336), "XMAS", Ui.Ic("gift"), Berry, () => Open(Page.Christmas), false);
            _nav["christmas"] = b;
            _xmasDot = Ui.ArtImg("Dot", b, "badge", Ui.Coral, 0); _xmasDot.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-14, -16), new Vector2(40, 42));
        }

        void UpdateChristmasNav()
        {
            if (_xmasDot == null) return;
            bool dot = S.AdventWaiting;
            if (_xmasDot.gameObject.activeSelf != dot) _xmasDot.gameObject.SetActive(dot);
        }

        /// <summary>Shown once a day while the season is on, after any other news.</summary>
        void ChristmasWelcome()
        {
            var s = S;
            s.ChristmasWelcomed(); GameRoot.Instance.Save();
            Telemetry.Log("Christmas.welcome", ("Christmas.daysLeft", s.ChristmasDaysLeft.ToString()), ("Christmas.doors", s.AdventOpenedCount.ToString()));
            int left = s.ChristmasDaysLeft;
            var card = Card(1100, 660, "MERRY CHRISTMAS");
            var days = Ui.Label("Days", card, left == 1 ? "Last day of Christmas at the harbour!" : left + " days of Christmas left at the harbour", 36, Berry, TextAnchor.MiddleCenter, false);
            days.rectTransform.Band(true, -104, 50, 40);
            string Line(string head, string body) { return "" + head + "   <color=#5A6E82>" + body + "</color>\n"; }
            int today = s.AdventToday;
            string door = today == 0 ? "Every door is out. Missed ones still open for " + Sim.MissedDoorGems + " gems until tonight."
                : s.AdventOpened(today) ? "Today's door is open. Come back tomorrow for the next."
                : "Door " + today + " is waiting: " + Sim.Advent[today - 1].Text.ToLowerInvariant() + ".";
            string body = Line("Advent calendar", door)
                + Line("Festive fish", "Five Christmas fish bite in every water. A hand line (FISH) finds them most.  " + s.FestiveCaught + " / 5 caught.")
                + Line("Christmas Derby", "The December weekends: festive fish score ten times the points.")
                + Line("Christmas Catch", "Land all five for 100 gems and a snowman on your quay every Christmas.");
            var bl = Ui.Label("B", card, body, 30, Ui.Ink, TextAnchor.UpperLeft, false); bl.rectTransform.Band(true, -170, 330, 70);
            bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 20; bl.resizeTextMaxSize = 30; bl.lineSpacing = 1.2f;
            bool waiting = s.AdventWaiting;
            var go = Ui.Button("Go", card, waiting ? "OPEN TODAY'S DOOR" : "SEE CHRISTMAS", Holly, () => { CloseCard(); Open(Page.Christmas); }, 34);
            ((RectTransform)go.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(180, 40), new Vector2(460, 110));
            var no = Ui.Button("Close", card, "LATER", Ui.Off, CloseCard, 34);
            ((RectTransform)no.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-250, 40), new Vector2(300, 110));
        }

        void ShowChristmas()
        {
            var s = S;
            var p = Frame("CHRISTMAS");
            if (!s.ChristmasActive) { CloseScreen(); return; }
            float y = 0;
            int left = s.ChristmasDaysLeft, today = s.AdventToday;
            y = Heading(y, "ADVENT CALENDAR   ·   " + s.AdventOpenedCount + " / " + Sim.AdventDoors + " opened   ·   " + (left == 1 ? "last day" : left + " days left"));
            // 25 doors, nine to a row: today's gold, opened ones green with what they held, missed ones for a few gems.
            const int cols = 9; const float w = 155, hgt = 150, gap = 6;
            float x0 = (1452 - (cols * (w + gap) - gap)) / 2;
            for (int d = 1; d <= Sim.AdventDoors; d++)
            {
                int door = d, cost = s.AdventCost(d); bool opened = s.AdventOpened(d), isToday = d == today, future = !opened && cost < 0;
                var col = opened ? new Color(0.72f, 0.93f, 0.76f) : isToday ? new Color(1f, 0.86f, 0.45f) : future ? new Color(0.86f, 0.84f, 0.8f) : new Color(0.98f, 0.9f, 0.86f);
                var tile = Ui.ArtImg("Door", _list, "card", col, 26);
                int i = d - 1;
                tile.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0 + i % cols * (w + gap), y - (i / cols) * (hgt + gap)), new Vector2(w, hgt));
                var num = Ui.Label("N", tile.transform, d.ToString(), 46, opened ? Holly : future ? new Color(0.5f, 0.54f, 0.6f) : Berry); num.rectTransform.Band(true, -6, 56, 6);
                var what = Ui.Label("W", tile.transform, Sim.Advent[d - 1].Text, 19, Ui.Dim, TextAnchor.MiddleCenter, false); what.rectTransform.Band(true, -60, 46, 8);
                what.resizeTextForBestFit = true; what.resizeTextMinSize = 13; what.resizeTextMaxSize = 19; what.verticalOverflow = VerticalWrapMode.Truncate;      // without this it never shrinks, and three lines run into the tag
                string tag = opened ? "OPENED" : isToday ? "OPEN" : cost > 0 ? cost + " GEMS" : "";
                if (tag != "")
                {
                    var tl = Ui.Label("T", tile.transform, tag, opened ? 20 : 24, opened ? Holly : isToday ? Ui.Ink : new Color(0.5f, 0.3f, 0.75f)); tl.rectTransform.Band(false, 8, 34, 6);
                }
                if (cost >= 0)
                {
                    tile.raycastTarget = true;
                    tile.gameObject.AddComponent<Button>().onClick.AddListener(() => AskAdvent(door));
                }
            }
            y -= Mathf.Ceil(Sim.AdventDoors / (float)cols) * (hgt + gap) + 10;

            // The festive fish, five across: tap one for its card.
            y = Heading(y, "FESTIVE FISH   ·   " + s.FestiveCaught + " / 5 caught   ·   about one cast in five by hand, now and then on a boat");
            const float fw = 282, fh = 250;
            for (int i = 0; i < Sim.FestiveFish.Count; i++)
            {
                var sp = Sim.FestiveFish[i]; var e = s.Entry(sp.Id); bool got = e != null;
                var tile = Ui.ArtImg("Fish", _list, "card", got ? Color.white : new Color(0.93f, 0.88f, 0.78f), 26);
                tile.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(4 + i * (fw + 7), y), new Vector2(fw, fh));
                { var tsp = sp; tile.raycastTarget = true; tile.gameObject.AddComponent<Button>().onClick.AddListener(() => ShowSpecies(tsp)); }
                var band = Ui.ArtImg("Band", tile.transform, "well", RarityInk[(int)sp.Rarity], 20); band.rectTransform.Band(true, -10, 34, 12);
                var rl = Ui.Label("R", band.transform, RarityNames[(int)sp.Rarity], 24, Color.white); rl.rectTransform.Fill();
                var pic = Ui.Img("Pic", tile.transform, got ? Color.white : new Color(0.086f, 0.196f, 0.31f, 0.35f)); pic.sprite = SpeciesPicture(sp); pic.preserveAspect = true;
                pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(140, 124));
                var n = Ui.Label("N", tile.transform, sp.Name, 26, Ui.Ink); n.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(fw - 16, 34));
                n.resizeTextForBestFit = true; n.resizeTextMinSize = 16; n.resizeTextMaxSize = 26;
                string line = got ? "Best " + e.best.ToString(e.best < 10 ? "0.0" : "0") + " kg  ·  x" + e.count : sp.Rarity >= Rarity.Epic ? "Hand line only" : "Not caught yet";
                var ll = Ui.Label("L", tile.transform, line, 21, Ui.Dim); ll.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(fw - 16, 30));
            }
            y -= fh + 14;

            // The derby and the collection.
            y = Heading(y, "CHRISTMAS DERBY AND THE CHRISTMAS CATCH");
            bool xmasDerby = s.DerbyOn ? s.DerbyFormatNow == DerbyFormat.Christmas : Sim.FormatOf(s.DerbyIndex + 1) == DerbyFormat.Christmas;
            string derbyWhen = !xmasDerby ? "No more Christmas Derbies this year." : s.DerbyOn ? "On now: " + Format.Time(s.DerbyLeft) + " left." : "Starts in " + Format.Time(s.DerbyIn) + " (Friday to Sunday).";
            bool derbyOpen = s.Unlocked("derby");
            y = Entry(y, Ui.Ic("trophy"), Ui.Ink, "Christmas Derby", "Every fish landed at the weekend scores; the five festive fish score ten times over. " + derbyWhen + (derbyOpen ? "" : " (The derby opens at your fifth dock.)"),
                derbyOpen && s.DerbyOn ? "DERBY" : null, Ui.Blue, derbyOpen && s.DerbyOn ? (Action)(() => Open(Page.Derby)) : null, null);
            var c = Array.Find(Sim.Collections, x => x.Id == "christmas");
            if (c != null)
            {
                bool claimed = s.CollectionClaimed(c.Id), done = s.CollectionDone(c);
                y = Entry(y, Ui.Ic("gift"), Berry, c.Name + "   " + Mathf.Min(c.Need, c.Have(s)) + " / " + c.Need, c.Blurb + ": " + c.Gems + " gems, and " + c.DecorName.Substring(0, 1).ToLowerInvariant() + c.DecorName.Substring(1) + ".",
                    claimed ? null : done ? "CLAIM" : null, Ui.Gold, claimed || !done ? null : (Action)(() =>
                    {
                        if (!S.ClaimCollection(c.Id)) return;
                        Telemetry.Log("Collection.claimed", ("Collection.id", c.Id));
                        Sfx.Play("star", 0.9f); Haptics.Success(); Toast("Christmas Catch done: +" + c.Gems + " gems, and a snowman on the quay");
                        GameRoot.Instance.Save(); ShowChristmas();
                    }), claimed ? "DONE" : null, claimed);
            }
            EndList(-y + 20);
        }

        void AskAdvent(int door)
        {
            var s = S; int cost = s.AdventCost(door);
            if (cost < 0) return;
            var a = Sim.Advent[door - 1];
            if (cost == 0) { OpenAdventDoor(door); return; }
            Confirm("DOOR " + door, "You missed this one. It opens for " + cost + " gems.\n\nBehind it: " + a.Text.ToLowerInvariant() + ".", "OPEN  " + cost + " GEMS", Ui.Grape, () => OpenAdventDoor(door));
        }

        void OpenAdventDoor(int door)
        {
            var s = S; bool missed = s.AdventCost(door) > 0;
            var a = s.OpenAdvent(door);
            if (a == null) { Sfx.Play("error", 0.5f); Toast("Not enough gems"); return; }
            Telemetry.Log("Christmas.door", ("Christmas.door", door.ToString()), ("Christmas.missed", missed ? "true" : "false"));
            Sfx.Play("star", 0.9f); Haptics.Success();
            string news = "Door " + door + ": " + a.Text;
            foreach (var card in s.LastAdventCards)
            {
                var own = s.Owned(card.Id);
                news += "  ·  " + card.Name + (own.level > 1 || own.copies > 0 ? " (now level " + own.level + ")" : " signs on!");
            }
            Toast(news);
            GameRoot.Instance.Save();
            if (_screen == Page.Christmas) ShowChristmas();
        }
    }
}
