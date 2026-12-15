using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Band limited, compressed and softly clipped on the audio thread.
    public sealed class BalnearioRadio : MonoBehaviour
    {
        public static readonly List<BalnearioRadio> Live = new List<BalnearioRadio>();
        private float envelope;
        private AudioSource source;
        private float startOffset;
        private bool stuck;
        private bool on = true;
        private float loopStart, loopEnd, chimeTimer;
        private AudioSource chime;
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
        public void Initialize(float offset)
        {
            source = gameObject.AddComponent<AudioSource>(); startOffset = offset;
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 1;
            source.minDistance = 1.5f; source.maxDistance = 23; source.volume = .42f;
            source.rolloffMode = AudioRolloffMode.Logarithmic; source.dopplerLevel = 0;
            source.clip = Resources.Load<AudioClip>("Ermo/Audio/balneario");
            gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 340;
            gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3100;
            gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = .24f;
            if (isActiveAndEnabled) StartPlayback();
        }
        private void OnEnable()
        {
            if (Application.isPlaying && !Live.Contains(this)) Live.Add(this);
            StartPlayback();
        }
        private void OnDisable() => Live.Remove(this);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Live.Clear();
        public void Toggle() => SetOn(!on);
        public void SetOn(bool value)
        {
            if (on == value) return;
            on = value;
            if (source != null)
            {
                if (on) source.UnPause(); else source.Pause();
            }
            if (chime != null)
            {
                if (on) chime.UnPause();
                else if (chime.isPlaying) chime.Pause();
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
        public void InitializeSpecial(float offset, float loopSeconds)
        {
            Initialize(offset);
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
            chime.minDistance = 1.5f; chime.maxDistance = 23f; chime.volume = .34f;
            chime.rolloffMode = AudioRolloffMode.Logarithmic; chime.dopplerLevel = 0f;
            chime.clip = AtacarejoSounds.Chime;
            speaker.AddComponent<AudioHighPassFilter>().cutoffFrequency = 420f;
            speaker.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2400f;
            speaker.AddComponent<AudioDistortionFilter>().distortionLevel = .18f;
        }

        private void Update()
        {
            if (!stuck || source == null || !on) return;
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
