using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Persistent main-thread bridge for the LAN session: pumps the socket
    // inbox, reports scene readiness, sends the local player snapshot and
    // presents the other player with the NPC human model, plus their summoned
    // CG motorbike and pillion riding.
    public sealed class MultiplayerSync : MonoBehaviour
    {
        private const float SnapshotInterval = .05f;
        private const float PillionMountRadius = 2.8f;
        private static readonly Vector3 PillionSeatLocal = new Vector3(0f, 0f, -.58f);
        private static readonly Vector3 PillionEyeLocal = new Vector3(0f, 1.48f, 0f);

        private RemotePlayerAvatar avatar;
        private Transform remoteBikeVisual;
        private readonly List<Material> remoteBikeMaterials = new List<Material>();
        private Vector3 remoteBikePos;
        private float remoteBikeYaw, remoteBikeLean;
        private bool hasRemoteBikePose;
        private bool remoteBikeVisible;
        private bool isPassenger;
        private bool lastSentBikeActive;
        private bool lastSentBikeRiding;
        private float nextBikeSendAt;
        private GUIStyle pillionPromptStyle;
        private FirstPersonWalker cachedWalker;
        private float nextSnapshotAt;
        private Vector3 lastSentPosition;
        private bool hasLastSentPosition;
        private string lastSnapshotScene;
        private float lastSnapshotAt;
        private bool wasInWorld;
        private PrologoSequence prologueSequence;
        private PrologoWorld prologueWorld;
        private string cachedScenePath;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            MultiplayerSession.ActionRequested += OnActionRequested;
            MultiplayerSession.ActionReceived += OnActionReceived;
        }

        private void OnDestroy()
        {
            MultiplayerSession.ActionRequested -= OnActionRequested;
            MultiplayerSession.ActionReceived -= OnActionReceived;
            CleanupRemoteBike();
        }

        // The host receives a client request, applies it to its own world and
        // relays the authoritative action back to the client.
        private void OnActionRequested(string action, string payload)
        {
            if (!MultiplayerSession.IsHost) return;
            switch (action)
            {
                case "water":
                {
                    MultiplayerSession.BroadcastAction("water");
                    var passage = Object.FindAnyObjectByType<WaterPassage>();
                    if (passage != null) passage.EnterWaterWorldFromNetwork();
                    break;
                }
                case "toboga":
                    MultiplayerSession.BroadcastAction("toboga");
                    TobogaTransitionFlow.EnterFromNetwork();
                    break;
                case "schoolRing":
                    if (SchoolWorld.Instance != null) SchoolWorld.Instance.HostRingRequested();
                    break;
                case "schoolRoomEnter":
                    if (SchoolWorld.Instance != null) SchoolWorld.Instance.HostRoomEnterRequested();
                    break;
                case "atacarejoReveal":
                    if (AtacarejoWorld.Instance != null)
                        AtacarejoWorld.Instance.ApplyNetworkReveal(payload, true);
                    break;
                case "atacarejoLoop":
                    if (AtacarejoWorld.Instance != null)
                        AtacarejoWorld.Instance.ApplyNetworkLoop(true);
                    break;
                case "freezerUse":
                {
                    var portal = Object.FindAnyObjectByType<FreezerPortal>();
                    if (portal != null) portal.ApplyNetworkUse(true);
                    break;
                }
                case "atacarejoExit":
                {
                    var exit = Object.FindAnyObjectByType<AtacarejoExitDoor>();
                    if (exit != null) exit.ApplyNetworkOpen(payload, true);
                    break;
                }
                case "schoolChunkRoll":
                    if (SchoolWorld.Instance != null) SchoolWorld.Instance.HostChunkRollRequested(payload);
                    break;
                case "schoolMarlon":
                    if (SchoolWorld.Instance != null) SchoolWorld.Instance.SpawnMarlonRoom();
                    break;
                case "schoolSino":
                    if (SchoolWorld.Instance != null) SchoolWorld.Instance.SpawnFinalSpecialRoom();
                    break;
            }
        }

        private void OnActionReceived(string action, string payload)
        {
            if (!MultiplayerSession.IsClient) return;
            switch (action)
            {
                case "water":
                {
                    var passage = Object.FindAnyObjectByType<WaterPassage>();
                    if (passage != null) passage.EnterWaterWorldFromNetwork();
                    break;
                }
                case "toboga":
                    TobogaTransitionFlow.EnterFromNetwork();
                    break;
                case "schoolState":
                    if (SchoolWorld.Instance != null) SchoolWorld.Instance.ApplyNetworkState(payload);
                    break;
                case "atacarejoReveal":
                    if (AtacarejoWorld.Instance != null)
                        AtacarejoWorld.Instance.ApplyNetworkReveal(payload, false);
                    break;
                case "atacarejoLoop":
                    if (AtacarejoWorld.Instance != null)
                        AtacarejoWorld.Instance.ApplyNetworkLoop(false);
                    break;
                case "freezerUse":
                {
                    var portal = Object.FindAnyObjectByType<FreezerPortal>();
                    if (portal != null) portal.ApplyNetworkUse(false);
                    break;
                }
                case "atacarejoExit":
                {
                    var exit = Object.FindAnyObjectByType<AtacarejoExitDoor>();
                    if (exit != null) exit.ApplyNetworkOpen(payload, false);
                    break;
                }
            }
        }

        private void Update()
        {
            MultiplayerSession.Pump();

            var scene = SceneManager.GetActiveScene();
            string scenePath = scene.path;
            if (scenePath != cachedScenePath)
            {
                cachedScenePath = scenePath;
                hasLastSentPosition = false;
                hasRemoteBikePose = false;
                lastSentBikeActive = false;
                lastSentBikeRiding = false;
                isPassenger = false;
                cachedWalker = null;
                prologueSequence = null;
                prologueWorld = null;
            }

            if (!MultiplayerSession.Active)
            {
                wasInWorld = false;
                HideAvatar();
                HideRemoteBike();
                if (isPassenger) ExitPillion(Object.FindAnyObjectByType<FirstPersonWalker>());
                return;
            }

            if (scenePath == PhaseDestination.MainMenuScene)
            {
                if (wasInWorld)
                {
                    wasInWorld = false;
                    HideAvatar();
                    HideRemoteBike();
                    isPassenger = false;
                    MultiplayerSession.Disconnect();
                    return;
                }
            }
            else if (MultiplayerSession.InGame)
            {
                wasInWorld = true;
            }

            if (!MultiplayerSession.InGame)
            {
                HideAvatar();
                HideRemoteBike();
                if (isPassenger) ExitPillion(Object.FindAnyObjectByType<FirstPersonWalker>());
                return;
            }

            var walker = Object.FindAnyObjectByType<FirstPersonWalker>();
            cachedWalker = walker;
            if (walker != null && scenePath != PhaseDestination.MainMenuScene)
                MultiplayerSession.NotifySceneReady(scenePath);

            UpdateRemoteBike(scenePath, walker);

            if (scenePath == PhaseDestination.PrologoScene)
                UpdatePrologueAvatar(scenePath);
            else
                UpdateGameplayAvatar(scenePath);

            if (walker != null && MultiplayerSession.Connected)
            {
                SendSnapshot(walker, scenePath);
                SendLocalBike(walker, scenePath);
            }
        }

        private void LateUpdate()
        {
            if (!isPassenger || cachedWalker == null || !remoteBikeVisible) return;
            Quaternion bikeRot = Quaternion.Euler(0f, remoteBikeYaw, 0f) * Quaternion.Euler(0f, 0f, remoteBikeLean);
            Vector3 seatPos = remoteBikePos + bikeRot * PillionSeatLocal;
            cachedWalker.SetPassengerPose(seatPos, remoteBikeYaw, remoteBikeLean);
        }

        private void UpdatePrologueAvatar(string scenePath)
        {
            if (prologueWorld == null) prologueWorld = Object.FindAnyObjectByType<PrologoWorld>();
            if (prologueSequence == null) prologueSequence = Object.FindAnyObjectByType<PrologoSequence>();
            if (prologueWorld == null || prologueSequence == null)
            {
                HideAvatar();
                return;
            }

            if (!prologueSequence.InSeatStage)
            {
                // During the walking/boarding film in the station, show the
                // other player walking beside the camera using their live
                // snapshot with a slight lateral offset so they never overlap
                // the local passenger's eye.
                var snap = MultiplayerSession.RemoteSnapshot;
                if (!snap.valid || string.IsNullOrEmpty(snap.scene) || snap.scene != scenePath)
                {
                    HideAvatar();
                    return;
                }
                Vector3 right = Quaternion.Euler(0f, snap.yaw, 0f) * Vector3.right;
                float sideOffset = MultiplayerSession.IsHost ? .62f : -.62f;
                Vector3 world = snap.pos + right * sideOffset;
                var walkAvatar = EnsureAvatar();
                walkAvatar.SetVisible(true);
                walkAvatar.SetGameplayPose(world, snap.yaw, snap.pitch, snap.roll,
                    snap.headYaw, false, false, snap.moving, false, false);
                return;
            }

            if (prologueWorld.Bus == null)
            {
                HideAvatar();
                return;
            }

            var bus = prologueWorld.Bus;
            Transform root = bus.Root;
            if (root == null)
            {
                HideAvatar();
                return;
            }

            // The second passenger sits in the aisle seat beside seat 14.
            Vector3 localSeat = new Vector3(-.68f, PrologoBusInterior.FloorY,
                PrologoBusInterior.SeatLocalZ);
            Vector3 feet = root.TransformPoint(localSeat);
            Quaternion rotation = Quaternion.Euler(0f, PrologoWorld.BusYaw, 0f);

            int stage = prologueSequence.StageIndex;
            float stageTime = prologueSequence.StageTime;
            float vibration = prologueSequence.SeatVibration;
            float time = Time.time;
            feet += Vector3.up * (Mathf.Sin(time * 26f) * .006f + Mathf.Sin(time * 11.3f) * .003f) * vibration;
            feet += Vector3.right * (Mathf.Sin(time * 17f) * .004f) * vibration;

            if (stage == 6) // Crash
            {
                const float crashDuration = 1.4f;
                float u = Mathf.Clamp01(stageTime / crashDuration);
                float thrown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stageTime / (crashDuration * .55f)));
                Vector3 forward = Quaternion.Euler(0f, PrologoWorld.BusYaw, 0f) * Vector3.forward;
                feet += forward * (thrown * 1.25f);
                feet += Vector3.up * (Mathf.Sin(thrown * Mathf.PI) * .12f);
                vibration = Mathf.Lerp(18f, 0f, u);
                feet += Vector3.up * (Mathf.Sin(time * 26f) * .006f + Mathf.Sin(time * 11.3f) * .003f) * vibration;
                feet += Vector3.right * (Mathf.Sin(time * 17f) * .004f) * vibration;
                float roll = Mathf.Sin(u * 18f) * 6f * (1f - u) + Mathf.Sin(time * 22f) * 2f * (1f - u);
                rotation = rotation * Quaternion.Euler(thrown * 26f, 0f, roll);
            }
            else if (stage == 7) // CrashBlack
            {
                rotation = rotation * Quaternion.Euler(26f, 0f, 0f);
            }

            var avatar = EnsureAvatar();
            avatar.SetVisible(true);
            var remote = MultiplayerSession.RemoteSnapshot;
            float lookPitch = remote.valid ? remote.headPitch : prologueSequence.SeatLookPitch;
            float lookYaw = remote.valid ? remote.headYaw : 0f;
            avatar.SetPrologueSeated(feet, rotation, lookPitch, lookYaw);
        }

        private void UpdateGameplayAvatar(string scenePath)
        {
            var snapshot = MultiplayerSession.RemoteSnapshot;
            if (!snapshot.valid || string.IsNullOrEmpty(snapshot.scene) || snapshot.scene != scenePath ||
                snapshot.space != (int)MultiplayerSession.CurrentSpace())
            {
                HideAvatar();
                return;
            }
            Vector3 world = MultiplayerSession.LogicalToWorld(snapshot.pos, snapshot.space);
            bool onBike = snapshot.driving || snapshot.passenger;
            if (snapshot.driving && !snapshot.passenger)
            {
                // Sit the remote rider on the CG saddle slightly behind the
                // bike pivot so their legs/arms align with the bike.
                Quaternion bikeRot = Quaternion.Euler(0f, snapshot.yaw, 0f) * Quaternion.Euler(0f, 0f, snapshot.roll);
                world += bikeRot * new Vector3(0f, 0f, -.18f);
            }
            var avatar = EnsureAvatar();
            avatar.SetVisible(true);
            avatar.SetGameplayPose(world, snapshot.yaw, snapshot.pitch, snapshot.roll,
                snapshot.headYaw, snapshot.crouch, snapshot.seated, snapshot.moving, snapshot.running, snapshot.waking,
                onBike);
        }

        // ---------------- remote CG motorbike & pillion ----------------

        private void SendLocalBike(FirstPersonWalker walker, string scenePath)
        {
            var bike = walker.Motorbike;
            bool active = bike != null && bike.HasBike;
            bool riding = active && bike.Riding;
            float now = Time.unscaledTime;
            bool stateChanged = active != lastSentBikeActive || riding != lastSentBikeRiding;
            if (!stateChanged && (!active || now < nextBikeSendAt)) return;
            nextBikeSendAt = now + (riding ? SnapshotInterval : .25f);
            lastSentBikeActive = active;
            lastSentBikeRiding = riding;
            int space = (int)MultiplayerSession.CurrentSpace();
            Vector3 logical = active ? MultiplayerSession.WorldToLogical(bike.WorldPosition) : Vector3.zero;
            float yaw = active ? bike.WorldYaw : 0f;
            float lean = active ? bike.LeanAngle : 0f;
            MultiplayerSession.SendBikeState(active, scenePath, space, logical, yaw, lean, riding);
        }

        private void UpdateRemoteBike(string scenePath, FirstPersonWalker walker)
        {
            var bike = MultiplayerSession.RemoteBike;
            bool valid = bike.active && !string.IsNullOrEmpty(bike.scene) &&
                bike.scene == scenePath && bike.space == (int)MultiplayerSession.CurrentSpace();
            if (!valid)
            {
                HideRemoteBike();
                if (isPassenger) ExitPillion(walker);
                return;
            }

            Vector3 targetPos = MultiplayerSession.LogicalToWorld(bike.pos, bike.space);
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            if (!hasRemoteBikePose || (targetPos - remoteBikePos).sqrMagnitude > 25f)
            {
                remoteBikePos = targetPos;
                remoteBikeYaw = bike.yaw;
                remoteBikeLean = bike.lean;
                hasRemoteBikePose = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-24f * dt);
                remoteBikePos = Vector3.Lerp(remoteBikePos, targetPos, k);
                remoteBikeYaw = Mathf.LerpAngle(remoteBikeYaw, bike.yaw, k);
                remoteBikeLean = Mathf.Lerp(remoteBikeLean, bike.lean, k);
            }

            EnsureRemoteBikeVisual();
            if (remoteBikeVisual != null)
            {
                if (!remoteBikeVisual.gameObject.activeSelf)
                    remoteBikeVisual.gameObject.SetActive(true);
                remoteBikeVisual.SetPositionAndRotation(remoteBikePos,
                    Quaternion.Euler(0f, remoteBikeYaw, 0f) * Quaternion.Euler(0f, 0f, remoteBikeLean));
                remoteBikeVisible = true;
            }

            if (walker == null) return;

            if (isPassenger)
            {
                if (!bike.riding || PhaseTransition.Busy || !walker.Passenger)
                {
                    ExitPillion(walker);
                    return;
                }
                if (CanReadWorldInput(walker) && GameInput.InteractPressed())
                {
                    GameInput.ConsumeInteract();
                    ExitPillion(walker);
                    return;
                }
                Quaternion bikeRot = Quaternion.Euler(0f, remoteBikeYaw, 0f) * Quaternion.Euler(0f, 0f, remoteBikeLean);
                walker.SetPassengerPose(remoteBikePos + bikeRot * PillionSeatLocal, remoteBikeYaw, remoteBikeLean);
                return;
            }

            if (bike.riding && CanReadWorldInput(walker) && CanBoardPillion(walker) && GameInput.InteractPressed())
            {
                GameInput.ConsumeInteract();
                EnterPillion(walker);
            }
        }

        private bool CanBoardPillion(FirstPersonWalker walker)
        {
            if (!remoteBikeVisible || walker == null || isPassenger) return false;
            if (walker.Driving || walker.Passenger || walker.TraversalActive || walker.Noclip || walker.WakingUp) return false;
            if (PhaseTransition.Busy || walker.MenuOpen || walker.InputLocked) return false;
            Vector3 p = walker.transform.position;
            if (Mathf.Abs(p.y - remoteBikePos.y) > 2.2f) return false;
            float dx = p.x - remoteBikePos.x, dz = p.z - remoteBikePos.z;
            return dx * dx + dz * dz <= PillionMountRadius * PillionMountRadius;
        }

        private void EnterPillion(FirstPersonWalker walker)
        {
            if (walker == null || !walker.BeginPassenger(remoteBikeYaw, PillionEyeLocal)) return;
            isPassenger = true;
            Quaternion bikeRot = Quaternion.Euler(0f, remoteBikeYaw, 0f) * Quaternion.Euler(0f, 0f, remoteBikeLean);
            walker.SetPassengerPose(remoteBikePos + bikeRot * PillionSeatLocal, remoteBikeYaw, remoteBikeLean);
        }

        private void ExitPillion(FirstPersonWalker walker)
        {
            isPassenger = false;
            if (walker == null || !walker.Passenger) return;
            Quaternion facing = Quaternion.Euler(0f, remoteBikeYaw, 0f);
            Vector3 spot = remoteBikePos + facing * new Vector3(1.3f, 0f, -.4f);
            if (Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider != null && !hit.collider.transform.IsChildOf(walker.transform))
            {
                spot.y = hit.point.y + .05f;
            }
            walker.EndPassenger(spot, remoteBikeYaw);
        }

        private static bool CanReadWorldInput(FirstPersonWalker walker)
        {
            return walker != null && !walker.MenuOpen && !walker.InputLocked &&
                Cursor.lockState == CursorLockMode.Locked && GameInput.HasAnyDevice();
        }

        private void EnsureRemoteBikeVisual()
        {
            if (remoteBikeVisual != null) return;
            var created = MotorbikeRide.CreateVisualInstance(remoteBikeMaterials);
            if (created == null) return;
            created.transform.SetParent(transform, false);
            created.SetActive(false);
            remoteBikeVisual = created.transform;
        }

        private void HideRemoteBike()
        {
            remoteBikeVisible = false;
            hasRemoteBikePose = false;
            if (remoteBikeVisual != null && remoteBikeVisual.gameObject.activeSelf)
                remoteBikeVisual.gameObject.SetActive(false);
        }

        private void CleanupRemoteBike()
        {
            if (remoteBikeVisual != null) Destroy(remoteBikeVisual.gameObject);
            remoteBikeVisual = null;
            remoteBikeVisible = false;
            foreach (var mat in remoteBikeMaterials)
                if (mat != null) Destroy(mat);
            remoteBikeMaterials.Clear();
        }

        private void OnGUI()
        {
            if (!MultiplayerSession.InGame || cachedWalker == null || !remoteBikeVisible) return;
            if (cachedWalker.MenuOpen || cachedWalker.InputLocked) return;
            var bike = MultiplayerSession.RemoteBike;
            string text;
            float y;
            if (isPassenger)
            {
                text = "Na garupa · Pressione " + GameInput.InteractPrompt + " para descer";
                y = Screen.height * .74f;
            }
            else if (bike.riding && CanBoardPillion(cachedWalker))
            {
                text = "Pressione " + GameInput.InteractPrompt + " para subir na garupa";
                y = Screen.height * .57f;
            }
            else return;

            if (pillionPromptStyle == null)
            {
                pillionPromptStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 42f, 16, 26)),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(.96f, .98f, .9f) }
                };
            }
            float width = Mathf.Clamp(Screen.width * .55f, 360f, 660f);
            GUI.Box(new Rect((Screen.width - width) * .5f, y, width, 42f), text, pillionPromptStyle);
        }

        private RemotePlayerAvatar EnsureAvatar()
        {
            if (avatar == null)
            {
                var go = new GameObject("Remote player (LAN)");
                go.transform.SetParent(transform, false);
                avatar = go.AddComponent<RemotePlayerAvatar>();
                avatar.Initialize(MultiplayerSession.IsHost ? 0 : 1);
            }
            return avatar;
        }

        private void HideAvatar()
        {
            if (avatar != null) avatar.SetVisible(false);
        }

        private void SendSnapshot(FirstPersonWalker walker, string scenePath)
        {
            float now = Time.unscaledTime;
            if (now < nextSnapshotAt) return;
            nextSnapshotAt = now + SnapshotInterval;

            Vector3 position = walker.transform.position;
            float dt = now - lastSnapshotAt;
            bool moving = false;
            if (hasLastSentPosition && lastSnapshotScene == scenePath && dt > .0001f)
            {
                Vector3 delta = position - lastSentPosition;
                delta.y = 0f;
                moving = delta.sqrMagnitude / (dt * dt) > .25f;
            }
            lastSentPosition = position;
            lastSnapshotScene = scenePath;
            lastSnapshotAt = now;
            hasLastSentPosition = true;

            float yaw = walker.transform.eulerAngles.y;
            float pitch = walker.LookPitch;
            float headPitch = pitch;
            float headYaw = 0f;
            float roll = walker.ViewOrientation != null
                ? Mathf.DeltaAngle(0f, walker.ViewOrientation.localEulerAngles.z) : 0f;
            if (scenePath == PhaseDestination.PrologoScene && prologueSequence != null && prologueSequence.InSeatStage)
            {
                headPitch = prologueSequence.SeatLookPitch;
                headYaw = prologueSequence.SeatLookYaw;
            }
            else if (walker.Driving || walker.Passenger)
            {
                headYaw = walker.DriveLookYaw;
                if (walker.Passenger) roll = remoteBikeLean;
                else if (walker.Motorbike != null) roll = walker.Motorbike.LeanAngle;
            }
            int space = (int)MultiplayerSession.CurrentSpace();
            Vector3 logical = MultiplayerSession.WorldToLogical(position);
            MultiplayerSession.SendSnapshot(scenePath, space, logical, yaw, pitch, roll,
                headPitch, headYaw, 0f,
                walker.IsCrouching, walker.Seated, walker.Driving && !walker.Passenger, walker.Passenger, walker.TraversalActive,
                moving, walker.IsRunning && moving, walker.WakingUp, walker.Noclip);
        }
    }
}
