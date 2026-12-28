using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>The view over the harbour: a three-quarter angle, dragged to pan and pinched (or scrolled) to zoom.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance { get; private set; }
        public Camera Cam { get; private set; }

        public const float Pitch = 38f, Yaw = 18f;
        public Vector3 Focus = new Vector3(18, 0, 14);      // up the quay toward the first docks (OpenOn)
        public float Distance = 150f;
        public const float MinDistance = 70f, MaxDistance = 260f;
        /// <summary>How far the view may pan and zoom: the harbour's by default, a room's while one is visited.</summary>
        public Vector2 LimX = new Vector2(-45, 60), LimZ = new Vector2(-40, 40), LimD = new Vector2(MinDistance, MaxDistance);
        public void ResetLimits() { LimX = new Vector2(-45, 60); LimZ = new Vector2(-40, 40); LimD = new Vector2(MinDistance, MaxDistance); }
        float _openDistance;
        /// <summary>The player has moved the view: the opening's gentle steering lets go of it.</summary>
        public bool Touched { get; private set; }
        /// <summary>Glides toward a place without a cut (the first steps, close to what they are about; null: the usual view).</summary>
        /// <param name="insist">In the very first steps, whatever the finger did: a stray swipe left the porter off the screen.</param>
        public void Steer(Vector3? at, float closer = 0.62f, bool insist = false)
        {
            if (Touched && !insist) return;
            float k = 1 - Mathf.Exp(-2.2f * Time.unscaledDeltaTime);
            var to = at ?? _home; float d = at.HasValue ? Mathf.Max(MinDistance, _openDistance * closer) : _openDistance;
            Focus = Vector3.Lerp(Focus, new Vector3(to.x, 0, to.z), k); Distance = Mathf.Lerp(Distance, d, k);
        }
        /// <summary>Starts on a place at once (the first picture of a new game).</summary>
        public void StartAt(Vector3 at) { Focus = new Vector3(at.x, 0, at.z); Distance = Mathf.Max(MinDistance, _openDistance * 0.62f); Cut(); }
        Vector3 _home;
        /// <summary>The opening view of a harbour with this many docks. The docks run down the quay from the lighthouse
        /// (Layout.Rows), so the first few are seen from up the quay, clear of the coins and goal card; as the quay fills the
        /// view moves back to its middle and stands a little further off, so all but the last dock are in sight.</summary>
        public void OpenOn(int docks)
        {
            float t = Mathf.Clamp01((docks - 3) / 5f);
            Focus.z = Mathf.Lerp(14f, 0f, t);
            _home = Focus;
            Distance = Mathf.Clamp(_openDistance * Mathf.Lerp(1f, 1.3f, t), MinDistance, MaxDistance);
            Cut();
        }
        /// <summary>Jumps straight to the view instead of gliding there (a cut to another place).</summary>
        public void Cut() { _shown = Distance; Place(); }
        float _shown;

        public static CameraRig Create()
        {
            var go = new GameObject("Camera");
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = go.AddComponent<Camera>();
            rig.Cam.fieldOfView = 22;
            rig.Cam.nearClipPlane = 1f; rig.Cam.farClipPlane = 2200f;
            rig.Cam.clearFlags = CameraClearFlags.Skybox;
            rig.Cam.backgroundColor = new Color(0.72f, 0.82f, 0.9f);
            go.tag = "MainCamera";
            go.AddComponent<AudioListener>();
            // A phone is wider than a tablet: on a narrow screen stand further back so the whole chain is in view.
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.78f;
            rig.Distance = Mathf.Clamp(325f / aspect, 150f, 250f);      // the same width of harbour on every screen: jetty to market
            if (aspect < 1.6f) rig.Focus.x += 8;      // a tall screen sees further down the shore, where the plots run off to the right
            // The cards on the left move in from the notch; the harbour moves with them, or the goal card lies over the first boat.
            if (Screen.width > 0) rig.Focus -= Quaternion.Euler(0, Yaw, 0) * Vector3.right * (SafeArea.Area.xMin / Screen.width / 0.069f * 6.5f);
            rig._shown = rig._openDistance = rig.Distance; rig._home = rig.Focus;
            rig.Place();
            Instance = rig;
            return rig;
        }

        /// <summary>Drag by screen pixels: the ground moves with the finger.</summary>
        public void Pan(Vector2 pixels)
        {
            Touched = true;
            float perPixel = 2f * Distance * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            var right = Quaternion.Euler(0, Yaw, 0) * Vector3.right;
            var fwd = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            Focus -= right * pixels.x * perPixel + fwd * pixels.y * perPixel / Mathf.Sin(Pitch * Mathf.Deg2Rad);
            Focus.x = Mathf.Clamp(Focus.x, LimX.x, LimX.y);
            Focus.z = Mathf.Clamp(Focus.z, LimZ.x, LimZ.y);
        }

        /// <summary>Zoom by a factor (over 1 = closer).</summary>
        public void Zoom(float factor) { Touched = true; Distance = Mathf.Clamp(Distance / Mathf.Max(0.01f, factor), LimD.x, LimD.y); }

        void LateUpdate()
        {
            _shown = Mathf.Lerp(_shown, Distance, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            Place();
        }

        void Place()
        {
            var rot = Quaternion.Euler(Pitch, Yaw, 0);
            transform.rotation = rot;
            transform.position = Focus - rot * Vector3.forward * _shown;
        }
    }
}
