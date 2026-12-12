using UnityEngine;

namespace Ermo
{
    // Áudio do sino. Tenta primeiro uma gravação em
    // Resources/Ermo/Audio/sino_escola.wav; sem arquivo, sintetiza um sino de
    // escola (parciais inarmônicos com decaimento longo). Trocar o som depois
    // é só colocar o arquivo com esse nome.
    public static class SchoolBellAudio
    {
        const int Rate = 44100;
        const float Duration = 4.6f;
        static AudioClip clip;

        public static AudioClip Clip => clip != null ? clip : clip = Load();

        static AudioClip Load()
        {
            var recorded = Resources.Load<AudioClip>("Ermo/Audio/sino_escola");
            return recorded != null ? recorded : Synthesize();
        }

        // Parciais de um sino real não são múltiplos inteiros da fundamental:
        // são essas razões que dão o metal e a cauda comprida.
        static AudioClip Synthesize()
        {
            int samples = Mathf.RoundToInt(Rate * Duration);
            var data = new float[samples];
            var partials = new[]
            {
                (ratio: 1.00f, gain: .46f, decay: 1.2f),
                (ratio: 2.00f, gain: .24f, decay: 1.8f),
                (ratio: 2.41f, gain: .20f, decay: 2.4f),
                (ratio: 3.02f, gain: .12f, decay: 3.1f),
                (ratio: 4.17f, gain: .08f, decay: 3.8f),
            };
            float fundamental = 392f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / .004f);
                float value = 0f;
                foreach (var partial in partials)
                    value += partial.gain * Mathf.Sin(2f * Mathf.PI * fundamental * partial.ratio * t) *
                             Mathf.Exp(-partial.decay * t);
                // Um toque de badalo logo no início.
                value += .3f * Mathf.Sin(2f * Mathf.PI * 1730f * t) * Mathf.Exp(-9f * t);
                data[i] = value * attack * .55f;
            }
            var created = AudioClip.Create("Sino da escola", samples, 1, Rate, false);
            created.SetData(data, 0);
            return created;
        }

        public static void Ring(Vector3 position, float volume = .85f, float pitch = 1f)
        {
            var go = new GameObject("Sino");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = Clip;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 3f;
            source.maxDistance = 80f;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = Mathf.Clamp(pitch, .4f, 1.6f);
            source.Play();
            Object.Destroy(go, Clip.length / Mathf.Max(.4f, source.pitch) + 1f);
        }
    }
}
