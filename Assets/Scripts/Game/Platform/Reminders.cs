using System;
using ReelEmpire.Core;
using UnityEngine;
#if UNITY_IOS
using Unity.Notifications.iOS;
#endif
#if UNITY_ANDROID
using Unity.Notifications.Android;
#endif

namespace ReelEmpire.Game
{
    /// <summary>
    /// Local reminder notifications (<see cref="Sim.ReminderPlan"/>), scheduled when the game goes to the background
    /// and cleared when it comes back. iOS (and Android 13+, POST_NOTIFICATIONS) is asked for permission after the
    /// first build that takes time ("we'll tell you when it's done"), never at launch. Settings can turn them off.
    /// Android posts them on one channel with the white fish as the status-bar icon ("icon_0", ProjectSetup).
    /// </summary>
    public static class Reminders
    {
        const string AskedKey = "notif.asked", OffKey = "notif.off";

        public static bool On
        {
            get { return PlayerPrefs.GetInt(OffKey, 0) == 0; }
            set { PlayerPrefs.SetInt(OffKey, value ? 0 : 1); PlayerPrefs.Save(); if (!value) Clear(); else AskOnce(); }
        }

        public static void AskOnce()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (PlayerPrefs.GetInt(AskedKey, 0) == 1) return;
            PlayerPrefs.SetInt(AskedKey, 1);
            PlayerPrefs.Save();
            GameRoot.Instance.StartCoroutine(Ask());
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        const string Channel = "reminders";
        static bool _channel;

        /// <summary>The one notification channel (Android 8+ lists it in the app's notification settings).</summary>
        static void EnsureChannel()
        {
            if (_channel) return;
            _channel = true;
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(Channel, "Harbour reminders",
                "Full docks, boats back from a voyage, the weekend derby, a crew chest ready.", Importance.Default));
        }

        static System.Collections.IEnumerator Ask()
        {
            EnsureChannel();
            var req = new PermissionRequest();      // Android 13+ shows the system prompt; older versions allow it already
            while (req.Status == PermissionStatus.RequestPending) yield return null;
            Telemetry.Log("Reminders.answer", ("Reminders.allowed", req.Status == PermissionStatus.Allowed ? "true" : "false"));
        }

        static System.Collections.IEnumerator WhichTapped()
        {
            string batch = null;
            try
            {
                var last = AndroidNotificationCenter.GetLastNotificationIntent();
                if (last != null) batch = last.Notification.IntentData;
            }
            catch (Exception) { }
            Tapped(batch);
            yield break;
        }
#endif

#if UNITY_IOS && !UNITY_EDITOR
        static System.Collections.IEnumerator Ask()
        {
            using (var req = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound, false))
            {
                while (!req.IsFinished) yield return null;
                Telemetry.Log("Reminders.answer", ("Reminders.allowed", req.Granted ? "true" : "false"));
            }
        }

        static System.Collections.IEnumerator WhichTapped()
        {
            var query = iOSNotificationCenter.QueryLastRespondedNotification();
            yield return query;
            Tapped(query.State == QueryLastRespondedNotificationState.HaveRespondedNotification && query.Notification != null ? query.Notification.Data : null);
        }
#endif

        /// <summary>Every batch of reminders carries the moment it was scheduled; the phone goes on reporting the last one
        /// tapped, so a batch is counted once.</summary>
        static string _countedBatch;

        static void Tapped(string batch)
        {
            if (string.IsNullOrEmpty(batch) || batch == _countedBatch) return;
            _countedBatch = batch;
            Telemetry.Log("Reminders.tapped");
        }

        /// <summary>Launch and coming back: was it a reminder that brought the player in?</summary>
        public static void CheckTapped()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (GameRoot.Instance != null) GameRoot.Instance.StartCoroutine(WhichTapped());
#endif
        }

        /// <summary>Clears pending and delivered reminders and the badge (launch and resume).</summary>
        public static void Clear()
        {
#if UNITY_IOS && !UNITY_EDITOR
            iOSNotificationCenter.RemoveAllScheduledNotifications();
            iOSNotificationCenter.RemoveAllDeliveredNotifications();
            iOSNotificationCenter.ApplicationBadge = 0;
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.CancelAllNotifications();     // scheduled and shown
#endif
        }

        /// <summary>Schedules the plan (going to the background).</summary>
        public static void Schedule()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Clear();
            if (GameRoot.Sim == null || !On) return;
            if (iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus != AuthorizationStatus.Authorized) return;
            int i = 0;
            string batch = DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (var r in GameRoot.Sim.ReminderPlan())
            {
                iOSNotificationCenter.ScheduleNotification(new iOSNotification
                {
                    Data = batch,
                    Identifier = "reelempire." + (i++),
                    Title = r.Title,
                    Body = r.Body,
                    ShowInForeground = false,
                    ForegroundPresentationOption = PresentationOption.Alert | PresentationOption.Sound,
                    Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = TimeSpan.FromSeconds(Math.Max(1, r.In)), Repeats = false },
                });
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            Clear();
            if (GameRoot.Sim == null || !On) return;
            if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed) return;
            EnsureChannel();
            string batch = DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (var r in GameRoot.Sim.ReminderPlan())
            {
                AndroidNotificationCenter.SendNotification(new AndroidNotification
                {
                    IntentData = batch,
                    Title = r.Title,
                    Text = r.Body,
                    SmallIcon = "icon_0",           // the white fish (Notifications settings)
                    FireTime = DateTime.Now.AddSeconds(Math.Max(1, r.In)),
                }, Channel);
            }
#endif
        }
    }
}
