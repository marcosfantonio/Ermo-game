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
            seedInput = GameSession.ResolveSeed(settings.seed);
            StartWorld(seedInput);
            GraphicsPresets.Changed -= OnGraphicsChanged;
            GraphicsPresets.Changed += OnGraphicsChanged;
        }

        private void StartWorld(string seed)
        {
            SceneManager.SetActiveScene(gameObject.scene);
            if (WaterWorld.Instance != null) WaterWorld.Instance.SetVisible(false);
            if (playerRig != null) { playerRig.SetActive(false); Destroy(playerRig); }
            if (session != null) { session.SetActive(false); Destroy(session); }
            if (sky != null) Destroy(sky);
            GraphicsPresets.Forget(runtimeSettings);
            if (runtimeSettings != null) Destroy(runtimeSettings);
            if (runtimeCameraProfile != null) Destroy(runtimeCameraProfile);
            runtimeSettings = Instantiate(settings);
            runtimeCameraProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeCameraProfile.ApplyTo(runtimeSettings);
            runtimeSettings.fogStyle = FogStyle.ExponentialDistance;
            runtimeSettings.seed = seed.Trim(); seedInput = runtimeSettings.seed;
            GraphicsPresets.Apply(runtimeSettings);
            GameSession.Remember(runtimeSettings.seed, PhaseDestination.SitioScene);
            session = new GameObject("Ermo — " + seedInput); session.transform.SetParent(transform, false);
            playerRig = new GameObject("Player and digital capture rig"); playerRig.transform.SetParent(session.transform,false);
            var player = new GameObject("Walker"); player.transform.SetParent(playerRig.transform, false);
            // WorldStore restores saved terrain parameters before the spawn height is sampled.
            world = session.AddComponent<ProceduralWorld>();
            world.Initialize(runtimeSettings, player.transform, surfaceShader);
            ConfigureAtmosphere();
            bool lying = GameSession.ArrivingFromPrologue;
            if (lying) GameSession.ArrivingFromPrologue = false;
            float z = 7f;
            if (lying && MultiplayerSession.InGame)
                z += MultiplayerSession.IsHost ? .75f : -.75f;
            float x = world.Sampler.RoadX(z) + (lying ? 5.5f : 0f);
            Vector3 spawn = world.Sampler.Point(x, z);
            player.transform.position = spawn + Vector3.up * (lying ? .05f : .6f);
            player.AddComponent<CharacterController>();
            walker = player.AddComponent<FirstPersonWalker>(); walker.Initialize(runtimeSettings);
            player.AddComponent<HouseInteraction>().Initialize(walker.View);
            player.AddComponent<RuralAudio>().Initialize(walker,world,runtimeSettings);
            playerRig.AddComponent<WaterPassage>().Initialize(walker,session,runtimeSettings);
            display = playerRig.AddComponent<PixelDisplay>(); display.Initialize(walker.View, runtimeSettings, lensShader, outputCamera);
            if (lying)
            {
                Vector3 groundFeet = spawn + Vector3.up * .05f;
                player.transform.position = groundFeet;
                Physics.SyncTransforms();
                var wake = player.AddComponent<PrologoFall>();
                wake.Initialize(walker, display, runtimeSettings, groundFeet);
                var residue = player.AddComponent<PrologoResidue>();
                residue.Initialize(walker, runtimeSettings);
            }
            PauseMenu.Attach(player.transform.gameObject, walker, "S Í T I O S");
            player.AddComponent<SitiosTutorialHints>().Initialize(walker);
            startedAt = lying ? Time.unscaledTime - IntroFadeDuration : Time.unscaledTime;
        }

        private void OnGraphicsChanged()
        {
            if (runtimeSettings == null) return;
            GraphicsPresets.Apply(runtimeSettings);
            world?.RefreshSettings();
            walker?.RefreshViewDistance();
            ErmoAtmosphere.Apply(runtimeSettings);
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

        private void OnGUI()
        {
            if (walker == null) return;
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            DrawIntroFade(width, height);
            GUI.matrix = previous;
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
            GraphicsPresets.Changed -= OnGraphicsChanged;
            // When the player rig was adopted by the Balneário scene, this
            // rural scene is being unloaded and the rig must keep living with
            // its runtime settings. Only clean up what still belongs here.
            bool detached = playerRig != null && playerRig.scene != gameObject.scene;
            if (!detached)
            {
                if (playerRig != null) Destroy(playerRig);
                GraphicsPresets.Forget(runtimeSettings);
                if (runtimeSettings != null) Destroy(runtimeSettings);
                if (runtimeCameraProfile != null) Destroy(runtimeCameraProfile);
                FirstPersonWalker.LockCursor(false);
            }
            if (sky != null) Destroy(sky);
        }
    }
}
