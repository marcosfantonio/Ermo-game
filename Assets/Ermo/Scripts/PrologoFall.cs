using UnityEngine;

namespace Ermo
{
    // The arrival in the Sítios right after the prologue crash: the player
    // wakes lying flat on the grass with the ear close to the ground while the
    // crash deafening plays and the ambience stays muffled. He blinks slowly
    // twice, gets up slowly, looks around gently and only then gets control.
    [DefaultExecutionOrder(-40)]
    public sealed class PrologoFall : MonoBehaviour
    {
        private const float LyingEye = .17f;
        private const float LyingRoll = 86f;
        private const float LyingPitch = 8f;
        private const float StandEye = 1.65f;
        private const float StandPitch = -2f;

        private const float OpenEnd = 1.3f;
        private const float Blink1CloseStart = 1.75f;
        private const float Blink1Closed = 2.4f;
        private const float Blink1OpenStart = 2.52f;
        private const float Blink1OpenEnd = 3.55f;
        private const float Blink2CloseStart = 3.95f;
        private const float Blink2Closed = 4.6f;
        private const float Blink2OpenStart = 4.72f;
        private const float Blink2OpenEnd = 5.75f;
        private const float RiseStart = 6.2f;
        private const float RiseEnd = 10.5f;
        private const float LookEnd = 15.4f;
        private const float DeafeningFadeOut = 2.2f;

        private FirstPersonWalker walker;
        private PixelDisplay display;
        private WorldSettings settings;
        private AudioSource deafening;
        private float deafeningVolume;
        private Vector3 groundFeet;
        private float yawForward;
        private float elapsed;
        private float blackAmount = 1f;
        private bool pausedAudio;
        private bool finished;

        public bool Finished => finished;
        public bool DeafeningFinished { get; private set; }

        public void Initialize(FirstPersonWalker player, PixelDisplay lens, WorldSettings config,
            Vector3 groundPoint)
        {
            walker = player;
            display = lens;
            settings = config;
            groundFeet = groundPoint;
            yawForward = 0f;

            if (walker != null)
            {
                walker.InputLocked = true;
                walker.SetVortexPose(groundFeet, yawForward, LyingPitch, LyingRoll, LyingEye);
            }

            var clip = Resources.Load<AudioClip>("Ermo/Audio/deafening");
            if (clip != null)
            {
                deafening = gameObject.AddComponent<AudioSource>();
                deafening.clip = clip;
                deafening.loop = false;
                deafening.playOnAwake = false;
                deafening.spatialBlend = 0f;
                deafening.dopplerLevel = 0f;
                // O zumbido da surdez toca por cima dos fones/abafado do mundo.
                deafening.bypassListenerEffects = true;
                deafeningVolume = .95f * Volume;
                deafening.volume = deafeningVolume;
                deafening.Play();
            }
            else DeafeningFinished = true;

            if (display != null)
            {
                display.SpeedBlur = 0f;
                display.FallBlur = 0f;
                display.WindBlur = 0f;
                display.AbyssDarkness = 0f;
                display.LyingBlur = 0f;
            }
            ApplyPose(0f);
        }

        private float Volume => settings != null ? Mathf.Clamp01(settings.audioVolume) : .7f;

        private void Update()
        {
            if (walker == null || finished) return;
            if (walker.MenuOpen)
            {
                if (!pausedAudio && deafening != null && deafening.isPlaying)
                {
                    deafening.Pause();
                    pausedAudio = true;
                }
                return;
            }
            if (pausedAudio)
            {
                if (deafening != null) deafening.UnPause();
                pausedAudio = false;
            }
            UpdateDeafening();

            elapsed += Time.unscaledDeltaTime;
            blackAmount = BlinkAlpha(elapsed);
            if (elapsed >= LookEnd) Finish();
            else ApplyPose(elapsed);
        }

        private static float Ease(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        private void UpdateDeafening()
        {
            if (DeafeningFinished || deafening == null) return;
            if (!deafening.isPlaying)
            {
                DeafeningFinished = true;
                return;
            }
            float remaining = deafening.clip.length - deafening.time;
            float fade = Mathf.Clamp01(remaining / DeafeningFadeOut);
            deafening.volume = deafeningVolume * fade * fade * (3f - 2f * fade);
        }

        // Eyes closed on arrival, slow opening, then two slow blinks and the
        // sight stays clear for the get-up and the look around.
        private float BlinkAlpha(float t)
        {
            if (t < OpenEnd) return 1f - Ease(t / OpenEnd);
            if (t < Blink1CloseStart) return 0f;
            if (t < Blink1Closed) return Ease((t - Blink1CloseStart) / (Blink1Closed - Blink1CloseStart));
            if (t < Blink1OpenStart) return 1f;
            if (t < Blink1OpenEnd) return 1f - Ease((t - Blink1OpenStart) / (Blink1OpenEnd - Blink1OpenStart));
            if (t < Blink2CloseStart) return 0f;
            if (t < Blink2Closed) return Ease((t - Blink2CloseStart) / (Blink2Closed - Blink2CloseStart));
            if (t < Blink2OpenStart) return 1f;
            if (t < Blink2OpenEnd) return 1f - Ease((t - Blink2OpenStart) / (Blink2OpenEnd - Blink2OpenStart));
            return 0f;
        }

        private void ApplyPose(float t)
        {
            float yaw = yawForward;
            float pitch = LyingPitch;
            float roll = LyingRoll;
            float eye = LyingEye;

            float lyingBlur = 0f;
            if (t < RiseStart)
            {
                // Lying very still, only a faint breath moving the eye.
                eye += Mathf.Sin(t * 1.35f) * .004f;
                lyingBlur = 1f;
            }
            else if (t < RiseEnd)
            {
                float u = Mathf.Clamp01((t - RiseStart) / (RiseEnd - RiseStart));
                float lift = Ease(Mathf.Clamp01(u / .4f));
                float stand = Ease(Mathf.Clamp01((u - .28f) / .72f));
                roll = Mathf.Lerp(Mathf.Lerp(LyingRoll, 52f, lift), 0f, stand);
                eye = Mathf.Lerp(Mathf.Lerp(LyingEye, .42f, lift), StandEye, stand);
                pitch = Mathf.Lerp(Mathf.Lerp(LyingPitch, 16f, lift), StandPitch, stand);
                // The blurred vision clears as the player manages to stand up.
                lyingBlur = 1f - Ease(u);
            }
            else
            {
                float v = Mathf.Clamp01((t - RiseEnd) / (LookEnd - RiseEnd));
                eye = StandEye;
                if (v < .30f)
                {
                    float k = Ease(v / .30f);
                    yaw = yawForward + Mathf.Lerp(0f, 24f, k);
                    pitch = Mathf.Lerp(StandPitch, 3f, k);
                }
                else if (v < .72f)
                {
                    float k = Ease((v - .30f) / .42f);
                    yaw = yawForward + Mathf.Lerp(24f, -26f, k);
                    pitch = Mathf.Lerp(3f, -4f, k);
                }
                else
                {
                    float k = Ease((v - .72f) / .28f);
                    yaw = yawForward + Mathf.Lerp(-26f, 0f, k);
                    pitch = Mathf.Lerp(-4f, StandPitch, k);
                }
                roll = Mathf.Sin(v * Mathf.PI * 2f) * .8f;
            }

            if (walker != null) walker.SetVortexPose(groundFeet, yaw, pitch, roll, eye);
            if (display != null) display.LyingBlur = lyingBlur;
        }

        private void Finish()
        {
            finished = true;
            blackAmount = 0f;
            if (display != null) display.LyingBlur = 0f;
            if (deafening != null && deafening.isPlaying) deafening.Stop();
            DeafeningFinished = true;
            if (walker == null) return;
            walker.SetVortexPose(groundFeet, yawForward, StandPitch, 0f, StandEye);
            Physics.SyncTransforms();
            walker.InputLocked = false;
        }

        private void OnGUI()
        {
            if (blackAmount <= .001f) return;
            GUI.depth = -500;
            GUI.color = new Color(0f, 0f, 0f, blackAmount);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
