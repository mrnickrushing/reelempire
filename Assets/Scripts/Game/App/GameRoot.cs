using ReelEmpire.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ReelEmpire.Game
{
    /// <summary>Boots the game in an empty scene: the simulation from the save, the light, the camera, the harbour and the HUD.</summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }
        public static Sim Sim { get; private set; }
        /// <summary>How long the app was closed, waiting for the welcome-back card (0: nothing).</summary>
        public double AwaySeconds { get; private set; }
        /// <summary>Game seconds per real second (the Editor play bot runs faster).</summary>
        public static float Speed = 1f;

        float _saveIn = 10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            new GameObject("Reel Empire").AddComponent<GameRoot>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;   // KeepAwake lets it sleep again after a while untouched
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) Destroy(cam.gameObject);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) Destroy(l.gameObject);

            AppleAccount.Start();
            GameCenter.Start();
            PlayCloud.Begin();   // Android: Google Play Games sign-in and the saved game (read over the network, a moment later)
            Reminders.Clear();
            var state = SaveSystem.Load();
            // The save in the player's iCloud: a new phone continues from it; a newer one from another device is offered.
            var cloud = CloudSave.Fetch();
            if (cloud != null)
            {
                var meta = CloudSave.Meta();
                var step = state == null ? CloudRules.Decide(false, meta, CloudSave.Me, CloudSave.Seen) : CloudSave.Step(meta);
                if (step == CloudStep.Adopt) { cloud.Repair(); state = cloud; CloudSave.Seen = cloud.savedAt; CloudSave.Know(meta); _adoptedCloud = true; }
                else if (step == CloudStep.Offer) { PendingCloud = cloud; PendingMeta = meta; _offerWhose = PlayCloud.PlayerId; }
            }
            CloudSave.NewerElsewhere += meta => { if (PendingCloud != null) return; var c = CloudSave.Fetch(); if (c == null) return; PendingCloud = c; PendingMeta = meta; _offerWhose = PlayCloud.PlayerId; if (Hud.Instance != null) Hud.Instance.OfferCloud(); };
            bool fresh = state == null;
            // Android reads its cloud copy (Google Play Games) after launch: a new game begun before it has been seen
            // must not overwrite it (CloudSave.Fresh; the player is asked when it turns up).
            if (fresh) { state = GameState.New(); CloudSave.Fresh = true; }
            Sim = new Sim(state) { UtcOffset = System.TimeZoneInfo.Local.GetUtcOffset(System.DateTime.Now).TotalSeconds };
            if (fresh) Sim.StartAtMorning();
            if (!fresh && state.savedAt > 0) AwaySeconds = System.Math.Max(0, SaveSystem.Now - state.savedAt);
            Store.Start();

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.35f;
            sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42, -150, 0);
            // The sky: an HDRI for the background, the ambient light and the reflections in glass and paint.
            var skyTex = Resources.Load<Cubemap>("Sky/sky");
            if (skyTex != null)
            {
                var sky = new Material(Shader.Find("Skybox/Cubemap"));
                sky.SetTexture("_Tex", skyTex); sky.SetFloat("_Exposure", 1.05f); sky.SetFloat("_Rotation", 200);
                RenderSettings.skybox = sky;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = skyTex;
                RenderSettings.reflectionIntensity = 0.15f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.32f, 0.26f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.83f, 0.92f);
            RenderSettings.fogStartDistance = 380; RenderSettings.fogEndDistance = 1000;

            Shader.SetGlobalFloat("_NightGlow", 0);
            gameObject.AddComponent<Telemetry>();   // anonymous play statistics (off in the Editor)
            if (_adoptedCloud) Telemetry.Log("Cloud.adopted");      // a new phone carried on from the cloud copy
            Reminders.CheckTapped();
            gameObject.AddComponent<FrameBudget>(); // on a device: the 3D view at no more than about 2000 px across, lower while frames run long
            Sfx.Init(transform);
            var rig = CameraRig.Create();
            Look.Create(rig.Cam, sun);
            StartCoroutine(Launch());
        }

        bool _ready;
        bool _adoptedCloud;

        /// <summary>The launch, a step a frame behind the loading screen: the harbour, then the interface.</summary>
        System.Collections.IEnumerator Launch()
        {
            var loading = LoadingScreen.Show();
            yield return null; yield return null;          // the screen is up before the heavy work starts
            loading.Progress = 0.25f;
            HarbourView.Create(transform);
            WeatherFx.Create(transform);
            loading.Progress = 0.7f;
            yield return null;
            Hud.Create();
            loading.Progress = 0.9f;
            yield return null;
            _ready = true;
            loading.Done = true;
        }

        void Update()
        {
            AppleAccount.Update();
            if (!_ready) return;
            Sim.Tick(Time.deltaTime * Speed);
            GameCenter.Sync(Sim);
            if (Sim.State.tutorialStep == 2) Ads.Start();      // no advert SDK while Marta is still teaching
            Ads.Tick();
            Sfx.Christmas = Sim.ChristmasSeason;
            Shader.SetGlobalFloat("_SnowCover", Sim.ChristmasSeason && !TrophyHall.Open ? 1 : 0);      // not on the hall's own floor
            Sfx.TickMusic(Sim.Night, Time.unscaledDeltaTime);
            Sfx.TickAmbience(Sim.Night, Time.unscaledDeltaTime);
            if ((_saveIn -= Time.unscaledDeltaTime) <= 0) { _saveIn = 10f; Save(); }
            KeepAwake();
        }

        float _lastTouch;
        /// <summary>The screen stays on while the harbour is being played and for five minutes after the last touch,
        /// then the device's own auto-lock applies again (an idle harbour earns while away anyway).</summary>
        void KeepAwake()
        {
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p != null && p.press.isPressed) _lastTouch = Time.unscaledTime;
            int want = Time.unscaledTime - _lastTouch < 300f ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (Screen.sleepTimeout != want) Screen.sleepTimeout = want;
        }

        public void ClearAway() { AwaySeconds = 0; }

        public void Save(bool now = false) { Stow(now); }
        /// <summary>Saves, and tells whether the harbour is safely on disk (the shop asks before taking money).</summary>
        public bool Stow(bool now = false)
        {
            bool kept = SaveSystem.Save(Sim.State);
            if (kept && PendingCloud == null) CloudSave.Push(Sim.State, Sim.Stars, now);
            return kept;
        }

        /// <summary>A newer save from another device, waiting for the player's choice (null: none).</summary>
        public GameState PendingCloud { get; private set; }
        public CloudMeta PendingMeta { get; private set; }
        string _offerWhose = "";

        /// <summary>The player's answer to "continue from your other device?".</summary>
        public void ResolveCloud(bool useCloud)
        {
            var cloud = PendingCloud; var meta = PendingMeta;
            PendingCloud = null; PendingMeta = null;
            if (cloud == null) return;
            if (PlayCloud.Supported && _offerWhose != PlayCloud.PlayerId) { CloudSave.Recheck(); return; }      // someone else has signed in to Play Games since: their own copy is looked at
            CloudSave.Seen = meta != null ? meta.SavedAt : cloud.savedAt;
            CloudSave.Know(meta);
            cloud.Repair();
            // What was paid for on the harbour that gives way comes along, whichever that is.
            if (useCloud)
            {
                var here = Sim.State; double away = System.Math.Max(0, SaveSystem.Now - cloud.savedAt);
                Rebuild(cloud, here, away); SaveSystem.Save(Sim.State);
            }
            else { Sim.CarryPurchases(cloud, true); Save(true); }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) { Save(true); Reminders.Schedule(); }
            else { Reminders.Clear(); Reminders.CheckTapped(); PlayCloud.Resume(); if (Sim != null) Sim.UtcOffset = System.TimeZoneInfo.Local.GetUtcOffset(System.DateTime.Now).TotalSeconds; }
            if (!paused)
                if (Sim != null && Sim.State.savedAt > 0) { AwaySeconds = System.Math.Max(0, SaveSystem.Now - Sim.State.savedAt); if (Hud.Instance != null) Hud.Instance.OfferAway(); }
        }

        void OnApplicationQuit() { Save(true); }

        /// <summary>Starts over (Editor and Settings): deletes the save and rebuilds everything.</summary>
        public void Restart()
        {
            var old = Sim.State;
            SaveSystem.Delete();
            CloudSave.Erase();
            Rebuild(GameState.New()); Sim.StartAtMorning();
            Sim.CarryPurchases(old, false);      // a payment the store still has to deliver isn't lost with the harbour
            SaveSystem.Save(Sim.State);
        }

        void Rebuild(GameState state, GameState paidOn = null, double away = 0)
        {
            Sim = new Sim(state) { UtcOffset = System.TimeZoneInfo.Local.GetUtcOffset(System.DateTime.Now).TotalSeconds };
            Sim.CarryPurchases(paidOn, true);
            AwaySeconds = away;
            AnglerView.Hide(); TrophyHall.Hide(); HarbourView.PreviewId = null;      // or the camera stays locked where they put it
            if (HarbourView.Instance != null) Destroy(HarbourView.Instance.gameObject);
            if (Hud.Instance != null) Destroy(Hud.Instance.gameObject);
            HarbourView.Create(transform);
            Hud.Create();
        }
    }
}
