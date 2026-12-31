using UnityEngine;

namespace Ermo
{
    // Engine sound for the motocicleta. The loops and the start clip were cut
    // from the CC0 BigSoundBank recording s0884 ("Starting a motorcycle" by
    // Joseph Sardin, bigsoundbank.com/starting-a-motorcycle-s0884.html); the
    // gear-shift clunk is synthesized. RPM crossfades the idle and high-rev
    // layers and shifts their pitch, so the engine note climbs through the
    // gears and drops on every shift.
    public sealed class MotorbikeAudio : MonoBehaviour
    {
        private const string IdlePath = "Ermo/Audio/moto_idle";
        private const string RevPath = "Ermo/Audio/moto_rev";
        private const string StartPath = "Ermo/Audio/moto_start";
        private const string ShiftPath = "Ermo/Audio/moto_shift";

        private AudioSource idleLoop, revLoop, oneShot;
        private AudioClip startClip, shiftClip;
        private float startDelay;
        private float level;
        private bool running;
        private bool initialized;

        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            var idleClip = Resources.Load<AudioClip>(IdlePath);
            var revClip = Resources.Load<AudioClip>(RevPath);
            startClip = Resources.Load<AudioClip>(StartPath);
            shiftClip = Resources.Load<AudioClip>(ShiftPath);
            if (idleClip == null) Debug.LogWarning("Motocicleta: som ausente em Resources/" + IdlePath + ".");
            if (revClip == null) Debug.LogWarning("Motocicleta: som ausente em Resources/" + RevPath + ".");
            idleLoop = CreateLoop(idleClip);
            revLoop = CreateLoop(revClip);
            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.spatialBlend = 0f;
            oneShot.dopplerLevel = 0f;
            oneShot.volume = 1f;
        }

        private AudioSource CreateLoop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            source.clip = clip;
            source.priority = 48;
            return source;
        }

        public void StartEngine(float masterVolume)
        {
            Initialize();
            running = true;
            level = 0f;
            // The start clip cranks for ~1.3 s before the idle catches; the
            // loops fade in right at that point.
            startDelay = 1.3f;
            if (startClip != null)
                oneShot.PlayOneShot(startClip, Mathf.Clamp01(.65f * masterVolume));
            if (idleLoop.clip != null)
            {
                idleLoop.time = 0f;
                idleLoop.volume = 0f;
                idleLoop.Play();
            }
            if (revLoop.clip != null)
            {
                revLoop.time = 0f;
                revLoop.volume = 0f;
                revLoop.Play();
            }
        }

        public void StopEngine()
        {
            running = false;
            level = 0f;
            if (idleLoop != null) { idleLoop.volume = 0f; idleLoop.Stop(); }
            if (revLoop != null) { revLoop.volume = 0f; revLoop.Stop(); }
            if (oneShot != null) oneShot.Stop();
        }

        public void PlayShift(bool up, float masterVolume)
        {
            if (shiftClip == null || oneShot == null || !running) return;
            oneShot.PlayOneShot(shiftClip, Mathf.Clamp01((up ? .46f : .40f) * masterVolume));
        }

        public void UpdateEngine(float dt, float rpm, float throttle, bool shifting,
            bool activeVolume, float masterVolume)
        {
            if (!initialized || !running) return;
            if (activeVolume) startDelay = Mathf.Max(0f, startDelay - dt);
            float targetLevel = activeVolume && startDelay <= 0f ? 1f : 0f;
            level = Mathf.MoveTowards(level, targetLevel, dt * (targetLevel > level ? 2.8f : 9f));

            float idleMix = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2400f, 4800f, rpm));
            float revMix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3200f, 5200f, rpm));
            float load = .6f + .4f * Mathf.Clamp01(throttle);
            float gain = level * Mathf.Clamp01(masterVolume) * .9f * load * (shifting ? .78f : 1f);

            if (idleLoop != null && idleLoop.clip != null)
            {
                idleLoop.volume = gain * idleMix;
                idleLoop.pitch = Mathf.Lerp(.92f, 1.75f, Mathf.InverseLerp(MotorbikeRide.IdleRpm, 4800f, rpm));
            }
            if (revLoop != null && revLoop.clip != null)
            {
                revLoop.volume = gain * revMix;
                revLoop.pitch = Mathf.Lerp(.72f, 1.36f, Mathf.InverseLerp(3600f, MotorbikeRide.RedlineRpm, rpm));
            }
        }
    }
}