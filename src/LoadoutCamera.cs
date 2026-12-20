using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LoadoutCamera
{
    [BepInPlugin(Id, "Loadout Camera", "1.2.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Id = "local.nuclearoption.loadoutcamera";
        private Harmony patches;
        private static AircraftSelectionMenu menu;
        private static Transform preview;
        private static CameraSelectionState pending;
        private static bool dragging, rightHeld, mouseFrame, previousManual;
        private static int lastFrame;
        private static Vector2 previous;
        private const float MaxPitch = 80f;
        private static float yaw, pitch;
        private static float zoom = 1f, desiredZoom = 1f;
        private static readonly List<RaycastResult> hits = new List<RaycastResult>();

        private void Awake()
        {
            patches = new Harmony(Id);
            try
            {
                patches.Patch(AccessTools.Method(typeof(CameraSelectionState), "UpdateOrbit"),
                    prefix: new HarmonyMethod(typeof(Plugin), "ApplyOrbit"));
                patches.Patch(AccessTools.Method(typeof(CameraSelectionState), "MoveCamera"),
                    prefix: new HarmonyMethod(typeof(Plugin), "ReadOrbit"),
                    postfix: new HarmonyMethod(typeof(Plugin), "CenterPreview"));
                patches.Patch(AccessTools.Method(typeof(AircraftSelectionMenu), "DestroyPreviewAircraft"),
                    prefix: new HarmonyMethod(typeof(Plugin), "ClearPreview"));
                patches.Patch(AccessTools.Method(typeof(AircraftSelectionMenu), "SpawnPreview"),
                    postfix: new HarmonyMethod(typeof(Plugin), "BindPreview"));
                Logger.LogInfo("Centered loadout camera ready (drag to orbit and tilt, scroll to zoom).");
            }
            catch (Exception ex)
            {
                patches.UnpatchSelf();
                Logger.LogError(ex);
            }
        }

        private void OnDestroy()
        {
            ClearPreview();
            if (patches != null) patches.UnpatchSelf();
        }

        private static void ClearPreview()
        {
            pending = null;
            menu = null;
            preview = null;
            zoom = desiredZoom = 1f;
            dragging = rightHeld = false;
        }

        private static void BindPreview(AircraftSelectionMenu __instance, Aircraft ___previewAircraft)
        {
            ClearPreview();
            if (!___previewAircraft) return;
            menu = __instance;
            preview = ___previewAircraft.transform;
        }

        // Check the start of a drag and each wheel event. An active drag may cross a control.
        private static bool OnControl(Vector2 position)
        {
            var events = EventSystem.current;
            if (!events) return false;
            var click = new PointerEventData(events) {
                position = position, button = PointerEventData.InputButton.Right
            };
            events.RaycastAll(click, hits);
            // A transparent overlay can be listed ahead of a live slider.
            bool blocked = false;
            foreach (var hit in hits)
            {
                var item = hit.gameObject;
                if (!item) continue;
                var control = item.GetComponentInParent<Selectable>();
                var list = item.GetComponentInParent<ScrollRect>();
                if ((control && control.isActiveAndEnabled) || (list && list.isActiveAndEnabled))
                {
                    blocked = true;
                    break;
                }
            }
            hits.Clear();
            return blocked;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ReadMouse(out Vector2 position, out bool down, out bool held, out float wheel)
        {
            position = Input.mousePosition;
            down = Input.GetMouseButtonDown(1);
            held = Input.GetMouseButton(1);
            wheel = Input.mouseScrollDelta.y;
            return Application.isFocused;
        }

        // MoveCamera also runs for map targets. Only capture a live aircraft menu preview.
        private static void ReadOrbit(CameraSelectionState __instance, Transform ___target,
            float ___orbitalAngle, float ___cameraHeight, bool ___manualViewMode)
        {
            pending = null;
            if (!menu || !menu.isActiveAndEnabled || !preview || preview != ___target)
            {
                dragging = rightHeld = false;
                return;
            }

            pending = __instance;
            yaw = ___orbitalAngle;
            pitch = ___cameraHeight * MaxPitch;
            previousManual = ___manualViewMode;
            Vector2 point;
            bool down, held;
            float wheel;
            bool focused = ReadMouse(out point, out down, out held, out wheel);
            mouseFrame = held || rightHeld || !focused;
            rightHeld = held;
            if (Time.frameCount - lastFrame > 1 || !focused || !held) dragging = false;
            lastFrame = Time.frameCount;
            if (!focused) return;

            bool scroll = wheel != 0f && point.x >= 0f && point.x < Screen.width &&
                          point.y >= 0f && point.y < Screen.height;
            bool overUI = (scroll || down) && OnControl(point);
            if (scroll && !overUI)
                desiredZoom = Mathf.Clamp(desiredZoom * Mathf.Pow(0.9f, wheel), 0.65f, 1.5f);

            if (!held) return;
            if (down)
            {
                dragging = !overUI;
                previous = point;
            }
            if (!dragging) return;

            var delta = (point - previous) / Mathf.Max(1, Screen.height);
            previous = point;
            yaw += delta.x * 240f;
            pitch = Mathf.Clamp(pitch - delta.y * 100f, 0f, MaxPitch);
        }

        // Between MoveCamera's input and the actual pivot rotation. Keep the game's
        // Free Look controls, distance smoothing, target tracking and fixed views.
        private static void ApplyOrbit(CameraSelectionState __instance, ref float ___orbitalAngle,
            ref float ___cameraHeight, ref bool ___manualViewMode)
        {
            if (!ReferenceEquals(pending, __instance)) return;
            if (!mouseFrame && ___manualViewMode) return;
            ___orbitalAngle = yaw;
            ___cameraHeight = pitch / MaxPitch;
            ___manualViewMode = previousManual;
        }

        // MoveCamera has updated the pivot yaw and smoothed the viewing distance.
        // Rotate a radius around the preview's own origin. Position and aim use
        // the same point in the same frame, even when the mouse moves quickly.
        private static void CenterPreview(CameraSelectionState __instance, CameraStateManager __0,
            float ___cameraHeight, float ___cameraDistance)
        {
            if (!ReferenceEquals(pending, __instance)) return;
            pending = null;
            if (!preview || ___cameraDistance <= 0f) return;

            var flat = Vector3.ProjectOnPlane(__0.cameraPivot.forward, Vector3.up).normalized;
            if (flat.sqrMagnitude < 0.5f) return;
            float elevation = Mathf.Clamp01(___cameraHeight) * MaxPitch * Mathf.Deg2Rad;
            var radial = flat * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
            // Scale the model-specific radius without changing the map camera's zoom or FOV.
            zoom = Mathf.Lerp(zoom, desiredZoom, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (Mathf.Abs(desiredZoom - zoom) < 0.0001f) zoom = desiredZoom;
            var position = preview.position + radial * (1.4f * ___cameraDistance * zoom);
            __0.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-radial, Vector3.up));
        }
    }
}
