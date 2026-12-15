using UnityEngine;

namespace Ermo
{
    // Distance-driven: never emits steps while idle, blocked, paused or airborne.
    public sealed class StepCadence
    {
        private float accumulated;
        // Idle CharacterController micro-slides/jitter must not count as walking.
        public const float MinimumMoveSpeed = .25f;
        public static bool IsMoving(float distance, float deltaTime) =>
            deltaTime > 0f && distance > Mathf.Max(.001f, deltaTime * MinimumMoveSpeed) && distance <= 2f;
        public static float StrideLength(bool running) => running ? 2.15f : 1.7f;
        public void Reset() => accumulated = 0;
        public bool Advance(float distance, bool grounded, bool paused, bool running)
        {
            if (paused || !grounded || distance <= .001f || distance > 2) { accumulated = 0; return false; }
            accumulated += distance;
            float stride = StrideLength(running);
            if (accumulated < stride) return false;
            accumulated -= stride;
            return true;
        }
    }

    // Plays the recorded concrete walking/running loops as one continuous take
    // while the player moves. Optional reverb is applied to both loops.
    public sealed class ConcreteStepLoop
    {
        private readonly AudioSource walk, run;
        private readonly AudioClip walkClip, runClip;

        public bool Available => walkClip != null || runClip != null;

        public ConcreteStepLoop(Transform parent, string label, AudioClip walking, AudioClip running,
            AudioReverbPreset? reverb = null)
        {
            walkClip = walking;
            runClip = running;
            walk = CreateSource(parent, label + " (andando)", walking, reverb);
            run = CreateSource(parent, label + " (correndo)", running, reverb);
        }

        public static float Gain(WorldSettings settings, bool running)
        {
            float volume = settings != null ? settings.audioVolume * settings.footstepVolume : .34f;
            return Mathf.Clamp01(volume * (running ? 1.18f : .85f) * 1.7f);
        }

        public void Tick(bool moving, bool running, float volume, float pitch = 1f)
        {
            AudioSource active = null;
            if (moving)
            {
                if (running && run != null) active = run;
                else if (walk != null) active = walk;
                else active = run;
            }
            if (active == null)
            {
                Stop();
                return;
            }
            AudioSource idle = active == walk ? run : walk;
            if (idle != null && idle.isPlaying) idle.Stop();
            if (!active.isPlaying) active.Play();
            active.volume = Mathf.Clamp01(volume);
            active.pitch = Mathf.Max(.1f, pitch);
        }

        public void Stop()
        {
            if (walk != null && walk.isPlaying) walk.Stop();
            if (run != null && run.isPlaying) run.Stop();
        }

        private static AudioSource CreateSource(Transform parent, string name, AudioClip clip,
            AudioReverbPreset? reverb)
        {
            if (clip == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            if (reverb.HasValue)
            {
                var filter = go.AddComponent<AudioReverbFilter>();
                filter.reverbPreset = reverb.Value;
            }
            return source;
        }
    }
}
