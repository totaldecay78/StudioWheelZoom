using BepInEx;
using BepInEx.Configuration;
using Studio;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StudioWheelZoom
{
    /// <summary>
    /// Enables mouse-wheel dolly zoom in Studio NEO V2 and blocks it while the
    /// cursor is over the studio UI (windows, menus, list scrollbars, sliders).
    ///
    /// Vanilla Studio ships a wheel-zoom implementation in
    /// <c>Studio.CameraControl.InputMouseWheelZoomProc</c>, but never enables it:
    /// its <c>zoomCondition</c> delegate is initialised to <c>false</c> in
    /// <c>CameraControl.Awake</c>. This plugin installs a condition that returns
    /// true only when the pointer is over the 3D viewport, and keeps
    /// <c>CameraControl.zoomSpeed</c> proportional to the current camera distance
    /// so one notch always removes/adds a constant fraction of the distance.
    ///
    /// The actual dolly stays in the game's code path, so it keeps working with
    /// Camera Control (darkseraph): when an active camera object follows the
    /// studio camera, it follows this zoom too and the new distance is saved.
    /// </summary>
    [BepInPlugin(Guid, "Studio Wheel Zoom", Version)]
    [BepInProcess("StudioNEOV2")]
    public class StudioWheelZoomPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.totaldecay78.studiowheelzoom";
        public const string Version = "0.1.1";

        // Unity's default "Mouse ScrollWheel" axis reports 0.1 per physical notch.
        private const float AxisUnitsPerNotch = 0.1f;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> StepPercent;
        internal static ConfigEntry<float> FineMultiplier;
        internal static ConfigEntry<float> FastMultiplier;
        internal static ConfigEntry<bool> InvertDirection;
        internal static ConfigEntry<bool> BlockOnUi;
        internal static ConfigEntry<bool> BlockOnGuide;
        internal static ConfigEntry<bool> BlockNearExtraGizmo;

        private static Studio.CameraControl _cameraCtrl;
        private static Studio.CameraControl.NoCtrlFunc _zoomCondition;

        private void Awake()
        {
            Enabled = Config.Bind(
                "General",
                "Enabled",
                true,
                "Enable mouse-wheel dolly zoom in the studio viewport.");

            StepPercent = Config.Bind(
                "Zoom",
                "Step per notch (%)",
                12f,
                new ConfigDescription(
                    "Percentage of the current camera-to-pivot distance added or removed per wheel notch. " +
                    "Progressive: 12 means 12% at any distance.",
                    new AcceptableValueRange<float>(1f, 50f)));

            FineMultiplier = Config.Bind(
                "Zoom",
                "Fine multiplier (Shift)",
                0.25f,
                new ConfigDescription(
                    "Multiplier applied to the step while Shift is held.",
                    new AcceptableValueRange<float>(0.05f, 1f)));

            FastMultiplier = Config.Bind(
                "Zoom",
                "Fast multiplier (Ctrl)",
                3f,
                new ConfigDescription(
                    "Multiplier applied to the step while Ctrl is held.",
                    new AcceptableValueRange<float>(1f, 10f)));

            InvertDirection = Config.Bind(
                "Zoom",
                "Invert direction",
                false,
                "When enabled, wheel up zooms out and wheel down zooms in.");

            BlockOnUi = Config.Bind(
                "Compatibility",
                "Block when pointer is over UI",
                true,
                "Do not zoom while the cursor is over a studio window, menu, button, " +
                "scrollbar or slider. Keeps wheel scrolling inside the UI intact.");

            BlockOnGuide = Config.Bind(
                "Compatibility",
                "Block while moving a gizmo",
                true,
                "Do not zoom while a studio gizmo (move/rotate/scale handle) is being manipulated.");

            BlockNearExtraGizmo = Config.Bind(
                "Compatibility",
                "Block near Extra Move Axis gizmo",
                true,
                "Do not zoom in the bottom-right area used by the Extra Move Axis plugin " +
                "(HS2_StudioExtraMoveAxis), where the wheel cycles FK bones.");

            _zoomCondition = IsZoomAllowed;

            Logger.LogInfo("Studio Wheel Zoom v" + Version + " loaded.");
        }

        private void Update()
        {
            if (!Singleton<Studio.Studio>.IsInstance())
            {
                _cameraCtrl = null;
                return;
            }

            Studio.CameraControl cameraCtrl = Singleton<Studio.Studio>.Instance.cameraCtrl;
            if (cameraCtrl == null)
            {
                _cameraCtrl = null;
                return;
            }

            // CameraControl instances are recreated when the studio scene is
            // reloaded; attach to the current one and restore our gate after
            // its Awake() reset the delegate.
            if (!ReferenceEquals(cameraCtrl, _cameraCtrl))
            {
                _cameraCtrl = cameraCtrl;
                cameraCtrl.zoomCondition = _zoomCondition;
                Logger.LogInfo("Wheel zoom attached to the studio camera.");
            }
            else if (cameraCtrl.zoomCondition != _zoomCondition)
            {
                cameraCtrl.zoomCondition = _zoomCondition;
            }

            if (!Enabled.Value)
            {
                return;
            }

            // Read the same axis as CameraControl.InputMouseWheelZoomProc. The
            // value is only used here to compute the speed for this frame; the
            // game applies the actual dolly in LateUpdate.
            float axis = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(axis) < 0.0001f)
            {
                return;
            }

            Studio.CameraControl.CameraData data = cameraCtrl.Export();
            float distance = Mathf.Abs(data.distance.z);

            // Floor keeps zoom-out usable if the camera sits exactly on its
            // pivot (distance 0), where a strictly proportional step would be 0.
            float step = Mathf.Max(distance, 1f) * (StepPercent.Value / 100f);
            float speed = step / AxisUnitsPerNotch;

            float multiplier = 1f;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                multiplier *= FineMultiplier.Value;
            }
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                multiplier *= FastMultiplier.Value;
            }

            speed *= multiplier;
            if (InvertDirection.Value)
            {
                speed = -speed;
            }

            cameraCtrl.zoomSpeed = speed;
        }

        private static bool IsZoomAllowed()
        {
            if (!Enabled.Value)
            {
                return false;
            }

            if (BlockOnUi.Value && EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                return false;
            }

            if (BlockOnGuide.Value && Singleton<Studio.GuideObjectManager>.IsInstance() &&
                Singleton<Studio.GuideObjectManager>.Instance.isOperationTarget)
            {
                return false;
            }

            if (BlockNearExtraGizmo.Value && ExtraMoveAxisHovered())
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// HS2_StudioExtraMoveAxis puts a "CustomManipulatorGizmo" in the
        /// bottom-right corner and cycles FK bones on wheel input when the
        /// cursor is within 20% of the screen height of it. Match that zone so
        /// both features never react to the same notch.
        /// </summary>
        private static bool ExtraMoveAxisHovered()
        {
            // zoomCondition is polled every LateUpdate; only pay for the
            // Find()/projection work on frames that actually carry a wheel notch.
            if (Mathf.Abs(Input.GetAxis("Mouse ScrollWheel")) < 0.0001f)
            {
                return false;
            }

            if (_cameraCtrl == null)
            {
                return false;
            }

            Camera camera = _cameraCtrl.mainCmaera;
            Transform gizmo = FindExtraGizmo(camera);
            if (gizmo == null)
            {
                camera = Camera.main;
                gizmo = FindExtraGizmo(camera);
            }
            if (gizmo == null || camera == null)
            {
                return false;
            }

            Vector3 screenPos = camera.WorldToScreenPoint(gizmo.position);
            if (screenPos.z <= 0f)
            {
                return false;
            }

            Vector2 mouse = Input.mousePosition;
            return Vector2.Distance(mouse, new Vector2(screenPos.x, screenPos.y)) <= Screen.height * 0.2f;
        }

        private static Transform FindExtraGizmo(Camera camera)
        {
            if (camera == null)
            {
                return null;
            }

            Transform gizmo = camera.transform.Find("CustomManipulatorGizmo");
            if (gizmo == null || !gizmo.gameObject.activeInHierarchy)
            {
                return null;
            }

            return gizmo;
        }
    }
}
