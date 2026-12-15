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

        private AudioSource hum, crowd, engine, road, oneShot, pa, steps, breathing, descending, rattle;
        private AudioSource busIdle, busLow, busMid, deafening;
        private AudioLowPassFilter deafFilter;
        private AudioClip descentClip;
        private AudioClip humClip, crowdClip, engineClip, roadClip, beepClip, clunkClip,
            punchClip, hissClip, glideClip, glitchClip, windClip, chimeClip, stepClip,
            rattleClip, crashClip, brakeClip, engineStartClip, deafeningClip;
        private AudioClip busStartClip, busIdleClip, busTakeoffClip, busLowClip, busMidClip, carCrashClip;
        private readonly List<AudioClip> owned = new List<AudioClip>();
        // 4 dB cut on the low-speed driving loop only; bus_mid keeps its level.
        private const float BusLowGain = .631f;
        private float master = 1f;
        private float engineTarget, roadTarget, driveLevel;
        private bool muffled, stationAmbience = true, recordedBus;
        private Vector3 lastPosition;
        private float stepAccumulator;
        private bool stepLeft;

        public bool Muffled => muffled;
        public bool Breathing => breathing != null && breathing.isPlaying;

        public void Initialize(FirstPersonWalker player, WorldSettings configuration, PrologoWorld station,
            bool stationAmbience = true)
        {
            walker = player;
            settings = configuration;
            world = station;
            this.stationAmbience = stationAmbience;
            master = Mathf.Clamp01(configuration != null ? configuration.audioVolume : 1f);

            BuildClips();

            hum = Source("Zumbido do saguão", humClip, stationAmbience ? .10f : 0f);
            crowd = Source("Pessoas ao fundo", crowdClip, stationAmbience ? .075f : 0f);
            engine = Source("Motor do ônibus", engineClip, 0f);
            road = Source("Pneus e vento", roadClip, 0f);
            recordedBus = busIdleClip != null && busLowClip != null && busMidClip != null;
            busIdle = Source("Ônibus parado", null, 0f);
            busLow = Source("Ônibus andando", null, 0f);
            busMid = Source("Ônibus acelerando", null, 0f);
            if (recordedBus)
            {
                busIdle.clip = busIdleClip;
                busIdle.loop = true;
                busLow.clip = busLowClip;
                busLow.loop = true;
                busMid.clip = busMidClip;
                busMid.loop = true;
                if (engine != null) { engine.Stop(); engine.volume = 0f; }
                if (road != null) { road.Stop(); road.volume = 0f; }
            }
            rattle = Source("Ônibus tremendo", null, 0f);
            deafening = Source("Surdez da batida", null, 0f);
            if (walker != null && walker.View != null)
            {
                deafFilter = walker.View.GetComponent<AudioLowPassFilter>();
                if (deafFilter == null)
                    deafFilter = walker.View.gameObject.AddComponent<AudioLowPassFilter>();
                deafFilter.enabled = false;
                deafFilter.lowpassResonanceQ = 1f;
            }
            oneShot = Source("Efeitos do prólogo", null, 1f);
            pa = Source("Alto-falante", null, .9f);
            steps = Source("Passos no saguão", null, 1f);
            lastPosition = transform.position;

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
        public void PlayStep(float volume = .115f)
        {
            if (steps == null || stepClip == null) return;
            steps.pitch = .85f + UnityEngine.Random.value * .10f;
            steps.panStereo = stepLeft ? -.05f : .05f;
            stepLeft = !stepLeft;
            steps.PlayOneShot(stepClip, Mathf.Clamp01(volume) * master);
        }
        public void PlayRustle() => PlayOneShot(glideClip, .20f);

        public void StartEngine(bool doorCue = true)
        {
            if (recordedBus)
            {
                if (busIdle != null && !busIdle.isPlaying) busIdle.Play();
                if (busLow != null && !busLow.isPlaying) busLow.Play();
                if (busMid != null && !busMid.isPlaying) busMid.Play();
            }
            else
            {
                if (engine != null && !engine.isPlaying) engine.Play();
                if (road != null && !road.isPlaying) road.Play();
            }
            engineTarget = .15f * master;
            roadTarget = 0f;
            if (doorCue) PlayDoor();
        }

        public void PlayEngineStart() =>
            PlayOneShot(busStartClip != null ? busStartClip : engineStartClip, .45f);

        public void PlayTakeOff()
        {
            if (busTakeoffClip != null) PlayOneShot(busTakeoffClip, .75f);
        }

        public void PlayDeafening()
        {
            if (deafFilter != null)
            {
                deafFilter.enabled = true;
                deafFilter.cutoffFrequency = 560f;
            }
            if (deafening == null || deafeningClip == null) return;
            deafening.clip = deafeningClip;
            deafening.loop = false;
            deafening.volume = .95f * master;
            deafening.Play();
        }

        public void SetEngine(float level) => engineTarget = Mathf.Clamp01(level) * master;
        public void SetRoad(float level) => roadTarget = Mathf.Clamp01(level) * master;
        public void SetDrive(float level) => driveLevel = Mathf.Clamp01(level);

        public void FadeOutEngine()
        {
            engineTarget = 0f;
            roadTarget = 0f;
        }

        public void CutEngine()
        {
            engineTarget = 0f;
            roadTarget = 0f;
            driveLevel = 0f;
            if (engine != null) { engine.Stop(); engine.volume = 0f; }
            if (road != null) { road.Stop(); road.volume = 0f; }
            if (busIdle != null) { busIdle.Stop(); busIdle.volume = 0f; }
            if (busLow != null) { busLow.Stop(); busLow.volume = 0f; }
            if (busMid != null) { busMid.Stop(); busMid.volume = 0f; }
        }

        public void PlayBrake() => PlayOneShot(brakeClip, .95f);

        public void PlayGlitch() => PlayOneShot(glitchClip, .45f);
        public void PlayWind() => PlayOneShot(windClip, .55f);

        public void BeginRattle()
        {
            if (rattle == null || rattleClip == null) return;
            rattle.clip = rattleClip;
            rattle.loop = true;
            rattle.volume = .18f * master;
            rattle.pitch = .85f;
            if (!rattle.isPlaying) rattle.Play();
        }

        public void SetRattle(float intensity)
        {
            if (rattle == null) return;
            float k = Mathf.Clamp01(intensity);
            rattle.volume = Mathf.Lerp(.18f, 1f, k) * master;
            rattle.pitch = Mathf.Lerp(.85f, 1.12f, k);
        }

        public void PlayCrash()
        {
            if (rattle != null) rattle.Stop();
            var clip = carCrashClip != null ? carCrashClip : crashClip;
            if (oneShot != null && clip != null) oneShot.PlayOneShot(clip, .5f * master);
        }

        // The plunge into the Sítios uses the same descending wind clip as
        // the giant tobogã: looped, with volume and pitch following the fall.
        public void PlayDescending()
        {
            if (descentClip == null) descentClip = Resources.Load<AudioClip>("Ermo/Audio/descendo");
            if (descentClip == null)
            {
                PlayWind();
                return;
            }
            if (descending == null) descending = Source("Vento da queda", null, 1f);
            descending.clip = descentClip;
            descending.loop = true;
            descending.time = Mathf.Min(20f, Mathf.Max(0f, descentClip.length - .1f));
            descending.volume = .22f * master;
            descending.pitch = .85f;
            descending.Play();
        }

        public void SetDescending(float intensity)
        {
            if (descending == null) return;
            float k = Mathf.Clamp01(intensity);
            descending.volume = Mathf.Lerp(.22f, .95f, k) * master;
            descending.pitch = Mathf.Lerp(.85f, 1.22f, k);
        }

        // The heavy breathing of the dream comes from the supplied clip in
        // Resources. The sequence relaxes the earbud muffle before calling it,
        // since the audio listener filter would otherwise swallow the breath.
        public void PlayBreathingHeavy(float volume = .85f)
        {
            var clip = Resources.Load<AudioClip>("Ermo/Audio/breathing_heavy");
            if (clip == null)
            {
                Debug.LogWarning("Prólogo: audio ausente em Resources/Ermo/Audio/breathing_heavy.");
                return;
            }
            if (breathing == null) breathing = Source("Respiração pesada", null, 1f);
            breathing.clip = clip;
            breathing.loop = true;
            breathing.volume = Mathf.Clamp01(volume) * master;
            breathing.Play();
        }

        public void SetBreathing(float volume)
        {
            if (breathing != null) breathing.volume = Mathf.Clamp01(volume) * master;
        }

        public void StopBreathing()
        {
            if (breathing != null) breathing.Stop();
        }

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

        // Kept for the sequence API, but the bus journey is no longer filtered:
        // the earbud low-pass belongs to the Sítios residue after the fall.
        public void SetMuffled(bool value) => muffled = value;

        public void SetMuffledCutoff(float cutoffHz) { }

        public void StopEverything()
        {
            if (hum != null) hum.Stop();
            if (crowd != null) crowd.Stop();
            if (engine != null) engine.Stop();
            if (road != null) road.Stop();
            if (busIdle != null) busIdle.Stop();
            if (busLow != null) busLow.Stop();
            if (busMid != null) busMid.Stop();
            if (pa != null) pa.Stop();
            if (breathing != null) breathing.Stop();
            if (descending != null) descending.Stop();
            if (rattle != null) rattle.Stop();
            if (deafening != null) deafening.Stop();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float speed = world != null && world.Road != null ? world.Road.Speed : 0f;
            float speedNorm = Mathf.Clamp01(speed / 35f);
            if (recordedBus)
            {
                bool moving = speed > .35f;
                float midMix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, .95f, driveLevel));
                float idleTarget = moving ? 0f : engineTarget;
                float loopLevel = Mathf.Clamp01(engineTarget * 2f);
                float lowTarget = moving ? loopLevel * (1f - midMix) * BusLowGain : 0f;
                float midTarget = moving ? loopLevel * midMix : 0f;
                if (busIdle != null)
                {
                    busIdle.volume = Mathf.MoveTowards(busIdle.volume, idleTarget, dt * .8f);
                    busIdle.pitch = 1f;
                }
                if (busLow != null)
                {
                    busLow.volume = Mathf.MoveTowards(busLow.volume, lowTarget, dt * .8f);
                    busLow.pitch = .90f + speedNorm * .20f;
                }
                if (busMid != null)
                {
                    busMid.volume = Mathf.MoveTowards(busMid.volume, midTarget, dt * .8f);
                    busMid.pitch = .92f + speedNorm * .18f + driveLevel * .12f;
                }
                if (engine != null) engine.volume = 0f;
                if (road != null) road.volume = 0f;
            }
            else
            {
                if (engine == null || road == null) return;
                engine.volume = Mathf.MoveTowards(engine.volume, engineTarget, dt * .5f);
                road.volume = Mathf.MoveTowards(road.volume, roadTarget, dt * .6f);
                engine.pitch = .80f + speedNorm * .25f + driveLevel * .75f;
                road.pitch = .82f + speedNorm * .28f + driveLevel * .75f;
            }
            if (hum != null) hum.volume = (stationAmbience ? .10f : 0f) * master;
            if (crowd != null) crowd.volume = (stationAmbience ? .075f : 0f) * master;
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
            steps.PlayOneShot(stepClip, (walker.IsRunning ? .22f : .15f) * master);
        }

        private void OnDestroy()
        {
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

            rattleClip = Synth("Prólogo — ônibus tremendo", 1.4f, t =>
            {
                double phase = 2 * Math.PI * t;
                double shake = Math.Sin(phase * 43) * .06 + Math.Sin(phase * 71) * .04 +
                               Math.Sin(phase * 113) * .025;
                double clatter = (Math.Sin(phase * 13.5) * .5 + .5) * Math.Sin(phase * 188) * .03;
                double road = Math.Sin(phase * 27) * .05;
                double noise = (UnityEngine.Random.value * 2f - 1f) * .055;
                return (float)(shake + clatter + road + noise);
            });

            engineStartClip = OneShot("Prólogo — motor ligando", 1.1f, t =>
            {
                float attack = Mathf.Clamp01(t * 25f);
                float tail = Mathf.Clamp01((1.1f - t) * 5f);
                float phase = 2f * Mathf.PI * (16f * t + 30f * t * t);
                float crank = Mathf.Sin(phase) * .22f + Mathf.Sin(phase * 2f) * .10f +
                              Mathf.Sin(2f * Mathf.PI * 55f * t) * .12f;
                float starter = Mathf.Sin(2f * Mathf.PI * 160f * t) * .08f * Mathf.Clamp01(1f - t * .8f);
                float noise = (UnityEngine.Random.value * 2f - 1f) * .06f;
                return (crank + starter + noise) * attack * tail;
            });

            brakeClip = OneShot("Prólogo — freada", .85f, t =>
            {
                float attack = Mathf.Clamp01(t * 30f);
                float squeal = Mathf.Sin(2f * Mathf.PI * (1400f * t - 900f * t * t)) * .14f *
                               Mathf.Clamp01((.85f - t) * 3f);
                float skid = (UnityEngine.Random.value * 2f - 1f) * .24f * Mathf.Clamp01(1f - t * .8f);
                float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * .25f * Mathf.Exp(-t * 8f);
                return (squeal + skid + thump) * attack;
            });

            crashClip = OneShot("Prólogo — batida", 1.5f, t =>
            {
                float attack = Mathf.Clamp01(t * 150f);
                float body = Mathf.Exp(-t * 3.8f);
                float boom = (Mathf.Sin(2f * Mathf.PI * 42f * t) * .65f +
                              Mathf.Sin(2f * Mathf.PI * 68f * t) * .45f +
                              Mathf.Sin(2f * Mathf.PI * 29f * t) * .40f) * body;
                float crunch = (UnityEngine.Random.value * 2f - 1f) * .55f * Mathf.Exp(-t * 14f);
                float metal = (Mathf.Sin(2f * Mathf.PI * 230f * t) * .16f +
                               Mathf.Sin(2f * Mathf.PI * 410f * t) * .08f) * Mathf.Exp(-t * 7f);
                return (boom + crunch + metal) * attack;
            });

            busStartClip = Resources.Load<AudioClip>("Ermo/Audio/bus_start");
            busIdleClip = Resources.Load<AudioClip>("Ermo/Audio/bus_idle");
            busTakeoffClip = Resources.Load<AudioClip>("Ermo/Audio/bus_takeoff");
            busLowClip = Resources.Load<AudioClip>("Ermo/Audio/bus_low");
            busMidClip = Resources.Load<AudioClip>("Ermo/Audio/bus_mid");
            carCrashClip = Resources.Load<AudioClip>("Ermo/Audio/car_crash");

            deafeningClip = OneShot("Prólogo — surdez", 5.2f, t =>
            {
                float attack = Mathf.Clamp01(t * 14f);
                float tail = Mathf.Clamp01((5.2f - t) * 2.4f);
                float ring = Mathf.Sin(2f * Mathf.PI * 360f * t) * .34f +
                             Mathf.Sin(2f * Mathf.PI * 540f * t) * .12f;
                float hum = Mathf.Sin(2f * Mathf.PI * 52f * t) * .30f +
                            Mathf.Sin(2f * Mathf.PI * 104f * t) * .16f;
                float noise = (UnityEngine.Random.value * 2f - 1f) * .14f;
                float pulse = .78f + .22f * Mathf.Sin(2f * Mathf.PI * .7f * t);
                return (ring + hum + noise) * pulse * attack * tail;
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
