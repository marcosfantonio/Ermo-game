using System;
using UnityEngine;

namespace Ermo
{
    // The terminal's ambience is generated: a fluorescent hum, the low room
    // tone, a PA chime, distant air brakes and cement footsteps. The boarding
    // calls and the bus mechanics are driven by RodoviariaSchedule: each
    // arrival, final call and departure has its own pre-rendered line, and the
    // buses carry an engine and pneumatic door that follow them in 3D. No music.
    public sealed class RodoviariaAudio : MonoBehaviour
    {
        public AudioSource Hum { get; private set; }
        public AudioSource Room { get; private set; }
        public AudioSource Footsteps { get; private set; }
        public bool HasClips => settings != null && settings.concreteWalkClip != null &&
                                settings.concreteRunClip != null &&
                                humClip != null && roomClip != null && brakeClip != null && chimeClip != null &&
                                stationClip != null && HasVoices() && engineClip != null && doorClip != null &&
                                airClip != null && beepClip != null && hornClip != null;
        // The current PA call, shown as a subtitle while the voice is audible.
        public string AnnouncementLine { get; private set; }
        public float AnnouncementStarts { get; private set; }
        public float AnnouncementEnds { get; private set; }

        private const string StationLine =
            "Atenção, passageiros. O embarque é feito somente no portão indicado no bilhete. Aguardem a chamada.";
        private const float ClueCueRadius = 6f;
        private const float ClueRearmRadius = 8f;

        private FirstPersonWalker walker;
        private WorldSettings settings;
        private RodoviariaWorld world;
        private RodoviariaSchedule schedule;
        private ConcreteStepLoop concreteSteps;
        private AudioSource[] busEngines;
        private readonly float[] engineStopAt = new float[RodoviariaTimetable.Count];
        private Vector3 previousPosition;
        private System.Random variation;
        private float nextBrake, nextHorn, nextStationCall;
        private AudioClip humClip, roomClip, brakeClip, chimeClip, completionClip, stationClip, clueClip;
        private AudioClip engineClip, doorClip, airClip, beepClip, hornClip;
        private AudioClip[] arrivalClips, finalClips, departureClips;
        private AudioSource chimeSource, completionSource, announcementSource, clueSource;
        private AudioSource[] platformSources;
        private bool[] clueNear;
        private bool completionPlayed;
        private bool stationPlayed;
        private float completedFade = 1f;

        public void Initialize(FirstPersonWalker player, WorldSettings config, RodoviariaWorld busStation)
        {
            walker = player;
            settings = config;
            world = busStation;
            schedule = world != null ? world.Schedule : null;
            variation = new System.Random(941);
            previousPosition = transform.position;
            humClip = Loop("Fluorescent hum", 4f, HumSample);
            roomClip = Loop("Empty hall", 6f, RoomSample);
            brakeClip = OneShot("Distant air brakes", 2.4f, BrakeSample);
            chimeClip = OneShot("Terminal chime", 2.2f, ChimeSample);
            completionClip = OneShot("Painting tone", 5.5f, CompletionSample);
            clueClip = OneShot("Clue shimmer", 1.45f, ClueSample);
            engineClip = Loop("Bus engine", 3.8f, EngineSample);
            doorClip = OneShot("Pneumatic door", 1.9f, DoorSample);
            airClip = OneShot("Air release", 2.6f, AirSample);
            beepClip = OneShot("Boarding beep", .55f, BeepSample);
            hornClip = OneShot("Distant horn", 1.6f, HornSample);
            stationClip = Resources.Load<AudioClip>("Ermo/Audio/rodoviaria_pa_0_aviso");
            arrivalClips = LoadVoices("chegada");
            finalClips = LoadVoices("final");
            departureClips = LoadVoices("partida");

            Hum = CreateSource("Fluorescent hum", humClip, true, .12f);
            Room = CreateSource("Hall room tone", roomClip, true, .075f);
            Footsteps = CreateSource("Footsteps", null, false, 1f);
            Footsteps.spatialBlend = 0f;
            concreteSteps = new ConcreteStepLoop(transform, "Passos no concreto",
                config.concreteWalkClip, config.concreteRunClip);
            chimeSource = CreateSource("PA chime", chimeClip, false, 1f);
            chimeSource.spatialBlend = 0f;
            var chimeEcho = chimeSource.gameObject.AddComponent<AudioEchoFilter>();
            chimeEcho.delay = 210f; chimeEcho.decayRatio = .32f; chimeEcho.wetMix = .28f; chimeEcho.dryMix = 1f;
            completionSource = CreateSource("Painting tone", completionClip, false, 1f);
            completionSource.spatialBlend = 0f;
            clueSource = CreateSource("Clue proximity", null, false, 1f);
            clueNear = world != null && world.Clues != null ? new bool[world.Clues.Count] : new bool[0];

            // The voice is broadcast through the hall, not attached to one
            // horn: a wide band, a gentle low-pass and one slap of echo sell
            // the PA without turning the announcer into a telephone.
            announcementSource = CreateSource("PA boarding call", null, false, 1f);
            announcementSource.spatialBlend = 0f;
            var announcementEcho = announcementSource.gameObject.AddComponent<AudioEchoFilter>();
            announcementEcho.delay = 215f; announcementEcho.decayRatio = .28f;
            announcementEcho.wetMix = .22f; announcementEcho.dryMix = 1f;
            var announcementHorn = announcementSource.gameObject.AddComponent<AudioLowPassFilter>();
            announcementHorn.cutoffFrequency = 4800f;
            announcementHorn.lowpassResonanceQ = .6f;

            platformSources = new AudioSource[3];
            for (int i = 0; i < platformSources.Length; i++)
            {
                var source = new GameObject("Distant bus " + (i + 1)).AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 10f;
                source.maxDistance = 190f;
                source.volume = 1f;
                platformSources[i] = source;
            }
            BuildBusEngines();
            if (schedule != null)
            {
                schedule.Cue += OnCue;
                schedule.Arrived += OnBusArrived;
                schedule.Departed += OnBusDeparted;
                schedule.BoardedEvent += OnBoarded;
            }
            nextBrake = Time.time + 9f;
            nextHorn = Time.time + 24f;
            nextStationCall = Time.time + 7f;
            if (Hum.clip != null) Hum.Play();
            if (Room.clip != null) Room.Play();
        }

        private AudioClip[] LoadVoices(string suffix)
        {
            var clips = new AudioClip[RodoviariaTimetable.Count];
            for (int i = 0; i < clips.Length; i++)
                clips[i] = Resources.Load<AudioClip>($"Ermo/Audio/rodoviaria_pa_{i + 1}_{suffix}");
            return clips;
        }

        private bool HasVoices()
        {
            if (arrivalClips == null || finalClips == null || departureClips == null) return false;
            for (int i = 0; i < RodoviariaTimetable.Count; i++)
                if (arrivalClips[i] == null || finalClips[i] == null || departureClips[i] == null) return false;
            return true;
        }

        private void BuildBusEngines()
        {
            busEngines = new AudioSource[RodoviariaTimetable.Count];
            if (world == null) return;
            foreach (var bus in world.ScheduledBuses)
            {
                if (bus == null || bus.Index < 0 || bus.Index >= busEngines.Length) continue;
                var go = new GameObject("Bus engine " + (bus.Index + 1));
                go.transform.SetParent(bus.transform, false);
                go.transform.localPosition = new Vector3(0f, 1f, 0f);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 7f;
                source.maxDistance = 165f;
                source.dopplerLevel = 0f;
                source.volume = .48f;
                source.clip = engineClip;
                busEngines[bus.Index] = source;
                engineStopAt[bus.Index] = -1f;
            }
        }

        private AudioSource CreateSource(string name, AudioClip clip, bool loop, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.clip = clip;
            source.volume = volume;
            return source;
        }

        private void LateUpdate()
        {
            if (settings == null || walker == null || Hum == null || Room == null || chimeSource == null) return;
            float master = Mathf.Clamp01(settings.audioVolume);
            float target = world != null && world.Completed ? .18f : 1f;
            completedFade = Mathf.MoveTowards(completedFade, target, Time.deltaTime * .22f);

            if (world != null && world.Completed && !completionPlayed)
            {
                completionPlayed = true;
                if (completionSource != null) completionSource.PlayOneShot(completionClip, .34f * master);
            }
            Hum.volume = .12f * master * completedFade;
            Room.volume = .075f * master * completedFade;
            if (announcementSource != null) announcementSource.volume = .72f * master * completedFade;
            if (!stationPlayed && Time.time >= nextStationCall && (world == null || !world.Completed))
            {
                stationPlayed = true;
                PlayStationCall(master);
            }
            UpdateClueProximity(master);

            Vector3 delta = transform.position - previousPosition;
            previousPosition = transform.position;
            float distance = new Vector2(delta.x, delta.z).magnitude;
            if (walker.MenuOpen && Footsteps.isPlaying) Footsteps.Stop();
            if (concreteSteps != null)
            {
                bool moving = walker.enabled && walker.Grounded && !walker.MenuOpen &&
                    !walker.WakingUp && !walker.TraversalActive && StepCadence.IsMoving(distance,Time.deltaTime) &&
                    master > .001f;
                concreteSteps.Tick(moving, walker.IsRunning,
                    ConcreteStepLoop.Gain(settings, walker.IsRunning), 1f);
            }

            // The PA itself is scheduled; these are only the distant platform
            // noises that fill the gaps between calls.
            if (Time.time > nextBrake && platformSources != null)
            {
                var source = platformSources[variation.Next(platformSources.Length)];
                float x = -60f + (float)variation.NextDouble() * 120f;
                float z = 45f + (float)variation.NextDouble() * 140f;
                source.transform.position = new Vector3(x, 2.2f, z);
                source.pitch = .82f + (float)variation.NextDouble() * .22f;
                source.PlayOneShot(brakeClip, .26f * master);
                nextBrake = Time.time + (float)(14 + variation.NextDouble() * 26);
            }
            if (Time.time > nextHorn && platformSources != null)
            {
                var source = platformSources[variation.Next(platformSources.Length)];
                source.transform.position = new Vector3(-50f + (float)variation.NextDouble() * 100f, 2.4f,
                    100f + (float)variation.NextDouble() * 45f);
                source.pitch = .9f + (float)variation.NextDouble() * .16f;
                source.PlayOneShot(hornClip, .10f * master);
                nextHorn = Time.time + (float)(34 + variation.NextDouble() * 44);
            }

            for (int i = 0; i < busEngines.Length; i++)
            {
                var engine = busEngines[i];
                if (engine == null) continue;
                engine.volume = .48f * master * completedFade;
                if (engineStopAt[i] > 0f && Time.time >= engineStopAt[i])
                {
                    engineStopAt[i] = -1f;
                    engine.Stop();
                }
            }
            if (AnnouncementLine != null && Time.time > AnnouncementEnds) AnnouncementLine = null;
        }

        // A clue plate sounds once when the player crosses into its radius. The
        // wider rearm radius keeps it quiet while the player stays nearby and
        // lets it sound again only after walking away and coming back.
        private void UpdateClueProximity(float master)
        {
            if (world == null || world.Completed || walker == null || walker.MenuOpen) return;
            if (clueSource == null || clueClip == null || clueNear == null || world.Clues == null) return;
            var clues = world.Clues;
            Vector3 player = walker.transform.position;
            for (int i = 0; i < clues.Count && i < clueNear.Length; i++)
            {
                var clue = clues[i];
                if (clue == null) continue;
                if (!clue.gameObject.activeInHierarchy)
                {
                    clueNear[i] = false;
                    continue;
                }
                float distance = Vector3.Distance(player, clue.transform.position);
                if (distance <= ClueCueRadius)
                {
                    if (clueNear[i]) continue;
                    clueNear[i] = true;
                    if (master <= .001f) continue;
                    clueSource.pitch = .98f + (float)variation.NextDouble() * .04f;
                    clueSource.PlayOneShot(clueClip, .32f * master * completedFade);
                }
                else if (distance > ClueRearmRadius)
                {
                    clueNear[i] = false;
                }
            }
        }

        private void PlayStationCall(float master)
        {
            if (stationClip == null || announcementSource == null) return;
            if (chimeSource != null)
            {
                chimeSource.pitch = .98f + (float)variation.NextDouble() * .04f;
                chimeSource.PlayOneShot(chimeClip, .14f * master);
            }
            AnnouncementLine = StationLine;
            AnnouncementStarts = Time.time + 1.15f;
            AnnouncementEnds = AnnouncementStarts + stationClip.length;
            announcementSource.Stop();
            announcementSource.clip = stationClip;
            announcementSource.pitch = .99f + (float)variation.NextDouble() * .02f;
            announcementSource.volume = .72f * master * completedFade;
            announcementSource.PlayDelayed(1.15f);
        }

        private void OnCue(int index, RodoviariaPaCue cue)
        {
            if (world != null && world.Completed) return;
            // The departure announcement ("the bus has left") is no longer voiced.
            if (cue == RodoviariaPaCue.Departure) return;
            var clip = ClipFor(index, cue);
            if (clip == null) return;
            float delay = cue == RodoviariaPaCue.Arrival ? 1.15f : cue == RodoviariaPaCue.FinalCall ? .28f : .42f;
            if (cue == RodoviariaPaCue.Arrival && chimeSource != null)
            {
                chimeSource.pitch = .98f + (float)variation.NextDouble() * .04f;
                chimeSource.PlayOneShot(chimeClip, .14f * Mathf.Clamp01(settings.audioVolume));
            }
            AnnouncementLine = RodoviariaTimetable.Line(index, cue);
            AnnouncementStarts = Time.time + delay;
            AnnouncementEnds = AnnouncementStarts + clip.length;
            announcementSource.Stop();
            announcementSource.clip = clip;
            announcementSource.pitch = .99f + (float)variation.NextDouble() * .02f;
            announcementSource.volume = .72f * Mathf.Clamp01(settings.audioVolume) * completedFade;
            announcementSource.PlayDelayed(delay);
        }

        private AudioClip ClipFor(int index, RodoviariaPaCue cue)
        {
            if (index < 0 || index >= RodoviariaTimetable.Count) return null;
            switch (cue)
            {
                case RodoviariaPaCue.Arrival: return arrivalClips != null ? arrivalClips[index] : null;
                case RodoviariaPaCue.FinalCall: return finalClips != null ? finalClips[index] : null;
                default: return departureClips != null ? departureClips[index] : null;
            }
        }

        private void OnBusArrived(int index)
        {
            if (busEngines != null && index >= 0 && index < busEngines.Length && busEngines[index] != null)
            {
                busEngines[index].pitch = .96f + (float)variation.NextDouble() * .07f;
                busEngines[index].Play();
            }
            PlayAtBus(index, doorClip, .55f);
            PlayAtBus(index, airClip, .38f);
        }

        private void OnBusDeparted(int index)
        {
            PlayAtBus(index, airClip, .46f);
            PlayAtBus(index, hornClip, .22f);
            if (busEngines != null && index >= 0 && index < busEngines.Length && busEngines[index] != null)
                engineStopAt[index] = Time.time + 5.2f;
        }

        private void OnBoarded(int index)
        {
            PlayAtBus(index, beepClip, .55f);
            PlayAtBus(index, doorClip, .62f);
        }

        private void PlayAtBus(int index, AudioClip clip, float volume)
        {
            if (clip == null || busEngines == null || index < 0 || index >= busEngines.Length) return;
            var source = busEngines[index];
            if (source == null) return;
            source.PlayOneShot(clip, volume * Mathf.Clamp01(settings.audioVolume) * completedFade);
        }

        private static AudioClip Loop(string name, float seconds, Func<float, float> sample)
        {
            return Build(name, seconds, sample, true);
        }

        private static AudioClip OneShot(string name, float seconds, Func<float, float> sample)
        {
            return Build(name, seconds, sample, false);
        }

        private static AudioClip Build(string name, float seconds, Func<float, float> sample, bool loop)
        {
            const int rate = 22050;
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
            var data = new float[count];
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float value = sample(t);
                if (loop)
                {
                    float edge = Mathf.Min(1f, Mathf.Min(t, seconds - t) / .08f);
                    value *= Mathf.Clamp01(edge);
                }
                data[i] = value;
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }
            if (peak > .92f)
                for (int i = 0; i < count; i++) data[i] *= .92f / peak;
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float HumSample(float t)
        {
            double phase = 2 * Math.PI * t;
            double tone = Math.Sin(phase * 60) * .040 + Math.Sin(phase * 120) * .017 + Math.Sin(phase * 180) * .007;
            double flutter = .84 + .16 * Math.Sin(2 * Math.PI * .27 * t) + .03 * Math.Sin(2 * Math.PI * 4.3 * t);
            double noise = (UnityEngine.Random.value * 2 - 1) * .0025;
            return (float)(tone * flutter + noise);
        }

        private static float RoomSample(float t)
        {
            float noise = UnityEngine.Random.value * 2 - 1;
            double rumble = Math.Sin(2 * Math.PI * 31 * t) * .006 + Math.Sin(2 * Math.PI * 47.5 * t) * .003;
            return (float)(noise * .012 + rumble);
        }

        private static float BrakeSample(float t)
        {
            float envelope = Mathf.Exp(-t * 1.35f);
            float hiss = (UnityEngine.Random.value * 2 - 1) * .16f;
            float thump = (float)Math.Sin(2 * Math.PI * 66 * t) * .09f * Mathf.Exp(-t * 5.5f);
            float release = t > .5f ? (float)Math.Sin(2 * Math.PI * 210 * (t - .5f)) * .015f * Mathf.Exp(-(t - .5f) * 2.4f) : 0f;
            return (hiss + thump + release) * envelope;
        }

        private static float EngineSample(float t)
        {
            double phase = 2 * Math.PI * t;
            double rumble = Math.Sin(phase * 19) * .040 + Math.Sin(phase * 38) * .070 +
                            Math.Sin(phase * 57) * .034 + Math.Sin(phase * 114) * .012;
            double flutter = .78 + .18 * Math.Sin(2 * Math.PI * 7.3 * t) + .08 * Math.Sin(2 * Math.PI * 1.7 * t);
            double noise = (UnityEngine.Random.value * 2 - 1) * .010;
            return (float)(rumble * flutter + noise);
        }

        private static float DoorSample(float t)
        {
            float hiss = (UnityEngine.Random.value * 2 - 1) * .20f *
                         Mathf.Clamp01(t / .04f) * Mathf.Exp(-Mathf.Max(0f, t - .04f) * 3.4f);
            float clunk = (float)Math.Sin(2 * Math.PI * 64 * t) * .16f * Mathf.Exp(-t * 17f);
            float seal = t > 1.05f
                ? (float)Math.Sin(2 * Math.PI * 118 * (t - 1.05f)) * .05f * Mathf.Exp(-(t - 1.05f) * 15f)
                : 0f;
            return hiss + clunk + seal;
        }

        private static float AirSample(float t)
        {
            float envelope = Mathf.Clamp01(t / .02f) * Mathf.Exp(-t * 1.15f);
            float hiss = (UnityEngine.Random.value * 2 - 1) * .15f;
            float thump = (float)Math.Sin(2 * Math.PI * 44 * t) * .05f * Mathf.Exp(-t * 3f);
            float squeal = t > .42f
                ? (float)Math.Sin(2 * Math.PI * 250 * (t - .42f)) * .018f * Mathf.Exp(-(t - .42f) * 2.6f)
                : 0f;
            return (hiss + thump + squeal) * envelope;
        }

        private static float BeepSample(float t)
        {
            float first = t < .13f ? (float)Math.Sin(2 * Math.PI * 880f * t) * .16f : 0f;
            float second = t >= .17f && t < .34f ? (float)Math.Sin(2 * Math.PI * 1174f * (t - .17f)) * .15f : 0f;
            return first + second;
        }

        private static float HornSample(float t)
        {
            float envelope = Mathf.Clamp01(t / .05f) * Mathf.Clamp01((1.55f - t) / .38f);
            double tone = Math.Sin(2 * Math.PI * 311 * t) * .15 + Math.Sin(2 * Math.PI * 392 * t) * .10 +
                          Math.Sin(2 * Math.PI * 466 * t) * .035;
            return (float)tone * envelope;
        }

        private static float ChimeSample(float t)
        {
            float first = (float)Math.Sin(2 * Math.PI * 784f * t) * Mathf.Exp(-t * 3.2f) * .14f;
            float second = t > .52f ? (float)Math.Sin(2 * Math.PI * 1046.5f * (t - .52f)) * Mathf.Exp(-(t - .52f) * 2.6f) * .12f : 0f;
            float echo = t > .78f ? (float)Math.Sin(2 * Math.PI * 784f * (t - .78f)) * Mathf.Exp(-(t - .78f) * 2.2f) * .035f : 0f;
            return first + second + echo;
        }

        private static float ClueSample(float t)
        {
            float attack = Mathf.Clamp01(t / .02f);
            float first = (float)Math.Sin(2 * Math.PI * 659.25f * t) * Mathf.Exp(-t * 4.6f);
            float second = t > .14f
                ? (float)Math.Sin(2 * Math.PI * 987.77f * (t - .14f)) * Mathf.Exp(-(t - .14f) * 3.8f)
                : 0f;
            float air = t > .30f
                ? (float)Math.Sin(2 * Math.PI * 1318.5f * (t - .30f)) * Mathf.Exp(-(t - .30f) * 5.2f) * .28f
                : 0f;
            return (first * .055f + second * .042f + air * .022f) * attack;
        }

        private static float CompletionSample(float t)
        {
            float swell = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .9f)) * Mathf.Clamp01((5.5f - t) / 2.4f);
            return ((float)Math.Sin(2 * Math.PI * 55f * t) * .10f + (float)Math.Sin(2 * Math.PI * 82.5f * t) * .04f) * swell;
        }

        private void OnDestroy()
        {
            if (concreteSteps != null) concreteSteps.Stop();
            if (schedule != null)
            {
                schedule.Cue -= OnCue;
                schedule.Arrived -= OnBusArrived;
                schedule.Departed -= OnBusDeparted;
                schedule.BoardedEvent -= OnBoarded;
            }
            if (busEngines != null)
            {
                foreach (var engine in busEngines)
                    if (engine != null) Destroy(engine.gameObject);
                busEngines = null;
            }
            if (humClip != null) Destroy(humClip);
            if (roomClip != null) Destroy(roomClip);
            if (brakeClip != null) Destroy(brakeClip);
            if (chimeClip != null) Destroy(chimeClip);
            if (completionClip != null) Destroy(completionClip);
            if (clueClip != null) Destroy(clueClip);
            if (engineClip != null) Destroy(engineClip);
            if (doorClip != null) Destroy(doorClip);
            if (airClip != null) Destroy(airClip);
            if (beepClip != null) Destroy(beepClip);
            if (hornClip != null) Destroy(hornClip);
        }
    }
}
