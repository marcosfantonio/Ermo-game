using UnityEngine;

namespace Ermo
{
    // Entry point of the Atacarejo phase. Whatever loads Atacarejo.unity,
    // this builds the player with the Dreamcore camera (the same pieces the
    // meadow uses), places them at the arrival and starts the market.
    // Everything a designer may want to change is here, in the Inspector:
    // the arrival point and the phase the staff entrance leads to.
    public sealed class AtacarejoBootstrap : MonoBehaviour
    {
        [Header("Jogador")]
        [SerializeField] WorldSettings settings;
        [SerializeField] Shader lensShader;

        [Header("Chegada no mercado (coordenadas da planta)")]
        [Tooltip("Chegada ao abrir a cena diretamente. Pelo Balneário o jogador acorda no freezer.")]
        [SerializeField] Vector3 arrival = AtacarejoLayout.Spawn;
        [SerializeField] float arrivalYaw;
        [Tooltip("A porta SAÍDA falsa devolve ao vestíbulo, não ao freezer.")]
        [SerializeField] Vector3 loopArrival = AtacarejoLayout.Spawn;

        [Header("Próxima fase (entrada de funcionários, atrás da câmara 13)")]
        [SerializeField] PhaseDestination nextPhase = new PhaseDestination();

        WorldSettings runtimeSettings;
        CyberShotProfile runtimeProfile;
        FirstPersonWalker walker;
        bool ownsPlayer;

        public PhaseDestination NextPhase => nextPhase;
        public WorldSettings Settings => runtimeSettings != null ? runtimeSettings : settings;

        void Start()
        {
            var world = AtacarejoWorld.Instance;
            if (world == null || settings == null || lensShader == null)
            {
                Debug.LogError("Atacarejo: AtacarejoWorld, WorldSettings ou PixelLens ausente na cena.");
                enabled = false;
                return;
            }
            walker = FindAnyObjectByType<FirstPersonWalker>();
            if (walker == null) { walker = CreatePlayer(); ownsPlayer = true; }
            if (walker.GetComponent<AtacarejoUse>() == null) walker.gameObject.AddComponent<AtacarejoUse>();
            PauseMenu.Attach(walker.gameObject, walker, "A T A C A R E J O");
            // The vortex asks for the freezer threshold; every other load
            // (direct scene, menu, validation) keeps the configured arrival.
            bool freezerArrival = FreezerArrival.ConsumeRequest();
            if (freezerArrival)
            {
                Transform rig = walker.transform.parent != null ? walker.transform.parent : walker.transform;
                var effects = rig.GetComponentInParent<WaterImmersionEffects>();
                if (effects == null) effects = rig.gameObject.AddComponent<WaterImmersionEffects>();
                effects.Initialize(Settings);
            }
            Vector3 spawn = freezerArrival ? FreezerArrival.ArrivalPoint : arrival;
            float yaw = freezerArrival ? FreezerArrival.ArrivalYaw : arrivalYaw;
            Vector3 loop = loopArrival == Vector3.zero ? AtacarejoLayout.Spawn : loopArrival;
            world.Begin(walker, Settings, spawn, yaw, nextPhase, loop, freezerArrival);
        }

        // Same rig as the meadow's ErmoBootstrap: walker, hands-free camera
        // motion, Dreamcore capture on its own output camera.
        FirstPersonWalker CreatePlayer()
        {
            runtimeSettings = Instantiate(settings);
            runtimeProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeProfile.ApplyTo(runtimeSettings);
            runtimeSettings.seed = GameSession.ResolveSeed(runtimeSettings.seed);
            GraphicsPresets.Apply(runtimeSettings);
            var rig = new GameObject("Jogador e câmera");
            var body = new GameObject("Walker");
            body.transform.SetParent(rig.transform, false);
            body.AddComponent<CharacterController>();
            var player = body.AddComponent<FirstPersonWalker>();
            player.Initialize(runtimeSettings);
            body.AddComponent<HouseInteraction>().Initialize(player.View);
            rig.AddComponent<PixelDisplay>().Initialize(player.View, runtimeSettings, lensShader);
            return player;
        }

        void OnDestroy()
        {
            GraphicsPresets.Forget(runtimeSettings);
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (ownsPlayer) FirstPersonWalker.LockCursor(false);
        }
    }
}
