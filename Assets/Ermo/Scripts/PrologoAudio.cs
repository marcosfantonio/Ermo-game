using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Prologue soundscape. Everything that is not one of the pre-rendered PA
    // lines is synthesised at runtime: the hall hum, the crowd behind the
    // counters, the bus engine, the tyres, the turnstile, the ticket punch and
    // the door. The earbuds are an AudioLowPassFilter on the listener, so the
    // world really does recede when the player puts them on.
    public sealed class PrologoAudio : MonoBehaviour
    {
        private WorldSettings settings;
        private FirstPersonWalker walker;
        private PrologoWorld world;

        private AudioSource hum, crowd, engine, road, oneShot, pa, steps;
        private AudioLowPassFilter muffle;
        private AudioClip humClip, crowdClip, engineClip, roadClip, beepClip, clunkClip,
            punchClip, hissClip, glideClip, glitchClip, windClip, chimeClip, stepClip;
        private readonly List<AudioClip> owned = new List<AudioClip>();
        private float master = .7f;
        private float engineTarget, roadTarget;
        private bool muffled, stationAmbience = true;
        private Vector3 lastPosition;
        private float stepAccumulator;
        private bool stepLeft;

        public bool Muffled => muffled;

        public void Initialize(FirstPersonWalker player, WorldSettings configuration, PrologoWorld station,
            bool stationAmbience = true)
        {
            walker = player;
            settings = configuration;
            world = station;
            this.stationAmbience = stationAmbience;
            master = Mathf.Clamp01(configuration != null ? configuration.audioVolume : .7f);

            BuildClips();

            hum = Source("Zumbido do saguão", humClip, stationAmbience ? .10f : 0f);
            crowd = Source("Pessoas ao fundo", crowdClip, stationAmbience ? .075f : 0f);
            engine = Source("Motor do ônibus", engineClip, 0f);
            road = Source("Pneus e vento", roadClip, 0f);
            oneShot = Source("Efeitos do prólogo", null, 1f);
            pa = Source("Alto-falante", null, .9f);
            steps = Source("Passos no saguão", null, 1f);
            lastPosition = transform.position;

            if (walker != null && walker.View != null)
            {
                muffle = walker.View.gameObject.AddComponent<AudioLowPassFilter>();
                muffle.cutoffFrequency = 22000f;
                muffle.lowpassResonanceQ = 1f;
            }

            if (stationAmbience)
            {
                PlayOneShot(chimeClip, .18f);
                PlayPA(0, .30f);
            }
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

        // ---------------- cues ----------------

        public void PlayTurnstile()
        {
            PlayOneShot(beepClip, .35f);
            PlayOneShot(clunkClip, .28f);
        }

        public void PlayTicket() => PlayOneShot(punchClip, .32f);
        public void PlayDoor() => PlayOneShot(hissClip, .38f);
        public void PlaySeat() => PlayOneShot(clunkClip, .12f);

        // A single footstep, for the scripted walk of the opening film (the
        // automatic step tracker is off while the walker is input-locked).
        public void PlayStep(float volume = .15f)
        {
            if (steps == null || stepClip == null) return;
            steps.pitch = .93f + UnityEngine.Random.value * .12f;
            steps.panStereo = stepLeft ? -.05f : .05f;
            stepLeft = !stepLeft;
            steps.PlayOneShot(stepClip, Mathf.Clamp01(volume) * master * (muffled ? .6f : 1f));
        }
        public void PlayRustle() => PlayOneShot(glideClip, .20f);

        public void StartEngine(bool doorCue = true)
        {
            if (engine != null && !engine.isPlaying) engine.Play();
            if (road != null && !road.isPlaying) road.Play();
            engineTarget = .15f * master;
            roadTarget = 0f;
            if (doorCue) PlayDoor();
        }

        public void SetEngine(float level) => engineTarget = Mathf.Clamp01(level) * master;
        public void SetRoad(float level) => roadTarget = Mathf.Clamp01(level) * master;

        public void FadeOutEngine()
        {
            engineTarget = 0f;
            roadTarget = 0f;
        }

        public void PlayGlitch() => PlayOneShot(glitchClip, .45f);
        public void PlayWind() => PlayOneShot(windClip, .55f);

        public void PlayPA(int index, float volume = .32f)
        {
            var clip = Resources.Load<AudioClip>("Ermo/Audio/rodoviaria_pa_" + index + "_aviso");
            if (clip == null) clip = Resources.Load<AudioClip>("Ermo/Audio/rodoviaria_pa_" + index + "_partida");
            if (clip == null) return;
            if (pa != null) pa.PlayOneShot(clip, volume * master);
        }

        public void PlayDeparturePA()
        {
            var clip = Resources.Load<AudioClip>("Ermo/Audio/rodoviaria_pa_1_partida");
            if (clip == null) return;
            if (pa != null) pa.PlayOneShot(clip, .34f * master);
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (oneShot == null || clip == null) return;
            oneShot.PlayOneShot(clip, Mathf.Clamp01(volume) * master);
        }

        public void SetMuffled(bool value)
        {
            muffled = value;
            if (muffle != null) muffle.cutoffFrequency = value ? 560f : 22000f;
        }

        public void StopEverything()
        {
            if (hum != null) hum.Stop();
            if (crowd != null) crowd.Stop();
            if (engine != null) engine.Stop();
            if (road != null) road.Stop();
            if (pa != null) pa.Stop();
        }

        private void Update()
        {
            if (engine == null || road == null) return;
            float damp = muffled ? .55f : 1f;
            engine.volume = Mathf.MoveTowards(engine.volume, engineTarget * damp, Time.deltaTime * .5f);
            road.volume = Mathf.MoveTowards(road.volume, roadTarget * damp, Time.deltaTime * .6f);
            float speed = world != null && world.Road != null ? world.Road.Speed : 0f;
            engine.pitch = .92f + Mathf.Clamp01(speed / 22f) * .16f;
            road.pitch = .9f + Mathf.Clamp01(speed / 26f) * .2f;
            if (hum != null) hum.volume = (stationAmbience ? .10f : 0f) * master * (muffled ? .35f : 1f);
            if (crowd != null) crowd.volume = (stationAmbience ? .075f : 0f) * master * (muffled ? .25f : 1f);
            UpdateSteps();
        }

        private void UpdateSteps()
        {
            if (walker == null || steps == null || stepClip == null) return;
            Vector3 position = walker.transform.position;
            Vector3 delta = position - lastPosition;
            lastPosition = position;
            float planar = new Vector2(delta.x, delta.z).magnitude;
            if (walker.TraversalActive || walker.MenuOpen || walker.InputLocked || !walker.Grounded ||
                planar <= .0001f) return;
            stepAccumulator += planar;
            float stride = walker.IsRunning ? .92f : .66f;
            if (stepAccumulator < stride) return;
            stepAccumulator = 0f;
            stepLeft = !stepLeft;
            steps.pitch = .93f + UnityEngine.Random.value * .12f + (walker.IsRunning ? .05f : 0f);
            steps.panStereo = stepLeft ? -.05f : .05f;
            steps.PlayOneShot(stepClip, (walker.IsRunning ? .22f : .15f) * master * (muffled ? .6f : 1f));
        }

        private void OnDestroy()
        {
            if (muffle != null) Destroy(muffle);
            foreach (var clip in owned) if (clip != null) Destroy(clip);
            owned.Clear();
        }

        // ---------------- synthesis ----------------

        private void BuildClips()
        {
            humClip = Synth("Prólogo — zumbido", 3f, t =>
                Mathf.Sin(2f * Mathf.PI * 60f * t) * .018f +
                Mathf.Sin(2f * Mathf.PI * 120f * t) * .009f +
                Mathf.Sin(2f * Mathf.PI * 240f * t) * .003f);

            crowdClip = Synth("Prólogo — pessoas", 8f, t =>
            {
                double murmur =
                    Math.Sin(2 * Math.PI * .75 * t) * .010 +
                    Math.Sin(2 * Math.PI * 1.5 * t + 1.3) * .007 +
                    Math.Sin(2 * Math.PI * 3.1 * t + 2.1) * .005 +
                    Math.Sin(2 * Math.PI * 5.4 * t + .7) * .003;
                double breath = .65 + .35 * Math.Sin(2 * Math.PI * .42 * t);
                return (float)(murmur * breath);
            });

            engineClip = Synth("Prólogo — motor", 2f, t =>
            {
                double phase = 2 * Math.PI * t;
                double rumble = Math.Sin(phase * 28.5) * .038 + Math.Sin(phase * 57) * .055 +
                                Math.Sin(phase * 85.5) * .030 + Math.Sin(phase * 114) * .012;
                double flutter = .8 + .16 * Math.Sin(2 * Math.PI * 3.2 * t) + .06 * Math.Sin(2 * Math.PI * 7.1 * t);
                return (float)(rumble * flutter);
            });

            roadClip = Synth("Prólogo — estrada", 3f, t =>
            {
                double swell = .5 + .5 * Math.Sin(2 * Math.PI * .5 * t);
                double hiss = Math.Sin(2 * Math.PI * 231 * t) * .005 + Math.Sin(2 * Math.PI * 437 * t) * .003;
                double tyre = Math.Sin(2 * Math.PI * 23 * t) * .020 + Math.Sin(2 * Math.PI * 47 * t) * .012;
                return (float)((hiss + tyre) * (.55 + swell * .45));
            });

            beepClip = OneShot("Prólogo — beep", .14f, t =>
            {
                float envelope = Mathf.Clamp01(t * 90f) * Mathf.Clamp01((.14f - t) * 40f);
                return (Mathf.Sin(2f * Mathf.PI * 1040f * t) * .22f +
                        Mathf.Sin(2f * Mathf.PI * 1580f * t) * .08f) * envelope;
            });

            clunkClip = OneShot("Prólogo — catraca", .22f, t =>
            {
                float envelope = Mathf.Exp(-t * 16f);
                float body = Mathf.Sin(2f * Mathf.PI * 92f * t) * .2f + Mathf.Sin(2f * Mathf.PI * 180f * t) * .1f;
                return body * envelope;
            });

            punchClip = OneShot("Prólogo — picote", .12f, t =>
            {
                float envelope = Mathf.Exp(-t * 48f);
                float click = (UnityEngine.Random.value * 2f - 1f) * .28f;
                return (click + Mathf.Sin(2f * Mathf.PI * 620f * t) * .15f) * envelope;
            });

            hissClip = OneShot("Prólogo — porta", .7f, t =>
            {
                float envelope = Mathf.Clamp01(t * 70f) * Mathf.Exp(-t * 3.6f);
                float noise = (UnityEngine.Random.value * 2f - 1f) * .16f;
                float air = Mathf.Sin(2f * Mathf.PI * 64f * t) * .06f * Mathf.Exp(-t * 5f);
                return (noise + air) * envelope;
            });

            glideClip = OneShot("Prólogo — tecido", .34f, t =>
            {
                float envelope = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((.34f - t) * 14f);
                float noise = (UnityEngine.Random.value * 2f - 1f) * .09f;
                float rub = Mathf.Sin(2f * Mathf.PI * 180f * t) * .03f;
                return (noise + rub) * envelope;
            });

            glitchClip = OneShot("Prólogo — estática", .9f, t =>
            {
                float envelope = Mathf.Clamp01((.9f - t) * 3f);
                float noise = (UnityEngine.Random.value * 2f - 1f) * .22f;
                float whine = Mathf.Sin(2f * Mathf.PI * (420f + Mathf.Sin(t * 30f) * 90f) * t) * .10f;
                return (noise + whine) * envelope;
            });

            windClip = OneShot("Prólogo — vento", 2.4f, t =>
            {
                float envelope = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((2.4f - t) * .9f);
                float noise = (UnityEngine.Random.value * 2f - 1f) * .12f;
                float low = Mathf.Sin(2f * Mathf.PI * 38f * t) * .06f;
                return (noise + low) * envelope;
            });

            chimeClip = OneShot("Prólogo — sinal", 1.3f, t =>
            {
                float envelope = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((1.3f - t) * 2.4f);
                float first = Mathf.Sin(2f * Mathf.PI * 660f * t) * .10f;
                float second = t > .38f ? Mathf.Sin(2f * Mathf.PI * 880f * (t - .38f)) * .10f : 0f;
                return (first + second) * envelope;
            });

            stepClip = OneShot("Prólogo — passo", .22f, t =>
            {
                float envelope = Mathf.Exp(-t * 24f);
                float noise = (UnityEngine.Random.value * 2f - 1f) * .20f;
                float thump = Mathf.Sin(2f * Mathf.PI * 78f * t) * .16f * Mathf.Exp(-t * 10f);
                return (noise + thump) * envelope;
            });
        }

        private AudioClip Synth(string name, float seconds, Func<float, float> sample)
        {
            const int rate = 22050;
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
            var data = new float[count];
            int fade = Mathf.Min(count / 8, Mathf.RoundToInt(rate * .08f));
            for (int i = 0; i < count; i++)
            {
                float value = sample(i / (float)rate);
                if (i < fade) value *= i / (float)fade;
                if (i > count - fade) value *= (count - i) / (float)fade;
                data[i] = Mathf.Clamp(value, -.95f, .95f);
            }
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            owned.Add(clip);
            return clip;
        }

        private AudioClip OneShot(string name, float seconds, Func<float, float> sample)
        {
            const int rate = 22050;
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
            var data = new float[count];
            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(sample(i / (float)rate), -.95f, .95f);
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            owned.Add(clip);
            return clip;
        }
    }
}
