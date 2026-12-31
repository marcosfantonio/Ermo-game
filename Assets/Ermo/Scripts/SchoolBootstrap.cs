using UnityEngine;

namespace Ermo
{
    // Entry point of the Escola de Férias phase. Whatever loads Escola.unity,
    // this builds the player with the Dreamcore camera (the same pieces the
    // meadow uses), places them in the corridor and starts the school.
    public sealed class SchoolBootstrap : MonoBehaviour
    {
        [Header("Jogador")]
        [SerializeField] WorldSettings settings;
        [SerializeField] Shader lensShader;

        [Header("Chegada na escola (coordenadas da planta)")]
        [SerializeField] Vector3 arrival = SchoolLayout.Spawn;
        [SerializeField] float arrivalYaw = SchoolLayout.SpawnYaw;

        [Header("Próxima fase")]
        [SerializeField] PhaseDestination nextPhase = new PhaseDestination();

        WorldSettings runtimeSettings;
        CyberShotProfile runtimeProfile;
        FirstPersonWalker walker;
        bool ownsPlayer;
        static bool lyingArrival;

        public WorldSettings Settings => runtimeSettings != null ? runtimeSettings : settings;
        public PhaseDestination NextPhase => nextPhase;

        // Called by the Atacarejo corridor: the next scene starts with the
        // player lying on the school corridor floor.
        public static void RequestLyingArrival() => lyingArrival = true;
        public static bool LyingArrivalPending => lyingArrival;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lyingArrival = false;

        void Start()
        {
            var world = SchoolWorld.Instance;
            if (world == null || settings == null || lensShader == null)
            {
                Debug.LogError("Escola: SchoolWorld, WorldSettings ou PixelLens ausente na cena.");
                enabled = false;
                return;
            }
            walker = FindAnyObjectByType<FirstPersonWalker>();
            if (walker == null) { walker = CreatePlayer(); ownsPlayer = true; }
            PauseMenu.Attach(walker.gameObject, walker, "E S C O L A");
            world.Begin(walker, Settings, arrival, arrivalYaw,
                        nextPhase != null && nextPhase.IsValid ? nextPhase : new PhaseDestination());
            if (lyingArrival)
            {
                lyingArrival = false;
                walker.BeginLyingWake();
            }
        }

        // Same rig as the meadow's ErmoBootstrap: walker, hands-free camera
        // motion, Dreamcore capture on its own output camera.
        FirstPersonWalker CreatePlayer()
        {
            runtimeSettings = Instantiate(settings);
            runtimeProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeProfile.ApplyTo(runtimeSettings);
            runtimeSettings.seed = GameSession.ResolveSeed(runtimeSettings.seed);
            var rig = new GameObject("Jogador e câmera");
            var body = new GameObject("Walker");
            body.transform.SetParent(rig.transform, false);
            body.AddComponent<CharacterController>();
            var player = body.AddComponent<FirstPersonWalker>();
            player.Initialize(runtimeSettings);
            body.AddComponent<SchoolInteraction>().Initialize(player.View);
            rig.AddComponent<PixelDisplay>().Initialize(player.View, runtimeSettings, lensShader);
            return player;
        }

        // Esc / F1 pause. The menu itself is the shared camera-style PauseMenu
        // (attached in Start), so nothing is drawn here.
        void OnDestroy()
        {
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (ownsPlayer) FirstPersonWalker.LockCursor(false);
        }
    }
}
