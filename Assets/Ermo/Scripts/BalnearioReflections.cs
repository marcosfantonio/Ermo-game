using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    public sealed class BalnearioReflections : MonoBehaviour
    {
        private ReflectionProbe probe;
        private int render = -1;
        private float nextCapture;
        private Vector3 lastCapturePosition;
        private bool hasCapturePosition;
        private bool reconfigure;
        private float CaptureInterval => GraphicsPresets.Current == GraphicsPreset.Ermos ? 6f
            : GraphicsPresets.Current == GraphicsPreset.Medio ? 10f : 20f;
        private int ProbeResolution => GraphicsPresets.Current == GraphicsPreset.Ermos ? 128 : 64;
        private float ProbeFarClip => GraphicsPresets.Current == GraphicsPreset.Ermos ? 120f
            : GraphicsPresets.Current == GraphicsPreset.Medio ? 90f : 60f;
        private float MoveRefreshDistance => GraphicsPresets.Current == GraphicsPreset.Baixo ? 40f : 28f;

        private void Awake()
        {
            probe = gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.hdr = true; probe.size = Vector3.one*600;
            probe.nearClipPlane = .15f;
            probe.cullingMask = ~(1 << 4); probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            ConfigureProbe();
        }
        private void OnEnable() { GraphicsPresets.Changed += OnGraphicsChanged; }
        private void OnDisable()
        {
            GraphicsPresets.Changed -= OnGraphicsChanged;
            Shader.SetGlobalFloat("_BalnearioReflectionReady",0);
        }
        private void OnGraphicsChanged()
        {
            if (probe == null) return;
            if (render >= 0) reconfigure = true;
            else ConfigureProbe();
            nextCapture = 0f;
        }
        private void ConfigureProbe()
        {
            probe.resolution = ProbeResolution;
            probe.farClipPlane = ProbeFarClip;
        }
        private void Update()
        {
            if (render >= 0 && probe.IsFinishedRendering(render))
            {
                Shader.SetGlobalTexture("_BalnearioReflection",probe.texture);
                Shader.SetGlobalVector("_BalnearioReflectionHDR",probe.textureHDRDecodeValues);
                Shader.SetGlobalFloat("_BalnearioReflectionReady",1); render = -1;
                if (reconfigure) { ConfigureProbe(); reconfigure = false; }
            }
            if (render >= 0 || Camera.main == null) return;
            Vector3 position = Camera.main.transform.position+Vector3.up*.5f;
            bool moved = hasCapturePosition &&
                (position-lastCapturePosition).sqrMagnitude >= MoveRefreshDistance*MoveRefreshDistance;
            if (Time.time < nextCapture && !moved) return;
            transform.position = position;
            lastCapturePosition = position; hasCapturePosition = true;
            render = probe.RenderProbe(); nextCapture = Time.time+CaptureInterval;
        }
    }
}
