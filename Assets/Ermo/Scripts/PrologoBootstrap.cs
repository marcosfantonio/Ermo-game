using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Entry point of the prologue scene. It owns the same 4:3 / 480-line
    // cyber-shot pipeline as the other phases, but the grade is a desaturated
    // daylight one: the station and the road have to read as the real world
    // before the repetition starts.
    public sealed class PrologoBootstrap : MonoBehaviour
    {
        public const string ScenePath = "Assets/Ermo/Scenes/Prologo.unity";

        [SerializeField] private WorldSettings settings;
        [SerializeField] private Shader skyShader;
        [SerializeField] private Shader lensShader;
        [SerializeField] private Camera outputCamera;

        public WorldSettings Configuration => settings;
        public FirstPersonWalker Walker => walker;
        public PrologoWorld World => world;

        private WorldSettings runtimeSettings;
        private WorldSettings sitiosSettings;
        private CyberShotProfile runtimeProfile;
        private PrologoWorld world;
        private FirstPersonWalker walker;
        private PrologoAudio audio;
        private PrologoSequence sequence;
        private PixelDisplay display;
        private GameObject session;
        private GameObject playerObject;
        private Material sky;

        private void Start()
        {
            foreach (var preview in ErmoPreview.FindLive())
            {
                preview.gameObject.SetActive(false);
                Destroy(preview.gameObject);
            }
            if (settings == null || skyShader == null || lensShader == null)
            {
                Debug.LogError("Ermo: abra Assets/Ermo/Scenes/Prologo.unity. Referências da fase ausentes.");
                enabled = false;
                return;
            }
            SceneManager.SetActiveScene(gameObject.scene);
            if (WaterWorld.Instance != null) WaterWorld.Instance.SetVisible(false);
            Build();
        }

        private void Build()
        {
            runtimeSettings = Instantiate(settings);
            sitiosSettings = Instantiate(settings);
            runtimeProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeProfile.captureHeight = 480;
            runtimeProfile.fourThree = true;
            runtimeProfile.pointUpscale = false;
            runtimeProfile.saturation = .84f;
            runtimeProfile.contrast = 1.02f;
            runtimeProfile.luminanceNoise = .010f;
            runtimeProfile.chromaNoise = .003f;
            runtimeProfile.sharpening = .58f;
            runtimeProfile.centerSoftness = .07f;
            runtimeProfile.edgeSoftness = .24f;
            runtimeProfile.bloom = .02f;
            runtimeProfile.compression = .46f;
            runtimeProfile.barrelDistortion = .028f;
            runtimeProfile.chromaticPixels = .15f;
            runtimeProfile.vignette = .034f;
            runtimeProfile.exposureCompensation = -.20f;
            runtimeProfile.handheld.intensity = .55f;
            runtimeProfile.ApplyTo(runtimeSettings);

            runtimeSettings.seed = GameSession.ResolveSeed(settings.seed);
            sitiosSettings.seed = runtimeSettings.seed;
            runtimeSettings.chunkSize = 160;
            runtimeSettings.viewDistance = 12;
            // Dense global fog: it wraps the whole world and dissolves the
            // lateral chunk border, not just the far horizon.
            runtimeSettings.fogStyle = FogStyle.HorizonOnly;
            runtimeSettings.fogStartFraction = .06f;
            runtimeSettings.fogFullFraction = .20f;
            runtimeSettings.fogDensity = .0016f;
            runtimeSettings.hazeColor = new Color(.56f, .63f, .67f);
            runtimeSettings.fieldOfView = 62f;
            runtimeSettings.breezeVolume = 0f;
            runtimeSettings.audioVolume = 1f;

            session = new GameObject("ERMO — Prólogo");
            session.transform.SetParent(transform, false);
            world = session.AddComponent<PrologoWorld>();
            world.Initialize(runtimeSettings, sitiosSettings);
            if (!world.Ready)
            {
                Debug.LogError("Prólogo: construção falhou. " + world.LastError);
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

            audio = playerObject.AddComponent<PrologoAudio>();
            audio.Initialize(walker, runtimeSettings, world);

            var pauseMenu = PauseMenu.Attach(playerObject, walker, "PRÓLOGO");

            display = playerObject.AddComponent<PixelDisplay>();
            display.Initialize(walker.View, runtimeSettings, lensShader, outputCamera);

            sequence = playerObject.AddComponent<PrologoSequence>();
            sequence.Initialize(walker, world, audio, display);

            var cutscene = playerObject.AddComponent<PrologoCutscene>();
            cutscene.Initialize(walker, world, sequence, audio, pauseMenu);

            ConfigureAtmosphere();
            Debug.Log("PRÓLOGO: estação diurna, ônibus e rodovia prontos.");
        }

        private void ConfigureAtmosphere()
        {
            ErmoAtmosphere.Apply(runtimeSettings);
            Color haze = new Color(.56f, .63f, .67f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = haze;
            float fogRange = runtimeSettings.chunkSize*runtimeSettings.viewDistance;
            float fogStart = fogRange*runtimeSettings.fogStartFraction;
            float fogEnd = Mathf.Max(fogStart+1f, fogRange*runtimeSettings.fogFullFraction);
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            Shader.SetGlobalVector("_ErmoHazeParams", new Vector4(fogStart, fogEnd,
                runtimeSettings.fogOpticalDepth, runtimeSettings.fogCloudiness));
            Shader.SetGlobalColor("_ErmoHazeColor", haze.linear);
            Shader.SetGlobalVector("_ErmoGodotFog", new Vector4(runtimeSettings.fogDensity, .25f, .65f, .07f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .43f, .42f);
            RenderSettings.reflectionIntensity = .28f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            QualitySettings.shadowDistance = 130f;

            sky = new Material(skyShader) { name = "Céu do prólogo — dia" };
            sky.SetColor("_Zenith", new Color(.16f, .33f, .54f));
            sky.SetColor("_Horizon", new Color(.56f, .65f, .72f));
            sky.SetColor("_Glow", new Color(.72f, .70f, .62f));
            sky.SetColor("_Cloud", new Color(.64f, .69f, .74f));
            RenderSettings.skybox = sky;

            var sunObject = new GameObject("Sol do prólogo");
            sunObject.transform.SetParent(session.transform, false);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .96f, .88f);
            sun.intensity = .82f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .7f;
            sun.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
            RenderSettings.sun = sun;
            Shader.SetGlobalVector("_ErmoSunDirection", -sun.transform.forward);
        }

        private void OnDestroy()
        {
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (sitiosSettings != null) Destroy(sitiosSettings);
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (sky != null) Destroy(sky);
            FirstPersonWalker.LockCursor(false);
        }
    }
}
