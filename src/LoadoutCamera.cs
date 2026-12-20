using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LoadoutCamera
{
    [BepInPlugin(Id, "Loadout Camera", "1.3.2")]
    [DefaultExecutionOrder(31000)]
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
        private static Aircraft aircraft;
        private static LoadoutSelector selector;
        private static Transform[] previewNodes;
        private static RectTransform liftControl;
        private static RectTransform liftHandle;
        private static TMP_Text liftStatus;
        private static Image liftTrack;
        private static bool raised, rebuild;
        private static float liftProgress, liftHeight;
        private static int viewFrame = -1;
        private static Camera sceneCamera;
        private static readonly Color green = new Color32(99,220,125,255);
        private static readonly Color white = new Color32(231,241,234,255);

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
                Logger.LogInfo("Loadout camera ready (right-drag, scroll, Lift aircraft).");
            }
            catch (Exception ex)
            {
                patches.UnpatchSelf();
                Logger.LogError(ex);
            }
        }

        private void Start()
        {
            // Optional compatibility. UI Plus projects world points into the same camera.
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var markers = a.GetType("UIPlus.Hangar.PylonMarkers", false);
                if (markers == null) continue;
                var project = AccessTools.Method(markers, "Project",
                    new Type[]{typeof(Camera), typeof(Vector3), typeof(Vector2).MakeByRefType()});
                if (project != null && AccessTools.Field(markers, "_aircraft") != null)
                    patches.Patch(project, prefix: new HarmonyMethod(typeof(Plugin), "LiftMarker"));
                break;
            }
        }

        private static void LiftMarker(Aircraft ____aircraft, ref Vector3 __1)
        {
            if (liftHeight > 0 && aircraft && ____aircraft == aircraft) __1.y += liftHeight;
        }

        private void OnDestroy()
        {
            ClearPreview();
            if (patches != null) patches.UnpatchSelf();
        }

        private static void ClearPreview()
        {
            if (selector) selector.onLoadoutChange -= Changed;
            if (liftControl)
            {
                liftControl.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(liftControl.gameObject);
            }
            liftControl = null;
            selector = null;
            aircraft = null;
            previewNodes = null;
            raised = false;
            liftHeight = liftProgress = 0f;
            sceneCamera = null;
            viewFrame = -1;
            ReleaseGraphics();
            pending = null;
            menu = null;
            preview = null;
            zoom = desiredZoom = 1f;
            dragging = rightHeld = false;
        }

        private static void BindPreview(AircraftSelectionMenu __instance, Aircraft ___previewAircraft,
            Transform[] ___aircraftPreview, LoadoutSelector ___loadoutSelector, TMP_Text ___loadoutValue)
        {
            ClearPreview();
            if (!___previewAircraft || ___previewAircraft.networked) return;
            menu = __instance;
            aircraft = ___previewAircraft;
            preview = aircraft.transform;
            previewNodes = ___aircraftPreview;
            selector = ___loadoutSelector;
            if (selector) selector.onLoadoutChange += Changed;
            if (___loadoutValue) BuildSwitch(___loadoutValue);
        }

        // The menu keeps multiple physically independent rigidbodies for wings,
        // landing gear, etc. Render their current poses at a common offset.
        // The aircraft, colliders and all joint anchors stay on the apron.
        private sealed class Surface
        {
            public Renderer source;
            public MeshFilter filter;
            public SkinnedMeshRenderer skin;
            public Mesh baked;
            public bool skip;
            public MeshRenderer copy;
            public MeshFilter geometry;
            public Material[] assigned;
            public bool hadProperties;
        }
        // Lights and local-space lamp particles can share a transform. Keep the
        // original URP lights and blink effects, moving only pure visual branches.
        private struct Lamp
        {
            public Transform anchor;
            public Vector3 local;
        }
        private static readonly List<Lamp> lamps = new List<Lamp>();
        private static readonly List<Surface> surfaces = new List<Surface>();
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static readonly List<Material> materials = new List<Material>();
        private static MaterialPropertyBlock block, indexedBlock;
        private static int refreshFrame;
        private static bool drawing;
        private static GameObject display;

        private static void Changed()
        {
            rebuild = true;
            refreshFrame = Time.frameCount + 3;
        }

        private static void RestoreVisible()
        {
            foreach (var r in hidden) if (r) r.forceRenderingOff = false;
            hidden.Clear();
        }

        private static void DropCache()
        {
            RestoreVisible();
            if (display)
            {
                display.SetActive(false);
                UnityEngine.Object.Destroy(display);
                display = null;
            }
            foreach (var item in surfaces) if (item.baked) UnityEngine.Object.Destroy(item.baked);
            foreach (var lamp in lamps)
                if (lamp.anchor) lamp.anchor.localPosition = lamp.local;
            lamps.Clear();
            surfaces.Clear();
            materials.Clear();
        }

        private static void ReleaseGraphics()
        {
            drawing = false;
            DropCache();
        }

        private static bool IsLampBranch(Transform anchor)
        {
            if (!anchor.parent) return false;
            foreach (var c in anchor.GetComponentsInChildren<Component>(true))
            {
                if (c is Transform || c is Light || c is ParticleSystemRenderer || c is MeshFilter) continue;
                if (c is ParticleSystem && ((ParticleSystem)c).main.simulationSpace == ParticleSystemSimulationSpace.Local) continue;
                if (c && c.GetType().Name == "UniversalAdditionalLightData") continue;
                // Never move a physical part, a mesh or an arbitrary script.
                return false;
            }
            return true;
        }

        private static bool HasAncestor(Transform node, HashSet<Transform> set)
        {
            for (var p = node.parent; p; p = p.parent)
                if (set.Contains(p)) return true;
            return false;
        }

        private static void Gather()
        {
            DropCache();
            display = new GameObject("Loadout Camera (visuals only)");
            display.hideFlags = HideFlags.HideAndDontSave;
            var roots = new HashSet<Transform>();
            roots.Add(preview);
            if (previewNodes != null)
                foreach (var tr in previewNodes) if (tr) roots.Add(tr);
            // Aerodynamic mounts such as the C-75 AESA and EW-25 radome
            // detach from the aircraft hierarchy after the menu snapshots it.
            var weapons = aircraft.weaponManager;
            if (weapons && weapons.hardpointSets != null)
                foreach (var set in weapons.hardpointSets)
                {
                    if (set == null || set.hardpoints == null) continue;
                    foreach (var point in set.hardpoints)
                    {
                        if (point == null) continue;
                        var mount = point.GetSpawnedPrefab();
                        if (mount) roots.Add(mount.transform);
                    }
                }
            var equipment = AccessTools.Field(typeof(Aircraft),"groundEquipment").GetValue(aircraft) as GameObject[];
            var leave = new HashSet<Transform>();
            if (equipment != null)
                foreach (var go in equipment)
                    if (go) foreach (var node in go.GetComponentsInChildren<Transform>(true)) leave.Add(node);
            var effects = new HashSet<Transform>();
            var lods = new HashSet<Renderer>();
            var high = new HashSet<Renderer>();
            foreach (var tr in roots)
            {
                if (HasAncestor(tr, roots) || leave.Contains(tr)) continue;
                foreach (var light in tr.GetComponentsInChildren<Light>(true))
                    if (!leave.Contains(light.transform)) effects.Add(light.transform);
                foreach (var group in tr.GetComponentsInChildren<LODGroup>(true))
                {
                    if (!group.enabled) continue;
                    var levels = group.GetLODs();
                    for (int i=0;i<levels.Length;i++)
                        foreach (var r in levels[i].renderers)
                            if (r) (i==0 ? high : lods).Add(r);
                }
                foreach (var r in tr.GetComponentsInChildren<Renderer>(true))
                {
                    if (leave.Contains(r.transform)) continue;
                    if (r is ParticleSystemRenderer)
                    {
                        // The Q-4D wing lights use particles without a Light.
                        var mat = r.sharedMaterial;
                        if ((mat && mat.name.StartsWith("lights_", StringComparison.OrdinalIgnoreCase)) ||
                            r.name.IndexOf("light", StringComparison.OrdinalIgnoreCase) >= 0)
                            effects.Add(r.transform);
                        continue;
                    }
                    var skin = r as SkinnedMeshRenderer;
                    var filter = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null;
                    if (!skin && !filter) continue;
                    surfaces.Add(new Surface { source=r, skin=skin, filter=filter });
                }
            }
            // A lamp may also contain a child spotlight. Apply the offset once.
            effects.RemoveWhere(t => !IsLampBranch(t));
            foreach (var t in effects)
                if (!HasAncestor(t, effects)) lamps.Add(new Lamp { anchor = t, local = t.localPosition });
            foreach (var s in surfaces) s.skip = lods.Contains(s.source) && !high.Contains(s.source);
            if (block == null) { block = new MaterialPropertyBlock(); indexedBlock = new MaterialPropertyBlock(); }
            rebuild = false;
        }

        private static void ShowSurface(Surface s, Mesh mesh)
        {
            var r = s.source;
            if (!s.copy)
            {
                // Never instantiate the source object. Only the two visual
                // components and shared assets belong in the elevated view.
                var go = new GameObject(r.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(display.transform,false);
                go.layer = r.gameObject.layer;
                s.geometry = go.GetComponent<MeshFilter>();
                s.copy = go.GetComponent<MeshRenderer>();
                s.copy.shadowCastingMode = r.shadowCastingMode;
                s.copy.receiveShadows = r.receiveShadows;
                s.copy.renderingLayerMask = r.renderingLayerMask;
                s.copy.sortingLayerID = r.sortingLayerID;
                s.copy.sortingOrder = r.sortingOrder;
                s.copy.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            if (s.geometry.sharedMesh != mesh) s.geometry.sharedMesh = mesh;
            var src = r.transform;
            var dest = s.copy.transform;
            dest.SetPositionAndRotation(src.position+Vector3.up*liftHeight,src.rotation);
            // BakeMesh(false) already includes the rig scale in its vertex
            // positions. Reapplying lossyScale enlarges the CI-22 main gear
            // by 108x. Static mesh filters still need their transform scale.
            dest.localScale = s.skin ? Vector3.one : src.lossyScale;
            r.GetSharedMaterials(materials);
            bool dirty = s.assigned == null || materials.Count != s.assigned.Length;
            for (int k=0;!dirty && k<materials.Count;k++) dirty = materials[k] != s.assigned[k];
            if (dirty)
            {
                s.assigned = materials.ToArray();
                s.copy.sharedMaterials = s.assigned;
            }
            if (r.HasPropertyBlock() || s.hadProperties)
            {
                r.GetPropertyBlock(block);
                s.copy.SetPropertyBlock(block.isEmpty ? null : block);
                for (int k=0;k<materials.Count;k++)
                {
                    r.GetPropertyBlock(indexedBlock,k);
                    s.copy.SetPropertyBlock(indexedBlock.isEmpty ? null : indexedBlock,k);
                }
                s.hadProperties = r.HasPropertyBlock();
            }
            if (!s.copy.enabled) s.copy.enabled = true;
        }

        private static void DrawPreview()
        {
            if (!sceneCamera || !aircraft || aircraft.networked) return;
            try
            {
                RestoreVisible();
                if (rebuild || Time.frameCount == refreshFrame) Gather();
                var offset = Vector3.up * liftHeight;
                foreach (var lamp in lamps)
                {
                    var t = lamp.anchor;
                    if (t && t.parent) t.position = t.parent.TransformPoint(lamp.local) + offset;
                }
                for (int i=0;i<surfaces.Count;i++)
                {
                    var s = surfaces[i];
                    var r = s.source;
                    if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy)
                    {
                        if (s.copy && s.copy.enabled) s.copy.enabled = false;
                        continue;
                    }
                    hidden.Add(r);
                    r.forceRenderingOff = true;
                    if (s.skip) continue;
                    Mesh mesh;
                    if (s.skin)
                    {
                        if (!s.skin.sharedMesh) { if (s.copy) s.copy.enabled = false; continue; }
                        if (!s.baked) { s.baked = new Mesh(); s.baked.MarkDynamic(); }
                        s.skin.BakeMesh(s.baked, false);
                        mesh = s.baked;
                    }
                    else mesh = s.filter ? s.filter.sharedMesh : null;
                    if (mesh && mesh.subMeshCount>0) ShowSurface(s,mesh);
                    else if (s.copy) s.copy.enabled = false;
                }
            }
            catch (Exception ex)
            {
                ReleaseGraphics();
                raised = false;
                liftProgress = liftHeight = 0f;
                if (liftControl) UpdateSwitch();
                Debug.LogWarning("[Loadout Camera] Lift disabled: " + ex);
            }
        }

        private void Update()
        {
            if (ReferenceEquals(menu,null)) return;
            if (hidden.Count != 0) RestoreVisible();
            if (!menu || !preview || !menu.isActiveAndEnabled) { ClearPreview(); return; }
            if (display && Time.frameCount-viewFrame>1)
            {
                ReleaseGraphics();
                liftProgress = liftHeight = 0f;
            }
            if (liftControl) PositionSwitch();
        }

        private static RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max,
            float left, float bottom, float right, float top)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent,false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = new Vector2(left,bottom);
            rt.offsetMax = new Vector2(right,top);
            return rt;
        }

        private static Image Paint(RectTransform rt, Color color)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private static TMP_Text Label(RectTransform rt, TMP_Text sample, string text, TextAlignmentOptions align)
        {
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = sample.font;
            label.fontSize = 18f;
            label.alignment = align;
            label.color = white;
            label.text = text;
            return label;
        }

        private static void BuildSwitch(TMP_Text sample)
        {
            Transform panel = sample.transform;
            while (panel && panel.name != "RightPanel") panel = panel.parent;
            if (!panel) return;
            var end = new Vector2(1f,0f);
            liftControl = Box(panel,"LoadoutCameraLift",Vector2.up,Vector2.one,5,4,-5,42);
            liftControl.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Paint(liftControl,new Color32(129,149,150,189)).raycastTarget = true;
            var face = Paint(Box(liftControl,"Face",Vector2.zero,Vector2.one,1,1,-1,-1),new Color32(24,30,31,237));
            var button = liftControl.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.48f,1.63f,1.55f);
            colors.pressedColor = new Color(.65f,.85f,.74f);
            colors.fadeDuration = .07f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            Label(Box(liftControl,"Caption",Vector2.zero,Vector2.one,10,0,-103,0),sample,"Lift aircraft",TextAlignmentOptions.MidlineLeft);
            liftStatus = Label(Box(liftControl,"State",end,Vector2.one,-110,0,-64,0),sample,"",TextAlignmentOptions.MidlineRight);
            liftTrack = Paint(Box(liftControl,"Track",end,Vector2.one,-53,9,-11,-9),green);
            liftHandle = Box(liftTrack.transform,"Handle",Vector2.zero,Vector2.up,0,3,14,-3);
            Paint(liftHandle,white);
            button.onClick.AddListener(ToggleLift);
            UpdateSwitch();
            PositionSwitch();
        }

        private static void PositionSwitch()
        {
            var other = liftControl.parent.Find("PylonLabelsSwitch");
            float y = other && other.gameObject.activeSelf ? 46f : 4f;
            if (liftControl.offsetMin.y == y) return;
            liftControl.offsetMin = new Vector2(5,y);
            liftControl.offsetMax = new Vector2(-5,y+38);
        }

        private static void ToggleLift()
        {
            if (!aircraft || aircraft.networked || !menu || !menu.isActiveAndEnabled) return;
            raised = !raised;
            if (raised) rebuild = true;
            UpdateSwitch();
        }

        private static void UpdateSwitch()
        {
            liftStatus.text = raised ? "ON" : "OFF";
            liftStatus.color = raised ? green : white;
            liftTrack.color = raised ? new Color32(48,148,80,255) : new Color32(79,92,98,255);
            liftHandle.anchoredPosition = new Vector2(raised ? 32 : 10,0);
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
            pitch = Mathf.Clamp(pitch - delta.y * 100f, raised ? -90f : 0f, raised ? 90f : MaxPitch);
        }

        // Between MoveCamera's input and the actual pivot rotation. Keep the game's
        // Free Look controls, distance smoothing, target tracking and fixed views.
        private static void ApplyOrbit(CameraSelectionState __instance, ref float ___orbitalAngle,
            ref float ___cameraHeight, ref bool ___manualViewMode)
        {
            if (!ReferenceEquals(pending, __instance)) return;
            if (!mouseFrame && ___manualViewMode && liftProgress == 0f && !raised) return;
            ___orbitalAngle = yaw;
            ___cameraHeight = pitch / MaxPitch;
            ___manualViewMode = previousManual;
        }

        // MoveCamera has updated the pivot yaw and smoothed the viewing distance.
        // Rotate a radius around the preview's own origin. Position and aim use
        // the same point in the same frame, even when the mouse moves quickly.
        private static void CenterPreview(CameraSelectionState __instance, CameraStateManager __0,
            ref float ___cameraHeight, float ___cameraDistance, float ___viewDistance)
        {
            if (!ReferenceEquals(pending, __instance)) return;
            pending = null;
            if (!preview || ___cameraDistance <= 0f) return;

            var flat = Vector3.ProjectOnPlane(__0.cameraPivot.forward, Vector3.up).normalized;
            if (flat.sqrMagnitude < 0.5f) return;
            viewFrame = Time.frameCount;
            sceneCamera = __0.mainCamera;
            if (!sceneCamera || !aircraft || aircraft.networked) raised = false;
            liftProgress = Mathf.MoveTowards(liftProgress, raised ? 1f : 0f, 2.5f * Time.unscaledDeltaTime);
            float blend = Mathf.SmoothStep(0f,1f,liftProgress);
            // Leave room beneath even at maximum zoom-out. During descent, pitch
            // returns to level before the camera can pass below the ground.
            liftHeight = blend * (Mathf.Max(___viewDistance,___cameraDistance) * 2.1f + 6f);
            if (liftHeight > 0f && !drawing)
            {
                drawing = rebuild = true;
            }
            else if (liftHeight <= 0f && drawing) ReleaseGraphics();
            // Scale the model-specific radius without changing the map camera's zoom or FOV.
            zoom = Mathf.Lerp(zoom, desiredZoom, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (Mathf.Abs(desiredZoom - zoom) < 0.0001f) zoom = desiredZoom;
            float radius = 1.4f * ___cameraDistance * zoom;
            float minAngle = -Mathf.Asin(Mathf.Clamp01(liftHeight / radius)) * Mathf.Rad2Deg;
            if (!raised) minAngle = Mathf.Max(minAngle, -90f * blend);
            float angle = Mathf.Clamp(___cameraHeight * MaxPitch, minAngle, MaxPitch + 10f * blend);
            ___cameraHeight = angle / MaxPitch;
            float elevation = angle * Mathf.Deg2Rad;
            var radial = flat * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
            var up = Vector3.up * Mathf.Cos(elevation) - flat * Mathf.Sin(elevation);
            var position = preview.position + Vector3.up * liftHeight + radial * radius;
            __0.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-radial, up));
            if (drawing) DrawPreview();
        }
    }
}
