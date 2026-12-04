using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ReelEmpire.Game
{
    /// <summary>The phone's taptic engine: a light tap, a firmer one, and the success pattern. Settings can turn it off.
    /// On Android the system haptics (the view's performHapticFeedback: no VIBRATE permission, and it follows the
    /// phone's own touch-feedback setting).</summary>
    public static class Haptics
    {
        const string OffKey = "re_haptics_off";
        public static bool On
        {
            get { return PlayerPrefs.GetInt(OffKey, 0) == 0; }
            set { PlayerPrefs.SetInt(OffKey, value ? 0 : 1); PlayerPrefs.Save(); }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void REHapticImpact(int style);
        [DllImport("__Internal")] static extern void REHapticSuccess();
        public static void Light() { if (On) REHapticImpact(0); }
        public static void Medium() { if (On) REHapticImpact(1); }
        public static void Success() { if (On) REHapticSuccess(); }
#elif UNITY_ANDROID && !UNITY_EDITOR
        // HapticFeedbackConstants: CLOCK_TICK 4, VIRTUAL_KEY 1, CONFIRM 16 (Android 11+).
        public static void Light() { if (On) Android(4); }
        public static void Medium() { if (On) Android(1); }
        public static void Success() { if (On) Android(AndroidSdk >= 30 ? 16 : 1); }

        static AndroidJavaObject _activity;

        static void Android(int constant)
        {
            try
            {
                if (_activity == null)
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        _activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                var act = _activity;
                act.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (var window = act.Call<AndroidJavaObject>("getWindow"))
                    using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                        view.Call<bool>("performHapticFeedback", constant);
                }));
            }
            catch (System.Exception) { }    // a nicety: never let it break a tap
        }

        static int _sdk;
        static int AndroidSdk
        {
            get
            {
                if (_sdk == 0) using (var v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                return _sdk;
            }
        }
#else
        public static void Light() { }
        public static void Medium() { }
        public static void Success() { }
#endif
    }
}
