using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Persistent main-thread bridge for the LAN session: pumps the socket
    // inbox, reports scene readiness, sends the local player snapshot and
    // presents the other player with the NPC human model.
    public sealed class MultiplayerSync : MonoBehaviour
    {
        private const float SnapshotInterval = .05f;

        private RemotePlayerAvatar avatar;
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
                prologueSequence = null;
                prologueWorld = null;
            }

            if (!MultiplayerSession.Active)
            {
                wasInWorld = false;
                HideAvatar();
                return;
            }

            if (scenePath == PhaseDestination.MainMenuScene)
            {
                if (wasInWorld)
                {
                    wasInWorld = false;
                    HideAvatar();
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
                return;
            }

            var walker = Object.FindAnyObjectByType<FirstPersonWalker>();
            if (walker != null && scenePath != PhaseDestination.MainMenuScene)
                MultiplayerSession.NotifySceneReady(scenePath);

            if (scenePath == PhaseDestination.PrologoScene)
                UpdatePrologueAvatar();
            else
                UpdateGameplayAvatar(scenePath);

            if (walker != null && MultiplayerSession.Connected)
                SendSnapshot(walker, scenePath);
        }

        private void UpdatePrologueAvatar()
        {
            if (prologueWorld == null) prologueWorld = Object.FindAnyObjectByType<PrologoWorld>();
            if (prologueSequence == null) prologueSequence = Object.FindAnyObjectByType<PrologoSequence>();
            if (prologueWorld == null || prologueSequence == null || prologueWorld.Bus == null ||
                !prologueSequence.InSeatStage)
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
            avatar.SetPrologueSeated(feet, rotation,
                prologueSequence.SeatLookPitch, prologueSequence.SeatLookYaw);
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
            var avatar = EnsureAvatar();
            avatar.SetVisible(true);
            avatar.SetGameplayPose(world, snapshot.yaw, snapshot.pitch, snapshot.roll,
                0f, snapshot.crouch, snapshot.seated, snapshot.moving, snapshot.running, snapshot.waking);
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
            float roll = walker.ViewOrientation != null
                ? Mathf.DeltaAngle(0f, walker.ViewOrientation.localEulerAngles.z) : 0f;
            int space = (int)MultiplayerSession.CurrentSpace();
            Vector3 logical = MultiplayerSession.WorldToLogical(position);
            MultiplayerSession.SendSnapshot(scenePath, space, logical, yaw, pitch, roll,
                pitch, 0f, 0f,
                walker.IsCrouching, walker.Seated, walker.Driving, walker.TraversalActive,
                moving, walker.IsRunning && moving, walker.WakingUp, walker.Noclip);
        }
    }
}
