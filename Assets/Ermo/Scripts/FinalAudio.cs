using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Paisagem sonora da rua: vento baixo, zumbido do poste mais próximo,
    // passos em pedra e batimento que cresce com o cansaço. O
    // filtro passa-baixa no ouvido do jogador prepara a transição para o ônibus.
    public sealed class FinalAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;

        private FirstPersonWalker walker;
        private FinalStreetWorld street;
        private float master = .7f;

        private AudioSource wind, hum, heart, breathing;
        private ConcreteStepLoop steps;
        private AudioLowPassFilter muffle;
        private readonly List<AudioClip> owned = new List<AudioClip>();

        private float fatigue, collapse;
        private bool walking;
        private Vector3 lastPosition;
        private float footstepVolume = .48f;
        private float humTarget, windTarget, heartTarget;

        public void Initialize(FirstPersonWalker player, FinalStreetWorld streetWorld, WorldSettings settings)
        {
            walker = player;
            street = streetWorld;
            master = Mathf.Clamp01(settings != null ? settings.audioVolume : .7f);
            if (settings != null) footstepVolume = settings.footstepVolume;
            lastPosition = transform.position;

            AudioClip windClip = NoiseLoop("Rua — vento", 6f, .015f, .55f, .22f);
            AudioClip humClip = Synth("Rua — poste", 2f, t =>
                Mathf.Sin(2f * Mathf.PI * 60f * t) * .045f +
                Mathf.Sin(2f * Mathf.PI * 120f * t) * .032f +
                Mathf.Sin(2f * Mathf.PI * 180f * t) * .018f +
                Mathf.Sin(2f * Mathf.PI * 240f * t) * .008f, true);
            AudioClip heartClip = HeartLoop();

            wind = Source("Vento da rua", windClip, 0f);
            hum = Source("Zumbido do poste", humClip, 0f);
            heart = Source("Batimento", heartClip, 0f);
            breathing = Source("Respiração do personagem", null, 0f);
            AudioClip breathClip = Resources.Load<AudioClip>("Ermo/Audio/breathing_heavy");
            if (breathClip != null)
            {
                breathing.clip = breathClip;
                breathing.loop = true;
            }
            else Debug.LogWarning("Despertar: áudio ausente em Resources/Ermo/Audio/breathing_heavy.");
            steps = new ConcreteStepLoop(transform, "Passos na rua",
                settings != null ? settings.concreteWalkClip : null,
                settings != null ? settings.concreteRunClip : null);

            if (walker != null && walker.View != null)
            {
                muffle = walker.View.gameObject.AddComponent<AudioLowPassFilter>();
                muffle.cutoffFrequency = 22000f;
                muffle.lowpassResonanceQ = 1f;
            }
        }

        public void SetState(float fatigueValue, bool walkingNow, float collapseAmount)
        {
            fatigue = Mathf.Clamp01(fatigueValue);
            walking = walkingNow && collapseAmount <= .001f;
            collapse = Mathf.Clamp01(collapseAmount);
        }

        private AudioSource Source(string name, AudioClip clip, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = clip != null;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            if (clip != null) source.Play();
            return source;
        }

        private void Update()
        {
            if (walker == null) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (dt <= 0f) return;

            float tired = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.3f, 1f, fatigue));
            float open = 1f - collapse;

            windTarget = master * .17f * Mathf.Lerp(1f, 1.25f, tired) * open;
            float lampDistance = 99f;
            if (street != null)
            {
                Vector3 lamp = street.NearestLamp(walker.transform.position);
                float dx = lamp.x - walker.transform.position.x;
                float dz = lamp.z - walker.transform.position.z;
                lampDistance = Mathf.Sqrt(dx * dx + dz * dz);
            }
            float nearLamp = Mathf.Clamp01(1f - lampDistance / 5.2f);
            humTarget = master * .19f * nearLamp * nearLamp * open;
            heartTarget = master * .34f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, .95f, fatigue)) *
                          (1f - collapse * .35f);

            wind.volume = Mathf.MoveTowards(wind.volume, windTarget, dt * .35f);
            hum.volume = Mathf.MoveTowards(hum.volume, humTarget, dt * .7f);
            heart.volume = Mathf.MoveTowards(heart.volume, heartTarget, dt * .45f);
            heart.pitch = Mathf.Lerp(.88f, 1.28f, tired);
            if (breathing != null && breathing.clip != null)
            {
                bool breathingNow = walking && !walker.MenuOpen && !walker.InputLocked && collapse <= .001f;
                if (breathingNow && !breathing.isPlaying) breathing.Play();
                float breathTarget = breathingNow ? master * .62f * Mathf.Lerp(.35f, 1f, tired) : 0f;
                breathing.volume = Mathf.MoveTowards(breathing.volume, breathTarget, dt * .8f);
                breathing.pitch = Mathf.Lerp(.94f, 1.1f, tired);
                if (!breathingNow && breathing.volume <= .001f && breathing.isPlaying) breathing.Stop();
            }
            if (muffle != null)
                muffle.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(380f), collapse));

            UpdateSteps(dt);
        }

        private void UpdateSteps(float dt)
        {
            Vector3 position = walker.transform.position;
            Vector3 delta = position - lastPosition;
            lastPosition = position;
            float planar = new Vector2(delta.x, delta.z).magnitude;
            bool moving = walking && !walker.MenuOpen && !walker.InputLocked && walker.Grounded &&
                StepCadence.IsMoving(planar,dt);
            if (steps == null) return;
            float tired = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.3f, 1f, fatigue));
            float pitch = Mathf.Lerp(1f, .72f, tired);
            float volume = master * footstepVolume * 1.4f * (1f - collapse) * Mathf.Lerp(.9f, .78f, tired);
            steps.Tick(moving, walker.IsRunning, volume, pitch);
        }

        // ---------------- synthesis ----------------

        private AudioClip NoiseLoop(string name, float seconds, float smoothing, float swing, float brightness)
        {
            uint state = 0x9E3779B9u;
            float filtered = 0f;
            return Synth(name, seconds, t =>
            {
                state = state * 1664525u + 1013904223u;
                float noise = ((state >> 8) & 0xFFFF) / 32767.5f - 1f;
                filtered += (noise - filtered) * smoothing;
                float low = Mathf.Sin(2f * Mathf.PI * .17f * t) * .5f + .5f;
                float gust = .5f + .5f * Mathf.Sin(2f * Mathf.PI * .11f * t + 1.7f);
                return filtered * (1f - swing + swing * (low * .65f + gust * .35f)) * brightness;
            }, true);
        }

        private AudioClip HeartLoop()
        {
            return Synth("Rua — batimento", 1.36f, t =>
            {
                float first = Thump(t, .07f, 46f);
                float second = Thump(t, .35f, 41f) * .78f;
                return (first + second) * .55f;
            }, true);
        }

        private static float Thump(float t, float start, float frequency)
        {
            float local = t - start;
            if (local < 0f || local > .32f) return 0f;
            float envelope = Mathf.Exp(-local * 17f) * Mathf.Clamp01(local * 180f);
            return Mathf.Sin(2f * Mathf.PI * frequency * local) * envelope;
        }

        private AudioClip Synth(string name, float seconds, Func<float, float> sample, bool loop)
        {
            int length = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
            var data = new float[length];
            for (int i = 0; i < length; i++)
                data[i] = Mathf.Clamp(sample(i / (float)SampleRate), -1f, 1f);
            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            owned.Add(clip);
            return clip;
        }

        private void OnDestroy()
        {
            if (steps != null) steps.Stop();
            if (muffle != null) Destroy(muffle);
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
        }
    }
}
