using UnityEngine;

namespace Ermo
{
    // Persistent audio carried on the player rig across the seamless
    // Balneário -> giant tobogã handoff. The park's running-water loop keeps
    // playing without a gap, and the Balneário radio music continues muffled
    // until it is heavily filtered and faded out underwater.
    public sealed class TobogaTransitionAudio : MonoBehaviour
    {
        private Transform audioRoot;
        private AudioSource water, music;
        private AudioLowPassFilter musicFilter;

        private float waterTargetVolume = .42f;
        private float waterTargetPitch = 1f;
        private float fallMuffle;
        private bool submerged;
        private bool fading;
        private float fadeElapsed, fadeDuration = 3.2f;

        public void Initialize(AudioClip flowClip, float flowTime, float flowVolume)
        {
            if (audioRoot != null) Destroy(audioRoot.gameObject);

            audioRoot = new GameObject("Toboga transition audio").transform;
            audioRoot.SetParent(transform, false);

            if (flowClip != null)
            {
                var waterObject = new GameObject("Toboga flume water flow");
                waterObject.transform.SetParent(audioRoot, false);
                water = waterObject.AddComponent<AudioSource>();
                water.clip = flowClip;
                water.loop = true;
                water.playOnAwake = false;
                water.spatialBlend = 0f;
                water.dopplerLevel = 0f;
                water.volume = Mathf.Clamp(flowVolume > .001f ? flowVolume : .42f, 0f, 1f);
                water.pitch = 1f;
                if (water.clip.length > .01f) water.time = Mathf.Repeat(flowTime, water.clip.length);
                water.Play();
            }

            var musicClip = Resources.Load<AudioClip>("Ermo/Audio/balneario");
            if (musicClip != null)
            {
                var musicObject = new GameObject("Balneario radio music carry");
                musicObject.transform.SetParent(audioRoot, false);
                music = musicObject.AddComponent<AudioSource>();
                music.clip = musicClip;
                music.loop = true;
                music.playOnAwake = false;
                music.spatialBlend = 0f;
                music.dopplerLevel = 0f;
                music.volume = .22f;
                if (music.clip.length > .01f) music.time = music.clip.length * .37f;
                musicFilter = musicObject.AddComponent<AudioLowPassFilter>();
                musicFilter.cutoffFrequency = 22000f;
                music.Play();
            }
            waterTargetVolume = .42f;
            waterTargetPitch = 1f;
            fallMuffle = 0f;
            submerged = false;
            fading = false;
            fadeElapsed = 0f;
        }

        public void SetDescent(float speedNorm, float endFallMuffle)
        {
            waterTargetVolume = Mathf.Lerp(.34f, .52f, Mathf.Clamp01(speedNorm));
            waterTargetPitch = Mathf.Lerp(.88f, 1.22f, Mathf.Clamp01(speedNorm));
            fallMuffle = Mathf.Clamp01(endFallMuffle);
        }

        public void EnterWater()
        {
            submerged = true;
            fading = true;
            fadeElapsed = 0f;
            fadeDuration = 3.2f;
        }

        public void Shutdown()
        {
            if (water != null) water.Stop();
            if (music != null) music.Stop();
            if (audioRoot != null) Destroy(audioRoot.gameObject);
            audioRoot = null;
            water = null; music = null; musicFilter = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (water != null)
            {
                float target = submerged ? 0f : waterTargetVolume;
                water.volume = Mathf.MoveTowards(water.volume, target, dt * (submerged ? 1.15f : 1.8f));
                water.pitch = Mathf.Lerp(water.pitch, waterTargetPitch, 1f - Mathf.Exp(-dt * 3f));
                if (submerged && water.volume <= .001f && water.isPlaying) water.Stop();
            }

            if (music != null)
            {
                // Open/unfiltered during the fall; only near the water surface
                // the low-pass closes, then slams shut once submerged.
                float cutoff;
                if (submerged) cutoff = 300f;
                else cutoff = 22000f * Mathf.Pow(850f / 22000f, fallMuffle);
                if (musicFilter != null)
                {
                    float speed = submerged ? 9f : 5.5f;
                    musicFilter.cutoffFrequency = Mathf.Exp(Mathf.Lerp(
                        Mathf.Log(Mathf.Max(40f, musicFilter.cutoffFrequency)),
                        Mathf.Log(Mathf.Max(40f, cutoff)),
                        1f - Mathf.Exp(-dt * speed)));
                    if (submerged) fading = true;
                }
                float targetVolume = submerged ? .24f : Mathf.Lerp(.22f, .27f, fallMuffle);
                if (fading)
                {
                    fadeElapsed += dt;
                    float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fadeElapsed / fadeDuration));
                    targetVolume *= fade;
                    if (fadeElapsed >= fadeDuration)
                    {
                        targetVolume = 0f;
                        if (music.volume <= .001f) { music.Stop(); music = null; return; }
                    }
                }
                music.volume = Mathf.MoveTowards(music.volume, targetVolume, dt * .45f);
            }
        }
    }
}
