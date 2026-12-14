using UnityEngine;

namespace Ermo
{
    // The arrival in the real Sítios after the prologue crash: the player
    // appears very high above the terrain, first looking forward and then down
    // while the fall accelerates, the camera shakes harder and the same
    // descending-wind clip used by the tobogã plays. Once on the ground the
    // screen fades from black into the usual lying wake.
    [DefaultExecutionOrder(-40)]
    public sealed class PrologoFall : MonoBehaviour
    {
        private const float Duration = 6.0f;
        private const float StartHeight = 175f;
        private const float GroundDuration = 4.0f;
        private const float WakeStart = 2.0f;

        private FirstPersonWalker walker;
        private PixelDisplay display;
        private WorldSettings settings;
        private AudioSource wind;
        private Vector3 landing;
        private float yawForward;
        private float elapsed;
        private float groundElapsed;
        private float blackAmount = 1f;
        private bool landed;
        private bool wakeStarted;

        public bool Finished => landed && blackAmount <= 0f;

        public void Initialize(FirstPersonWalker player, PixelDisplay lens, WorldSettings config,
            Vector3 groundPoint)
        {
            walker = player;
            display = lens;
            settings = config;
            landing = groundPoint;
            yawForward = 0f;

            if (walker != null)
            {
                walker.InputLocked = true;
                walker.BeginTraversal(true);
            }

            var clip = Resources.Load<AudioClip>("Ermo/Audio/descendo");
            if (clip != null)
            {
                wind = gameObject.AddComponent<AudioSource>();
                wind.clip = clip;
                wind.loop = true;
                wind.playOnAwake = false;
                wind.spatialBlend = 0f;
                wind.dopplerLevel = 0f;
                wind.volume = .22f * Volume;
                wind.pitch = .85f;
                wind.Play();
            }

            if (display != null)
            {
                display.SpeedBlur = 0f;
                display.FallBlur = 0f;
                display.WindBlur = 0f;
                display.AbyssDarkness = 0f;
            }
            ApplyPose(0f);
        }

        private float Volume => settings != null ? Mathf.Clamp01(settings.audioVolume) : .7f;

        private void Update()
        {
            if (walker == null) return;
            float dt = Time.deltaTime;
            if (!landed)
            {
                if (walker.MenuOpen)
                {
                    if (wind != null && wind.isPlaying) wind.Pause();
                    return;
                }
                if (wind != null && !wind.isPlaying) wind.UnPause();
                blackAmount = Mathf.MoveTowards(blackAmount, 0f, Time.unscaledDeltaTime / .3f);
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / Duration);
                ApplyPose(u);
                float speed = Mathf.Pow(u, 1.2f);
                if (wind != null)
                {
                    wind.volume = Mathf.Lerp(.22f, .95f, speed) * Volume;
                    wind.pitch = Mathf.Lerp(.85f, 1.22f, speed);
                }
                if (display != null)
                {
                    display.SpeedBlur = Mathf.Lerp(.04f, .95f, speed);
                    display.FallBlur = Mathf.Clamp01(Mathf.Pow(u, 1.4f));
                    display.WindBlur = Mathf.Lerp(.08f, .62f, speed);
                }
                if (u >= 1f) Land();
                return;
            }

            groundElapsed += Time.unscaledDeltaTime;
            if (!wakeStarted && groundElapsed >= WakeStart) BeginGroundWake();

            // Two 2 s blink cycles: fade in (0-1), fade out (1-2), then the
            // final fade in (2-3) already shows him starting to get up.
            float t = groundElapsed;
            if (t < 1f) blackAmount = 1f - t;
            else if (t < 2f) blackAmount = t - 1f;
            else if (t < 3f) blackAmount = 3f - t;
            else blackAmount = 0f;
            blackAmount = Mathf.Clamp01(blackAmount);

            if (groundElapsed >= GroundDuration) enabled = false;
        }

        private void ApplyPose(float u)
        {
            float t = Time.time;
            float fall = u * u;
            Vector3 position = landing + Vector3.up * (StartHeight * (1f - fall));
            float sway = Mathf.Lerp(.15f, 1f, u * u);
            position += new Vector3(Mathf.Sin(t * 9.3f) * .10f * sway, 0f, Mathf.Cos(t * 7.7f) * .10f * sway);

            float lookDown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - .12f) / .76f));
            float shake = Mathf.Lerp(.10f, 1f, u * u);
            float yaw = yawForward + (Mathf.Sin(t * 17f) * .45f + Mathf.Sin(t * 29f) * .22f) * shake;
            float pitch = Mathf.Lerp(-5f, 62f, lookDown) +
                (Mathf.Sin(t * 23f) * 1.1f + Mathf.Sin(t * 37f) * .55f) * shake;
            float roll = (Mathf.Sin(t * 13f) * 2.4f + Mathf.Sin(t * 31f) * .9f) * shake;
            walker.SetVortexPose(position, yaw, pitch, roll, 1.65f);
        }

        private void Land()
        {
            landed = true;
            groundElapsed = 0f;
            wakeStarted = false;
            blackAmount = 1f;
            if (wind != null) wind.Stop();
            if (display != null)
            {
                display.SpeedBlur = 0f;
                display.FallBlur = 0f;
                display.WindBlur = 0f;
                display.AbyssDarkness = 0f;
            }
            Vector3 groundFeet = landing + Vector3.up * .05f;
            transform.position = groundFeet;
            Physics.SyncTransforms();
            walker.SetVortexPose(groundFeet, yawForward, 8f, 84f, .17f);
        }

        private void BeginGroundWake()
        {
            wakeStarted = true;
            walker.EndTraversal();
            walker.InputLocked = false;
            walker.BeginLyingWake();
            var residue = gameObject.AddComponent<PrologoResidue>();
            residue.Initialize(walker, settings);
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
