using RayNeo;           // HeadTrackedPoseDriver (Editor debug pose hook)
using UnityEngine;
using UnityEngine.InputSystem;

namespace RayneoIdle.UI
{
    /// <summary>
    /// Editor-only stand-in for the glasses (test on the PC with mouse + keyboard). Disabled on device builds.
    ///
    /// Editor key map (full list also in docs/README.md, "Editor controls"):
    ///   Head turning (this script, drives UiFactory.FindHead(), the same transform MapAimController aims with):
    ///     W / S        = look up / down (pitch, clamped to +-maxPitchDeg)
    ///     A / D        = look left / right (yaw)
    ///     Right mouse held + move = free look (mouse look)
    ///     Q            = snap forward          E = snap right at the map (lookRightYawDeg)
    ///   Touchpad (InputAdapter editor path, see InputAdapter.Update):
    ///     Left click / Space / Enter   = tap (Confirm; on the map: tap the target under the reticle)
    ///     Right click (short, no drag) / Esc / Backspace = double tap (Back)
    ///     Mouse wheel up / Left arrow  = swipe forward (Prev)
    ///     Mouse wheel down / Right arrow = swipe back (Next)
    ///     Shift + wheel, Up / Down arrows = swipe up / down
    ///   Debug (IdleDebugKeys, only in scenes that have it): F6 chest search, F7 demo slot, see its header.
    ///
    /// Also sets the camera to the glasses' 30 deg view and draws a small dot at screen centre (= the head-aim ray).
    /// </summary>
    public class EditorHeadLook : MonoBehaviour
    {
        [SerializeField] private float lookRightYawDeg = 55f;   // matches TreasureMapView.mapYawDeg (default 55)
        [SerializeField] private float keyTurnDegPerSec = 60f;  // W/A/S/D turn speed (smooth, held keys)
        [SerializeField] private float mouseDegPerPixel = 0.15f; // right-drag look sensitivity
        [SerializeField] private float maxPitchDeg = 60f;       // clamp: no looking past +-60 deg up / down
        [SerializeField] private bool showCenterDot = true;     // Game view dot where the head ray points

        private Transform head;

        private void Start()
        {
            if (!Application.isEditor) { enabled = false; return; }
            head = UiFactory.FindHead();
            var cam = head != null ? head.GetComponent<Camera>() : null;
            if (cam != null) cam.fieldOfView = UiFactory.VerticalFovDeg(); // same 30 deg view as the glasses
        }

        private void Update()
        {
            if (head == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            // Snaps (kept from the first version): Q forward, E right at the map.
            if (kb != null && kb.qKey.wasPressedThisFrame) { SetHead(Quaternion.identity); return; }
            if (kb != null && kb.eKey.wasPressedThisFrame) { SetHead(Quaternion.Euler(0, lookRightYawDeg, 0)); return; }

            // Read yaw / pitch back from the head each frame, so snaps and other scripts (AimTest) stay in sync.
            Vector3 e = head.rotation.eulerAngles;
            float yaw = e.y;
            float pitch = e.x > 180f ? e.x - 360f : e.x; // Unity pitch: positive = looking down
            float dYaw = 0f, dPitch = 0f;

            if (kb != null)
            {
                // Trigger: held W/A/S/D, keyTurnDegPerSec deg per second (unscaled, works while time is paused).
                float step = keyTurnDegPerSec * Time.unscaledDeltaTime;
                if (kb.aKey.isPressed) dYaw -= step;
                if (kb.dKey.isPressed) dYaw += step;
                if (kb.wKey.isPressed) dPitch -= step;
                if (kb.sKey.isPressed) dPitch += step;
            }
            if (mouse != null && mouse.rightButton.isPressed)
            {
                // Trigger: right button held + mouse moved (a short right click without drag is Back in InputAdapter).
                Vector2 d = mouse.delta.ReadValue();
                dYaw += d.x * mouseDegPerPixel;
                dPitch -= d.y * mouseDegPerPixel;
            }
            if (dYaw == 0f && dPitch == 0f) return;
            pitch = Mathf.Clamp(pitch + dPitch, -maxPitchDeg, maxPitchDeg);
            SetHead(Quaternion.Euler(pitch, yaw + dYaw, 0f));
        }


        /// <summary>
        /// Sets the head's world rotation. With the RayNeo XR Plugin rig the SDK's HeadTrackedPoseDriver rewrites the
        /// head pose every frame in the Editor from its own debug pose, so the rotation also goes through its static
        /// SetQuaternion hook (local to the rig). Scenes with a plain camera (tests) just take head.rotation.
        /// </summary>
        private void SetHead(Quaternion world)
        {
            head.rotation = world; // same-frame readers (MapAimController) see it at once
#if UNITY_EDITOR
            if (head.GetComponent<HeadTrackedPoseDriver>() != null)
            {
                Quaternion parent = head.parent != null ? head.parent.rotation : Quaternion.identity;
                HeadTrackedPoseDriver.SetQuaternion(Quaternion.Inverse(parent) * world);
            }
#endif
        }

        private void OnGUI()
        {
            if (!showCenterDot || head == null) return;
            // 6 px cyan dot at the Game view centre = where MapAimController's head ray hits.
            const float size = 6f;
            var old = GUI.color;
            GUI.color = new Color(0.30f, 0.89f, 1f); // RayNeo cyan #4DE2FF
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - size * 0.5f, Screen.height * 0.5f - size * 0.5f, size, size), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
