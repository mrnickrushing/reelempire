using UnityEngine;
using UnityEngine.UI;

namespace ReelEmpire.Game
{
    /// <summary>
    /// What covers the launch while the harbour is built behind it: the game's key picture, its name, a progress bar
    /// with an aircraft riding it, a tip, and the Rushing Technologies logo (every game's loading screen carries it).
    /// GameRoot moves <see cref="Progress"/> as it builds; the screen fades once it is told it's done and has been
    /// up long enough to be read.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        public static LoadingScreen Instance { get; private set; }
        public float Progress;
        public bool Done;

        static readonly string[] Tips =
        {
            "The weakest stage holds the whole harbour back. The four circles at the bottom show it: the red one is too slow.",
            "Hire a skipper and the boat sails by itself, even while you're away.",
            "Levels 10, 25, 50 and 100 double a dock. Level 25 and 100 make its boat twice as fast.",
            "The market has a favourite every day: that product sells for half as much again.",
            "Smoked and canned fish sell for far more, but the hall works them slowly. Upgrade the hall to keep up.",
            "What the hall can't keep up with is sold fresh: nothing is ever wasted.",
            "Some fish only bite at night, in the rain or in one season. Check the book.",
            "The first catch of a new species pays gems.",
            "A new dock lands eight times what the one before it does.",
            "The docks hold a few hours of work while you're away. Come back before they fill.",
            "Buy NEXT to go straight to the next milestone level.",
            "No forced ads: one only plays when you tap for it.",
        };
        /// <summary>1-26 December (by the phone's own date: the game isn't loaded yet).</summary>
        static readonly string[] ChristmasTips =
        {
            "A new door on the advent calendar every day until the 25th. Tap XMAS.",
            "Five festive fish bite in every water this Christmas. A hand line (FISH) finds them most.",
            "The Christmas Derby runs on the December weekends: festive fish score ten times the points.",
            "Land all five festive fish for 100 gems and a snowman on your quay.",
            "Missed a door? It still opens for a few gems until the 26th.",
        };
        static bool Christmas { get { return ReelEmpire.Core.Sim.InSeason(System.DateTime.Now); } }
        RectTransform[] _flakes; float[] _flakeSpeed;

        CanvasGroup _group;
        RectTransform _fill, _plane, _rays;
        Text _percent;
        float _shown, _age, _fade = 1;

        public static LoadingScreen Show()
        {
            var go = new GameObject("Loading");
            var ls = go.AddComponent<LoadingScreen>();
            Instance = ls;
            ls.Build();
            return ls;
        }

        void Build()
        {
            var root = Ui.Canvas("Loading canvas", transform);
            root.GetComponent<Canvas>().sortingOrder = 100;
            _group = root.gameObject.AddComponent<CanvasGroup>();
            // A bright sea: turquoise shading to deep blue at the bottom, with soft rays behind the name.
            var back = Ui.Img("Back", root, new Color(0.13f, 0.72f, 0.8f));
            back.rectTransform.Fill(); back.raycastTarget = true;
            var hero = Resources.Load<Sprite>("UI/Loading/hero");
            if (hero != null)
            {
                var art = Ui.Img("Hero", root, Color.white); art.sprite = hero;
                art.rectTransform.Fill();
                var fit = art.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = hero.rect.width / hero.rect.height;
            }
            else
                for (int i = 0; i < 8; i++)
                {
                    var band = Ui.Img("Deep", root, new Color(0.04f, 0.3f, 0.55f, 0.16f)).rectTransform;
                    band.Band(false, 0, 620 * (8 - i) / 8f);
                }

            _rays = Ui.ArtImg("Rays", root, "rays", new Color(1f, 1f, 1f, 0.22f), 0).rectTransform;
            _rays.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -300), new Vector2(1500, 1500));
            var title = Ui.Label("Title", root, "REEL EMPIRE", 180, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1400, 210));
            title.Stroke(7f);
            bool xmas = Christmas;
            var ribbon = Ui.Ribbon("Ribbon", root, xmas ? new Color(0.16f, 0.52f, 0.3f) : Ui.Coral);
            ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -360), new Vector2(xmas ? 680 : 520, 118));
            var sub = Ui.Label("Sub", ribbon.transform, xmas ? "MERRY CHRISTMAS" : "IDLE TYCOON", 54, Color.white);
            sub.rectTransform.Fill(); sub.rectTransform.offsetMin = new Vector2(0, 24); sub.Stroke(2.5f);

            // The bar: a paper track, a green fill, a coin riding its leading edge.
            var bar = Ui.ArtImg("Bar", root, "pill", Color.white, 62, 2f).rectTransform;
            bar.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 330), new Vector2(880, 78));
            var track = Ui.Rect("Track", bar); track.Fill(); track.offsetMin = new Vector2(16, 20); track.offsetMax = new Vector2(-16, -14);
            _fill = Ui.Img("Fill", track, Ui.Green, true).rectTransform;
            _fill.anchorMin = Vector2.zero; _fill.anchorMax = new Vector2(0.02f, 1); _fill.offsetMin = _fill.offsetMax = Vector2.zero;
            var planeImg = Ui.Img("Coin", track, Color.white); planeImg.sprite = Ui.Art("coin"); planeImg.preserveAspect = true;
            _plane = planeImg.rectTransform;
            _plane.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96, 96));
            _percent = Ui.Label("Percent", root, "", 42, Color.white);
            _percent.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 420), new Vector2(800, 54));
            _percent.Stroke(2.5f);

            if (xmas)
            {
                int left = 26 - System.DateTime.Now.Day + 1;
                var days = Ui.Label("Days", root, left == 1 ? "Last day of Christmas at the harbour" : left + " days of Christmas left", 44, Color.white);
                days.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -486), new Vector2(1000, 60)); days.Stroke(2.5f);
                // Snow falling over everything (soft dots drifting down, wrapped round at the bottom).
                _flakes = new RectTransform[60]; _flakeSpeed = new float[60];
                for (int i = 0; i < _flakes.Length; i++)
                {
                    var f = Ui.Img("Flake", root, new Color(1, 1, 1, Random.Range(0.55f, 0.95f)), true); f.raycastTarget = false;
                    float size = Random.Range(10f, 26f);
                    f.rectTransform.Place(new Vector2(Random.value, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -Random.Range(0f, 1500f)), new Vector2(size, size));
                    _flakes[i] = f.rectTransform; _flakeSpeed[i] = size * 6;
                }
            }
            var pool = xmas && Random.value < 0.6f ? ChristmasTips : Tips;
            var tip = Ui.Label("Tip", root, pool[Random.Range(0, pool.Length)], 36, Color.white, TextAnchor.MiddleCenter, false);
            tip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 220), new Vector2(1000, 100));
            tip.Stroke(2f);

            // The studio's mark on its own dark plate (it is drawn for a dark ground).
            var plate = Ui.Img("Studio", root, new Color(0.05f, 0.09f, 0.17f, 1f), true).rectTransform;
            plate.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(300, 176));
            var logo = Resources.Load<Sprite>("UI/Brand/rushingtech");
            if (logo != null)
            {
                var li = Ui.Img("Logo", plate, Color.white); li.sprite = logo; li.preserveAspect = true;
                li.rectTransform.Fill(8);
            }
            else Ui.Label("Name", plate, "RUSHING\nTECHNOLOGIES", 34, Color.white).rectTransform.Fill();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _age += dt;
            // The bar never jumps and never sits still: it eases toward the real progress, creeping a little meanwhile.
            float goal = Done ? 1 : Mathf.Min(0.94f, Mathf.Max(Progress, _shown + dt * 0.03f));
            _shown = Mathf.MoveTowards(_shown, goal, dt * (Done ? 1.6f : 0.7f));
            _fill.anchorMax = new Vector2(Mathf.Max(0.02f, _shown), 1);
            _plane.anchorMin = _plane.anchorMax = new Vector2(Mathf.Max(0.02f, _shown), 0.5f);
            _plane.anchoredPosition = new Vector2(0, Mathf.Sin(_age * 6) * 2);
            _percent.text = _shown >= 0.999f ? "LINES AWAY!" : "Rigging the boats  " + Mathf.RoundToInt(_shown * 100) + "%";
            _rays.localRotation = Quaternion.Euler(0, 0, _age * 10);
            if (_flakes != null)
                for (int i = 0; i < _flakes.Length; i++)
                {
                    var p = _flakes[i].anchoredPosition;
                    p.y -= _flakeSpeed[i] * dt; p.x += Mathf.Sin(_age * 1.3f + i) * 14 * dt;
                    if (p.y < -1500) p.y = 20;
                    _flakes[i].anchoredPosition = p;
                }
            if (Done && _shown >= 0.999f && _age > 2.2f)
            {
                _fade -= dt * 2.2f;
                _group.alpha = Mathf.Clamp01(_fade);
                if (_fade <= 0) { if (Instance == this) Instance = null; Destroy(gameObject); }
            }
        }
    }
}
