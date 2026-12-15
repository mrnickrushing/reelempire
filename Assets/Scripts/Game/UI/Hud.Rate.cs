using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>
    /// Asking for a rating. After a milestone level (12 stars and up, nothing else on screen) the store's own prompt is
    /// requested: Apple's rating sheet on iPhone and iPad, Google Play's in-app review on Android (Plugins/Android/
    /// HarbourReview.java). There is no card of the game's own in front of it (App Review 5.6.1), and the store decides
    /// whether it actually shows. At most three requests, at least 120 days apart. Settings keeps a Rate row that opens
    /// the store page itself.
    /// </summary>
    public sealed partial class Hud
    {
        const string RateTimesPref = "re_rate_times", RateLastPref = "re_rate_last", RateOldPref = "re_rate_asked";
        const int RateFromStars = 12, RateMaxTimes = 3;
        const double RateGapDays = 120;
        public const string ReviewUrl = "https://apps.apple.com/app/id6834551337?action=write-review";
        public const string PlayMarketUrl = "market://details?id=com.rushingtech.reel", PlayWebUrl = "https://play.google.com/store/apps/details?id=com.rushingtech.reel";

        float _rateIn = -1;
        float _rateWaiting = -1;   // Android: seconds left to hear whether Play launched its review flow

        static double NowDays { get { return (System.DateTime.UtcNow - new System.DateTime(2026, 1, 1)).TotalDays; } }

        static bool RateDue
        {
            get
            {
                // Earlier versions asked once with a card of their own: that counts as the first time, starting now.
                if (PlayerPrefs.GetInt(RateOldPref, 0) == 1 && !PlayerPrefs.HasKey(RateTimesPref))
                {
                    PlayerPrefs.DeleteKey(RateOldPref);
                    MarkRateAsked();
                }
                if (PlayerPrefs.GetInt(RateTimesPref, 0) >= RateMaxTimes) return false;
                string last = PlayerPrefs.GetString(RateLastPref, "");
                double then;
                return last.Length == 0 || !double.TryParse(last, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out then) || NowDays - then >= RateGapDays;
            }
        }

        static void MarkRateAsked()
        {
            PlayerPrefs.SetInt(RateTimesPref, PlayerPrefs.GetInt(RateTimesPref, 0) + 1);
            PlayerPrefs.SetString(RateLastPref, NowDays.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        /// <summary>A good moment just happened (a milestone level): ask once the screen is clear again.</summary>
        void RateSoon()
        {
            if (!RateDue || S.Stars < RateFromStars) return;
            _rateIn = 2.5f;
        }

        void UpdateRate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_rateWaiting >= 0)
            {
                int state = PlayReviewState();
                if (state == 1) { _rateWaiting = -1; MarkRateAsked(); Telemetry.Log("Rate.prompted"); }
                else if (state < 0 || (_rateWaiting -= Time.unscaledDeltaTime) < 0) _rateWaiting = -1;   // not counted
            }
#endif
            if (_rateIn < 0) return;
            if (ModalOpen || SheetOpen || ScreenOpen) return;      // wait for cards and the sheet to be out of the way
            if ((_rateIn -= Time.unscaledDeltaTime) > 0) return;
            _rateIn = -1;
            if (!RateDue) return;
            RequestRating();
        }

        /// <summary>The store's own rating prompt. Counted only once it was really put up: at once on iOS, on Android when
        /// Play says its flow was launched (polled in <see cref="UpdateRate"/>).</summary>
        void RequestRating()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (UnityEngine.iOS.Device.RequestStoreReview()) { MarkRateAsked(); Telemetry.Log("Rate.prompted"); }
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var review = new AndroidJavaClass("com.rushingtech.reel.HarbourReview"))
                    review.CallStatic("ask", activity);
                _rateWaiting = 30f;
            }
            catch (System.Exception e) { Debug.LogWarning("[Rate] " + e.Message); }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static int PlayReviewState()
        {
            try { using (var review = new AndroidJavaClass("com.rushingtech.reel.HarbourReview")) return review.CallStatic<int>("state"); }
            catch (System.Exception) { return -1; }
        }
#endif

        /// <summary>The Settings row: straight to the store's review page.</summary>
        static void OpenStoreReview()
        {
            OpenReviewPage();
        }

        /// <summary>The store's review page: the App Store's, or on Android the game's Play page.</summary>
        static void OpenReviewPage()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (OpenPlayStore()) return;
            Application.OpenURL(PlayWebUrl);
#else
            Application.OpenURL(ReviewUrl);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Opens market://details in the Play Store app; false where nothing can open it (no Play Store).</summary>
        static bool OpenPlayStore()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var uris = new AndroidJavaClass("android.net.Uri"))
                using (var uri = uris.CallStatic<AndroidJavaObject>("parse", PlayMarketUrl))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW", uri))
                {
                    activity.Call("startActivity", intent);     // throws ActivityNotFoundException without a store
                    return true;
                }
            }
            catch (System.Exception) { return false; }
        }
#endif
    }
}
