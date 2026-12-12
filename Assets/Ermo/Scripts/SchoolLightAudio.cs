using UnityEngine;

namespace Ermo
{
    // Zumbido contínuo das fluorescentes e crepitação elétrica das lâmpadas
    // que piscam perto da sala especial. O zumbido é uma fonte 2D posicionada
    // pelo pan da lâmpada mais próxima; os estalos são one-shots 3D no ponto
    // da lâmpada que está piscando.
    public sealed class SchoolLightAudio : MonoBehaviour
    {
        const int Rate = 44100;
        const float HumDuration = 2f;
        const float CrackleDuration = 3f;
        const float HumLevel = .06f;
        const float FlickerLevel = .95f;
        const float ZapLevel = .16f;
        const float HumRadius = 14f;
        const float ZapRadius = 18f;
        const string HumResource = "Ermo/Audio/zumbido_luz";
        const string CrackleResource = "Ermo/Audio/crepitacao_luz";
        const string ZapResource = "Ermo/Audio/estalo_luz";

        static AudioClip humClip, crackleClip, zapClip;
        AudioSource hum, flicker;
        readonly AudioSource[] zaps = new AudioSource[3];
        int zapIndex;
        FirstPersonWalker walker;
        WorldSettings settings;
        System.Random variation;
        float nextZap;

        public bool Ready => hum != null && flicker != null;
        public float HumVolume => hum != null ? hum.volume : 0f;
        public float FlickerVolume => flicker != null ? flicker.volume : 0f;
        public int ZapsPlayed { get; private set; }

        public void Begin(FirstPersonWalker player, WorldSettings config)
        {
            walker = player;
            settings = config;
            if (variation == null) variation = new System.Random(9217);
            if (hum != null)
            {
                if (!hum.isPlaying) hum.Play();
                if (!flicker.isPlaying) flicker.Play();
                return;
            }

            humClip = LoadOrSynth(HumResource, SynthesizeHum);
            crackleClip = LoadOrSynth(CrackleResource, SynthesizeCrackle);
            zapClip = LoadOrSynth(ZapResource, SynthesizeZap);
            hum = Source("Zumbido das lâmpadas", humClip, true);
            // O AudioSource nasce em volume 1; sem isso o zumbido estala alto
            // no primeiro frame da fase e só depois desce para o alvo.
            hum.volume = 0f;
            hum.Play();
            flicker = Source("Crepitação da sala especial", crackleClip, true);
            flicker.volume = 0f;
            flicker.Play();
            for (int i = 0; i < zaps.Length; i++)
            {
                zaps[i] = Source("Estalo elétrico " + (i + 1), zapClip, false);
                zaps[i].spatialBlend = 1f;
                zaps[i].rolloffMode = AudioRolloffMode.Linear;
                zaps[i].minDistance = 1.2f;
                zaps[i].maxDistance = ZapRadius;
            }
        }

        AudioSource Source(string name, AudioClip clip, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.clip = clip;
            return source;
        }

        void LateUpdate()
        {
            if (walker == null || hum == null) return;

            SchoolLamp nearest = null;
            float nearestSqr = float.MaxValue;
            var lamps = SchoolLamp.All;
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                if (lamp == null) continue;
                float distance = (lamp.transform.position - walker.transform.position).sqrMagnitude;
                if (distance >= nearestSqr) continue;
                nearestSqr = distance;
                nearest = lamp;
            }

            float nearestDistance = nearest != null ? Mathf.Sqrt(nearestSqr) : HumRadius;
            float near = nearest != null ? Mathf.Clamp01(1f - nearestDistance / HumRadius) : 0f;
            float volume = settings != null ? settings.audioVolume : .7f;
            float lampLevel = nearest != null ? nearest.CurrentLevel : 0f;
            float influence = SchoolGuide.Influence(walker.transform.position, out float wave);
            // Perto da sala especial a crepitação precisa dominar; o zumbido
            // contínuo abaixa para não mascarar os estalos.
            float humDuck = Mathf.Lerp(1f, .45f, influence);
            float humTarget = nearest != null
                ? volume * HumLevel * humDuck * Mathf.Lerp(.25f, 1f, near) * Mathf.Lerp(.75f, 1f, lampLevel)
                : 0f;
            hum.volume = Mathf.MoveTowards(hum.volume, humTarget, Time.deltaTime * .4f);
            hum.panStereo = nearest != null ? Pan(nearest.transform.position) * .25f : 0f;

            float flickerTarget = influence > .005f
                ? volume * FlickerLevel * Mathf.Lerp(.15f, 1f, influence)
                : 0f;
            flickerTarget *= .62f + .38f * Mathf.Abs(Mathf.Sin(Time.time * 15f + wave * 4f));
            flicker.volume = Mathf.MoveTowards(flicker.volume, flickerTarget, Time.deltaTime * 2.4f);
            flicker.panStereo = nearest != null ? Pan(nearest.transform.position) * .55f : 0f;
            flicker.pitch = .97f + .05f * Mathf.Sin(Time.time * 2.3f);

            if (nearest == null || influence <= .15f || nearestDistance > ZapRadius || Time.time < nextZap) return;
            nextZap = Time.time + Mathf.Lerp(.35f, .12f, influence) *
                      (.75f + (float)variation.NextDouble() * .5f);
            var zap = zaps[zapIndex];
            zapIndex = (zapIndex + 1) % zaps.Length;
            zap.transform.position = nearest.transform.position;
            zap.pitch = .9f + (float)variation.NextDouble() * .2f;
            float gain = volume * ZapLevel * influence * (.8f + (float)variation.NextDouble() * .4f);
            zap.PlayOneShot(zapClip, Mathf.Clamp01(gain));
            ZapsPlayed++;
        }

        float Pan(Vector3 world)
        {
            Vector3 local = walker.transform.InverseTransformPoint(world);
            return Mathf.Clamp(local.x / 8f, -.7f, .7f);
        }

        static AudioClip LoadOrSynth(string path, System.Func<AudioClip> fallback)
        {
            var recorded = Resources.Load<AudioClip>(path);
            return recorded != null ? recorded : fallback();
        }

        static AudioClip SynthesizeHum()
        {
            int samples = Mathf.RoundToInt(Rate * HumDuration);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)Rate;
                // Frequências que completam ciclos inteiros em 2 s: o loop
                // não tem degrau no ponto de emenda.
                float mains = Mathf.Sin(2f * Mathf.PI * 120f * t) * .55f +
                              Mathf.Sin(2f * Mathf.PI * 240f * t) * .26f +
                              Mathf.Sin(2f * Mathf.PI * 360f * t) * .12f +
                              Mathf.Sin(2f * Mathf.PI * 60f * t) * .08f +
                              Mathf.Sin(2f * Mathf.PI * 720f * t) * .035f;
                float breath = .92f + .08f * Mathf.Sin(2f * Mathf.PI * .5f * t);
                data[i] = mains * breath;
            }
            return Create("Zumbido das fluorescentes", data, .72f);
        }

        static AudioClip SynthesizeCrackle()
        {
            int samples = Mathf.RoundToInt(Rate * CrackleDuration);
            var data = new float[samples];
            var random = new System.Random(7331);

            // Leito de sibilo: parciais agudos que também fecham o loop.
            for (int partial = 0; partial < 24; partial++)
            {
                float target = 700f + partial * 211f;
                float frequency = Mathf.Round(target * CrackleDuration) / CrackleDuration;
                float phase = (float)random.NextDouble() * Mathf.PI * 2f;
                float gain = .014f + (float)random.NextDouble() * .022f;
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (float)Rate;
                    data[i] += Mathf.Sin(2f * Mathf.PI * frequency * t + phase) * gain;
                }
            }

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)Rate;
                data[i] *= .65f + .35f * Mathf.Sin(2f * Mathf.PI * 3f * t);
            }

            // Estalos curtos, longe das bordas para não cortar no loop.
            for (int click = 0; click < 28; click++)
            {
                int start = (int)(Rate * (.08f + random.NextDouble() * (CrackleDuration - .16f)));
                int length = (int)(Rate * (.003f + random.NextDouble() * .008f));
                float amplitude = .25f + (float)random.NextDouble() * .55f;
                for (int j = 0; j < length && start + j < samples; j++)
                {
                    float envelope = Mathf.Exp(-j / (Rate * .0025f));
                    data[start + j] += amplitude * envelope * ((float)random.NextDouble() * 2f - 1f);
                }
            }
            return Create("Crepitação elétrica", data, 1.1f);
        }

        static AudioClip SynthesizeZap()
        {
            const float duration = .22f;
            int samples = Mathf.RoundToInt(Rate * duration);
            var data = new float[samples];
            var random = new System.Random(1907);
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / .003f);
                float envelope = attack * Mathf.Exp(-18f * t);
                float noise = (float)random.NextDouble() * 2f - 1f;
                float tone = Mathf.Sin(2f * Mathf.PI * 120f * t) * .45f +
                             Mathf.Sin(2f * Mathf.PI * 240f * t) * .22f;
                data[i] = (noise * .75f + tone * .25f) * envelope;
            }
            return Create("Estalo elétrico", data, .9f);
        }

        static AudioClip Create(string name, float[] data, float peakTarget)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            if (peak > .0001f)
            {
                float scale = peakTarget / peak;
                for (int i = 0; i < data.Length; i++) data[i] *= scale;
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
