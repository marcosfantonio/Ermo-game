using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ermo
{
    public sealed class PixelDisplay : MonoBehaviour
    {
        private Camera view;
        [SerializeField] private WorldSettings settings;
        private RenderTexture target;
        private RenderTexture sensor, history;
        private bool historyValid;
        private float nextCapture;
        private int captureFrame;
        public int CapturedFrames => captureFrame;
        private CyberShotProfile lastProfile;
        private WaterPassage waterPassage;
        public CyberShotCamera CameraSimulation { get; private set; }
        public RenderTexture ProcessedFrame { get; private set; }
        private RawImage image;
        private Material effect;
        public Camera OutputCamera { get; private set; }
        private int lastWidth, lastHeight;
        public bool ReducedMotion => false;
        public bool EffectsEnabled => true;
        private bool lastPixelGrid;
        private bool lastPixelatedUpscale;
        private bool lastFourThree;
        private float speedBlur, fallBlur, lyingBlur, windBlur, abyssDarkness, etherealVal, revealFlash;
        private float externalImmersion = -1f;
        // Scripted radial smear for the prologue fall (0 = off, 1 = full).
        public float SpeedBlur
        {
            get => speedBlur;
            set => speedBlur = Mathf.Clamp(value, 0f, 1.8f);
        }

        // Extra full-frame blur reserved for the prologue plunge.
        public float FallBlur
        {
            get => fallBlur;
            set => fallBlur = Mathf.Clamp(value, 0f, 1.35f);
        }

        // Soft focus while the player lies on the ground waking up in Sítios.
        public float LyingBlur
        {
            get => lyingBlur;
            set => lyingBlur = Mathf.Clamp01(value);
        }

        // Gray, desaturated dream grade with stronger lens barrel distortion
        // and red/blue fringing while the sleeping bus accelerates.
        public float Ethereal
        {
            get => etherealVal;
            set => etherealVal = Mathf.Clamp01(value);
        }

        // Short bright dissolve used when the bus/world is replaced by Sítios.
        public float RevealFlash
        {
            get => revealFlash;
            set => revealFlash = Mathf.Clamp01(value);
        }
        // Strong radial wind/speed smear for the giant tobogã descent.
        public float WindBlur
        {
            get => windBlur;
            set => windBlur = Mathf.Clamp(value, 0f, 2.1f);
        }
        // Dark fog swallowing the screen at the bottom of the vortex.
        public float AbyssDarkness
        {
            get => abyssDarkness;
            set => abyssDarkness = Mathf.Clamp01(value);
        }
        // Lets a self-contained scene (the giant tobogã transition or the
        // flooded freezer arrival) drive the submerged lens/audio grade
        // without a WaterPassage component.
        public void SetExternalImmersion(float value) => externalImmersion = Mathf.Clamp01(value);
        private bool FourThree => settings.captureFourThree && settings.foundFootage && !settings.legacyVhs && !settings.pixelGrid;
        private int lastRenderHeight;
        public void Initialize(Camera camera, WorldSettings worldSettings, Shader shader, Camera outputCamera = null)
        {
            view = camera; settings = worldSettings;
            waterPassage = GetComponent<WaterPassage>();
            // The eye renders offscreen. A real display camera is also necessary:
            // an overlay Canvas alone does not count as a Game View camera.
            OutputCamera = outputCamera;
            if (OutputCamera == null)
            {
                var outputObject = new GameObject("Display 1 output");
                outputObject.transform.SetParent(transform, false);
                OutputCamera = outputObject.AddComponent<Camera>();
            }
            // In the Sítios the display camera is authored in the scene, so it
            // would be destroyed when that scene is unloaded on the way to the
            // Balneário. Adopt it into the rig, which is what survives the
            // crossing, so the output is never lost.
            if (!OutputCamera.transform.IsChildOf(transform))
                OutputCamera.transform.SetParent(transform, false);
            OutputCamera.targetDisplay = 0;
            // Keep the output camera renderable for Unity/URP, but do not draw
            // the world a second time. Layer 31 is reserved for volumes and
            // has no scene geometry; the overlay Canvas draws the captured image.
            OutputCamera.cullingMask = 1 << 31;
            OutputCamera.clearFlags = CameraClearFlags.SolidColor;
            OutputCamera.backgroundColor = Color.black;
            OutputCamera.depth = view.depth + 1;
            OutputCamera.allowHDR = false;
            OutputCamera.allowMSAA = false;
            OutputCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasObject = new GameObject("Pixel screen");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            var screenObject = new GameObject("Lens", typeof(RectTransform)); screenObject.transform.SetParent(canvasObject.transform, false);
            image = screenObject.AddComponent<RawImage>(); image.raycastTarget = false;
            var rect = image.rectTransform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            effect = new Material(shader);
            view.allowMSAA = false; view.allowHDR = true;
            CameraSimulation = view.gameObject.AddComponent<CyberShotCamera>();
            CameraSimulation.Initialize(view,settings,this);
            UpdateEffect();
            RenderPipelineManager.endCameraRendering += ProcessFrame;
            Resize();
        }
        private void Update()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight || lastPixelGrid != settings.pixelGrid || lastRenderHeight != settings.renderHeight || lastPixelatedUpscale != settings.pixelatedUpscale || lastFourThree != FourThree) Resize();
            if (lastProfile != settings.cameraProfile)
            {
                historyValid = false; nextCapture = 0;
                lastProfile = settings.cameraProfile;
            }
            UpdateEffect();
        }
        private void UpdateEffect()
        {
            var profile = settings.cameraProfile;
            bool digital = settings.foundFootage && !settings.legacyVhs;
            float eth = etherealVal;
            effect.SetFloat("_Distortion", ReducedMotion ? 0 :
                (digital ? profile.barrelDistortion : settings.lensDistortion) + eth * .075f);
            effect.SetFloat("_Strength",EffectsEnabled ? 1 : 0);
            effect.SetFloat("_Grain",digital ? profile.luminanceNoise : settings.filmGrain);
            effect.SetFloat("_Vignette",digital ? profile.vignette : settings.vignette);
            effect.SetFloat("_Chromatic",ReducedMotion ? 0 :
                (digital ? profile.chromaticPixels : settings.chromatic) + eth * 2.1f);
            effect.SetFloat("_Dither",settings.dither);
            effect.SetFloat("_LegacyVhs",settings.legacyVhs ? 1 : 0);
            effect.SetFloat("_TapeStrength",EffectsEnabled && !ReducedMotion ? settings.tapeStrength : 0);
            effect.SetFloat("_Saturation",settings.tapeSaturation);
            effect.SetFloat("_Contrast",settings.tapeContrast);
            effect.SetFloat("_FoundFootage",settings.foundFootage ? 1 : 0);
            effect.SetFloat("_CaptureSoftness",profile.centerSoftness);
            effect.SetFloat("_CaptureSaturation",profile.saturation * Mathf.Lerp(1f, .32f, eth));
            effect.SetFloat("_CaptureContrast",profile.contrast * Mathf.Lerp(1f, .93f, eth));
            effect.SetFloat("_CaptureExposure",CameraSimulation.ExposureEV + eth * .12f + revealFlash * .45f);
            effect.SetFloat("_CaptureSharpness",profile.sharpening * Mathf.Lerp(1f, .92f, eth));
            effect.SetFloat("_CaptureBloom",profile.bloom + eth * .08f + revealFlash * .32f);
            effect.SetFloat("_DigitalCompression",profile.compression);
            Vector3 balance = Vector3.Lerp(CameraSimulation.WhiteBalance, new Vector3(.98f, 1f, 1.02f), eth);
            effect.SetVector("_WhiteBalance", new Vector4(balance.x, balance.y, balance.z, 0f));
            effect.SetFloat("_ChromaNoise",profile.chromaNoise);
            effect.SetFloat("_WhiteClip",profile.whiteClip);
            effect.SetFloat("_EdgeSoftness",profile.edgeSoftness);
            effect.SetFloat("_FocusBlur",Mathf.Max(CameraSimulation.FocusBlur,
                speedBlur*.35f + fallBlur*.95f + windBlur*.25f + lyingBlur*.85f));
            effect.SetFloat("_WindBlur",ReducedMotion ? 0 : windBlur);
            effect.SetFloat("_AbyssDarkness",abyssDarkness);
            effect.SetFloat("_FlatQuantization",profile.flatQuantization);
            effect.SetFloat("_DetailQuantization",profile.detailQuantization);
            effect.SetFloat("_ChromaSubsampling",profile.chromaSubsampling);
            effect.SetFloat("_TemporalLoss",ReducedMotion ? 0 : profile.temporalDetailLoss);
            effect.SetFloat("_CameraMotion",CameraSimulation.CameraMotion);
            float immersion = waterPassage != null ? waterPassage.Immersion : 0f;
            if (externalImmersion >= 0f) immersion = externalImmersion;
            effect.SetFloat("_WaterImmersion",immersion);
            var waterEffects = waterPassage != null ? waterPassage.Effects
                : GetComponentInParent<WaterImmersionEffects>();
            effect.SetFloat("_WaterWetness",waterEffects != null ? waterEffects.Wetness : 0);
            effect.SetFloat("_WaterEffectTime",waterEffects != null ? waterEffects.EffectTime : 0);
            effect.SetFloat("_WaterSplash",waterEffects != null ? waterEffects.Splash : 0);
            effect.SetFloat("_RunEdgeEffect",ReducedMotion ? 0 : Mathf.Max(CameraSimulation.RunningAmount,
                Mathf.Max(speedBlur*.85f, Mathf.Max(fallBlur * 1.4f, windBlur * .75f))));
        }
        private void ProcessFrame(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || target == null || ProcessedFrame == null) return;
            var command = CommandBufferPool.Get("Ermo Cyber-shot low-resolution capture");
            bool digital = EffectsEnabled && settings.foundFootage && !settings.legacyVhs;
            bool fallback = digital && CameraSimulation.ScheduleMeter(command,target);
            bool capture = !digital || Time.unscaledTime >= nextCapture;
            if (capture)
            {
                if (digital)
                {
                    effect.SetFloat("_CaptureFrame",captureFrame++);
                    effect.SetFloat("_HistoryValid",historyValid ? 1 : 0);
                    effect.SetTexture("_HistoryTex",history);
                    command.Blit(target,sensor,effect,0);
                    command.Blit(sensor,ProcessedFrame,effect,1);
                    command.Blit(sensor,history);
                    historyValid = true;
                    float period = 1/CyberShotProfile.GameplayCaptureFps;
                    nextCapture += period;
                    if (nextCapture < Time.unscaledTime-period) nextCapture = Time.unscaledTime+period;
                }
                else { command.Blit(target,ProcessedFrame,effect,0); historyValid = false; }
            }
            context.ExecuteCommandBuffer(command);
            // URP has already submitted its own commands by the time this
            // callback runs; without an explicit Submit the capture blits stay
            // queued and never execute in the player build.
            context.Submit();
            CommandBufferPool.Release(command);
            if (fallback) CameraSimulation.ReadFallbackMeter();
        }
        private void Resize()
        {
            lastWidth = Screen.width; lastHeight = Screen.height;
            lastPixelGrid = settings.pixelGrid; lastRenderHeight = settings.renderHeight;
            lastPixelatedUpscale = settings.pixelatedUpscale;
            lastFourThree = FourThree;
            if (target != null) { view.targetTexture = null; target.Release(); Destroy(target); }
            int height = settings.renderHeight <= 0 ? Mathf.Max(1, lastHeight) : Mathf.Max(1,settings.renderHeight);
            int width = Mathf.Max(1, Mathf.RoundToInt(height * lastWidth / (float)Mathf.Max(1, lastHeight)));
            if (FourThree) width = Mathf.Max(1,Mathf.RoundToInt(height*4f/3f));
            if (settings.pixelGrid) { width = 640; height = 360; }
            var rect = image.rectTransform;
            if (settings.pixelGrid)
            {
                float scale = Mathf.Min(lastWidth/640f,lastHeight/360f);
                if (scale >= 1) scale = Mathf.Floor(scale);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
                rect.sizeDelta = new Vector2(640,360)*scale; rect.anchoredPosition = Vector2.zero;
            }
            else if (FourThree)
            {
                float scale = Mathf.Min(lastWidth/(float)width,lastHeight/(float)height);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
                rect.sizeDelta = new Vector2(width,height)*scale; rect.anchoredPosition = Vector2.zero;
            }
            else { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
            var filter = settings.pixelGrid || settings.pixelatedUpscale ? FilterMode.Point : FilterMode.Bilinear;
            target = new RenderTexture(width,height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
                { name = "Landscape HDR sensor input", filterMode = FilterMode.Bilinear, antiAliasing = 1 };
            if (ProcessedFrame != null) { ProcessedFrame.Release(); Destroy(ProcessedFrame); }
            ProcessedFrame = new RenderTexture(width,height,0) { name = "Cyber-shot compressed capture", filterMode = filter, antiAliasing = 1 };
            ReleaseSensorBuffers();
            sensor = new RenderTexture(width,height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
                { name = "Cyber-shot CCD / optics", filterMode = FilterMode.Bilinear };
            history = new RenderTexture(width,height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
                { name = "Cyber-shot previous sensor frame", filterMode = FilterMode.Bilinear };
            sensor.Create(); history.Create(); historyValid = false; nextCapture = 0;
            target.Create(); ProcessedFrame.Create();
            view.targetTexture = target; view.aspect = width / (float)height; image.texture = ProcessedFrame;
        }
        private void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering -= ProcessFrame;
            if (view != null) view.targetTexture = null;
            if (target != null) { target.Release(); Destroy(target); }
            if (ProcessedFrame != null) { ProcessedFrame.Release(); Destroy(ProcessedFrame); }
            if (effect != null) Destroy(effect);
            ReleaseSensorBuffers();
        }
        private void ReleaseSensorBuffers()
        {
            if (sensor != null) { sensor.Release(); Destroy(sensor); }
            if (history != null) { history.Release(); Destroy(history); }
        }
    }
}
