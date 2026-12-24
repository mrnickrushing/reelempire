using System;
using System.Collections.Generic;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The Species Book as a fishing planner: over the tiles, one fish worth going after now (the pinned one, else a
    /// missing fish that's biting, else a missing one, else the record with the most room), where it lives, when it
    /// bites and the ways to go after it (fish here, put on the bait, book a charter, pin it); and filters for what's
    /// biting now, what's missing, and records.
    /// </summary>
    public sealed partial class Hud
    {
        string _bookFilter = "all";

        static readonly string[] BookFilterIds = { "all", "biting", "missing", "records" };
        static readonly string[] BookFilterNames = { "ALL", "BITING NOW", "MISSING", "RECORDS" };

        bool BookFilterKeeps(SpeciesDef sp)
        {
            var s = S; bool got = s.Entry(sp.Id) != null;
            switch (_bookFilter)
            {
                case "biting": return s.Biting(sp);
                case "missing": return !got;
                case "records": return got;
                default: return true;
            }
        }

        /// <summary>How far short of the biggest of its kind the best one landed is (0 = a record that can't be beaten).</summary>
        float RecordRoom(SpeciesDef sp) { var e = S.Entry(sp.Id); return e == null ? 0 : Mathf.Clamp01(1 - e.best / Mathf.Max(0.01f, sp.MaxKg)); }

        SpeciesDef BookFeatured(List<SpeciesDef> all)
        {
            var s = S;
            var pinned = s.Pinned; if (pinned != null && all.Contains(pinned)) return pinned;
            bool open(SpeciesDef sp) { return s.Plan(sp).Open; }
            foreach (var sp in all) if (s.Entry(sp.Id) == null && open(sp) && s.Biting(sp)) return sp;
            foreach (var sp in all) if (s.Entry(sp.Id) == null && open(sp)) return sp;
            SpeciesDef best = null; float room = 0.08f;
            foreach (var sp in all) { float r = RecordRoom(sp); if (r > room) { room = r; best = sp; } }
            return best;
        }

        /// <summary>The featured target at the top of the list; returns where the list goes on.</summary>
        float BookFeature(List<SpeciesDef> all)
        {
            var s = S; var sp = BookFeatured(all);
            if (sp == null) return 0;
            var e = s.Entry(sp.Id); bool got = e != null; var p = s.Plan(sp);
            var panel = Ui.ArtImg("Feature", _list, "card", new Color(0.86f, 0.95f, 0.98f), 26);
            panel.rectTransform.Band(true, 0, 236, 4);
            var tab = Ui.ArtImg("Tab", panel.transform, "tag", Ui.Coral, 30); tab.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -12), new Vector2(s.State.pinned == sp.Id ? 200 : 256, 42));
            var tl = Ui.Label("T", tab.transform, s.State.pinned == sp.Id ? "YOUR TARGET" : got ? "A RECORD TO BEAT" : "GO AFTER THIS ONE", 22, Color.white).Readable(); tl.rectTransform.Fill(); tl.rectTransform.offsetMin = new Vector2(0, 4); tl.Stroke(1.5f);
            var pic = Ui.Img("Pic", panel.transform, got ? Color.white : new Color(0.086f, 0.196f, 0.31f, 0.45f)); pic.sprite = SpeciesPicture(sp); pic.preserveAspect = true;
            pic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34, -10), new Vector2(210, 140));
            var band = Ui.ArtImg("Band", panel.transform, "well", RarityInk[(int)sp.Rarity], 20); band.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(54, 14), new Vector2(170, 32));
            var rl = Ui.Label("R", band.transform, RarityNames[(int)sp.Rarity], 18, Color.white).Readable(); rl.rectTransform.Fill();

            var name = Ui.Label("N", panel.transform, (got ? sp.Name : sp.Name + "  <size=24><color=#5A6E82>not in your book</color></size>") + (p.BitingNow ? "  <size=24><color=#1E9E4A>BITING NOW</color></size>" : ""), 38, Ui.Ink, TextAnchor.UpperLeft);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(276, -30), new Vector2(760, 50));
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 24; name.resizeTextMaxSize = 38;
            string Line(string k, string v) { return "<color=#5A6E82>" + k + "</color>  " + v; }
            string facts = Line("LIVES", p.Where + (p.Here ? " (here)" : !p.Open ? " (further on)" : "")) + "     " + Line("BITES", p.When) + "\n"
                + (got ? Line("BEST", e.best.ToString(e.best < 10 ? "0.0" : "0") + " kg of up to " + sp.MaxKg.ToString("0") + " kg") + "     " : "") + Line("BAIT", p.Bait);
            var fl = Ui.Label("F", panel.transform, facts, 24, Ui.Ink, TextAnchor.UpperLeft, false); fl.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(276, -84), new Vector2(760, 70));
            fl.resizeTextForBestFit = true; fl.resizeTextMinSize = 16; fl.resizeTextMaxSize = 24; fl.lineSpacing = 1.15f;
            var nx = Ui.Label("X", panel.transform, "<b>Now:</b> " + p.Next, 23, new Color(0.1f, 0.42f, 0.55f), TextAnchor.UpperLeft, false).Readable(); nx.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(276, -160), new Vector2(760, 64));
            nx.resizeTextForBestFit = true; nx.resizeTextMinSize = 16; nx.resizeTextMaxSize = 23; nx.verticalOverflow = VerticalWrapMode.Truncate;

            // The ways to go after it, most direct first (at most three buttons in the column).
            var acts = new List<KeyValuePair<string, Action>>(); var cols = new List<Color>();
            bool angling = s.Unlocked("angling");
            if (angling && (p.Here || Sim.IsFestive(sp)) && p.Open) { acts.Add(new KeyValuePair<string, Action>("FISH HERE", () => { CloseScreen(); OpenAngling(); })); cols.Add(Ui.Green); }
            if (p.CanApply) { var plan = p; acts.Add(new KeyValuePair<string, Action>("EQUIP " + p.Bait.ToUpperInvariant(), () => { if (S.ApplyPlan(plan)) { Sfx.Play("confirm", 0.7f); Toast(plan.Bait + " is on at " + Content.Berths[plan.Berth].Name); GameRoot.Instance.Save(); ShowBook(); } })); cols.Add(Ui.Blue); }
            if (angling && p.Open && !p.Here && !Sim.IsFestive(sp) && s.CharterWaters().Exists(d => d.Id == sp.Harbour))
            {
                var aim = got ? CharterAim.Record : CharterAim.Missing; string water = sp.Harbour;
                acts.Add(new KeyValuePair<string, Action>(s.Charter != null ? "ON A CHARTER" : "BOOK A CHARTER", s.Charter != null ? (Action)(() => { CloseScreen(); OpenAngling(); }) : () => { _charterWater = water; _charterAim = aim; Open(Page.CharterPick); })); cols.Add(Ui.Grape);
            }
            bool pinned = s.State.pinned == sp.Id;
            if (acts.Count < 3) { acts.Add(new KeyValuePair<string, Action>(pinned ? "UNPIN" : "PIN AS TARGET", () => { S.Pin(pinned ? "" : sp.Id); Sfx.Play(pinned ? "close" : "confirm", 0.6f); GameRoot.Instance.Save(); ShowBook(); })); cols.Add(pinned ? Ui.Off : Ui.Coral); }
            float bh = acts.Count >= 3 ? 64 : 76, gap = acts.Count >= 3 ? 8 : 14, total = acts.Count * bh + (acts.Count - 1) * gap;
            for (int i = 0; i < acts.Count; i++)
            {
                var b = Ui.Button("Act", panel.transform, acts[i].Key, cols[i], acts[i].Value, 26);
                ((RectTransform)b.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, total / 2 - bh / 2 - i * (bh + gap) - 4), new Vector2(330, bh));
            }
            var more = panel.gameObject.AddComponent<Button>(); panel.raycastTarget = true; more.onClick.AddListener(() => ShowSpecies(sp));
            return -246;
        }

        float BookFilters(float y)
        {
            for (int i = 0; i < BookFilterIds.Length; i++)
            {
                string id = BookFilterIds[i]; bool on = _bookFilter == id;
                var b = Ui.Button("Filter", _list, BookFilterNames[i], on ? Ui.Blue : Ui.Off, () => { _bookFilter = id; _listY = 0; if (_list != null) _list.anchoredPosition = Vector2.zero; ShowBook(); }, 24);
                ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(4 + i * 236, y - 4), new Vector2(226, 58));
            }
            return y - 72;
        }
    }
}
