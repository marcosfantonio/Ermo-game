using UnityEngine;

namespace Ermo
{
    public sealed class HouseInteractable : MonoBehaviour
    {
        private static AudioClip doorClip, windowOpenClip, windowCloseClip;
        private static bool soundsLoaded;
        private HouseHinge[] hinges;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private bool isDoor;
        private bool isOpen;
        private string syncKey;
        private bool syncSubscribed;

        public string Prompt => isOpen
            ? $"Aperte {GameInput.InteractPrompt} para fechar"
            : $"Aperte {GameInput.InteractPrompt} para abrir";

        public float OpeningFraction
        {
            get
            {
                if (isDoor) return Mathf.Clamp01(Quaternion.Angle(closedRotation, transform.rotation)/90f);
                if (hinges == null || hinges.Length == 0) return 0;
                float amount = 0;
                foreach (var hinge in hinges) amount += hinge.OpeningFraction;
                return amount/hinges.Length;
            }
        }

        public void Bind(string houseId, bool forceDoorOpen = false)
        {
            LoadSounds();
            isDoor = transform.name.ToLowerInvariant().Contains("door");
            closedRotation = transform.rotation;
            openRotation = Quaternion.AngleAxis(90f, Vector3.up) * closedRotation;
            hinges = GetComponentsInChildren<HouseHinge>(true);
            foreach (var hinge in hinges) hinge.Bind();
            var random = new System.Random(unchecked((int)WorldHash.Of(houseId + ":" + transform.name)));
            if (isDoor && (forceDoorOpen || random.NextDouble() < .16)) isOpen = true;
            else if (!isDoor && random.NextDouble() < .24)
                isOpen = true;
            syncKey = MultiplayerSession.StableTransformKey("house", transform);
            if (!syncSubscribed)
            {
                syncSubscribed = true;
                MultiplayerSession.StateChanged += OnRemoteState;
            }
            if (MultiplayerSession.TryGetState(syncKey, out string saved))
                isOpen = saved == "1";
            ApplyOpenState(true);
        }

        private void OnRemoteState(string key, string value)
        {
            if (key != syncKey) return;
            bool remote = value == "1";
            if (isOpen == remote) return;
            isOpen = remote;
            if (isDoor && isOpen)
                openRotation = Quaternion.AngleAxis(90f, Vector3.up) * closedRotation;
            ApplyOpenState(false);
            if (isDoor)
            {
                AudioClip clip = isOpen ? doorClip : doorClip;
                if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, .5f);
            }
        }

        private void OnDestroy()
        {
            if (!syncSubscribed) return;
            syncSubscribed = false;
            MultiplayerSession.StateChanged -= OnRemoteState;
        }

        public void Toggle(Vector3 actorPosition, Vector3 soundPosition)
        {
            isOpen = !isOpen;
            if (isOpen && isDoor)
            {
                // Swing the quarter-turn toward the side where the player is standing.
                float side = Vector3.Dot(actorPosition - transform.position, transform.forward);
                openRotation = Quaternion.AngleAxis(side >= 0 ? 90f : -90f, Vector3.up) * closedRotation;
            }
            ApplyOpenState(false);
            AudioClip clip = isDoor ? doorClip : (isOpen ? windowOpenClip : windowCloseClip);
            if (clip != null) AudioSource.PlayClipAtPoint(clip, soundPosition, isDoor ? .72f : .432f);
            if (!string.IsNullOrEmpty(syncKey))
                MultiplayerSession.PublishState(syncKey, isOpen ? "1" : "0");
        }

        private static void LoadSounds()
        {
            if (soundsLoaded) return;
            doorClip = Resources.Load<AudioClip>("Ermo/Audio/abrir_porta");
            windowOpenClip = Resources.Load<AudioClip>("Ermo/Audio/window_open_custom");
            windowCloseClip = Resources.Load<AudioClip>("Ermo/Audio/window_close_custom");
            soundsLoaded = true;
        }

        private void ApplyOpenState(bool instantly)
        {
            if (isDoor)
            {
                if (instantly) transform.rotation = isOpen ? openRotation : closedRotation;
                return;
            }
            foreach (var hinge in hinges) hinge.SetOpen(isOpen, instantly);
        }

        private void Update()
        {
            if (!isDoor) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                isOpen ? openRotation : closedRotation, 240f * Time.deltaTime);
        }
    }

}
