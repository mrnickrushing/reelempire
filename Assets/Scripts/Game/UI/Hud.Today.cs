using System;
using System.Collections.Generic;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The top of TODAY: READY TO COLLECT (everything that can be taken this moment, with COLLECT ALL for what is taken
    /// in place) and ONE GOAL TO FINISH (the nearest-done of the guide's goal, the day's tasks and the season tier, with
    /// the way straight to it). The rows further down leave out what is shown here.
    /// </summary>
    public sealed partial class Hud
    {
        readonly List<string> _todayReady = new List<string>(); bool _todayGoal;

        float TodayTop(float y)
        {
            var s = S; _todayReady.Clear(); _todayGoal = false;
            // What collects in place, for COLLECT ALL.
            var instant = new List<Func<bool>>();
            float head = y; y -= 64;      // the heading goes in once we know there's something under it

            if (s.GiftReady)
            {
                int gi = s.GiftIndex; var gift = Sim.Gifts[gi];
                Func<bool> take = () => S.ClaimGift() != null; instant.Add(take);
                y = Entry(y, Ui.Pic("gift"), Color.white, "Day " + (gi + 1) + " gift: " + gift.Name, "A gift for every day you play: day 7 is 60 gems.", "TAKE IT", Ui.Gold, () => { if (take()) { Sfx.Play("claim", 0.9f); Toast("Today's gift: " + gift.Name); GameRoot.Instance.Save(); ShowToday(); } }, null, true);
                _todayReady.Add("gift");
            }
            var ct = s.Contract;
            if (ct != null && s.ContractDone)
            {
                instant.Add(() => S.ClaimContract() != null);
                y = Entry(y, Ui.Pic("contract"), Color.white, "Contract done: " + ct.who, s.ContractRewardText(ct) + ".", "CLAIM", Ui.Green, ClaimContract, null, true);
                _todayReady.Add("contract");
            }
            for (int i = 0; i < s.State.voyages.Count; i++)
            {
                var v = s.State.voyages[i]; if (s.VoyageLeft(v) > 0) continue;
                var d = Sim.Voyages[v.kind]; var vv = v;
                Func<bool> unload = () => { int at = S.State.voyages.IndexOf(vv); return at >= 0 && S.CollectVoyage(at) > 0; }; instant.Add(unload);
                y = Entry(y, Ui.Pic("voyage"), Color.white, d.Name + " is back", "A full hold: +" + Format.Money(s.VoyageWorth(v)) + " and " + d.Gems + " gems.", "UNLOAD", Ui.Green, () =>
                {
                    if (!unload()) return;
                    Sfx.Play("coin", 0.9f); Toast(d.Name + ": unloaded"); GameRoot.Instance.Save(); ShowToday(); if (S.NewGround != null) ShowGround(S.NewGround);
                }, null, true);
                _todayReady.Add("voyage");
            }
            for (int i = 0; i < Sim.Tasks.Length; i++)
            {
                if (!s.TaskDone(i) || s.TaskClaimed(i)) continue;
                var t = Sim.Tasks[i]; int k = i;
                instant.Add(() => S.ClaimTask(k));
                y = Entry(y, Ui.Ic("target"), Ui.Ink, t.Text + ": done", "Today's task. +" + t.Gems + " gems.", "+" + t.Gems + " GEMS", Ui.Green, () => { if (S.ClaimTask(k)) { Sfx.Play("claim", 0.8f); GameRoot.Instance.Save(); ShowToday(); } }, null, true);
                _todayReady.Add("task");
            }
            // What takes its own page: these lead there.
            if (s.Unlocked("season") && s.SeasonWaiting > 0) { y = Entry(y, Ui.Pic("season"), Color.white, "Season rewards", s.SeasonWaiting + " to take on the " + Sim.SeasonNames[s.Season].ToLowerInvariant() + " season's track.", "OPEN", Ui.Blue, () => Open(Page.Season), null, true); _todayReady.Add("season"); }
            if (s.Unlocked("orders") && s.OrdersReady > 0) { y = Entry(y, Ui.Pic("order"), Color.white, "Orders ready to hand over", s.OrdersReady + " filled: the town pays when you hand " + (s.OrdersReady > 1 ? "them" : "it") + " over.", "OPEN", Ui.Blue, () => Open(Page.Orders), null, true); _todayReady.Add("orders"); }
            if (s.Unlocked("book") && s.CollectionsWaiting > 0) { int cw = s.CollectionsWaiting; y = Entry(y, Ui.Pic("catch"), Color.white, "Collections done", cw + " collection" + (cw > 1 ? "s" : "") + " to claim for your harbour.", "OPEN", Ui.Blue, () => Open(Page.Collections), null, true); _todayReady.Add("collections"); }
            if (s.Unlocked("research") && s.ResearchReady) { y = Entry(y, Ui.Pic("chart"), Color.white, "Research ready", s.State.notes + " notes in hand: something can be learned.", "OPEN", Ui.Blue, () => Open(Page.Research), null, true); _todayReady.Add("research"); }
            if (s.Unlocked("derby") && s.DerbyPrizeWaiting >= 0) { y = Entry(y, Ui.Pic("derby"), Color.white, "Derby prize", "The last derby is over: your prize is waiting.", "OPEN", Ui.Blue, () => Open(Page.Derby), null, true); _todayReady.Add("derby"); }

            if (_todayReady.Count > 0)
            {
                var h = Ui.Label("Head", _list, "READY TO COLLECT  (" + _todayReady.Count + ")", 30, new Color(0.12f, 0.55f, 0.27f), TextAnchor.MiddleLeft);
                h.rectTransform.Band(true, head - 8, 48, 14);
                if (instant.Count > 1)
                {
                    var all = Ui.Button("All", _list, "COLLECT ALL", Ui.Gold, () =>
                    {
                        int got = 0; foreach (var f in instant) if (f()) got++;
                        if (got == 0) return;
                        Sfx.Play("claim", 0.9f); Sfx.Play("coin", 0.8f); Haptics.Success(); CoinBurst(12);
                        Toast("Collected " + got + " thing" + (got > 1 ? "s" : "")); GameRoot.Instance.Save(); ShowToday();
                        if (S.NewGround != null) ShowGround(S.NewGround);
                    }, 26);
                    ((RectTransform)all.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4, head - 2), new Vector2(300, 58));
                }
            }
            else y = head;

            // One goal to finish: whichever is nearest done, and the way to it.
            string name = null, blurb = null, button = "GO"; float best = -1; Action go = null;
            void Consider(float frac, string n, string b, Action a, string btn = "GO") { if (frac > best && frac < 1) { best = frac; name = n; blurb = b; go = a; button = btn; } }
            var g = s.Goal;
            if (g != null && !s.GoalDone && s.State.tutorialStep != 1) Consider((float)(s.GoalHave / Math.Max(1, g.Need)) + 0.05f, g.Text, (g.Need > 1 ? Format.Money(s.GoalHave) + " / " + Format.Money(g.Need) + ". " : "") + "The goal card's next step.", () => { CloseScreen(); Toast("The goal card shows the way"); });
            for (int i = 0; i < Sim.Tasks.Length; i++)
            {
                if (s.TaskDone(i)) continue;
                var t = Sim.Tasks[i]; double have = s.TaskHave(i);
                Action a = t.Id == "levels" ? (Action)(() => { CloseScreen(); var hb = H; var neck = S.Bottleneck(hb); int wb = 0; for (int b = 1; b < hb.berths.Count; b++) if (S.BerthRate(hb, b) < S.BerthRate(hb, wb)) wb = b; OpenSheet(neck, neck == Stage.Berth ? wb : 0); })
                    : t.Id == "sales" ? (Action)(() => { CloseScreen(); Toast("Tap the trucks, or hire a market manager"); })
                    : () => { CloseScreen(); Toast("Tap the boats to send them out"); };
                Consider((float)(have / t.Need), t.Text, Format.Money(have) + " / " + Format.Money(t.Need) + " today: +" + t.Gems + " gems.", a);
            }
            long sHave; int sNeed; s.SeasonProgress(out sHave, out sNeed);
            if (s.Unlocked("season") && sNeed > 0) Consider((float)sHave / sNeed, Sim.SeasonNames[s.Season] + " season: tier " + (s.SeasonTier + 1), sHave + " / " + sNeed + " points. Tasks, contracts and orders all score.", () => Open(Page.Season), "OPEN");
            if (name != null)
            {
                y = Heading(y, "ONE GOAL TO FINISH");
                y = Entry(y, Ui.Ic("target"), Ui.Ink, name, blurb, button, Ui.Blue, go, null, false);
                // How near: a bar under the row.
                var row = (RectTransform)_list.GetChild(_list.childCount - 1);
                var back = Ui.Img("Near", row, Ui.Faint, true); back.rectTransform.anchorMin = Vector2.zero; back.rectTransform.anchorMax = new Vector2(1, 0);
                back.rectTransform.offsetMin = new Vector2(124, 4); back.rectTransform.offsetMax = new Vector2(-340, 12);
                var bar = Ui.Img("Bar", back.transform, Ui.Blue, true); bar.rectTransform.anchorMin = Vector2.zero; bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(best), 1); bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;
                _todayGoal = true;
            }
            return y;
        }
    }
}
