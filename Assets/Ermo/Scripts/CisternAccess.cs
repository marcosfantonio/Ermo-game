using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // A ground-level concrete cistern replaces the old elevated water boxes.
    // The authored "tampa" mesh keeps its own pivot: the lid turns -180° on
    // local X and ends up open above and behind the hatch.
    public sealed class CisternAccess : MonoBehaviour
    {
        public const float LidOpenAngle = -180f;
        public const float OpenDuration = 1.7f;
        public static readonly List<CisternAccess> Live = new List<CisternAccess>();

        public bool IsOpen => openAmount >= .999f;
        public bool IsOpening => openTarget > .5f && openAmount < .999f;
        public bool IsClosing => openTarget < .5f && openAmount > .001f;
        public Vector3 OpeningCenter { get; private set; }
        public Vector3 EntryPoint => OpeningCenter+Vector3.up*.18f;
        // The pose moves the feet, but only the camera is seen: aim the eye just
        // under the authored water surface so the scene cut happens in water.
        public Vector3 DeepPoint
        {
            get
            {
                float eye = wet ? Mathf.Max(waterSurfaceY-.05f,waterBottomY+.05f) : OpeningCenter.y-1.2f;
                return new Vector3(OpeningCenter.x,eye-1.65f,OpeningCenter.z);
            }
        }
        // Treading pose for ordinary water: the camera stays just above the
        // surface while the player decides when to climb back out.
        public Vector3 TreadPoint
        {
            get
            {
                float feet = wet ? waterSurfaceY-1.52f : OpeningCenter.y-1.2f;
                return new Vector3(OpeningCenter.x,feet,OpeningCenter.z);
            }
        }
        public bool HasWater => wet;
        public bool Special { get; private set; }
        public float WaterSurfaceY => waterSurfaceY;

        private Transform lid;
        private Quaternion lidBaseRotation;
        private Vector3 lidBasePosition;
        private bool wet;
        private float waterSurfaceY, waterBottomY;
        private AudioSource water;
        private AudioSource creak;
        private AudioSource music;
        private static AudioClip dripClip;
        private AudioClip creakClip, thudClip;
        private float openAmount, openTarget;
        private bool opening;
        private float closeness, volume = .7f;
        private string syncKey;
        private bool syncSubscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Live.Clear();

        // Ordinary cisterns get sparse drips instead of a flowing-water loop.
        private static AudioClip DripClip()
        {
            if (dripClip != null) return dripClip;
            const int rate = 22050;
            const float length = 4.4f;
            int count = Mathf.RoundToInt(rate*length);
            var data = new float[count];
            float[] times = { .25f, 1.1f, 1.75f, 2.8f, 3.35f, 4.05f };
            float[] frequencies = { 1250f, 950f, 1500f, 820f, 1320f, 1050f };
            for (int drip = 0; drip < times.Length; drip++)
            {
                int start = Mathf.RoundToInt(times[drip]*rate);
                float frequency = frequencies[drip];
                int tail = Mathf.RoundToInt(rate*.18f);
                for (int i = 0; i < tail && start+i < count; i++)
                {
                    float t = i/(float)rate;
                    float envelope = Mathf.Exp(-t*38f);
                    // A short downward chirp: the classic "plink" of a drop.
                    float phase = 2*Mathf.PI*(frequency*t-900f*t*t);
                    data[start+i] += Mathf.Sin(phase)*envelope*.16f;
                    data[start+i] += Mathf.Sin(2*Mathf.PI*2100f*t)*envelope*.028f;
                }
            }
            dripClip = AudioClip.Create("Cistern drips",count,1,rate,false);
            dripClip.SetData(data,0);
            return dripClip;
        }

        private void OnEnable() { if (Application.isPlaying && !Live.Contains(this)) Live.Add(this); }
        private void OnDisable() => Live.Remove(this);

        public void Bind(Transform lidTransform, Vector3 openingCenter, bool hasWater, float waterSurface,
            float waterBottom, bool special, WorldSettings settings, Transform parent)
        {
            lid = lidTransform;
            lidBaseRotation = lid.localRotation;
            lidBasePosition = lid.localPosition;
            OpeningCenter = openingCenter;
            wet = hasWater;
            Special = special;
            waterSurfaceY = waterSurface;
            waterBottomY = waterBottom;
            volume = settings != null ? settings.audioVolume : 1f;

            AudioClip waterClip = special
                ? (settings != null ? settings.waterfallClip : null)
                : DripClip();
            if (waterClip != null)
            {
                var source = new GameObject(special ? "Water far below the hatch" : "Drips inside the cistern");
                source.transform.SetParent(parent,false);
                source.transform.position = wet
                    ? new Vector3(openingCenter.x,waterSurfaceY,openingCenter.z)
                    : openingCenter+Vector3.down*2.5f;
                water = source.AddComponent<AudioSource>();
                water.playOnAwake = false; water.loop = true; water.spatialBlend = 1;
                water.rolloffMode = AudioRolloffMode.Logarithmic;
                water.minDistance = special ? 1.4f : 1.8f;
                water.maxDistance = special ? 26f : 20f;
                water.dopplerLevel = 0; water.clip = waterClip;
                water.volume = 0;
                var filter = source.AddComponent<AudioLowPassFilter>();
                // Only the passage keeps the hollow, heavily muffled water. An
                // ordinary cistern has sparse drips in a concrete tank.
                filter.cutoffFrequency = special ? 620f : 5200f;
                if (Application.isPlaying) water.Play();
            }

            if (special)
            {
                // The Balneário leaks through the closed hatch: heavily
                // muffled, spatial, only audible in the last few metres.
                var musicObject = new GameObject("Balneário beyond the hatch");
                musicObject.transform.SetParent(parent,false);
                musicObject.transform.position = openingCenter;
                music = musicObject.AddComponent<AudioSource>();
                music.playOnAwake = false; music.loop = true; music.spatialBlend = 1;
                music.rolloffMode = AudioRolloffMode.Logarithmic;
                music.minDistance = .8f; music.maxDistance = 17f;
                music.dopplerLevel = 0;
                music.clip = Resources.Load<AudioClip>("Ermo/Audio/balneario");
                music.volume = 0;
                var filter = musicObject.AddComponent<AudioLowPassFilter>();
                filter.cutoffFrequency = 190f;
                filter.lowpassResonanceQ = .7f;
                if (Application.isPlaying && music.clip != null)
                {
                    music.time = music.clip.length*.37f;
                    music.Play();
                }
            }

            creak = gameObject.AddComponent<AudioSource>();
            creak.playOnAwake = false; creak.spatialBlend = .35f;
            creak.minDistance = 2f; creak.maxDistance = 18f;
            creakClip = Resources.Load<AudioClip>("Ermo/Audio/door_open");
            thudClip = Resources.Load<AudioClip>("Ermo/Audio/door_close");

            ApplyLidPose(0f, 0f, 0f);
            syncKey = MultiplayerSession.StableTransformKey("cistern", transform);
            if (!syncSubscribed)
            {
                syncSubscribed = true;
                MultiplayerSession.StateChanged += OnRemoteState;
            }
            if (MultiplayerSession.TryGetState(syncKey, out string saved))
            {
                bool open = saved == "1";
                openTarget = open ? 1f : 0f;
                openAmount = openTarget;
                opening = false;
            }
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
            bool open = value == "1";
            if ((openTarget >= .5f) == open) return;
            openTarget = open ? 1f : 0f;
            opening = true;
        }

        private void PublishOpenState() =>
            MultiplayerSession.PublishState(syncKey, openTarget >= .5f ? "1" : "0");

        public void Open()
        {
            if (openTarget >= 1f) return;
            openTarget = 1f; opening = true;
            if (creak != null && creakClip != null)
            {
                creak.pitch = .58f;
                creak.PlayOneShot(creakClip,.55f*volume);
            }
            PublishOpenState();
        }

        public void Close()
        {
            if (openTarget <= 0f) return;
            openTarget = 0f; opening = true;
            if (creak != null && creakClip != null)
            {
                creak.pitch = .46f;
                creak.PlayOneShot(creakClip,.45f*volume);
            }
            PublishOpenState();
        }

        public float Closeness(Vector3 position)
        {
            float distance = Vector3.Distance(position,OpeningCenter);
            return Mathf.Clamp01(1f-Mathf.InverseLerp(2.2f,12f,distance));
        }

        public bool NearHatch(Vector3 position)
        {
            float horizontal = new Vector2(position.x-OpeningCenter.x,position.z-OpeningCenter.z).magnitude;
            return horizontal <= 2.8f && position.y >= transform.position.y-1.2f && position.y <= OpeningCenter.y+2.2f;
        }

        public void Tick(float dt, FirstPersonWalker player)
        {
            closeness = player != null ? Closeness(player.View.transform.position) : 0f;
            if (opening)
            {
                openAmount = Mathf.MoveTowards(openAmount,openTarget,dt/OpenDuration);
                if (Mathf.Abs(openAmount-openTarget) <= .0001f)
                {
                    openAmount = openTarget; opening = false;
                    if (creak != null && thudClip != null)
                    {
                        creak.pitch = openTarget > .5f ? .52f : .46f;
                        creak.PlayOneShot(thudClip,.35f*volume);
                    }
                }
            }

            float vibration = openAmount >= .999f || opening ? 0f : closeness;
            float shakeX = (Mathf.PerlinNoise(Time.time*5.1f,.37f)-.5f)*.42f*vibration;
            float shakeZ = (Mathf.PerlinNoise(1.73f,Time.time*4.3f)-.5f)*.26f*vibration;
            float shakeY = (Mathf.PerlinNoise(Time.time*6.7f,4.1f)-.5f)*.006f*vibration;
            float pose = openAmount*openAmount*(3-2*openAmount);
            ApplyLidPose(LidOpenAngle*pose,shakeX,shakeZ);
            if (lid != null) lid.localPosition = lidBasePosition+Vector3.up*shakeY;

            if (water != null)
            {
                if (closeness <= .001f)
                {
                    if (water.isPlaying) water.Pause();
                }
                else if (!water.isPlaying) water.Play();
                float target = Special ? Mathf.Lerp(.18f,.85f,closeness)*volume
                    : Mathf.Lerp(.05f,.30f,closeness)*volume;
                if (IsOpen) target *= 1.2f;
                water.volume = Mathf.MoveTowards(water.volume,target,dt*.9f);
                float pitch = Special ? (IsOpen?.88f:.94f) : 1f;
                water.pitch = Mathf.MoveTowards(water.pitch,pitch,dt*.2f);
            }
            if (music != null)
            {
                if (closeness <= .001f)
                {
                    if (music.isPlaying) music.Pause();
                }
                else if (!music.isPlaying) music.Play();
                float target = closeness*closeness*.62f*volume;
                if (IsOpen) target *= 1.2f;
                music.volume = Mathf.MoveTowards(music.volume,target,dt*.55f);
            }
        }

        private void ApplyLidPose(float angle, float shakeX, float shakeZ)
        {
            if (lid == null) return;
            lid.localRotation = lidBaseRotation*Quaternion.Euler(angle+shakeX,0f,shakeZ);
        }
    }
}
