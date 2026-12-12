using UnityEngine;

namespace Ermo
{
    // Zumbido e um baque grave que acompanham o deslocamento do sino. Como o
    // sino, é sintetizado uma vez — nenhum arquivo novo no projeto.
    public static class SchoolShiftAudio
    {
        const int Rate = 44100;
        const float Duration = 1.9f;
        static AudioClip clip;

        public static AudioClip Clip => clip != null ? clip : clip = Synthesize();

        static AudioClip Synthesize()
        {
            int samples = Mathf.RoundToInt(Rate * Duration);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)Rate;
                // Tinnitus: dois parciais agudos próximos, batendo devagar.
                float ring = Mathf.Sin(2f * Mathf.PI * 6420f * t) +
                             .6f * Mathf.Sin(2f * Mathf.PI * 6890f * t);
                ring *= Mathf.Clamp01(t / .06f) * Mathf.Exp(-1.35f * t) * .035f;
                // O corpo do sino: um baque grave.
                float thump = Mathf.Sin(2f * Mathf.PI * 54f * t) * Mathf.Exp(-5.5f * t) * .5f;
                // Um sopro de pressão que some devagar.
                float pressure = Mathf.Sin(2f * Mathf.PI * 31f * t) *
                                 Mathf.Clamp01(t / .2f) * Mathf.Exp(-2.2f * t) * .16f;
                data[i] = (ring + thump + pressure) * .8f;
            }
            var created = AudioClip.Create("Sino da escola — deslocamento", samples, 1, Rate, false);
            created.SetData(data, 0);
            return created;
        }

        // 2D: o zumbido é dentro da cabeça, não uma fonte no corredor.
        public static void Play(Vector3 position)
        {
            var go = new GameObject("Sino / zumbido");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = Clip;
            source.spatialBlend = 0f;
            source.volume = .6f;
            source.Play();
            Object.Destroy(go, Clip.length + 1f);
        }
    }
}
