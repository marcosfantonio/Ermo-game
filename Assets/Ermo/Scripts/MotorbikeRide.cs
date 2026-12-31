using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Spawned by typing "motocicleta" in Sítios, Balneário or Atacarejo.
    // The bike has no physical collider and is driven through the walker's
    // CharacterController, so collisions, slopes and floating-origin shifts
    // stay consistent with the on-foot controller.
    [DefaultExecutionOrder(-5)]
    public sealed class MotorbikeRide : MonoBehaviour
    {
        private const string ModelPath = "Ermo/Moto/moto";
        private const string TextureRoot = "Ermo/Moto/tx_";
        private const float MountRadius = 2.4f;
        private const float MaxSpeed = 20f;
        private const float ReverseSpeed = 1.9f;
        private const float ReverseAccel = 2.8f;
        private const float Brake = 14f;
        private const int GearCount = 5;
        internal const float IdleRpm = 1400f;
        internal const float RedlineRpm = 9000f;
        private const float UpShiftRpm = 8500f;
        private const float DownShiftRpm = 3200f;
        private const float ShiftDuration = .18f;
        private const float LaunchRpm = 4200f;
        private const float TopGearAccel = 2.8f;
        private const float RollingResistance = .25f;
        private const float AeroDrag = .0018f;
        private const float EngineBrakeFactor = .55f;
        // Wheel speed (m/s) -> engine rpm in each gear, at the gearbox output.
        // Fifth is the direct/top gear and the reference for GearRatio. The
        // steps are evenly spaced (~25% rpm drop per upshift) and each gear
        // pulls to ~8500 rpm (~6.8 / 9.0 / 12.0 / 15.7 m/s); fifth sits at
        // ~7600 rpm at the 20 m/s (72 km/h) top speed.
        private static readonly float[] GearRpmPerMps = { 1250f, 940f, 710f, 540f, 380f };
        private const float LowSteer = 82f;
        private const float HighSteer = 42f;
        private const float ReverseSteer = .65f;
        private const float MaxLean = 10f;
        private static readonly Vector3 DrivingEye = new Vector3(0f, 1.42f, -.20f);
        private static readonly Vector2[] SpawnDirections =
        {
            new Vector2(0f, 1f), new Vector2(.68f, .74f), new Vector2(-.68f, .74f),
            new Vector2(1f, .12f), new Vector2(-1f, .12f),
            new Vector2(.72f, -.7f), new Vector2(-.72f, -.7f), new Vector2(0f, -1f)
        };
        private static readonly Vector2[] DismountDirections =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f),
            new Vector2(0f, -1f), new Vector2(0f, 1f),
            new Vector2(.7f, -.7f), new Vector2(-.7f, -.7f),
            new Vector2(.7f, .7f), new Vector2(-.7f, .7f)
        };

        public bool Parked => hasBike && isParked;
        public bool Riding => hasBike && isDriving;
        public bool HasBike => hasBike;
        public Vector3 WorldPosition => isDriving && walker != null ? walker.transform.position : parkedPosition;
        public float WorldYaw => isDriving ? headingYaw : parkedYaw;
        public float LeanAngle => isDriving ? lean : 0f;

        private FirstPersonWalker walker;
        private Transform visualRoot;
        private GameObject modelInstance;
        private GameObject modelSource;
        private bool modelLookupAttempted;
        private Shader litShader;
        private readonly Dictionary<string, Material> convertedMaterials = new Dictionary<string, Material>();
        private readonly List<Material> runtimeMaterials = new List<Material>();
        private readonly HashSet<string> warnedMaterials = new HashSet<string>();
        private readonly HashSet<string> warnedTextures = new HashSet<string>();
        private bool initialized;
        private bool hasBike, isParked, isDriving;
        private Vector3 parkedPosition;
        private float parkedYaw, headingYaw, speed, steer, lean;
        private int gear = 1;
        private float rpm = IdleRpm, shiftTimer, driveThrottle;
        private MotorbikeAudio engineAudio;
        private GUIStyle promptStyle;

        public int CurrentGear => gear;
        public float CurrentRpm => rpm;
        public bool Shifting => shiftTimer > 0f;
        private float AudioVolume => walker != null ? Mathf.Clamp01(walker.AudioVolume) : 1f;

        public void Initialize(FirstPersonWalker player)
        {
            if (initialized && walker == player) return;
            walker = player;
            initialized = true;
            engineAudio = GetComponent<MotorbikeAudio>();
            if (engineAudio == null) engineAudio = gameObject.AddComponent<MotorbikeAudio>();
            engineAudio.Initialize();
        }

        public bool SpawnNearPlayer()
        {
            if (walker == null) return false;
            if (hasBike && visualRoot == null) HandleLostVisual();
            if (isDriving || walker.Driving) return false;
            if (!EnsureVisual())
            {
                Debug.LogWarning("Motocicleta: modelo ausente em Resources/" + ModelPath + ".");
                return false;
            }
            Vector3 origin = walker.transform.position;
            float yaw = walker.transform.eulerAngles.y;
            if (!FindSpawnSpot(origin, yaw, out Vector3 spot)) return false;
            parkedPosition = spot;
            parkedYaw = yaw;
            headingYaw = yaw;
            speed = 0f; steer = 0f; lean = 0f;
            ResetDrivetrain();
            isParked = true;
            isDriving = false;
            if (visualRoot != null) visualRoot.gameObject.SetActive(true);
            ApplyVisual();
            return true;
        }

        public bool TryMount()
        {
            if (!CanMount()) return false;
            walker.Teleport(parkedPosition, parkedYaw);
            if (!walker.BeginDriving(parkedYaw, DrivingEye)) return false;
            headingYaw = parkedYaw;
            speed = 0f; steer = 0f; lean = 0f;
            ResetDrivetrain();
            isParked = false;
            isDriving = true;
            if (engineAudio != null) engineAudio.StartEngine(AudioVolume);
            ApplyVisual();
            Debug.Log("Motocicleta: montada. W acelera (marchas automáticas), S freia/ré, A/D inclinam e " +
                GameInput.InteractPrompt + " desmonta.");
            return true;
        }

        public bool TryDismount()
        {
            if (!isDriving || walker == null) return false;
            Vector3 bikePosition = walker.transform.position;
            float yaw = headingYaw;
            Vector3 spot = FindDismountSpot(bikePosition, yaw);
            isDriving = false;
            isParked = true;
            parkedPosition = bikePosition;
            parkedYaw = yaw;
            speed = 0f; steer = 0f; lean = 0f;
            ResetDrivetrain();
            if (engineAudio != null) engineAudio.StopEngine();
            walker.EndDriving(spot, yaw);
            ApplyVisual();
            Debug.Log("Motocicleta: desmontada.");
            return true;
        }

        public void SyncAfterWalkerTeleport(float yawDegrees)
        {
            if (!isDriving) return;
            headingYaw = yawDegrees;
            speed = 0f; steer = 0f; lean = 0f;
            ResetDrivetrain();
            if (walker != null) walker.SetDrivingPose(headingYaw, lean);
            ApplyVisual();
        }

        // Called by WaterWorld/AtacarejoWorld when their floating origin
        // rebases, using the same world-space displacement applied to the
        // player. A driven bike follows the walker in LateUpdate instead.
        public void ShiftWorld(Vector3 delta)
        {
            if (delta.sqrMagnitude <= 0f) return;
            if (!hasBike || !isParked || visualRoot == null) return;
            parkedPosition += delta;
            visualRoot.position = parkedPosition;
        }

        private bool CanMount()
        {
            if (!hasBike || !isParked || isDriving || walker == null) return false;
            if (walker.Driving || walker.TraversalActive || walker.Noclip || walker.WakingUp) return false;
            if (PhaseTransition.Busy || walker.MenuOpen || walker.InputLocked) return false;
            Vector3 a = walker.transform.position;
            float dy = Mathf.Abs(a.y - parkedPosition.y);
            if (dy > 2.2f) return false;
            float dx = a.x - parkedPosition.x, dz = a.z - parkedPosition.z;
            return dx * dx + dz * dz <= MountRadius * MountRadius;
        }

        private static bool CanReadWorldInput(FirstPersonWalker walker)
        {
            return walker != null && !walker.MenuOpen && !walker.InputLocked &&
                Cursor.lockState == CursorLockMode.Locked && GameInput.HasAnyDevice();
        }

        private void Update()
        {
            if (walker == null) return;
            if (hasBike && visualRoot == null) HandleLostVisual();
            if (!hasBike) return;

            if (isDriving)
            {
                if (walker.MenuOpen || walker.InputLocked || PhaseTransition.Busy)
                {
                    if (engineAudio != null)
                        engineAudio.UpdateEngine(Time.deltaTime, rpm, driveThrottle,
                            false, false, AudioVolume);
                    ApplyVisual();
                    return;
                }
                if (CanReadWorldInput(walker) && GameInput.InteractPressed())
                {
                    GameInput.ConsumeInteract();
                    TryDismount();
                }
                if (isDriving)
                {
                    TickDriving(Time.deltaTime);
                    if (engineAudio != null && isDriving)
                        engineAudio.UpdateEngine(Time.deltaTime, rpm, driveThrottle,
                            shiftTimer > 0f, true, AudioVolume);
                }
                ApplyVisual();
                return;
            }

            if (isParked)
            {
                if (CanReadWorldInput(walker) && CanMount() && GameInput.InteractPressed())
                {
                    GameInput.ConsumeInteract();
                    TryMount();
                }
                ApplyVisual();
            }
        }

        private void LateUpdate()
        {
            if (walker == null) return;
            if (hasBike && visualRoot == null) HandleLostVisual();
            if (hasBike && (isDriving || isParked)) ApplyVisual();
        }

        private void ResetDrivetrain()
        {
            gear = 1;
            rpm = IdleRpm;
            shiftTimer = 0f;
            driveThrottle = 0f;
        }

        private void TickDriving(float dt)
        {
            if (dt <= 0f) return;
            Vector2 input = GameInput.Move();
            float throttle = Mathf.Clamp(input.y, -1f, 1f);
            float steerInput = Mathf.Clamp(input.x, -1f, 1f);
            float speedCap = DrivingSpeedCap();
            float maxForward = Mathf.Min(MaxSpeed, speedCap);
            if (shiftTimer > 0f) shiftTimer = Mathf.Max(0f, shiftTimer - dt);

            if (throttle > .05f)
            {
                if (speed < -.05f)
                {
                    // Braking out of reverse.
                    gear = 1;
                    driveThrottle = 0f;
                    speed = Mathf.MoveTowards(speed, 0f, Brake * dt);
                }
                else
                {
                    UpdateGearbox(throttle);
                    driveThrottle = shiftTimer > 0f ? 0f : throttle;
                    if (driveThrottle > 0f)
                    {
                        float accel = TopGearAccel * GearRatio(gear) * TorqueFactor(rpm) *
                            driveThrottle * ClutchFactor();
                        speed += accel * dt;
                        speed -= ApplyResistance(speed) * dt;
                    }
                    else
                    {
                        speed -= ApplyResistance(speed) * dt;
                    }
                    if (speed > maxForward) speed = maxForward;
                    if (speed < 0f) speed = 0f;
                }
            }
            else if (throttle < -.05f)
            {
                if (speed > .3f)
                {
                    driveThrottle = 0f;
                    speed = Mathf.MoveTowards(speed, 0f, Brake * dt);
                    UpdateGearbox(throttle);
                }
                else
                {
                    // Low-speed reverse keeps the gearbox in first.
                    gear = 1;
                    shiftTimer = 0f;
                    driveThrottle = 0f;
                    speed = Mathf.MoveTowards(speed, -ReverseSpeed * (-throttle), ReverseAccel * dt);
                }
            }
            else
            {
                driveThrottle = 0f;
                UpdateGearbox(throttle);
                float resistance = ApplyResistance(speed) +
                    EngineBrakeFactor * GearRatio(gear) * (speed < -.05f ? .5f : 1f);
                speed = Mathf.MoveTowards(speed, 0f, resistance * dt);
            }

            speed = Mathf.Clamp(speed, -ReverseSpeed, maxForward);
            UpdateEngineSpeed(dt, throttle);

            float speedAbs = Mathf.Abs(speed);
            float speedFactor = Mathf.Clamp01(speedAbs / MaxSpeed);
            steer = Mathf.MoveTowards(steer, steerInput, dt * 5f);

            float yawRate = 0f;
            if (speedAbs >= .05f)
            {
                float turnRate = Mathf.Lerp(LowSteer, HighSteer, speedFactor);
                float reverseFactor = speed < 0f ? ReverseSteer : 1f;
                yawRate = steer * turnRate * Mathf.Sign(speed) * reverseFactor;
            }
            headingYaw = Mathf.Repeat(headingYaw + yawRate * dt, 360f);
            float targetLean = -steer * MaxLean * speedFactor;
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-dt * 6f));

            Vector3 forward = Quaternion.Euler(0f, headingYaw, 0f) * Vector3.forward;
            walker.MoveCharacter(forward * speed, dt);
            if ((walker.LastMoveFlags & CollisionFlags.Sides) != 0)
                speed = Mathf.MoveTowards(speed, 0f, 6f * dt);
            walker.SetDrivingPose(headingYaw, lean);
        }

        private void UpdateGearbox(float throttle)
        {
            if (speed < -.05f)
            {
                gear = 1;
                return;
            }
            if (shiftTimer > 0f) return;
            float wheelRpm = Mathf.Abs(speed) * GearRpmPerMps[gear - 1];
            if (gear > 1 && wheelRpm <= DownShiftRpm)
            {
                StartShift(gear - 1, false);
                return;
            }
            if (throttle > .05f && gear < GearCount && wheelRpm >= UpShiftRpm)
                StartShift(gear + 1, true);
        }

        private void StartShift(int newGear, bool up)
        {
            if (newGear < 1 || newGear > GearCount || newGear == gear) return;
            gear = newGear;
            shiftTimer = ShiftDuration;
            if (engineAudio != null) engineAudio.PlayShift(up, AudioVolume);
        }

        private void UpdateEngineSpeed(float dt, float throttle)
        {
            float speedAbs = Mathf.Abs(speed);
            float wheelRpm = speedAbs * GearRpmPerMps[gear - 1];
            float target;
            float rate;
            if (speed < -.05f)
            {
                target = Mathf.Clamp(IdleRpm + (speedAbs / ReverseSpeed) * 900f, IdleRpm, 2600f);
                rate = 20000f;
            }
            else if (throttle > .05f && gear == 1 && wheelRpm < LaunchTargetRpm(throttle))
            {
                // Clutch slip launches the bike: the engine holds LaunchRpm
                // until the wheel speed catches up, then rpm follows it.
                target = LaunchTargetRpm(throttle);
                rate = 30000f;
            }
            else if (speedAbs < .3f && throttle <= .05f)
            {
                target = IdleRpm;
                rate = 7000f;
            }
            else
            {
                target = Mathf.Clamp(wheelRpm, IdleRpm, RedlineRpm);
                // Tight coupling: within a gear the needle is locked to road
                // speed (wheelRpm), only easing quickly through gear shifts.
                rate = shiftTimer > 0f ? 28000f : 45000f;
            }
            rpm = Mathf.MoveTowards(rpm, Mathf.Clamp(target, IdleRpm, RedlineRpm), rate * dt);
            rpm = Mathf.Clamp(rpm, IdleRpm, RedlineRpm);
        }

        private static float LaunchTargetRpm(float throttle) =>
            Mathf.Lerp(IdleRpm, LaunchRpm, Mathf.Clamp01(throttle));

        private float ClutchFactor()
        {
            if (gear != 1) return 1f;
            float launchSpeed = LaunchRpm / GearRpmPerMps[0];
            if (speed >= launchSpeed) return 1f;
            return Mathf.Lerp(.55f, 1f, Mathf.Clamp01(Mathf.Max(0f, speed) / launchSpeed));
        }

        private static float TorqueFactor(float engineRpm)
        {
            if (engineRpm <= 1800f)
                return Mathf.Lerp(.5f, .64f, Mathf.InverseLerp(IdleRpm, 1800f, engineRpm));
            if (engineRpm <= 5200f)
                return Mathf.Lerp(.64f, 1f, Mathf.InverseLerp(1800f, 5200f, engineRpm));
            if (engineRpm <= 7200f) return 1f;
            return Mathf.Lerp(1f, .7f, Mathf.InverseLerp(7200f, RedlineRpm, engineRpm));
        }

        private static float GearRatio(int g)
        {
            int index = Mathf.Clamp(g, 1, GearCount) - 1;
            return GearRpmPerMps[index] / GearRpmPerMps[GearCount - 1];
        }

        private static float ApplyResistance(float speed)
        {
            float magnitude = Mathf.Abs(speed);
            return RollingResistance + AeroDrag * magnitude * magnitude;
        }

        private float DrivingSpeedCap()
        {
            var water = WaterWorld.Instance;
            if (water == null || !water.Visible || walker == null) return MaxSpeed;
            Vector3 feet = walker.transform.position;
            Vector3 sample = feet + Vector3.up * .1f;
            if (water.TryGetPoolWater(sample, out float surface, out _) && surface - feet.y > .45f)
                return 2.2f;
            if (water.IsWater(sample)) return 2.2f;
            return MaxSpeed;
        }

        private void ApplyVisual()
        {
            if (visualRoot == null) return;
            if (isDriving)
            {
                Vector3 position = walker != null ? walker.transform.position : parkedPosition;
                visualRoot.SetPositionAndRotation(position,
                    Quaternion.Euler(0f, headingYaw, 0f) * Quaternion.Euler(0f, 0f, lean));
            }
            else if (isParked)
            {
                visualRoot.SetPositionAndRotation(parkedPosition, Quaternion.Euler(0f, parkedYaw, 0f));
            }
        }

        private void OnGUI()
        {
            if (walker == null || walker.MenuOpen || walker.InputLocked || !hasBike || visualRoot == null) return;
            string text;
            float y;
            string gearText = null;
            float gearY = 0f;
            if (isDriving)
            {
                text = "Dirigir: " + GameInput.MovePrompt + " acelera/freia/curva · " +
                    GameInput.InteractPrompt + " desmontar";
                y = Screen.height * .74f;
                string gearName = speed < -.05f ? "Ré" : gear + "ª marcha";
                gearText = gearName + " · " + Mathf.RoundToInt(rpm) + " rpm · " +
                    Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f) + " km/h";
                gearY = y - 46f;
            }
            else if (isParked && CanMount())
            {
                text = "Pressione " + GameInput.InteractPrompt + " para montar na moto";
                y = Screen.height * .57f;
            }
            else return;

            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 42f, 16, 26)),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(.96f, .98f, .9f) }
                };
            }
            float width = Mathf.Clamp(Screen.width * .55f, 360f, 660f);
            if (gearText != null)
                GUI.Box(new Rect((Screen.width - width) * .5f, gearY, width, 42f), gearText, promptStyle);
            GUI.Box(new Rect((Screen.width - width) * .5f, y, width, 42f), text, promptStyle);
        }

        // ---------------- spawning and ground probes ----------------

        private bool FindSpawnSpot(Vector3 origin, float yaw, out Vector3 spot)
        {
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            float[] rings = { 2.2f, 2.7f, 3.3f, 4f };
            foreach (float ring in rings)
            {
                for (int i = 0; i < SpawnDirections.Length; i++)
                {
                    Vector2 d = SpawnDirections[i].normalized;
                    Vector3 offset = facing * new Vector3(d.x, 0f, d.y) * ring;
                    Vector3 probe = origin + offset;
                    if (!TryFindGround(probe, origin.y, out Vector3 point, out _)) continue;
                    if (!HasBikeClearance(point, yaw)) continue;
                    spot = point;
                    return true;
                }
            }
            spot = default;
            return false;
        }

        private Vector3 FindDismountSpot(Vector3 bikePosition, float yaw)
        {
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            float[] first = { 1.35f, 1.7f };
            for (int i = 0; i < DismountDirections.Length; i++)
            {
                Vector2 d = DismountDirections[i].normalized;
                for (int r = 0; r < first.Length; r++)
                {
                    float distance = first[r] + (i >= 4 ? .2f : 0f);
                    Vector3 probe = bikePosition + facing * new Vector3(d.x, 0f, d.y) * distance;
                    if (!TryFindGround(probe, bikePosition.y, out Vector3 point, out _)) continue;
                    if (!walker.CanFitAt(point)) continue;
                    return point;
                }
            }
            float[] rings = { 2.3f, 3f };
            foreach (float ring in rings)
            {
                for (int i = 0; i < DismountDirections.Length; i++)
                {
                    Vector2 d = DismountDirections[i].normalized;
                    Vector3 probe = bikePosition + facing * new Vector3(d.x, 0f, d.y) * ring;
                    if (!TryFindGround(probe, bikePosition.y, out Vector3 point, out _)) continue;
                    if (!walker.CanFitAt(point)) continue;
                    return point;
                }
            }
            return bikePosition;
        }

        private bool TryFindGround(Vector3 at, float baseY, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            Vector3 rayOrigin = new Vector3(at.x, baseY + 1.2f, at.z);
            var hits = Physics.RaycastAll(rayOrigin, Vector3.down, 5.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float bestDistance = float.MaxValue;
            RaycastHit bestHit = default;
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || IsOwnCollider(hit.collider)) continue;
                if (hit.distance >= bestDistance) continue;
                bestDistance = hit.distance;
                bestHit = hit;
                found = true;
            }
            if (!found || bestHit.normal.y < .55f) return false;
            if (IsWaterAt(bestHit.point) || IsWaterAt(bestHit.point + Vector3.up * .18f)) return false;
            point = bestHit.point;
            normal = bestHit.normal;
            return true;
        }

        private bool HasBikeClearance(Vector3 position, float yaw)
        {
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 center = position + Vector3.up * .75f;
            Vector3 half = new Vector3(.48f, .55f, 1.08f);
            var hits = Physics.OverlapBox(center, half, facing, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit == null || IsOwnCollider(hit)) continue;
                return false;
            }
            return true;
        }

        private bool IsOwnCollider(Collider collider)
        {
            if (collider == null) return false;
            if (walker != null && (collider.transform == walker.transform ||
                collider.transform.IsChildOf(walker.transform))) return true;
            if (visualRoot != null && (collider.transform == visualRoot ||
                collider.transform.IsChildOf(visualRoot))) return true;
            return false;
        }

        private static bool IsWaterAt(Vector3 point)
        {
            var water = WaterWorld.Instance;
            if (water == null || !water.Visible) return false;
            if (water.IsWater(point) || water.IsWater(point + Vector3.up * .18f)) return true;
            if (water.TryGetPoolWater(point, out _, out _)) return true;
            if (water.TryGetPoolWater(point + Vector3.up * .1f, out _, out _)) return true;
            return false;
        }

        // ---------------- visual and materials ----------------

        // Creates a standalone visual copy of the CG bike (used by
        // MultiplayerSync to render the other player's summoned bike).
        public static GameObject CreateVisualInstance(List<Material> ownedMaterials)
        {
            var source = Resources.Load<GameObject>(ModelPath);
            if (source == null) return null;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var rootObject = new GameObject("Motocicleta (LAN)");
            var instance = Instantiate(source, rootObject.transform, false);
            instance.name = "Moto";
            instance.transform.localPosition = Vector3.zero;
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                Destroy(collider);
            var cache = new Dictionary<string, Material>();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var original = renderer.sharedMaterials;
                var mapped = new Material[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    string name = CleanMaterialName(original[i] != null ? original[i].name : "missing");
                    if (!cache.TryGetValue(name, out var material) || material == null)
                    {
                        material = BuildBikeMaterial(name, original[i], shader);
                        cache[name] = material;
                        ownedMaterials?.Add(material);
                    }
                    mapped[i] = material;
                }
                renderer.sharedMaterials = mapped;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            return rootObject;
        }

        private static Material BuildBikeMaterial(string name, Material source, Shader preferredShader)
        {
            TryMaterialValues(name, out float metallic, out float roughness);
            string texName = name == "pneu_dianteiro" ? "pneu_d"
                : name == "pneu_traseiro" ? "pneu_t" : name;
            Texture2D texture = Resources.Load<Texture2D>(TextureRoot + texName);
            Shader shader = preferredShader;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null && source != null) shader = source.shader;
            var material = new Material(shader) { name = "Moto " + name };
            Color color = Color.white;
            if (texture == null && source != null)
            {
                if (source.HasProperty("_BaseColor")) color = source.GetColor("_BaseColor");
                else if (source.HasProperty("_Color")) color = source.GetColor("_Color");
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (texture != null)
            {
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            }
            float smoothness = 1f - roughness;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 1f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
            material.enableInstancing = true;
            return material;
        }

        private bool EnsureVisual()
        {
            if (hasBike && visualRoot != null && modelInstance != null) return true;
            if (hasBike && visualRoot == null) HandleLostVisual();
            if (modelSource == null && !modelLookupAttempted)
            {
                modelLookupAttempted = true;
                modelSource = Resources.Load<GameObject>(ModelPath);
                if (modelSource == null) Debug.LogWarning("Motocicleta: não encontrei " + ModelPath + " em Resources.");
            }
            if (modelSource == null) return false;
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Lit");
                if (litShader == null) litShader = Shader.Find("Standard");
                if (litShader == null && modelSource != null)
                {
                    var renderers = modelSource.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0) litShader = renderers[0].sharedMaterial != null
                        ? renderers[0].sharedMaterial.shader : null;
                }
            }

            var rootObject = new GameObject("Motocicleta");
            visualRoot = rootObject.transform;
            modelInstance = Instantiate(modelSource, visualRoot, false);
            modelInstance.name = "Moto";
            // Keep the importer's root rotation and scale (the Blender FBX
            // exports a 100x scale plus an axis-conversion rotation). Resetting
            // them shrinks the mesh to ~2 cm and hides the whole bike; only
            // anchor the root at the origin above the visual pivot.
            modelInstance.transform.localPosition = Vector3.zero;
            foreach (var collider in modelInstance.GetComponentsInChildren<Collider>(true))
                Destroy(collider);
            ConvertModelMaterials(modelInstance);
            rootObject.SetActive(false);
            hasBike = true;
            return true;
        }

        private void ConvertModelMaterials(GameObject go)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                var original = renderer.sharedMaterials;
                var mapped = new Material[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    string name = CleanMaterialName(original[i] != null ? original[i].name : "missing");
                    if (!convertedMaterials.TryGetValue(name, out var material) || material == null)
                    {
                        material = CreateMaterial(name, original[i]);
                        convertedMaterials[name] = material;
                    }
                    mapped[i] = material;
                }
                renderer.sharedMaterials = mapped;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
        }

        private Material CreateMaterial(string name, Material source)
        {
            TryMaterialValues(name, out float metallic, out float roughness);
            Texture2D texture = LoadTexture(name);
            Shader shader = litShader;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null && source != null) shader = source.shader;
            var material = new Material(shader) { name = "Moto " + name };
            Color color = Color.white;
            if (texture == null && source != null)
            {
                if (source.HasProperty("_BaseColor")) color = source.GetColor("_BaseColor");
                else if (source.HasProperty("_Color")) color = source.GetColor("_Color");
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (texture != null)
            {
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            }
            float smoothness = 1f - roughness;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 1f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
            material.enableInstancing = true;
            runtimeMaterials.Add(material);
            return material;
        }

        private Texture2D LoadTexture(string name)
        {
            string texture = name == "pneu_dianteiro" ? "pneu_d"
                : name == "pneu_traseiro" ? "pneu_t" : name;
            var result = Resources.Load<Texture2D>(TextureRoot + texture);
            if (result == null && warnedTextures.Add(name))
                Debug.LogWarning("Motocicleta: textura ausente em Resources/" + TextureRoot + texture + ".");
            return result;
        }

        private static string CleanMaterialName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "missing";
            string name = raw.Replace(" (Instance)", "").Trim().ToLowerInvariant();
            return string.IsNullOrEmpty(name) ? "missing" : name;
        }

        private static void TryMaterialValues(string name, out float metallic, out float roughness)
        {
            switch (name)
            {
                case "aco_escuro": metallic = .9f; roughness = .45f; return;
                case "aluminio": metallic = .9f; roughness = .42f; return;
                case "borracha": metallic = 0f; roughness = .85f; return;
                case "botao_cinza": metallic = 0f; roughness = .45f; return;
                case "carenagem": metallic = .45f; roughness = .25f; return;
                case "cromo": metallic = 1f; roughness = .12f; return;
                case "lente_farol": metallic = .7f; roughness = .08f; return;
                case "lente_laranja": metallic = 0f; roughness = .15f; return;
                case "lente_vermelha": metallic = 0f; roughness = .15f; return;
                case "mangueira": metallic = 0f; roughness = .5f; return;
                case "marcador": metallic = 0f; roughness = .2f; return;
                case "paralama_claro": metallic = .25f; roughness = .3f; return;
                case "pintura_preta": metallic = .2f; roughness = .3f; return;
                case "plastico_preto": metallic = 0f; roughness = .55f; return;
                case "pneu_dianteiro": metallic = 0f; roughness = .85f; return;
                case "pneu_traseiro": metallic = 0f; roughness = .85f; return;
                case "velocimetro": metallic = 0f; roughness = .2f; return;
                case "vinil_banco": metallic = 0f; roughness = .62f; return;
                default: metallic = .1f; roughness = .65f; return;
            }
        }

        private void HandleLostVisual()
        {
            bool wasDriving = isDriving;
            if (wasDriving && walker != null && walker.Driving)
                walker.EndDriving(walker.transform.position, walker.transform.eulerAngles.y);
            CleanupVisual();
            if (wasDriving)
                Debug.LogWarning("Motocicleta: a moto saiu da cena durante a pilotagem; o jogador foi desmontado.");
        }

        private void CleanupVisual()
        {
            if (visualRoot != null) Destroy(visualRoot.gameObject);
            visualRoot = null;
            modelInstance = null;
            foreach (var material in runtimeMaterials)
                if (material != null) Destroy(material);
            runtimeMaterials.Clear();
            convertedMaterials.Clear();
            hasBike = false;
            isParked = false;
            isDriving = false;
            speed = 0f; steer = 0f; lean = 0f;
            ResetDrivetrain();
            if (engineAudio != null) engineAudio.StopEngine();
        }

        private void OnDestroy()
        {
            if (isDriving && walker != null && walker.Driving)
                walker.EndDriving(walker.transform.position, walker.transform.eulerAngles.y);
            CleanupVisual();
        }
    }
}
