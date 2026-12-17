using UnityEngine;
using UnityEngine.InputSystem;

namespace Killcraft
{
    // Viewer-local. Leave the simulated player and aim on the recorded track so that
    // moving the camera cannot steer shots, doors or checkpoints, even in a shared replay.
    internal static class ReplayCamera
    {
        public static bool Enabled { get; private set; }

        private static Camera view, hud;
        private static int hudMask;
        private static Vector3 position, savedPosition;
        private static Quaternion savedRotation;
        private static float yaw, pitch;
        private static bool rendering, looking;

        public static void Toggle()
        {
            if (Enabled)
            {
                Stop();
                return;
            }
            var cc = MonoSingleton<CameraController>.Instance;
            if (!ReplayPlayer.Active || cc == null || cc.cam == null) return;

            Transform eye = cc.cam.transform;
            yaw = eye.eulerAngles.y;
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, eye.eulerAngles.x), -89f, 89f);
            Vector3 back = -eye.forward;
            float distance = 4f;
            if (Physics.SphereCast(eye.position, 0.2f, back, out RaycastHit hit, distance,
                LayerMaskDefaults.Get(LMD.Environment), QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0f, hit.distance - 0.1f);
            position = eye.position + back * distance;
            Enabled = true;
            Attach(cc);
        }

        private static void Attach(CameraController cc)
        {
            view = cc.cam;
            hud = HarmonyLib.Traverse.Create(cc).Field("hudCamera").GetValue<Camera>();
            if (hud != null)
            {
                hudMask = hud.cullingMask;
                hud.cullingMask = 0;
            }
            Camera.onPreCull += BeginView;
            Camera.onPostRender += EndView;
        }

        // Only change the transform while drawing the world. The game also renders a
        // HUD and a final compositing camera parented to this one.
        private static void BeginView(Camera camera)
        {
            if (camera != view || rendering) return;
            Transform t = camera.transform;
            savedPosition = t.localPosition;
            savedRotation = t.localRotation;
            rendering = true;
            t.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        }

        private static void EndView(Camera camera)
        {
            if (camera != view || !rendering) return;
            rendering = false;
            if (camera == null) return;
            Transform t = camera.transform;
            t.localPosition = savedPosition;
            t.localRotation = savedRotation;
        }

        // A backwards seek reloads the level. Keep the spectator pose but release
        // everything belonging to the old scene until the new camera is available.
        public static void Detach()
        {
            if (!Enabled) return;
            Camera.onPreCull -= BeginView;
            Camera.onPostRender -= EndView;
            EndView(view);
            if (hud != null) hud.cullingMask = hudMask;
            view = hud = null;
            ReleaseMouse();
        }

        public static void Stop()
        {
            Detach();
            Enabled = false;
        }

        private static void ReleaseMouse()
        {
            looking = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public static void Frame(CameraController cc, bool allowInput, bool hideControls)
        {
            if (Enabled && (view == null || cc == null || cc.cam != view))
            {
                Detach();
                if (cc != null && cc.cam != null) Attach(cc);
            }
            bool fly = Enabled && allowInput && Application.isFocused;
            var mouse = Mouse.current;
            bool aim = fly && mouse != null && mouse.rightButton.isPressed;
            Vector2 delta = aim && looking ? mouse.delta.ReadValue() : Vector2.zero;
            looking = aim;
            Cursor.lockState = aim ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !aim && !(fly && hideControls);
            if (!fly) return;

            var kb = Keyboard.current;
            Vector3 axes = kb == null ? Vector3.zero : new Vector3(
                kb.dKey.ReadValue() - kb.aKey.ReadValue(),
                kb.rKey.ReadValue() - kb.fKey.ReadValue(),
                kb.wKey.ReadValue() - kb.sKey.ReadValue());
            Move(axes, delta, kb != null && kb.shiftKey.isPressed, Time.unscaledDeltaTime);
        }

        private static void Move(Vector3 axes, Vector2 delta, bool fast, float seconds)
        {
            yaw = Mathf.Repeat(yaw + delta.x * 0.12f, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * 0.12f, -89f, 89f);
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 direction = look * new Vector3(axes.x, 0f, axes.z) + Vector3.up * axes.y;
            position += Vector3.ClampMagnitude(direction, 1f) * ((fast ? 48f : 12f) * Mathf.Min(seconds, 0.1f));
        }
    }
}
