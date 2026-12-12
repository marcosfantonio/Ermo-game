using UnityEngine;
using UnityEngine.InputSystem;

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
        GUIStyle pauseTitle, pauseText;

        public WorldSettings Settings => runtimeSettings != null ? runtimeSettings : settings;
        public PhaseDestination NextPhase => nextPhase;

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
            world.Begin(walker, Settings, arrival, arrivalYaw,
                        nextPhase != null && nextPhase.IsValid ? nextPhase : new PhaseDestination());
        }

        // Same rig as the meadow's ErmoBootstrap: walker, hands-free camera
        // motion, Dreamcore capture on its own output camera.
        FirstPersonWalker CreatePlayer()
        {
            runtimeSettings = Instantiate(settings);
            runtimeProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeProfile.ApplyTo(runtimeSettings);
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

        // Esc / F1 pauses, like in the meadow (only for a player we built).
        void Update()
        {
            if (!ownsPlayer || walker == null || walker.InputLocked || Keyboard.current == null) return;
            var keyboard = Keyboard.current;
            if (!keyboard.escapeKey.wasPressedThisFrame && !keyboard.f1Key.wasPressedThisFrame) return;
            walker.MenuOpen = !walker.MenuOpen;
            FirstPersonWalker.LockCursor(!walker.MenuOpen);
        }

        void OnGUI()
        {
            if (!ownsPlayer || walker == null || !walker.MenuOpen) return;
            if (pauseTitle == null)
            {
                pauseTitle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                pauseText = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            }
            GUI.color = new Color(0f, 0f, 0f, .6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * .42f, Screen.width, 40), "E S C O L A   D E   F É R I A S", pauseTitle);
            GUI.Label(new Rect(0, Screen.height * .42f + 44, Screen.width, 24), "Esc  continuar", pauseText);
        }

        void OnDestroy()
        {
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (ownsPlayer) FirstPersonWalker.LockCursor(false);
        }
    }
}
