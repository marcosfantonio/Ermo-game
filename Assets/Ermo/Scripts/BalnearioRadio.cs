using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Band limited, compressed and softly clipped on the audio thread.
    public sealed class BalnearioRadio : MonoBehaviour
    {
        public static readonly List<BalnearioRadio> Live = new List<BalnearioRadio>();
        private static readonly Dictionary<Vector2Int,List<BalnearioRadio>> byCell = new Dictionary<Vector2Int,List<BalnearioRadio>>();
        public Vector2Int Cell { get; private set; }
        private bool registered;
        private float envelope;
        private AudioSource source;
        private float startOffset;
        private bool stuck;
        private bool on = true;
        private bool nearby = true;
        private const float AudibleDistance = 50f;
        private const float MaxDistance = 45f;
        private float loopStart, loopEnd, chimeTimer;
        private AudioSource chime;
        private string syncKey;
        private bool syncSubscribed;
        public bool IsOn => on;
        public Vector3 InteractionPoint => transform.position + Vector3.up * .105f;
        private void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float x = data[i];
                envelope += (Math.Abs(x)-envelope)*(Math.Abs(x) > envelope ? .015f : .00015f);
                float gain = envelope > .12f ? (float)Math.Pow(.12f/envelope,.72f) : 1;
                data[i] = (float)Math.Tanh(x*gain*3.2f)*.65f;
            }
        }
        public void Initialize(float offset, Vector2Int cell)
        {
            if (registered) Unregister();
            Cell = cell;
            Register();
            source = gameObject.AddComponent<AudioSource>(); startOffset = offset;
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 1;
            source.minDistance = 1.5f; source.maxDistance = MaxDistance; source.volume = .42f;
            source.rolloffMode = AudioRolloffMode.Logarithmic; source.dopplerLevel = 0;
            source.clip = Resources.Load<AudioClip>("Ermo/Audio/balneario");
            gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 340;
            gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3100;
            gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = .24f;
            SetupSync();
            if (isActiveAndEnabled) StartPlayback();
        }

        private void SetupSync()
        {
            syncKey = MultiplayerSession.StableTransformKey("radio", transform);
            if (!syncSubscribed)
            {
                syncSubscribed = true;
                MultiplayerSession.StateChanged += OnRemoteState;
            }
            if (MultiplayerSession.TryGetState(syncKey, out string saved))
                on = saved != "0";
        }

        private void OnDestroy()
        {
            if (!syncSubscribed) return;
            syncSubscribed = false;
            MultiplayerSession.StateChanged -= OnRemoteState;
        }

        private void OnRemoteState(string key, string value)
        {
            if (key != syncKey) return;
            SetOn(value != "0");
        }
        public static List<BalnearioRadio> InCell(Vector2Int cell) =>
            byCell.TryGetValue(cell,out var list) ? list : null;
        private void Register()
        {
            if (registered || !Application.isPlaying) return;
            registered = true;
            if (!Live.Contains(this)) Live.Add(this);
            if (!byCell.TryGetValue(Cell,out var list))
            {
                list = new List<BalnearioRadio>();
                byCell.Add(Cell,list);
            }
            list.Add(this);
        }
        private void Unregister()
        {
            if (!registered) return;
            registered = false;
            Live.Remove(this);
            if (byCell.TryGetValue(Cell,out var list)) list.Remove(this);
        }
        private void OnEnable()
        {
            Register();
            StartPlayback();
        }
        private void OnDisable() => Unregister();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Live.Clear(); byCell.Clear(); }
        public void Toggle()
        {
            bool value = !on;
            SetOn(value);
            if (!string.IsNullOrEmpty(syncKey))
                MultiplayerSession.PublishState(syncKey, value ? "1" : "0");
        }

        public void OnRemoteToggle(bool value)
        {
            if (string.IsNullOrEmpty(syncKey)) SetupSync();
            SetOn(value);
        }

        public void SetOn(bool value)
        {
            if (on == value) return;
            on = value;
            if (source != null)
            {
                if (on && nearby) source.UnPause(); else source.Pause();
            }
            if (chime != null)
            {
                if (on && nearby) chime.UnPause();
                else if (chime.isPlaying) chime.Pause();
            }
        }
        public void SetNearby(bool value)
        {
            if (nearby == value) return;
            nearby = value;
            if (source != null)
            {
                if (on && nearby) source.UnPause(); else if (source.isPlaying) source.Pause();
            }
            if (chime != null)
            {
                if (on && nearby) chime.UnPause(); else if (chime.isPlaying) chime.Pause();
            }
        }
        // Radios outside their audible range must not keep decoding/filtering
        // the loop on the audio thread across all streamed sectors.
        public static void TickNearby(Vector3 listenerPosition)
        {
            float limit = AudibleDistance*AudibleDistance;
            for (int i = Live.Count-1; i >= 0; i--)
            {
                var radio = Live[i];
                if (radio == null) { Live.RemoveAt(i); continue; }
                radio.SetNearby((radio.transform.position-listenerPosition).sqrMagnitude <= limit);
            }
        }
        private void StartPlayback()
        {
            if (source == null || source.clip == null) return;
            source.time = startOffset*source.clip.length;
            if (on) source.Play();
        }

        // The special slide's radio is locked inside a few seconds of the
        // park tape, and the supermarket call bleeds through the same speaker.
        public void InitializeSpecial(float offset, float loopSeconds, Vector2Int cell)
        {
            Initialize(offset,cell);
            stuck = true;
            loopStart = offset*source.clip.length;
            loopEnd = Mathf.Min(source.clip.length,loopStart+Mathf.Max(.5f,loopSeconds));
            source.loop = false;
            source.time = loopStart;
            chimeTimer = 1.4f;
            var speaker = new GameObject("Atacarejo call inside the radio");
            speaker.transform.SetParent(transform,false);
            chime = speaker.AddComponent<AudioSource>();
            chime.playOnAwake = false; chime.loop = false; chime.spatialBlend = 1f;
            chime.minDistance = 1.5f; chime.maxDistance = MaxDistance; chime.volume = .34f;
            chime.rolloffMode = AudioRolloffMode.Logarithmic; chime.dopplerLevel = 0f;
            chime.clip = AtacarejoSounds.Chime;
            speaker.AddComponent<AudioHighPassFilter>().cutoffFrequency = 420f;
            speaker.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2400f;
            speaker.AddComponent<AudioDistortionFilter>().distortionLevel = .18f;
        }

        private void Update()
        {
            if (!stuck || source == null || !on || !nearby) return;
            if (source.time >= loopEnd || source.time < loopStart-.05f) source.time = loopStart;
            chimeTimer -= Time.deltaTime;
            if (chime != null && chimeTimer <= 0f)
            {
                chimeTimer = 9.5f;
                chime.pitch = .92f;
                chime.Play();
            }
        }
    }
}
