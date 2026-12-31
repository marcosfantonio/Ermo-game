using UnityEngine;

namespace Ermo
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonWalker : MonoBehaviour
    {
        public bool MenuOpen { get; set; }
        // Velocidade de plataforma (escadas rolantes) somada ao movimento do
        // jogador; quem move a plataforma define o valor a cada frame.
        public Vector3 PlatformVelocity { get; set; }
        // Usado pelo final da escola: a náusea toma a tela, mas o jogador não
        // pode continuar andando durante a transição.
        public bool InputLocked { get; set; }
        public bool ReducedMotion => false;
        public bool Noclip { get; private set; }
        private const float NoclipSpeed = 14f;
        private const float NoclipBoostSpeed = 40f;
        // A rua final usa estes dois ajustes para tirar a corrida e diminuir o
        // ritmo conforme o cansaço; o resto das fases mantém os padrões.
        public bool AllowRunning { get; set; } = true;
        public float SpeedMultiplier { get; set; } = 1f;
        public Camera View { get; private set; }
        public Transform ViewOrientation { get; private set; }
        public HandheldCameraMotion Handheld { get; private set; }
        public Vector2 LookDeltaDegrees { get; private set; }
        public bool WakingUp => Time.unscaledTime-wakeStartedAt < wakeDuration;
        public bool Grounded => controller != null && controller.isGrounded;
        public bool IsRunning { get; private set; }
        public bool TraversalActive { get; private set; }
        public bool TraversalLocksLook { get; private set; }
        public bool Seated { get; private set; }
        public bool Driving { get; private set; }
        public bool Passenger { get; private set; }
        public float DriveLookYaw => driveLookYaw;
        public MotorbikeRide Motorbike { get; private set; }
        public float AudioVolume => settings != null ? Mathf.Clamp01(settings.audioVolume) : 1f;
        public CollisionFlags LastMoveFlags { get; private set; }
        public float VerticalSpeed => fallSpeed;
        public float LookPitch => pitch;
        private float traversalRoll;
        [SerializeField, Range(.2f, 2)] private float jumpHeight = .85f;
        private const float Gravity = 22;
        // Standing capsule and eye (initialized below) plus the crouched pose.
        private const float StandHeight = 1.78f, CrouchHeight = .95f;
        private const float StandEye = 1.65f, CrouchEye = .88f;
        private CharacterController controller;
        private WorldSettings settings;
        private float yaw, pitch, fallSpeed;
        private float smoothedSpeed;
        private float wakeStartedAt;
        private int suppressJumpFrame = -1;
        private float wakeDuration = 2.2f;
        private bool lyingWake;
        private float crouchAmount;
        private bool riseHeld;
        private float seatedEyeHeight = StandEye;
        private float worldViewRange;
        private Vector3 seatedReturnPosition;
        private float seatedReturnYaw, seatedReturnPitch;
        private float driveLookYaw, drivingRoll;
        private Vector3 drivingEyeLocal = new Vector3(0f, 1.42f, -.20f);
        public bool IsCrouching => crouchAmount > .5f;
        public bool HeadUnderwater { get; private set; }
        public void Initialize(WorldSettings worldSettings)
        {
            settings = worldSettings;
            controller = GetComponent<CharacterController>();
            controller.height = StandHeight; controller.radius = .28f; controller.center = Vector3.up * (StandHeight * .5f);
            controller.stepOffset = .32f; controller.slopeLimit = 55;
            ViewOrientation = new GameObject("View orientation — mouse / wake").transform;
            ViewOrientation.SetParent(transform,false); ViewOrientation.localPosition = Vector3.up*StandEye;
            var motion = new GameObject("Handheld motion — additive offsets");
            motion.transform.SetParent(ViewOrientation,false);
            Handheld = motion.AddComponent<HandheldCameraMotion>(); Handheld.Initialize(this,settings);
            var cameraObject = new GameObject("Eye"); cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(motion.transform, false);
            View = cameraObject.AddComponent<Camera>(); View.fieldOfView = settings.fieldOfView;
            View.nearClipPlane = .07f; View.farClipPlane = CameraFarClip;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<ObjectCulling>().Initialize(View);
            cameraObject.AddComponent<LodSystem>().Initialize(View);
            var phaseHotkeys = gameObject.AddComponent<PhaseHotkeys>();
            phaseHotkeys.Initialize(this);
            var motorbike = GetComponent<MotorbikeRide>();
            if (motorbike == null) motorbike = gameObject.AddComponent<MotorbikeRide>();
            motorbike.Initialize(this);
            Motorbike = motorbike;
            yaw = 0; pitch = 30;
            InputLocked = false;
            lyingWake = false;
            crouchAmount = 0f; riseHeld = false; HeadUnderwater = false;
            wakeDuration = 2.2f;
            wakeStartedAt = Time.unscaledTime;
            ViewOrientation.localPosition = Vector3.up * 1.12f;
            ViewOrientation.localRotation = Quaternion.Euler(pitch, 0, 0);
            LockCursor(true);
        }

        // Never draw past the point where the linear fog is already opaque:
        // the prologue corridor is 1.7 km long, but its fog closes at ~20% of
        // the view range (384 m). Exponential worlds keep the full range
        // because their fog never reaches full opacity.
        private float CameraFarClip
        {
            get
            {
                if (settings == null) return 500f;
                float range = settings.chunkSize*settings.viewDistance;
                if (settings.fogStyle == FogStyle.ExponentialDistance) return range;
                return Mathf.Clamp(range*settings.fogFullFraction+40f, 80f, range);
            }
        }

        // Active destinations (the Balneário) close their own fog horizon much
        // earlier than the rural range. 0 restores the settings-based range.
        public void SetWorldViewRange(float farClip)
        {
            worldViewRange = farClip > 0f ? farClip : 0f;
            RefreshViewDistance();
        }

        // The graphics presets can change the view distance at runtime.
        public void RefreshViewDistance()
        {
            if (View == null) return;
            View.farClipPlane = worldViewRange > 0f
                ? Mathf.Min(worldViewRange, CameraFarClip)
                : CameraFarClip;
        }

        private void TickDrivingView(float deltaTime)
        {
            if (GameInput.HasAnyDevice() && !MenuOpen && !InputLocked && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = GameInput.LookDelta(deltaTime);
                LookDeltaDegrees = delta;
                driveLookYaw = Mathf.Repeat(driveLookYaw + delta.x + 180f, 360f) - 180f;
                pitch = Mathf.Clamp(pitch - delta.y, -82f, 82f);
            }
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = drivingEyeLocal;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, driveLookYaw, drivingRoll);
            }
            bool inWater = TryGetWater(out float waterSurface, out _);
            HeadUnderwater = inWater && View != null && View.transform.position.y < waterSurface - .02f;
            if (View != null)
                View.fieldOfView = Mathf.Lerp(View.fieldOfView, settings.fieldOfView, 1 - Mathf.Exp(-deltaTime * 2f));
        }

        // Steering the moto takes over the body heading; the camera keeps a
        // free look offset relative to it.
        public bool BeginDriving(float headingYaw, Vector3 eyeLocal)
        {
            if (!enabled || MenuOpen || WakingUp || TraversalActive || Noclip || controller == null) return false;
            Driving = true;
            ResetCrouch();
            drivingEyeLocal = eyeLocal;
            yaw = headingYaw; driveLookYaw = 0f; drivingRoll = 0f; pitch = -3f;
            fallSpeed = 0f; smoothedSpeed = 0f; IsRunning = false;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = drivingEyeLocal;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, driveLookYaw, drivingRoll);
            }
            Physics.SyncTransforms();
            return true;
        }

        public void SetDrivingPose(float headingYaw, float roll)
        {
            if (!Driving) return;
            yaw = headingYaw;
            drivingRoll = roll;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = drivingEyeLocal;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, driveLookYaw, drivingRoll);
            }
        }

        public bool BeginPassenger(float headingYaw, Vector3 eyeLocal)
        {
            if (!enabled || MenuOpen || WakingUp || TraversalActive || Driving || Noclip || controller == null) return false;
            Passenger = true;
            Driving = true;
            controller.enabled = false;
            ResetCrouch();
            drivingEyeLocal = eyeLocal;
            yaw = headingYaw; driveLookYaw = 0f; drivingRoll = 0f; pitch = -3f;
            fallSpeed = 0f; smoothedSpeed = 0f; IsRunning = false;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = drivingEyeLocal;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, driveLookYaw, drivingRoll);
            }
            Physics.SyncTransforms();
            return true;
        }

        public void SetPassengerPose(Vector3 worldPosition, float headingYaw, float roll)
        {
            if (!Passenger) return;
            yaw = headingYaw;
            drivingRoll = roll;
            transform.position = worldPosition;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = drivingEyeLocal;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, driveLookYaw, drivingRoll);
            }
        }

        public void EndPassenger(Vector3 position, float yawDegrees)
        {
            if (!Passenger) return;
            Passenger = false;
            Driving = false;
            ResetCrouch();
            yaw = yawDegrees; driveLookYaw = 0f; drivingRoll = 0f; pitch = -3f;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = Vector3.up * StandEye;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            if (controller != null) controller.enabled = true;
            fallSpeed = -2f; smoothedSpeed = 0f; IsRunning = false;
            Physics.SyncTransforms();
        }

        public void EndDriving(Vector3 position, float yawDegrees)
        {
            if (!Driving) return;
            Passenger = false;
            Driving = false;
            bool collision = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            ResetCrouch();
            yaw = yawDegrees; driveLookYaw = 0f; drivingRoll = 0f; pitch = -3f;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = Vector3.up * StandEye;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            if (controller != null) controller.enabled = collision;
            fallSpeed = -2f; smoothedSpeed = 0f; IsRunning = false;
            Physics.SyncTransforms();
        }

        // Standing clearance at an arbitrary point, ignoring the walker itself.
        // Used by the moto dismount search before moving the capsule there.
        public bool CanFitAt(Vector3 feetPosition, float radius = .28f, float height = StandHeight)
        {
            radius = Mathf.Max(.05f, radius);
            height = Mathf.Max(height, radius * 2f + .02f);
            Vector3 bottom = feetPosition + Vector3.up * (radius + .02f);
            Vector3 top = feetPosition + Vector3.up * (height - radius);
            foreach (var hit in Physics.OverlapCapsule(bottom, top, radius * .95f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit == null) continue;
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            if (settings == null) return;
            LookDeltaDegrees = Vector2.zero;
            if (InputLocked && !TraversalActive) return;
            float wakeProgress = Mathf.Clamp01((Time.unscaledTime - wakeStartedAt) / wakeDuration);
            float wakeEase = wakeProgress * wakeProgress * (3f - 2f * wakeProgress);
            if (wakeProgress < 1f)
            {
                if (lyingWake)
                {
                    // Waking up on the ground after the prologue: the eye rises
                    // from the grass while the horizon slowly levels out.
                    pitch = Mathf.Lerp(14f, -3f, wakeEase);
                    ViewOrientation.localPosition = Vector3.up * Mathf.Lerp(.20f, 1.65f, wakeEase);
                    float wakeRoll = Mathf.Lerp(82f, 0f, wakeEase);
                    ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, wakeRoll);
                }
                else
                {
                    pitch = Mathf.Lerp(30f, -3f, wakeEase);
                    ViewOrientation.localPosition = Vector3.up * Mathf.Lerp(1.12f, 1.65f, wakeEase);
                    ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
                return;
            }
            if (lyingWake)
            {
                lyingWake = false;
                pitch = -3f;
                yaw = transform.eulerAngles.y;
                ViewOrientation.localPosition = Vector3.up * 1.65f;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            if (Driving)
            {
                TickDrivingView(Time.deltaTime);
                return;
            }

            if (!GameInput.HasAnyDevice() || MenuOpen || InputLocked || Cursor.lockState != CursorLockMode.Locked) return;
            if (TraversalActive && TraversalLocksLook) return;
            Vector2 delta = GameInput.LookDelta(Time.deltaTime);
            LookDeltaDegrees = delta;
            yaw += delta.x; pitch = Mathf.Clamp(pitch - delta.y, -82, 82);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (TraversalActive)
            {
                ViewOrientation.localPosition = Vector3.up*(Seated ? seatedEyeHeight : StandEye);
                ViewOrientation.localRotation = Quaternion.Euler(pitch,0,traversalRoll);
                return;
            }
            if (Noclip)
            {
                TickNoclip(Time.deltaTime);
                return;
            }
            Vector2 input = GameInput.Move();
            // Crouching: hold Ctrl (or C). Inside a pool, Space/A releases the
            // crouch so the player rises back to the floating height.
            bool inWater = TryGetWater(out float waterSurface, out _);
            bool rise = GameInput.JumpHeld();
            bool crouchHeld = GameInput.CrouchHeld();
            if (inWater && rise) crouchHeld = false;
            TickCrouch(crouchHeld,Time.deltaTime);
            riseHeld = inWater && rise;
            ViewOrientation.localPosition = Vector3.up*Mathf.Lerp(StandEye,CrouchEye,crouchAmount);
            ViewOrientation.localRotation = Quaternion.Euler(pitch,0,0);
            bool running = AllowRunning && GameInput.RunHeld() && input.y > 0 && !IsCrouching;
            IsRunning = running;
            float targetSpeed = input.magnitude * (running ? 6.2f : Mathf.Lerp(3.3f,1.7f,crouchAmount)) *
                                Mathf.Max(0f, SpeedMultiplier);
            smoothedSpeed = Mathf.MoveTowards(smoothedSpeed, targetSpeed, Time.deltaTime * 12);
            Vector3 movement = (transform.right * input.x + transform.forward * input.y).normalized * smoothedSpeed
                + PlatformVelocity;
            if (GameInput.JumpPressed() && Time.frameCount != suppressJumpFrame) TryJump();
            MoveCharacter(movement,Time.deltaTime);
            HeadUnderwater = inWater && View.transform.position.y < waterSurface-.02f;
            View.fieldOfView = Mathf.Lerp(View.fieldOfView, settings.fieldOfView + (running && !ReducedMotion ? 5.5f : 0), 1 - Mathf.Exp(-Time.deltaTime * 2));
        }

        public void ToggleNoclip() => SetNoclip(!Noclip);

        public void SetNoclip(bool active)
        {
            if (Noclip == active || controller == null) return;
            if (active && Driving) return;
            Noclip = active;
            ResetCrouch();
            fallSpeed = 0f; smoothedSpeed = 0f; IsRunning = false;
            HeadUnderwater = false; riseHeld = false;
            controller.enabled = !Noclip;
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = Vector3.up * StandEye;
                ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            Physics.SyncTransforms();
        }

        // Flight cheat: moves in the look direction with WASD/left stick,
        // Space/A and Ctrl/C (or R3) go up/down and Shift/LB boosts. The
        // CharacterController stays disabled, so nothing blocks the player.
        private void TickNoclip(float deltaTime)
        {
            Vector2 input = GameInput.Move();
            Vector3 move = ViewOrientation.right * input.x + ViewOrientation.forward * input.y;
            if (GameInput.JumpHeld()) move += Vector3.up;
            if (GameInput.CrouchHeld()) move -= Vector3.up;
            if (move.sqrMagnitude > 1f) move.Normalize();
            float speed = GameInput.RunHeld() ? NoclipBoostSpeed : NoclipSpeed;
            transform.position += move * speed * deltaTime;
            IsRunning = false;
            HeadUnderwater = false;
            View.fieldOfView = Mathf.Lerp(View.fieldOfView, settings.fieldOfView, 1 - Mathf.Exp(-deltaTime * 2));
        }

        // Hold Ctrl (or C): the capsule shrinks from the feet up and the eye
        // follows. Standing back up waits until there is room overhead.
        private void TickCrouch(bool held, float deltaTime)
        {
            if (held) crouchAmount = Mathf.MoveTowards(crouchAmount,1f,deltaTime*6f);
            else if (crouchAmount > 0f && CanStand()) crouchAmount = Mathf.MoveTowards(crouchAmount,0f,deltaTime*6f);
            float height = Mathf.Lerp(StandHeight,CrouchHeight,crouchAmount);
            controller.height = height;
            controller.center = Vector3.up*(height*.5f);
        }

        private bool CanStand()
        {
            if (controller == null) return true;
            float radius = controller.radius*.95f;
            Vector3 feet = transform.position;
            foreach (var hit in Physics.OverlapCapsule(feet+Vector3.up*(controller.radius+.02f),
                feet+Vector3.up*(StandHeight-controller.radius),radius,~0,QueryTriggerInteraction.Ignore))
            {
                if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }

        private void ResetCrouch()
        {
            crouchAmount = 0f; riseHeld = false; HeadUnderwater = false;
            if (controller == null) return;
            controller.height = StandHeight;
            controller.center = Vector3.up*(StandHeight*.5f);
        }

        private bool TryGetWater(out float surface, out float floor)
        {
            surface = floor = 0f;
            var water = WaterWorld.Instance;
            return water != null && water.TryGetPoolWater(transform.position,out surface,out floor);
        }

        // Menus that close on the same key as the jump (Space) must not make the
        // player jump on the closing frame.
        public void SuppressJumpThisFrame() => suppressJumpFrame = Time.frameCount;

        public bool TryJump()
        {
            if (!enabled || MenuOpen || WakingUp || TraversalActive || Driving || controller == null || !controller.enabled || !controller.isGrounded || IsCrouching || fallSpeed > 0)
                return false;
            fallSpeed = Mathf.Sqrt(2*Gravity*jumpHeight);
            return true;
        }

        // Shared by normal input and the batch physics test; horizontal speeds,
        // gravity and collision handling still belong to this same controller.
        public void MoveCharacter(Vector3 planarVelocity, float deltaTime)
        {
            LastMoveFlags = CollisionFlags.None;
            if (TraversalActive || deltaTime <= 0 || controller == null || !controller.enabled) return;
            if (controller.isGrounded && fallSpeed < 0) fallSpeed = -2;
            fallSpeed = Mathf.Max(fallSpeed-Gravity*deltaTime,-35);
            // Inside a pool the same capsule handles the water: crouching sinks
            // below the surface, Space rises, and otherwise the deep runout
            // pools support the player at swimming height. Shallow pools keep
            // walking physics. Traversals still own the deliberate dive.
            bool water = TryGetWater(out float surface,out float floor);
            bool inColumn = water && surface-transform.position.y > .9f;
            if (inColumn && IsCrouching && !riseHeld)
                fallSpeed = Mathf.MoveTowards(fallSpeed,-1.8f,deltaTime*20f);
            else if (inColumn && riseHeld)
            {
                float floatFeet = surface-1.25f;
                if (transform.position.y < floatFeet-.05f) fallSpeed = Mathf.MoveTowards(fallSpeed,2.4f,deltaTime*30f);
                else if (fallSpeed > 0) fallSpeed = 0f;
            }
            else if (water && surface-floor > 1.7f && transform.position.y < surface-1)
            {
                float buoyancy = Mathf.Clamp((surface-1.25f-transform.position.y)*3,-2,2.8f);
                fallSpeed = controller.isGrounded && buoyancy > 0 ? buoyancy : Mathf.MoveTowards(fallSpeed,buoyancy,deltaTime*45);
            }
            var flags = controller.Move((planarVelocity+Vector3.up*fallSpeed)*deltaTime);
            LastMoveFlags = flags;
            if ((flags & CollisionFlags.Above) != 0 && fallSpeed > 0) fallSpeed = 0;
        }

        public bool BeginTraversal(bool lockLook)
        {
            if (TraversalActive || Driving || MenuOpen || WakingUp || !enabled) return false;
            ResetCrouch();
            TraversalActive = true; TraversalLocksLook = lockLook;
            fallSpeed = 0; smoothedSpeed = 0; IsRunning = false;
            return true;
        }

        public bool BeginSeated(Vector3 anchorPosition, float facingYaw, float eyeHeight)
        {
            if (!BeginTraversal(false)) return false;
            Seated = true;
            seatedEyeHeight = Mathf.Clamp(eyeHeight,.7f,1.8f);
            seatedReturnPosition = transform.position;
            seatedReturnYaw = yaw;
            seatedReturnPitch = pitch;
            yaw = facingYaw; pitch = -4f;
            bool collision = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            transform.position = anchorPosition;
            transform.rotation = Quaternion.Euler(0,yaw,0);
            if (controller != null) controller.enabled = collision;
            ViewOrientation.localPosition = Vector3.up*seatedEyeHeight;
            ViewOrientation.localRotation = Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            return true;
        }

        public void EndSeated()
        {
            if (!Seated) return;
            Seated = false;
            bool collision = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            yaw = seatedReturnYaw; pitch = seatedReturnPitch;
            transform.position = seatedReturnPosition;
            transform.rotation = Quaternion.Euler(0,yaw,0);
            if (controller != null) controller.enabled = collision;
            EndTraversal();
            Physics.SyncTransforms();
        }

        public void MoveOnLadder(Vector3 displacement)
        {
            if (TraversalActive && controller.enabled) controller.Move(displacement);
        }

        // Development teleport: keeps the same controller/rig, cancels any fall
        // and leaves the player looking along the supplied yaw.
        public void Teleport(Vector3 position, float yawDegrees)
        {
            bool collision = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            ResetCrouch();
            yaw = yawDegrees; pitch = -3f;
            if (Driving) { driveLookYaw = 0f; drivingRoll = 0f; }
            transform.position = position;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (ViewOrientation != null)
            {
                ViewOrientation.localPosition = Driving ? drivingEyeLocal : Vector3.up*1.65f;
                ViewOrientation.localRotation = Driving
                    ? Quaternion.Euler(pitch, driveLookYaw, drivingRoll)
                    : Quaternion.Euler(pitch,0,0);
            }
            if (controller != null) controller.enabled = collision;
            fallSpeed = 0; smoothedSpeed = 0; IsRunning = false;
            if (Driving && Motorbike != null) Motorbike.SyncAfterWalkerTeleport(yawDegrees);
            Physics.SyncTransforms();
        }

        public void SetTraversalPose(Vector3 position, float lookPitch, float roll)
        {
            bool collision = controller.enabled; controller.enabled = false;
            transform.position = position; controller.enabled = collision;
            pitch = Mathf.Clamp(lookPitch,-82,82); traversalRoll = roll;
            ViewOrientation.localPosition = Vector3.up*1.65f;
            ViewOrientation.localRotation = Quaternion.Euler(pitch,0,roll);
        }

        public void SetSlidePose(Vector3 position, float heading, float lookPitch, float eyeHeight)
        {
            yaw = heading; transform.rotation = Quaternion.Euler(0,yaw,0);
            SetTraversalPose(position,lookPitch,0);
            ViewOrientation.localPosition = Vector3.up*eyeHeight;
        }

        // The whirlpool needs a roll the slide pose never uses.
        public void SetVortexPose(Vector3 position, float heading, float lookPitch, float roll, float eyeHeight)
        {
            yaw = heading; transform.rotation = Quaternion.Euler(0,yaw,0);
            SetTraversalPose(position,lookPitch,roll);
            ViewOrientation.localPosition = Vector3.up*eyeHeight;
        }

        public void EndTraversal(bool jump = false)
        {
            TraversalActive = TraversalLocksLook = false; Seated = false; traversalRoll = 0;
            fallSpeed = jump ? Mathf.Sqrt(2*Gravity*jumpHeight) : -2;
            ViewOrientation.localPosition = Vector3.up*1.65f;
            ViewOrientation.localRotation = Quaternion.Euler(pitch,0,0);
        }

        // The Sítios arrival after the prologue: the player wakes lying in the
        // grass, eye low and rolled, then stands up over a few seconds.
        public void BeginLyingWake()
        {
            lyingWake = true;
            wakeDuration = 3.6f;
            wakeStartedAt = Time.unscaledTime;
            yaw = Random.Range(0f, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pitch = 14f;
            fallSpeed = 0f;
            smoothedSpeed = 0f;
            if (ViewOrientation == null) return;
            ViewOrientation.localPosition = Vector3.up * .20f;
            ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 82f);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { MenuOpen = true; LockCursor(false); }
        }
        private void OnDisable() => LockCursor(false);
    }
}
