using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Folha de porta da escola. O transform é a dobradiça: a folha pende da
    // origem e gira um quarto de volta em Y, sempre para o lado oposto ao do
    // jogador, para não varrer a câmera.
    public sealed class SchoolDoor : MonoBehaviour
    {
        // A folha abre só até 88°: em 92° ela cruzava o vão e a espessura da
        // porta entrava no batente. O puxador também fica livre da parede.
        const float OpenAngle = 88f;
        const float Speed = 220f;
        static AudioClip clip;
        static readonly List<SchoolDoor> doors = new List<SchoolDoor>();
        Quaternion closed;
        Quaternion open;
        bool isOpen;
        string syncKey;
        bool syncSubscribed;

        public bool IsOpen => isOpen;
        public float OpeningFraction => Mathf.Clamp01(Quaternion.Angle(closed, transform.localRotation) / OpenAngle);
        public static IReadOnlyList<SchoolDoor> All => doors;

        // O sino fecha todas as portas de uma vez, sem som: ninguém pode ser
        // pego dentro de um vão quando os blocos forem reconstruídos.
        public void CloseImmediate()
        {
            isOpen = false;
            open = closed;
            transform.localRotation = closed;
            if (!string.IsNullOrEmpty(syncKey))
                MultiplayerSession.StoreState(syncKey, "0");
        }

        // Centro da folha, não a dobradiça: é nele que o jogador aponta.
        public Vector3 LeafCenter => transform.TransformPoint(new Vector3(0f, 1.1f, .58f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            doors.Clear();
            clip = null;
        }

        void OnEnable() => doors.Add(this);
        void OnDisable() => doors.Remove(this);

        void Awake()
        {
            closed = transform.localRotation;
            open = closed;
            syncKey = MultiplayerSession.StableTransformKey("schooldoor", transform);
            if (!syncSubscribed)
            {
                syncSubscribed = true;
                MultiplayerSession.StateChanged += OnRemoteState;
            }
            if (MultiplayerSession.TryGetState(syncKey, out string saved) && saved == "1")
            {
                isOpen = true;
                open = Quaternion.AngleAxis(-OpenAngle, Vector3.up) * closed;
                transform.localRotation = open;
            }
        }

        void OnDestroy()
        {
            if (!syncSubscribed) return;
            syncSubscribed = false;
            MultiplayerSession.StateChanged -= OnRemoteState;
        }

        void OnRemoteState(string key, string value)
        {
            if (key != syncKey) return;
            bool remote = value == "1";
            if (isOpen == remote) return;
            isOpen = remote;
            open = isOpen
                ? Quaternion.AngleAxis(-OpenAngle, Vector3.up) * closed
                : closed;
            if (clip == null) clip = Resources.Load<AudioClip>("Ermo/Audio/abrir_porta");
            if (clip == null) clip = Resources.Load<AudioClip>("Ermo/Audio/door_open");
            if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, .55f);
        }

        public void Toggle(Vector3 actorPosition, Vector3 soundPosition)
        {
            isOpen = !isOpen;
            float side = Vector3.Dot(actorPosition - transform.position, transform.right);
            open = isOpen
                ? Quaternion.AngleAxis(side >= 0f ? -OpenAngle : OpenAngle, Vector3.up) * closed
                : closed;
            if (clip == null) clip = Resources.Load<AudioClip>("Ermo/Audio/abrir_porta");
            if (clip == null) clip = Resources.Load<AudioClip>("Ermo/Audio/door_open");
            if (clip != null) AudioSource.PlayClipAtPoint(clip, soundPosition, .72f);
            if (!string.IsNullOrEmpty(syncKey))
                MultiplayerSession.PublishState(syncKey, isOpen ? "1" : "0");
        }

        void Update()
        {
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, open, Speed * Time.deltaTime);
        }
    }
}
