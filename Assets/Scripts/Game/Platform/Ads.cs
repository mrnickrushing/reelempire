using System;
using ReelEmpire.Core;
using UnityEngine;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

namespace ReelEmpire.Game
{
    /// <summary>
    /// Rewarded adverts (Google AdMob): only ever shown because the player tapped a WATCH button, and paid out through
    /// <c>Sim.Ads</c>. Requests are non-personalised ("npa"), so nothing is tracked and iOS never asks
    /// for tracking permission (Android: Google Mobile Ads, the same rules). In the Editor an advert is "watched" at once so the rewards can be tried.
    /// </summary>
    public static class Ads
    {
        // The rewarded unit from the AdMob account, and Google's public test unit, which only ever serves test
        // adverts: debug and TestFlight builds use that one, so nobody testing taps a real advert (Google closes
        // accounts for that). Android has its own AdMob app and units; its debug builds use Google's Android test unit.
#if UNITY_ANDROID
        const string LiveUnit = "ca-app-pub-2509790196257770/8558809886", TestUnit = "ca-app-pub-3940256099942544/5224354917";
#else
        const string LiveUnit = "ca-app-pub-2509790196257770/1704424246", TestUnit = "ca-app-pub-3940256099942544/1712485313";
#endif
        static string RewardedUnit { get { return Telemetry.TestBuild ? TestUnit : LiveUnit; } }

        static bool _started, _loading;
        static float _retryAt;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        static RewardedAd _ad;
#endif

        /// <summary>An advert is loaded and can be shown this moment.</summary>
        public static bool Ready
        {
            get
            {
#if UNITY_EDITOR
                return true;
#elif UNITY_IOS || UNITY_ANDROID
                return _ad != null && _ad.CanShowAd();
#else
                return false;
#endif
            }
        }

        /// <summary>Called once the game is running, never at launch. Adverts wait on the player's privacy answer:
        /// Google's consent service is asked first (it shows its own form where one is required), and the advert
        /// SDK is only switched on when that service says adverts may be requested.</summary>
        public static void Start()
        {
            if (_started) return;
            _started = true;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            GoogleMobileAds.Common.MobileAdsEventExecutor.Initialize();      // the consent answer arrives on this queue, which otherwise starts with the SDK
            Ask();
#endif
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        enum Gate { Asking, Shut, Open }
        static Gate _gate = Gate.Asking;
        static float _askAt;      // when to put the question again after no answer came
        static int _choice;       // counts changes to the privacy answer, so an advert fetched under an old one is dropped

        static void Ask()
        {
            _gate = Gate.Asking; _askAt = 0;
            ConsentInformation.Update(new ConsentRequestParameters(), noAnswer =>
            {
                if (noAnswer != null) { Settle(); return; }      // offline: an answer given on an earlier day still counts
                ConsentForm.LoadAndShowConsentFormIfRequired(_ => Settle());
            });
        }

        static void Settle()
        {
            if (_gate == Gate.Open) return;
            if (!ConsentInformation.CanRequestAds()) { _gate = Gate.Shut; _askAt = Time.unscaledTime + 240; return; }
            _gate = Gate.Open;
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G });      // family-safe adverts only
            MobileAds.Initialize(_ => Load());
        }
#endif

        /// <summary>The law where this player lives asks for a standing way back to the advert privacy choices.</summary>
        public static bool PrivacyRowNeeded
        {
            get
            {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                return _started && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
                return false;
#endif
            }
        }

        /// <summary>Opens Google's privacy choices again (Settings).</summary>
        public static void PrivacyChoices(Action<bool> shown)
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            ConsentForm.ShowPrivacyOptionsForm(problem =>
            {
                _choice++;
                if (_ad != null) { _ad.Destroy(); _ad = null; }
                if (_gate == Gate.Open) { if (ConsentInformation.CanRequestAds()) Load(); } else Settle();
                shown(problem == null);
            });
#else
            shown(false);
#endif
        }

        /// <summary>Keeps an advert waiting: tries again a while after a failed load, and asks for consent again when
        /// the first try got no answer.</summary>
        public static void Tick()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (!_started) return;
            if (_gate == Gate.Shut && _askAt > 0 && Time.unscaledTime >= _askAt) Ask();
            if (_gate == Gate.Open && _ad == null && !_loading && _retryAt > 0 && Time.unscaledTime >= _retryAt) Load();
#endif
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        static void Load()
        {
            if (_loading || _gate != Gate.Open || !ConsentInformation.CanRequestAds()) return;
            _loading = true; _retryAt = 0;
            var request = new AdRequest();
            request.Extras.Add("npa", "1");       // non-personalised: no tracking
            int underChoice = _choice;
            RewardedAd.Load(RewardedUnit, request, (ad, error) =>
            {
                _loading = false;
                if (error != null || ad == null) { _retryAt = Time.unscaledTime + 60; return; }
                if (underChoice != _choice) { ad.Destroy(); _retryAt = Time.unscaledTime + 2; return; }      // the answer changed while it was fetched
                _ad = ad;
            });
        }
#endif

        /// <summary>Shows an advert for <paramref name="reward"/>; <paramref name="done"/> hears true only if it was
        /// watched to the reward. The statistics hear what was asked for and how it ended.</summary>
        public static void Show(AdReward reward, Action<bool> done)
        {
            var kind = ("Ad.reward", reward.ToString());
            Telemetry.Log("Ad.requested", kind);
            Action<bool> told = ok => { Telemetry.Log(ok ? "Ad.rewarded" : "Ad.unfinished", kind); done(ok); };
#if UNITY_EDITOR
            told(true);
#elif UNITY_IOS || UNITY_ANDROID
            if (!Ready) { Telemetry.Log("Ad.unavailable", kind, ("Ad.why", "notLoaded")); done(false); return; }
            var ad = _ad; _ad = null;
            bool earned = false, said = false;
            Action finish = () => { if (said) return; said = true; ad.Destroy(); AudioListener.volume = Sfx.Muted ? 0 : 1; Load(); told(earned); };
            ad.OnAdFullScreenContentClosed += finish;
            ad.OnAdFullScreenContentFailed += _ => finish();
            AudioListener.volume = 0;
            ad.Show(_ => earned = true);
#else
            told(false);
#endif
        }

        /// <summary>A button offering <paramref name="reward"/> for an ad was put in front of the player.</summary>
        public static void Offered(AdReward reward) { Telemetry.Log("Ad.offered", ("Ad.reward", reward.ToString())); }

        /// <summary>The player asked for an ad and none could be offered (none loaded, or today's are used up).</summary>
        public static void Missing(AdReward reward, string why) { Telemetry.Log("Ad.unavailable", ("Ad.reward", reward.ToString()), ("Ad.why", why)); }
    }
}
