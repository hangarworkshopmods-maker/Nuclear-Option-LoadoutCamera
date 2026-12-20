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
    [BepInPlugin(Id, "Loadout Camera", "1.5.1")]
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
        private static RectTransform flightControl;
        private static RectTransform bayControl;
        private static bool baysOpen, baysOnly;
        private static bool raised, rebuild, flight;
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
                Logger.LogInfo("Loadout Camera ready (right-drag, scroll, Lift Aircraft, Flight Mode, Open Weapon Bays).");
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
            if (flightControl)
            {
                flightControl.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(flightControl.gameObject);
            }
            if (bayControl)
            {
                bayControl.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(bayControl.gameObject);
            }
            bayControl = null;
            baysOpen = baysOnly = false;
            bayDoors.Clear();
            flightControl = null;
            flight = false;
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
            FindWeaponBays();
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
            public FlightPose pose;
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
            foreach (var light in landingLights) if (light) light.SetActive(true);
            landingLights.Clear();
            poses.Clear();
            tracks.Clear();
            linkages.Clear();
            surfaces.Clear();
            materials.Clear();
        }

        private static void ReleaseGraphics()
        {
            drawing = false;
            clocks.Clear();
            moving = false;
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

        // Each component has its own reversible clock. Loadout changes rebuild
        // the renderers, but don't rewind a half-folded leg or a closing canopy.
        private sealed class Motion
        {
            public float seconds, travel, doors, returnRate;
            public float Fraction { get { return Mathf.Clamp01(seconds / travel); } }
            public float DoorClosure { get { return Mathf.Clamp01(seconds - travel); } }
        }

        private static readonly Dictionary<Component,Motion> clocks = new Dictionary<Component,Motion>();
        private static readonly List<Action> tracks = new List<Action>();
        private static readonly List<Action> linkages = new List<Action>();
        private static bool moving;
        private static int motionFrame = -1;

        private static Motion Clock(Component part, float travel, float doors = 0f, float returnRate = 1f)
        {
            Motion m;
            if (!clocks.TryGetValue(part, out m)) clocks[part] = m = new Motion();
            m.travel = Mathf.Max(.01f, travel);
            m.doors = doors;
            m.returnRate = returnRate;
            return m;
        }

        private static void AdvanceFlight()
        {
            if (!moving || motionFrame == Time.frameCount) return;
            motionFrame = Time.frameCount;
            bool active = flight;
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            foreach (var m in clocks.Values)
            {
                float rate = flight ? 1f : m.returnRate * (raised ? 1f : 4f);
                m.seconds = Mathf.MoveTowards(m.seconds, flight ? m.travel + m.doors : 0f, dt * rate);
                active |= m.seconds > 0f;
            }
            if (!active)
            {
                moving = false;
                rebuild = true;
                clocks.Clear();
            }
        }

        // A pose maps the source pivot to a different position and orientation
        // in the lifted model. Never drive the live gear, joints or flight inputs.
        private sealed class FlightPose
        {
            public Transform pivot;
            public FlightPose parent;
            public Vector3? localPosition;
            public Quaternion? localRotation;
            public Quaternion? worldRotation;
            public Vector3? worldPosition;
            public bool stowed;
            public int frame = -1;
            public Quaternion rotation;
            public Vector3 translation;

            public void Update()
            {
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                var basis = pivot.parent;
                var target = localPosition.HasValue && basis ? basis.TransformPoint(localPosition.Value) : pivot.position;
                var orientation = localRotation.HasValue && basis ? basis.rotation * localRotation.Value : pivot.rotation;
                if (parent != null)
                {
                    parent.Update();
                    target = parent.rotation * target + parent.translation;
                    orientation = parent.rotation * orientation;
                }
                rotation = (worldRotation ?? orientation) * Quaternion.Inverse(pivot.rotation);
                translation = (worldPosition ?? target) - rotation * pivot.position;
            }
        }

        private static readonly Dictionary<Transform,FlightPose> poses = new Dictionary<Transform,FlightPose>();
        private static readonly List<GameObject> landingLights = new List<GameObject>();

        private static FlightPose PoseFor(Transform t)
        {
            FlightPose result;
            for (; t; t = t.parent)
                if (poses.TryGetValue(t, out result)) return result;
            return null;
        }

        private static FlightPose Pose(Transform t)
        {
            FlightPose result;
            if (!poses.TryGetValue(t, out result)) poses[t] = result = new FlightPose { pivot = t };
            return result;
        }

        private static void Retract(Transform t, Motion m, Quaternion? rotation, Vector3? position = null)
        {
            if (!t || !t.parent) return;
            var pose = Pose(t);
            tracks.Add(() => {
                if (!t) return;
                if (rotation.HasValue) pose.localRotation = Quaternion.Slerp(t.localRotation, rotation.Value, m.Fraction);
                if (position.HasValue) pose.localPosition = Vector3.Lerp(t.localPosition, position.Value, m.Fraction);
            });
        }

        // These are serialized model settings, looked up once per preview rebuild.
        private static T Read<T>(object instance, string name)
        {
            if (instance == null) return default(T);
            var f = instance.GetType().GetField(name, System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f == null) return default(T);
            var value = f.GetValue(instance);
            return value is T ? (T)value : default(T);
        }

        // Project a point through its moving ancestors. In particular a stay
        // can be attached to a moving leg while its far pin stays on the airframe.
        private static Vector3 Point(Transform t, out Quaternion delta, bool parentOnly = false)
        {
            var p = PoseFor(parentOnly ? t.parent : t);
            if (p == null) { delta = Quaternion.identity; return t.position; }
            p.Update();
            delta = p.rotation;
            return delta * t.position + p.translation;
        }

        private static void FollowPin(Transform arm, Transform pin)
        {
            var pose = Pose(arm);
            linkages.Add(() => {
                if (!arm || !pin) return;
                Quaternion unused;
                var direction = Point(pin, out unused) - Point(arm, out unused, true);
                if (direction.sqrMagnitude > .000001f)
                    pose.worldRotation = Quaternion.LookRotation(direction, Vector3.up);
            });
        }

        // The two torque links must meet at one elbow as the oleo unloads.
        // Keep their original bend direction and clamp roundoff at full extension.
        private static void TorqueLinks(object joint)
        {
            var first = Read<Transform>(joint, "hinge1");
            var second = Read<Transform>(joint, "hinge2");
            float a = Read<float>(joint, "a"), b = Read<float>(joint, "b");
            if (!first || !second || a <= 0f || b <= 0f) return;
            var p = Pose(first);
            var q = Pose(second);
            linkages.Add(() => {
                if (!first || !second) return;
                Quaternion r1, r2;
                var x = Point(first, out r1, true);
                var y = Point(second, out r2, true);
                float span = Vector3.Distance(x, y);
                if (span < .0001f) return;
                var axis = (y - x) / span;
                float along = (span * span + a * a - b * b) / (2f * span);
                var bend = Vector3.ProjectOnPlane(r1 * first.forward, axis).normalized;
                var elbow = x + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                p.worldRotation = Quaternion.FromToRotation(r1 * first.forward, elbow - x) * r1 * first.rotation;
                q.worldRotation = Quaternion.FromToRotation(r2 * second.forward, elbow - y) * r2 * second.rotation;
            });
        }

        private static void GearPose(LandingGear gear)
        {
            var hinge = Read<Transform>(gear, "gearHinge");
            float angle = Read<float>(gear, "foldDegrees");
            float speed = Mathf.Abs(Read<float>(gear, "foldSpeed"));
            var travel = Read<Vector3>(gear, "hingeFoldMotion");
            if (!hinge || (Mathf.Abs(angle) < .001f && travel.sqrMagnitude < .000001f)) return;
            var doors = Read<System.Collections.IList>(gear, "gearDoors");
            float duration = speed > .001f && Mathf.Abs(angle) > .001f ? Mathf.Abs(angle) / speed : 3f;
            var m = Clock(gear, duration, doors != null && doors.Count > 0 ? 1f : 0f);
            var basePos = Read<Vector3>(gear, "hingeBasePos");
            var baseAngles = Read<Vector3>(gear, "hingeBaseAngles");
            var leg = Pose(hinge);
            tracks.Add(() => {
                leg.localRotation = Quaternion.Euler(baseAngles + Vector3.right * (angle * m.Fraction));
                leg.localPosition = basePos + travel * m.Fraction;
            });
            var strut = Read<Transform>(gear, "strutRotationTransform");
            float turn = Read<float>(gear, "strutRotation");
            if (strut && strut != hinge)
            {
                var swivel = Pose(strut);
                tracks.Add(() => swivel.localRotation = Quaternion.AngleAxis(turn * m.Fraction, Vector3.up));
            }
            var stop = Read<GameObject>(gear, "bumpStop");
            var wheel = Read<GameObject>(gear, "unsprung");
            if (stop && wheel && wheel.transform.parent && wheel.transform != hinge)
            {
                var axle = wheel.transform;
                var suspension = Pose(axle);
                float stroke = Read<float>(gear, "suspensionTravel");
                float drop = stroke - Read<float>(gear, "wheelRadius");
                tracks.Add(() => {
                    if (!axle || !axle.parent || !stop) return;
                    var extended = stop.transform.position - stop.transform.up * drop;
                    if ((extended - axle.position).sqrMagnitude <= stroke * stroke)
                        suspension.localPosition = axle.parent.InverseTransformPoint(
                            Vector3.Lerp(axle.position, extended, Mathf.SmoothStep(0f, 1f, m.seconds / .35f)));
                });
            }
            var parts = Read<Array>(gear, "movingParts");
            if (parts != null)
                foreach (var part in parts)
                {
                    var arm = Read<Transform>(part, "transform");
                    if (!arm) continue;
                    var pin = Read<Transform>(part, "target");
                    var angles = Read<Vector3>(part, "foldAngles");
                    if (angles != Vector3.zero)
                    {
                        var p = Pose(arm);
                        tracks.Add(() => p.localRotation = Quaternion.Euler(angles * m.Fraction));
                    }
                    else if (pin) FollowPin(arm, pin);
                }
            var joints = Read<Array>(gear, "joints");
            if (joints != null) foreach (var joint in joints) TorqueLinks(joint);
            if (doors == null) return;
            foreach (var door in doors)
            {
                var leaf = Read<Transform>(door, "transform");
                if (!leaf) continue;
                var p = Pose(leaf);
                var open = Read<Vector3>(door, "openAngle");
                var closed = Read<Vector3>(door, "closedAngle");
                tracks.Add(() => p.localRotation = Quaternion.Euler(Vector3.Lerp(open, closed, m.DoorClosure)));
            }
        }

        // A bay can span multiple stations and several detached preview bodies.
        // Follow the hardpoint references, excluding cargo ramps and empty pivots.
        private sealed class BayHinge
        {
            public float angle, openSpeed, closeSpeed, amount;
            public Vector3 basis;
        }

        private static readonly Dictionary<BayDoor,BayHinge> bayDoors = new Dictionary<BayDoor,BayHinge>();

        private static void FindWeaponBays()
        {
            var weapons = aircraft.weaponManager;
            if (!weapons || weapons.hardpointSets == null) return;
            foreach (var set in weapons.hardpointSets)
            {
                if (set == null || set.hardpoints == null) continue;
                foreach (var point in set.hardpoints)
                {
                    if (point == null || point.bayDoors == null) continue;
                    foreach (var door in point.bayDoors)
                    {
                        if (!door || door is CargoRamp || bayDoors.ContainsKey(door)) continue;
                        float angle = Read<float>(door, "hingeAngle");
                        if (Mathf.Approximately(angle, 0f) || !door.GetComponentInChildren<Renderer>(true)) continue;
                        float open = Read<float>(door, "openSpeed"), close = Read<float>(door, "closeSpeed");
                        bayDoors.Add(door, new BayHinge {
                            basis = Read<Vector3>(door, "baseAngle"), angle = angle,
                            openSpeed = open > 0f ? open : 2f, closeSpeed = close > 0f ? close : 1f
                        });
                    }
                }
            }
        }

        // Bay motion is independent of the gear clocks and survives a loadout rebuild.
        private static bool AdvanceBays()
        {
            bool visible = false;
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            foreach (var hinge in bayDoors.Values)
            {
                float rate = baysOpen ? hinge.openSpeed : hinge.closeSpeed;
                hinge.amount = Mathf.MoveTowards(hinge.amount, baysOpen ? 1f : 0f, dt * rate);
                visible |= hinge.amount > 0f;
            }
            return visible;
        }

        private static void CollectFlightPoses(Transform root)
        {
            foreach (var gear in root.GetComponentsInChildren<LandingGear>(true)) GearPose(gear);
            foreach (var canopy in root.GetComponentsInChildren<Canopy>(true))
            {
                var hinges = Read<Array>(canopy, "canopyHinges");
                if (hinges == null) continue;
                float speed = Read<float>(canopy, "openSpeed");
                var m = Clock(canopy, speed > 0f ? 3f / speed : 3f, 0f, 3f);
                foreach (var h in hinges) Retract(Read<Transform>(h, "transform"), m, Quaternion.identity);
            }
            foreach (var device in root.GetComponentsInChildren<HighLiftDevice>(true))
            {
                var parts = Read<Array>(device, "movingParts");
                if (parts == null) continue;
                var m = Clock(device, 1f);
                foreach (var part in parts)
                {
                    bool rotate = Read<bool>(part, "rotate"), move = Read<bool>(part, "move");
                    if (!move && !rotate) continue;
                    Retract(Read<Transform>(part, "transform"), m,
                        rotate ? (Quaternion?)Quaternion.Euler(Read<Vector3>(part, "anglesRetracted")) : null,
                        move ? (Vector3?)Read<Vector3>(part, "positionRetracted") : null);
                }
            }
            foreach (var brake in root.GetComponentsInChildren<Airbrake>(true))
            {
                var pivots = Read<Transform[]>(brake, "transforms");
                var closed = Read<Vector3[]>(brake, "baseAngles");
                if (pivots == null || closed == null) continue;
                var m = Clock(brake, 1f);
                for (int i = 0; i < Mathf.Min(pivots.Length, closed.Length); i++)
                    Retract(pivots[i], m, Quaternion.Euler(closed[i]));
            }
            foreach (var door in root.GetComponentsInChildren<BayDoor>(true))
            {
                if (bayDoors.ContainsKey(door)) continue;
                var angles = Read<Vector3>(door, "baseAngle");
                float speed = Read<float>(door, "closeSpeed");
                Retract(door.transform, Clock(door, speed > 0f ? 1f / speed : 1f), Quaternion.Euler(angles.x, angles.y, 0));
            }
        }

        // Some replacement models render the linkage outside the stock hinge
        // hierarchy. Use their visual pivots only. No aircraft plugin is required.
        private static void SwingGroup(Transform[] parts, Transform pivot, Motion m, float start, float stop)
        {
            if (!pivot) return;
            foreach (var t in parts)
            {
                if (!t) continue;
                var p = Pose(t);
                tracks.Add(() => {
                    if (!pivot || !t || !aircraft) return;
                    float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, stop, m.Fraction));
                    var arc = Quaternion.AngleAxis(-90f * progress, aircraft.transform.right);
                    p.worldPosition = pivot.position + arc * (t.position - pivot.position);
                    p.worldRotation = arc * t.rotation;
                    p.stowed = progress >= 1f;
                });
            }
        }

        private static void CollectCustomRig()
        {
            foreach (var rig in aircraft.GetComponents<MonoBehaviour>())
            {
                if (!rig || rig.GetType().Name != "Surfaces") continue;
                var nose = Read<Transform[]>(rig, "noseRig");
                var leaves = Read<Transform[]>(rig, "leaves");
                var shut = Read<Quaternion[]>(rig, "shut");
                var legs = Read<LandingGear[]>(rig, "struts");
                if (nose == null || nose.Length != 11 || leaves == null || shut == null ||
                    legs == null || legs.Length < 3 || !legs[0] || !legs[1] || !legs[2]) continue;
                var front = Clock(legs[0], 3f);
                SwingGroup(new[] { nose[0], nose[1], nose[2], nose[3], nose[4], nose[5], nose[8], nose[9], nose[10] },
                    nose[0], front, .18f, .78f);
                for (int i = 6; i <= 7; i++)
                {
                    if (!nose[i]) continue;
                    bool forward = i == 7;
                    var leaf = nose[i];
                    var p = Pose(leaf);
                    tracks.Add(() => {
                        if (!leaf || !aircraft) return;
                        var closed = aircraft.transform.rotation;
                        var f = front.Fraction;
                        var open = Mathf.SmoothStep(0f, 1f, f / .17f) * Mathf.SmoothStep(0f, 1f, (1f - f) / .2f);
                        p.worldRotation = forward ? closed * Quaternion.AngleAxis(-106f * open, Vector3.forward)
                            : Quaternion.Slerp(leaf.rotation, closed, Mathf.SmoothStep(0f, 1f, f));
                    });
                }
                var barrels = Read<Transform[]>(rig, "barrels");
                if (barrels != null && barrels.Length == 2)
                    for (int side = 0; side < 2; side++)
                    {
                        var parts = new List<Transform>();
                        // Some custom rigs mount both torque links to the bay, outside the strut hierarchy.
                        foreach (var name in new[] { "barrels", "sliders", "stubs", "stays", "rods", "forks", "ties", "shoes" })
                        {
                            var pair = Read<Transform[]>(rig, name);
                            if (pair != null && pair.Length > side) parts.Add(pair[side]);
                        }
                        SwingGroup(parts.ToArray(), barrels[side], Clock(legs[side+1], 3f), .22f, .79f);
                    }
                for (int i = 0; i < Mathf.Min(leaves.Length, shut.Length); i++)
                {
                    if (!leaves[i]) continue;
                    var m = clocks[legs[i < 2 ? 0 : 1 + i % 2]];
                    var p = Pose(leaves[i]);
                    var zero = shut[i];
                    float angle = (i % 2 == 0 ? -1 : 1) * (i < 2 ? 83f : i < 4 ? -87f : i < 6 ? 95f : -94f);
                    bool split = i >= 4 && leaves.Length >= 8;
                    tracks.Add(() => {
                        float f = m.Fraction;
                        float opening = Mathf.SmoothStep(0f, 1f, (1f - f) / .2f);
                        if (split) opening *= Mathf.SmoothStep(0f, 1f, f / .2f);
                        p.localRotation = zero * Quaternion.AngleAxis(angle * opening, Vector3.forward);
                    });
                }
                var hinges = Read<Transform[]>(rig, "hinges");
                var rest = Read<Quaternion[]>(rig, "start");
                var controls = Clock(rig, 1f);
                if (hinges != null && rest != null)
                    foreach (int i in new[] { 0, 7, 8 })
                        if (i < hinges.Length && i < rest.Length) Retract(hinges[i], controls, rest[i]);
                foreach (var name in new[] { "brakeBarrel", "brakeRod" })
                {
                    var rod = Read<Transform>(rig, name);
                    if (!rod) continue;
                    var p = Pose(rod);
                    tracks.Add(() => p.stowed = controls.Fraction >= 1f);
                }
            }
        }

        private static bool IsLandingLight(Transform t)
        {
            if (PoseFor(t) != null) return true;
            var ps = t.GetComponent<ParticleSystemRenderer>();
            if (ps && ps.sharedMaterial && ps.sharedMaterial.name.StartsWith("lights_runway", StringComparison.OrdinalIgnoreCase)) return true;
            string name = t.name;
            return name.IndexOf("gearlight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("landinglight", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void AddLiftRoots(HashSet<Transform> roots)
        {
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
        }

        private static void Gather()
        {
            DropCache();
            display = new GameObject("Loadout Camera (visuals only)");
            display.hideFlags = HideFlags.HideAndDontSave;
            var roots = new HashSet<Transform>();
            // Parked previews need only the door meshes. Never move the original
            // hinge or trigger the aircraft's weapon, audio or network code.
            if (!baysOnly) AddLiftRoots(roots);
            foreach (var pair in bayDoors)
            {
                if (!pair.Key) continue;
                var pivot = pair.Key.transform;
                roots.Add(pivot);
                var pose = Pose(pivot);
                var hinge = pair.Value;
                tracks.Add(() => pose.localRotation = Quaternion.Euler(
                    hinge.basis.x, hinge.basis.y, hinge.angle * hinge.amount));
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
                if (moving) CollectFlightPoses(tr);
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
            if (moving) CollectCustomRig();
            foreach (var pair in poses) pair.Value.parent = PoseFor(pair.Key.parent);
            // A lamp may also contain a child spotlight. Apply the offset once.
            effects.RemoveWhere(t => !IsLampBranch(t));
            foreach (var t in effects)
            {
                if (HasAncestor(t, effects)) continue;
                if (moving && IsLandingLight(t))
                {
                    if (t.gameObject.activeSelf)
                    {
                        landingLights.Add(t.gameObject);
                        t.gameObject.SetActive(false);
                    }
                    continue;
                }
                lamps.Add(new Lamp { anchor = t, local = t.localPosition });
            }
            foreach (var s in surfaces)
            {
                s.skip = lods.Contains(s.source) && !high.Contains(s.source);
                if (poses.Count == 0 || s.skip) continue;
                s.pose = PoseFor(s.source.transform);
            }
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
            var position = src.position;
            var orientation = src.rotation;
            if (s.pose != null)
            {
                s.pose.Update();
                position = s.pose.rotation * position + s.pose.translation;
                orientation = s.pose.rotation * orientation;
            }
            dest.SetPositionAndRotation(position + Vector3.up * liftHeight, orientation);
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
                foreach (var sample in tracks) sample();
                foreach (var solve in linkages) solve();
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
                    if (s.pose != null && s.pose.stowed)
                    {
                        if (s.copy) s.copy.enabled = false;
                        continue;
                    }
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
                raised = flight = baysOpen = false;
                foreach (var hinge in bayDoors.Values) hinge.amount = 0f;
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
            if (bayDoors.Count != 0)
                bayControl = CreateSwitch(panel, sample, "LoadoutCameraBays", "Open Weapon Bays", ToggleBays);
            liftControl = CreateSwitch(panel, sample, "LoadoutCameraLift", "Lift Aircraft", ToggleLift);
            flightControl = CreateSwitch(panel, sample, "LoadoutCameraFlight", "Flight Mode", ToggleFlight);
            UpdateSwitch();
        }

        private static RectTransform CreateSwitch(Transform panel, TMP_Text sample, string name, string caption,
            UnityEngine.Events.UnityAction action)
        {
            var end = new Vector2(1f,0f);
            var row = Box(panel,name,Vector2.up,Vector2.one,5,4,-5,42);
            row.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Paint(row,new Color32(129,149,150,189)).raycastTarget = true;
            var face = Paint(Box(row,"Face",Vector2.zero,Vector2.one,1,1,-1,-1),new Color32(24,30,31,237));
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.48f,1.63f,1.55f);
            colors.pressedColor = new Color(.65f,.85f,.74f);
            colors.fadeDuration = .07f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            Label(Box(row,"Caption",Vector2.zero,Vector2.one,10,0,-103,0),sample,caption,TextAlignmentOptions.MidlineLeft);
            Label(Box(row,"State",end,Vector2.one,-110,0,-64,0),sample,"",TextAlignmentOptions.MidlineRight);
            var track = Paint(Box(row,"Track",end,Vector2.one,-53,9,-11,-9),green);
            Paint(Box(track.transform,"Handle",Vector2.zero,Vector2.up,0,3,14,-3),white);
            button.onClick.AddListener(action);
            return row;
        }

        private static void PositionRow(RectTransform row, float y)
        {
            if (row.offsetMin.y == y) return;
            row.offsetMin = new Vector2(5,y);
            row.offsetMax = new Vector2(-5,y+38);
        }

        private static void PositionSwitch()
        {
            var panel = liftControl.parent;
            // UI Plus owns the bottom rows. Stack only the available camera controls above them.
            var labels = panel.Find("PylonLabelsSwitch") as RectTransform;
            var snap = panel.Find("UIPlusSnap") as RectTransform;
            float y = 4f;
            if (labels && labels.gameObject.activeSelf) y = Mathf.Max(y, labels.offsetMax.y + 4f);
            if (snap && snap.gameObject.activeSelf) y = Mathf.Max(y, snap.offsetMax.y + 4f);
            if (bayControl)
            {
                PositionRow(bayControl, y);
                y += 42f;
            }
            PositionRow(liftControl, y);
            if (raised && flightControl) PositionRow(flightControl, y + 42f);
        }

        private static void ToggleBays()
        {
            if (!bayControl || !aircraft || aircraft.networked || !menu || !menu.isActiveAndEnabled) return;
            baysOpen = !baysOpen;
            UpdateSwitch();
        }

        private static void ToggleLift()
        {
            if (!aircraft || aircraft.networked || !menu || !menu.isActiveAndEnabled) return;
            raised = !raised;
            if (raised && !moving) rebuild = true;
            flight = false;
            UpdateSwitch();
        }

        private static void ToggleFlight()
        {
            if (!raised || !flightControl || !flightControl.gameObject.activeInHierarchy ||
                !aircraft || aircraft.networked || !menu || !menu.isActiveAndEnabled) return;
            flight = !flight;
            if (flight && !moving) moving = rebuild = true;
            UpdateSwitch();
        }

        private static void SetState(RectTransform row, bool on)
        {
            var status = row.Find("State").GetComponent<TMP_Text>();
            var track = row.Find("Track").GetComponent<Image>();
            status.text = on ? "ON" : "OFF";
            status.color = on ? green : white;
            track.color = on ? new Color32(48,148,80,255) : new Color32(79,92,98,255);
            ((RectTransform)track.transform.Find("Handle")).anchoredPosition = new Vector2(on ? 32 : 10,0);
        }

        private static void UpdateSwitch()
        {
            if (bayControl) SetState(bayControl, baysOpen);
            SetState(liftControl, raised);
            if (!flightControl) return;
            flightControl.gameObject.SetActive(raised);
            SetState(flightControl, flight);
            PositionSwitch();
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
            if ((!sceneCamera || !aircraft || aircraft.networked) && raised)
            {
                raised = flight = false;
                rebuild = true;
                if (liftControl) UpdateSwitch();
            }
            AdvanceFlight();
            // Return to the parked pose before the raised preview descends.
            if (raised || !moving)
                liftProgress = Mathf.MoveTowards(liftProgress, raised ? 1f : 0f, 2.5f * Time.unscaledDeltaTime);
            float blend = Mathf.SmoothStep(0f,1f,liftProgress);
            // Leave room beneath even at maximum zoom-out. During descent, pitch
            // returns to level before the camera can pass below the ground.
            liftHeight = blend * (Mathf.Max(___viewDistance,___cameraDistance) * 2.1f + 6f);
            bool showBays = AdvanceBays();
            bool parked = liftHeight <= 0f;
            if (parked && !showBays)
            {
                if (drawing) ReleaseGraphics();
            }
            else if (!drawing || baysOnly != parked)
            {
                baysOnly = parked;
                drawing = rebuild = true;
                moving = flight;
            }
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
