using System;
using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// What the day holds, on the HUD: the fish of the day on a tag under the conditions (tap it to make it the target),
    /// a storm said a minute before it breaks, and the hand rod's card on the fishing screen. Rules: <c>Sim.Daily</c>.
    /// </summary>
    public sealed partial class Hud
    {
        Image _fishDay; Text _fishDayText, _rodText;
        bool _fishDayWas;
        long _stormTold = -1, _stormHere = -1;

        void BuildDaily()
        {
            _fishDay = Ui.ArtImg("FishDay", _root, "tag", Color.white, 30);
            _fishDay.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -148), new Vector2(500, 54));
            _fishDay.raycastTarget = true; _fishDay.gameObject.AddComponent<Button>().onClick.AddListener(PinFishOfDay);
            _fishDayText = Ui.Label("T", _fishDay.transform, "", 24, Ui.Ink, TextAnchor.MiddleCenter, false); _fishDayText.rectTransform.Fill();
            _fishDayText.rectTransform.offsetMin = new Vector2(16, 4); _fishDayText.rectTransform.offsetMax = new Vector2(-16, 0);
            _fishDayText.resizeTextForBestFit = true; _fishDayText.resizeTextMinSize = 16; _fishDayText.resizeTextMaxSize = 24;
            _fishDayWas = S.FishOfDayDone;
        }

        void PinFishOfDay()
        {
            var sp = S.FishOfTheDay; if (sp == null) return;
            Sfx.Play("click", 0.5f); Haptics.Light();
            if (S.FishOfDayDone) { Toast("Landed today. Another kind tomorrow."); return; }
            if (S.Pin(sp.Id)) { Telemetry.Log("Target.pinned", ("Target.from", "fishday")); Toast(sp.Name + " is your target: the card says where and when"); }
        }

        void UpdateDaily(Sim s)
        {
            var sp = s.FishOfTheDay;
            if (_fishDay.gameObject.activeSelf != (sp != null)) _fishDay.gameObject.SetActive(sp != null);
            if (sp != null)
            {
                bool done = s.FishOfDayDone;
                _fishDayText.text = done ? "<color=#2E9B4F>✓</color>  " + sp.Name + " landed today" : "Fish of the day: " + sp.Name + "  <color=#D9631E>+" + Sim.FishOfDayGems + " gems</color>";
                if (done && !_fishDayWas) { Sfx.Play("claim", 0.9f); Haptics.Success(); Toast("Fish of the day! " + sp.Name + "  +" + Sim.FishOfDayGems + " gems"); Telemetry.Log("FishDay.landed"); }
                _fishDayWas = done;
            }
            if (!s.Unlocked("book")) return;
            // A storm is an appointment: said a minute ahead, and again as it breaks.
            double storm = s.StormIn; long slot = (long)Math.Floor(s.RealNow() / Sim.WeatherEvery);
            if (storm > 0 && storm <= 60 && _stormTold != slot) { _stormTold = slot; Sfx.Play("chime", 0.7f, 0.7f); Toast("Storm rolling in: the deep ones are stirring"); }
            if (storm == 0 && _stormHere != slot) { _stormHere = slot; Toast(s.StormFishMissing ? "The storm is here: its fish bite only now" : "The storm is here"); }
        }

        /// <summary>The conditions tag: a storm within ten minutes takes the weather's place, counting down.</summary>
        string ConditionsText(Sim s)
        {
            double storm = s.StormIn;
            string weather = storm > 0 && storm <= 600 ? "Storm in " + Format.Time(storm) : WeatherName(s.Weather);
            return (s.IsNight ? "Night" : "Day") + "  •  " + weather + "  •  " + Sim.SeasonNames[s.Season];
        }

        // ---- the rod

        void BuildRodButton()
        {
            var b = Ui.Button("Rod", _angRoot, "", Ui.Blue, ShowRod, 28);
            ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -30), new Vector2(340, 96));
            _rodText = b.GetComponentInChildren<Text>(); _rodText.resizeTextForBestFit = true; _rodText.resizeTextMinSize = 18; _rodText.resizeTextMaxSize = 28;
            _rodText.text = Sim.Rods[S.Rod].Name.ToUpperInvariant();
        }

        static string RodSays(int rod) { return rod == 0 ? "The plain green band and the fish as they come." : "Green band " + Sim.RodBandPercent(rod) + "% wider, the line bears more, heavier fish."; }

        void ShowRod()
        {
            if (_cast == Cast.Wait || _cast == Cast.Bite || _cast == Cast.Fight) { Toast("Finish this cast first"); return; }
            var s = S; var next = s.NextRod; int rod = s.Rod;
            string have = "<b>" + Sim.Rods[rod].Name + "</b>\n" + RodSays(rod);
            if (next == null) { Confirm("YOUR ROD", have + "\n\nThe best rod on the quay.", "FISH ON", Ui.Green, () => { }, "CLOSE"); return; }
            Confirm("YOUR ROD", have + "\n\n<b>Next: " + next.Name + "</b>\n" + RodSays(rod + 1), "BUY  " + next.Gems + " GEMS", s.State.gems >= next.Gems ? Ui.Green : Ui.Off, () =>
            {
                if (!S.BuyRod()) { Sfx.Play("error", 0.5f); Toast("Not enough gems for the " + next.Name); return; }
                Sfx.Play("claim", 0.9f); Haptics.Success(); GameRoot.Instance.Save();
                Telemetry.Log("Rod.bought", ("Rod.tier", S.Rod.ToString()));
                if (_rodText != null) _rodText.text = Sim.Rods[S.Rod].Name.ToUpperInvariant();
                Toast(next.Name + ": a wider green band and heavier fish");
            }, "CLOSE");
        }
    }
}
