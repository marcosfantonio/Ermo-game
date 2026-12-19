using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Phase entry point for "A Rodoviária Sem Destino". It owns the same
    // camera pipeline as the other Ermos phases (Dreamcore profile, 4:3
    // 480-line capture, permanent distance fog) and builds the terminal once.
    public sealed class RodoviariaBootstrap : MonoBehaviour
    {
        public const string ScenePath = "Assets/Ermo/Scenes/Rodoviaria.unity";

        [SerializeField] private WorldSettings settings;
        [SerializeField] private Shader skyShader;
        [SerializeField] private Shader duskSkyShader;
        [SerializeField] private Shader lensShader;
        [SerializeField] private Camera outputCamera;
        public WorldSettings Configuration => settings;
        public Shader SurfaceShader => skyShader;
        public FirstPersonWalker Walker => walker;
        public RodoviariaWorld World => world;

        private WorldSettings runtimeSettings;
        private CyberShotProfile runtimeCameraProfile;
        private RodoviariaWorld world;
        private FirstPersonWalker walker;
        private RodoviariaAudio audio;
        private PixelDisplay display;
        private GameObject session;
        private GameObject playerObject;
        private Material sky;
        private string seedInput;
        private GUIStyle paLine;
        private float startedAt;
        private const float IntroFadeDuration = 2.4f;

        private void Start()
        {
            foreach (var preview in ErmoPreview.FindLive())
            {
                preview.gameObject.SetActive(false);
                Destroy(preview.gameObject);
            }
            if (settings == null || skyShader == null || lensShader == null)
            {
                Debug.LogError("Ermo: abra Assets/Ermo/Scenes/Rodoviaria.unity. Referências da fase ausentes.");
                enabled = false;
                return;
            }
            SceneManager.SetActiveScene(gameObject.scene);
            if (WaterWorld.Instance != null) WaterWorld.Instance.SetVisible(false);
            StartStation();
        }

        private void StartStation()
        {
            if (playerObject != null) { playerObject.SetActive(false); Destroy(playerObject); }
            if (session != null) { session.SetActive(false); Destroy(session); }
            if (sky != null) Destroy(sky);

            runtimeSettings = Instantiate(settings);
            runtimeCameraProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeCameraProfile.ApplyTo(runtimeSettings);
            runtimeSettings.seed = GameSession.ResolveSeed(settings.seed);
            runtimeSettings.fogStyle = FogStyle.ExponentialDistance;
            runtimeSettings.fogDensity = .0086f;
            runtimeSettings.hazeColor = new Color(.10f, .115f, .135f);
            runtimeSettings.fieldOfView = 60f;
            runtimeSettings.audioVolume = Mathf.Clamp01(runtimeSettings.audioVolume);
            runtimeSettings.breezeVolume = 0f;
            seedInput = runtimeSettings.seed;

            session = new GameObject("ERMO — A Rodoviária Sem Destino");
            session.transform.SetParent(transform, false);
            world = session.AddComponent<RodoviariaWorld>();
            world.Initialize(runtimeSettings);
            if (!world.Ready)
            {
                Debug.LogError("Rodoviaria: construção falhou. " + world.LastError);
                enabled = false;
                return;
            }
            GameSession.Remember(runtimeSettings.seed, ScenePath);

            playerObject = new GameObject("Walkers");
            playerObject.transform.SetParent(session.transform, false);
            playerObject.transform.position = world.Spawn;
            playerObject.transform.rotation = Quaternion.Euler(0f, world.SpawnYaw, 0f);
            playerObject.AddComponent<CharacterController>();
            walker = playerObject.AddComponent<FirstPersonWalker>();
            walker.Initialize(runtimeSettings);
            PauseMenu.Attach(playerObject, walker, "R O D O V I Á R I A");
            playerObject.AddComponent<RodoviariaInteraction>().Initialize(walker.View, world);
            audio = playerObject.AddComponent<RodoviariaAudio>();
            audio.Initialize(walker, runtimeSettings, world);
            display = playerObject.AddComponent<PixelDisplay>();
            display.Initialize(walker.View, runtimeSettings, lensShader, outputCamera);

            ConfigureAtmosphere();
            startedAt = Time.unscaledTime;
            Debug.Log($"Rodoviária pronta: {world.SnackBars.Count} lanchonetes fechadas, " +
                      $"{world.ModelsPlaced} modelos importados, {world.LightCount} luzes.");
        }

        private void ConfigureAtmosphere()
        {
            ErmoAtmosphere.Apply(runtimeSettings);
            // The phase is an interior at dusk. Override the meadow's blue
            // horizon fog with a darker terminal haze while keeping the same
            // exponential distance model.
            Color haze = new Color(.10f, .115f, .135f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = haze;
            RenderSettings.fogDensity = runtimeSettings.fogDensity;
            Shader.SetGlobalColor("_ErmoHazeColor", haze.linear);
            // The station sky is a dusk dome, not the summer blue of the
            // outdoor phases: push the sky shader toward the interior haze.
            Shader.SetGlobalVector("_ErmoGodotFog",
                new Vector4(runtimeSettings.fogDensity, runtimeSettings.fogAerialPerspective, .65f, .38f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .375f, .345f);
            RenderSettings.reflectionIntensity = .35f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            QualitySettings.shadowDistance = 165f;

            Shader chosenSky = duskSkyShader != null ? duskSkyShader : skyShader;
            sky = new Material(chosenSky) { name = "Rodoviaria dusk sky" };
            sky.SetColor("_Zenith", new Color(.10f, .13f, .22f));
            sky.SetColor("_Horizon", new Color(.32f, .35f, .40f));
            sky.SetColor("_Glow", new Color(.60f, .42f, .26f));
            sky.SetColor("_Cloud", new Color(.20f, .22f, .24f));
            RenderSettings.skybox = sky;
            var sunObject = new GameObject("Dusk through the skylight");
            sunObject.transform.SetParent(session.transform, false);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .82f, .63f);
            sun.intensity = .55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .65f;
            sun.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
            RenderSettings.sun = sun;
        }

        private void OnGUI()
        {
            if (walker == null) return;
            if (paLine == null)
                paLine = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.UpperCenter, wordWrap = true };
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            DrawEnding(width, height);
            if (!walker.MenuOpen)
            {
                DrawBoarding(width, height);
                DrawIntroFade(width, height);
                DrawRide(width, height);
            }
            GUI.matrix = previous;
        }

        private void DrawBoarding(float width, float height)
        {
            if (world == null || world.Schedule == null) return;
            string text = world.Schedule.PromptText();
            if (string.IsNullOrEmpty(text)) return;
            var box = new Rect(width * .22f, height * .735f, width * .56f, 34f);
            GUI.color = new Color(0f, 0f, 0f, .58f);
            GUI.DrawTexture(new Rect(box.x - 8f, box.y - 4f, box.width + 16f, box.height + 6f), Texture2D.whiteTexture);
            GUI.color = new Color(.94f, .92f, .78f, .96f);
            GUI.Label(box, text, paLine);
            GUI.color = Color.white;
        }

        private void DrawRide(float width, float height)
        {
            if (world == null || world.Schedule == null || world.Schedule.RideFade <= .001f) return;
            float fade = Mathf.Clamp01(world.Schedule.RideFade);
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawEnding(float width, float height)
        {
            if (world == null || !world.Completed) return;
            float since = Time.unscaledTime - world.CompletedAt;
            float fade = Mathf.Clamp01((since - 1.2f) / 5.2f);
            fade = fade * fade * (3f - 2f * fade);
            if (fade > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, fade);
                GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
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
            if (runtimeCameraProfile != null) Destroy(runtimeCameraProfile);
            if (sky != null) Destroy(sky);
            FirstPersonWalker.LockCursor(false);
        }
    }
}
