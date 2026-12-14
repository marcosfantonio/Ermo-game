using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Standalone Shopping scene: builds the player rig, the digital-capture screen
    // and the shared pause screen around the mall that ShoppingWorld has already
    // assembled.
    public sealed class ShoppingBootstrap : MonoBehaviour
    {
        [SerializeField] private Camera outputCamera;
        [SerializeField] private Shader lensShader;

        private ShoppingWorld world;
        private ShoppingAudio audio;
        private WorldSettings runtimeSettings;
        private CyberShotProfile runtimeProfile;
        private FirstPersonWalker walker;
        private PixelDisplay display;
        private GameObject playerRig;
        private bool showInfo = true;
        private bool started;
        private float startedAt;
        private const float IntroFadeDuration = 2.4f;
        private GUIStyle small;

        private void Start()
        {
            world = GetComponent<ShoppingWorld>();
            if (world == null) world = FindFirstObjectByType<ShoppingWorld>();
            if (world == null || !world.Ready)
            {
                Debug.LogError("Ermo: the Shopping scene is missing its ShoppingWorld component.");
                enabled = false;
                return;
            }
            if (lensShader == null) lensShader = Shader.Find("Ermo/Pixel Lens");
            if (lensShader == null)
            {
                Debug.LogError("Ermo: the Pixel Lens shader is missing. Rebuild Shopping.unity from Ermo > Build Shopping Scene.");
                enabled = false;
                return;
            }

            runtimeSettings = ScriptableObject.CreateInstance<WorldSettings>();
            try { runtimeProfile = CyberShotProfile.CreateGameplayProfile(); }
            catch (System.InvalidOperationException exception)
            {
                Debug.LogError("Ermo: " + exception.Message);
                enabled = false;
                return;
            }
            runtimeProfile.ApplyTo(runtimeSettings);
            runtimeSettings.seed = world.Seed;
            runtimeSettings.chunkSize = 96;
            runtimeSettings.viewDistance = 2;
            runtimeSettings.fieldOfView = 64f;
            runtimeSettings.captureFourThree = true;
            runtimeSettings.audioVolume = .7f;
            runtimeSettings.renderHeight = 480;

            ConfigureAtmosphere();
            world.Validate();
            BuildPlayer();
            started = true;
            startedAt = Time.unscaledTime;
        }

        private void ConfigureAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.30f, .27f, .32f) * 1.45f;
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            var skylight = new GameObject("Skylight after hours");
            skylight.transform.SetParent(transform, false);
            var sun = skylight.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(.82f, .90f, 1f);
            sun.intensity = .45f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .5f;
            skylight.transform.rotation = Quaternion.Euler(58f, -34f, 0f);
            RenderSettings.sun = sun;
        }

        private void BuildPlayer()
        {
            playerRig = new GameObject("Player and digital capture rig");
            playerRig.transform.SetParent(transform, false);
            var player = new GameObject("Walker");
            player.transform.SetParent(playerRig.transform, false);
            player.transform.position = world.Spawn + Vector3.up * .05f;
            player.AddComponent<CharacterController>();
            walker = player.AddComponent<FirstPersonWalker>();
            walker.Initialize(runtimeSettings);
            audio = world.gameObject.GetComponent<ShoppingAudio>();
            if (audio == null) audio = world.gameObject.AddComponent<ShoppingAudio>();
            audio.Initialize(walker, runtimeSettings.audioVolume, world.Layout);
            display = playerRig.AddComponent<PixelDisplay>();
            display.Initialize(walker.View, runtimeSettings, lensShader, outputCamera);
            PauseMenu.Attach(player, walker, "SHOPPING");
            world.StartCorridor(walker);
        }

        private void Update()
        {
            if (!started || walker == null) return;
            if (!walker.MenuOpen && GameInput.InfoPressed()) showInfo = !showInfo;
        }

        private static string HintText()
        {
            if (GameInput.UsingGamepad)
                return "Analógico esq.  caminhar    LB  correr    A  pular    Analógico dir.  olhar\n" +
                       "R3  agachar    X  interagir    Y  interface    Start  opções    B  voltar";
            return "WASD  caminhar    SHIFT  correr    ESPAÇO  pular    MOUSE  olhar\n" +
                   "CTRL  agachar    E  interagir    H  interface    ESC  opções";
        }

        private void OnGUI()
        {
            if (!started || walker == null) return;
            if (small == null) small = new GUIStyle(GUI.skin.label) { fontSize = 12 };
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            GUI.color = new Color(.94f, .97f, .83f, .9f);
            if (showInfo && !walker.MenuOpen && Time.unscaledTime - startedAt < 16f)
                GUI.Label(new Rect(28, height - 62, 700, 48), HintText(), small);
            DrawIntroFade(width, height);
        }

        private void DrawIntroFade(float width, float height)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - startedAt) / IntroFadeDuration);
            float eased = progress * progress * (3f - 2f * progress);
            float alpha = 1f - eased;
            if (alpha <= 0f) return;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void OnDestroy()
        {
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeProfile != null) Destroy(runtimeProfile);
            FirstPersonWalker.LockCursor(false);
        }
    }
}
