using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Entrada da cutscene final. Constrói a rua noturna, o jogador e, já
    // desligados, o ônibus e a rodovia do prólogo. A câmera usa o mesmo
    // pipeline Dreamcore das outras fases, com gradação de noite.
    public sealed class FinalBootstrap : MonoBehaviour
    {
        public const string ScenePath = "Assets/Ermo/Scenes/Despertar.unity";

        [SerializeField] private WorldSettings settings;
        [SerializeField] private Shader skyShader;
        [SerializeField] private Shader lensShader;
        [SerializeField] private Camera outputCamera;

        private WorldSettings runtimeSettings;
        private CyberShotProfile runtimeProfile;
        private FinalStreetWorld street;
        private PrologoWorld roadWorld;
        private FirstPersonWalker walker;
        private PixelDisplay display;
        private Material sky;
        private GameObject session;

        private void Start()
        {
            foreach (var preview in ErmoPreview.FindLive())
            {
                preview.gameObject.SetActive(false);
                Destroy(preview.gameObject);
            }
            if (settings == null || skyShader == null || lensShader == null)
            {
                Debug.LogError("Despertar: referências da cena ausentes.");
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
            runtimeProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeProfile.captureHeight = 480;
            runtimeProfile.fourThree = true;
            runtimeProfile.pointUpscale = false;
            runtimeProfile.saturation = .86f;
            runtimeProfile.contrast = 1.08f;
            runtimeProfile.luminanceNoise = .024f;
            runtimeProfile.chromaNoise = .006f;
            runtimeProfile.sharpening = .56f;
            runtimeProfile.centerSoftness = .07f;
            runtimeProfile.edgeSoftness = .25f;
            runtimeProfile.bloom = .12f;
            runtimeProfile.compression = .5f;
            runtimeProfile.barrelDistortion = .028f;
            runtimeProfile.chromaticPixels = .17f;
            runtimeProfile.vignette = .062f;
            runtimeProfile.exposureCompensation = .2f;
            runtimeProfile.handheld.intensity = .6f;
            runtimeProfile.ApplyTo(runtimeSettings);

            runtimeSettings.seed = GameSession.ResolveSeed(settings.seed);
            runtimeSettings.fogStyle = FogStyle.ExponentialDistance;
            runtimeSettings.fogDensity = .0045f;
            runtimeSettings.hazeColor = new Color(.012f, .016f, .026f);
            runtimeSettings.fieldOfView = 62f;
            runtimeSettings.breezeVolume = 0f;
            runtimeSettings.audioVolume = 1f;

            session = new GameObject("ERMO — Despertar");
            session.transform.SetParent(transform, false);

            street = session.AddComponent<FinalStreetWorld>();
            street.Build(runtimeSettings.seed);

            roadWorld = session.AddComponent<PrologoWorld>();
            roadWorld.Initialize(runtimeSettings);
            if (!roadWorld.Ready)
            {
                Debug.LogError("Despertar: ônibus/rodovia do prólogo falharam. " + roadWorld.LastError);
                enabled = false;
                return;
            }
            roadWorld.HideEverything();
            GameSession.Remember(runtimeSettings.seed, ScenePath);

            var playerObject = new GameObject("Jogador e câmera");
            playerObject.transform.SetParent(session.transform, false);
            playerObject.transform.position = street.Spawn;
            playerObject.transform.rotation = Quaternion.Euler(0f, street.SpawnYaw, 0f);
            playerObject.AddComponent<CharacterController>();
            walker = playerObject.AddComponent<FirstPersonWalker>();
            walker.Initialize(runtimeSettings);
            walker.AllowRunning = false;

            var pauseMenu = PauseMenu.Attach(playerObject, walker, "DESPERTAR");
            var sequence = playerObject.AddComponent<FinalSequence>();
            sequence.Initialize(walker, street, roadWorld, runtimeSettings, pauseMenu);

            EnsureOutputCamera();
            display = playerObject.AddComponent<PixelDisplay>();
            display.Initialize(walker.View, runtimeSettings, lensShader, outputCamera);

            ConfigureAtmosphere();
            Debug.Log("DESPERTAR PRONTO: rua noturna, ônibus e rodovia prontos.");
        }

        private void EnsureOutputCamera()
        {
            if (outputCamera != null) return;
            var cameraObject = new GameObject("Display 1 output");
            cameraObject.transform.SetParent(session.transform, false);
            outputCamera = cameraObject.AddComponent<Camera>();
            outputCamera.cullingMask = 0;
            outputCamera.clearFlags = CameraClearFlags.SolidColor;
            outputCamera.backgroundColor = Color.black;
            outputCamera.depth = 1;
            outputCamera.allowHDR = false;
            outputCamera.allowMSAA = false;
            outputCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        }

        private void ConfigureAtmosphere()
        {
            ErmoAtmosphere.Apply(runtimeSettings);
            Color haze = new Color(.012f, .016f, .026f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = haze;
            RenderSettings.fogDensity = runtimeSettings.fogDensity;
            Shader.SetGlobalColor("_ErmoHazeColor", haze.linear);
            Shader.SetGlobalVector("_ErmoGodotFog", new Vector4(runtimeSettings.fogDensity, .25f, .65f, .07f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.02f, .024f, .038f);
            RenderSettings.reflectionIntensity = .08f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            QualitySettings.shadowDistance = 80f;

            sky = new Material(skyShader) { name = "Céu do despertar — noite" };
            sky.SetColor("_Zenith", new Color(.003f, .004f, .008f));
            sky.SetColor("_Horizon", new Color(.012f, .016f, .027f));
            sky.SetColor("_Glow", new Color(.004f, .005f, .009f));
            sky.SetColor("_Cloud", new Color(.006f, .008f, .013f));
            RenderSettings.skybox = sky;
        }

        private void OnDestroy()
        {
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (sky != null) Destroy(sky);
            FirstPersonWalker.LockCursor(false);
        }
    }
}
