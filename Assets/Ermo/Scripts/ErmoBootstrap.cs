using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ermo
{
    public sealed class ErmoBootstrap : MonoBehaviour
    {
        [SerializeField] private WorldSettings settings;
        [SerializeField] private Shader surfaceShader;
        [SerializeField] private Shader skyShader;
        [SerializeField] private Shader lensShader;
        [SerializeField] private Camera outputCamera;
        public WorldSettings Configuration => settings;
        public Shader SurfaceShader => surfaceShader;
        private WorldSettings runtimeSettings;
        private CyberShotProfile runtimeCameraProfile;
        private ProceduralWorld world;
        private FirstPersonWalker walker;
        private PixelDisplay display;
        private GameObject session;
        private GameObject playerRig;
        private Material sky;
        private string seedInput;
        private bool showInfo = true;
        private GUIStyle small, pauseTitle, pauseText;
        private float startedAt;
        private const float IntroFadeDuration = 2.2f;

        private void Start()
        {
            foreach (var preview in ErmoPreview.FindLive())
            {
                preview.gameObject.SetActive(false); Destroy(preview.gameObject);
            }
            if (settings == null || surfaceShader == null || skyShader == null || lensShader == null)
            {
                Debug.LogError("Ermo: scene references are missing. Open Assets/Ermo/Scenes/Sitios.unity.");
                enabled = false; return;
            }
            seedInput = settings.seed;
            StartWorld(seedInput);
        }

        private void StartWorld(string seed)
        {
            SceneManager.SetActiveScene(gameObject.scene);
            if (WaterWorld.Instance != null) WaterWorld.Instance.SetVisible(false);
            if (playerRig != null) { playerRig.SetActive(false); Destroy(playerRig); }
            if (session != null) { session.SetActive(false); Destroy(session); }
            if (sky != null) Destroy(sky);
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeCameraProfile != null) Destroy(runtimeCameraProfile);
            runtimeSettings = Instantiate(settings);
            runtimeCameraProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeCameraProfile.ApplyTo(runtimeSettings);
            runtimeSettings.fogStyle = FogStyle.ExponentialDistance;
            runtimeSettings.seed = seed.Trim(); seedInput = runtimeSettings.seed;
            session = new GameObject("Ermo — " + seedInput); session.transform.SetParent(transform, false);
            playerRig = new GameObject("Player and digital capture rig"); playerRig.transform.SetParent(session.transform,false);
            var player = new GameObject("Walker"); player.transform.SetParent(playerRig.transform, false);
            // WorldStore restores saved terrain parameters before the spawn height is sampled.
            world = session.AddComponent<ProceduralWorld>();
            world.Initialize(runtimeSettings, player.transform, surfaceShader);
            ConfigureAtmosphere();
            float z = 7, x = world.Sampler.RoadX(z);
            player.transform.position = world.Sampler.Point(x, z) + Vector3.up * .6f;
            player.AddComponent<CharacterController>();
            walker = player.AddComponent<FirstPersonWalker>(); walker.Initialize(runtimeSettings);
            player.AddComponent<HouseInteraction>().Initialize(walker.View);
            player.AddComponent<RuralAudio>().Initialize(walker,world,runtimeSettings);
            playerRig.AddComponent<WaterPassage>().Initialize(walker,session,runtimeSettings);
            display = playerRig.AddComponent<PixelDisplay>(); display.Initialize(walker.View, runtimeSettings, lensShader, outputCamera);
            PhaseHotkeys.CompletePendingBalnearioEntry(playerRig.GetComponent<WaterPassage>());
            startedAt = Time.unscaledTime;
        }

        private void ConfigureAtmosphere()
        {
            ErmoAtmosphere.Apply(runtimeSettings);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.84f,.63f,.51f)*.22f;
            sky = new Material(skyShader); RenderSettings.skybox = sky;
            var sunObject = new GameObject("Low sunset"); sunObject.transform.SetParent(session.transform, false);
            var sun = sunObject.AddComponent<Light>(); sun.type = LightType.Directional;
            sun.color = new Color(1f,.80f,.58f); sun.intensity = 1.45f; sun.shadows = LightShadows.Soft;
            // Low sunset ahead-left along the road, like the reference photograph.
            sun.transform.rotation = Quaternion.Euler(12,164,0); RenderSettings.sun = sun;
            Shader.SetGlobalVector("_ErmoSunDirection", -sun.transform.forward);
        }

        private void Update()
        {
            if (walker == null || Keyboard.current == null) return;
            var keyboard = Keyboard.current;
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame)
            {
                walker.MenuOpen = !walker.MenuOpen;
                FirstPersonWalker.LockCursor(!walker.MenuOpen);
            }
            if (keyboard.hKey.wasPressedThisFrame && !walker.MenuOpen) showInfo = !showInfo;
        }

        private void OnGUI()
        {
            if (walker == null) return;
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { fontSize = 12 };
            }
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            GUI.color = new Color(.94f, .97f, .83f, .9f);
            if (showInfo && !walker.MenuOpen && !(walker.GetComponentInParent<WaterPassage>()?.InWaterWorld ?? false))
            {
                if (Time.unscaledTime - startedAt < 14)
                    GUI.Label(new Rect(28, height - 62, 650, 48), "WASD  caminhar    SHIFT  correr    ESPAÇO  pular    MOUSE  olhar\nESC / F1  pausa    H  interface", small);
            }
            if (!walker.MenuOpen) { DrawIntroFade(width, height); return; }
            DrawPauseOverlay(width, height);
            DrawIntroFade(width, height);
        }

        // Paused phase shows only its name, the same way the atacarejo does.
        private void DrawPauseOverlay(float width, float height)
        {
            if (pauseTitle == null)
            {
                pauseTitle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                pauseText = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            }
            GUI.color = new Color(0f, 0f, 0f, .6f);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            bool inBalneario = walker.GetComponentInParent<WaterPassage>()?.InWaterWorld ?? false;
            string phase = inBalneario ? "B A L N E Á R I O" : "S Í T I O S";
            GUI.Label(new Rect(0, height * .42f, width, 40), phase, pauseTitle);
            GUI.Label(new Rect(0, height * .42f + 44, width, 24), "Esc  continuar", pauseText);
        }

        private void DrawIntroFade(float width, float height)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - startedAt) / IntroFadeDuration);
            float easedProgress = progress * progress * (3f - 2f * progress);
            float alpha = 1f - easedProgress;
            if (alpha <= 0f) return;
            GUI.color = new Color(0, 0, 0, alpha);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void OnDestroy()
        {
            if (playerRig != null && playerRig.transform.parent == null) Destroy(playerRig);
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeCameraProfile != null) Destroy(runtimeCameraProfile);
            if (sky != null) Destroy(sky);
            FirstPersonWalker.LockCursor(false);
        }
    }
}
