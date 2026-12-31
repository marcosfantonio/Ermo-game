using UnityEngine;

namespace Ermo
{
    // One interactive service door between two shops. The leaf swings on a
    // hinge, E toggles it (through ShoppingCorridorUse) and walking through the
    // threshold hands the player to the shared backstage.
    public sealed class ShoppingCorridorDoor : MonoBehaviour
    {
        private Transform hinge;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private float opening = 1f;
        private float wallX = 7f;
        private float openSeconds = .55f;
        private float progress;
        private bool targetOpen;
        private int index = -1;
        private int side = 1;
        private ShoppingCorridorWorld world;
        private string syncKey;
        private bool syncSubscribed;

        public bool IsOpen => progress > .65f;
        public float OpeningFraction => progress;
        public int Index => index;
        public int Side => side;

        public void Initialize(Transform hingePivot, float wallDistance, float doorWidth,
            float openAngle, float seconds)
        {
            hinge = hingePivot;
            wallX = Mathf.Max(1f, wallDistance);
            opening = Mathf.Max(.4f, doorWidth);
            openSeconds = Mathf.Max(.2f, seconds);
            if (hinge != null)
            {
                closedRotation = hinge.localRotation;
                openRotation = closedRotation * Quaternion.Euler(0f, Mathf.Clamp(openAngle, 20f, 100f), 0f);
            }
        }

        // Called whenever a pooled chunk is assigned a new corridor index. The
        // door always comes back closed and with the new plan identity.
        public void Configure(int planIndex, int doorSide)
        {
            index = planIndex;
            side = doorSide >= 0 ? 1 : -1;
            targetOpen = false;
            progress = 0f;
            if (hinge != null) hinge.localRotation = closedRotation;
            syncKey = MultiplayerSession.StableTransformKey("shopdoor", transform) + ":" + index;
            if (!syncSubscribed)
            {
                syncSubscribed = true;
                MultiplayerSession.StateChanged += OnRemoteState;
            }
            if (MultiplayerSession.TryGetState(syncKey, out string saved) && saved == "1")
            {
                targetOpen = true;
                progress = 1f;
                if (hinge != null) hinge.localRotation = openRotation;
            }
        }

        public void Bind(ShoppingCorridorWorld corridor) => world = corridor;

        private void OnDestroy()
        {
            if (!syncSubscribed) return;
            syncSubscribed = false;
            MultiplayerSession.StateChanged -= OnRemoteState;
        }

        private void OnRemoteState(string key, string value)
        {
            if (key != syncKey) return;
            targetOpen = value == "1";
        }

        private void PublishState()
        {
            if (!string.IsNullOrEmpty(syncKey))
                MultiplayerSession.PublishState(syncKey, targetOpen ? "1" : "0");
        }

        public void Toggle()
        {
            targetOpen = !targetOpen;
            PublishState();
        }

        public void Open()
        {
            targetOpen = true;
            PublishState();
        }

        // The safe spot back in the corridor, and the yaw that looks back at
        // the corridor centre.
        public Vector3 FrontPoint => transform.TransformPoint(new Vector3(wallX - .85f, 0f, 0f));
        public float FrontYaw => transform.eulerAngles.y - 90f;

        private void Update() => Tick(Time.deltaTime);

        // Update and the batch validation share the same animation step.
        public void Tick(float deltaTime)
        {
            if (hinge == null) return;
            if (!Mathf.Approximately(progress, targetOpen ? 1f : 0f))
            {
                progress = Mathf.MoveTowards(progress, targetOpen ? 1f : 0f,
                    Mathf.Max(0f, deltaTime) / Mathf.Max(.2f, openSeconds));
                float eased = progress * progress * (3f - 2f * progress);
                hinge.localRotation = Quaternion.Slerp(closedRotation, openRotation, eased);
            }

            if (world == null || !world.CanEnterDoor || !IsOpen) return;
            var player = world.Walker;
            if (player == null) return;
            Vector3 local = transform.InverseTransformPoint(player.transform.position);
            // Past the wall plane but still inside the short vestibule.
            if (local.x > wallX + .32f && local.x < wallX + 1.34f &&
                Mathf.Abs(local.z) < opening * .5f && local.y < 2.2f)
                world.EnterBackstage(this);
        }
    }
}
