using UnityEngine;

namespace Ermo
{
    // Música do laboratório de jogos: toca em loop dentro da sala, abafada
    // (passa-baixa) e baixa enquanto a porta está fechada; abrindo a porta
    // fica limpa e mais alta dentro da sala. Ao fechar ou se afastar, volta
    // a ficar baixa e abafada.
    public sealed class SchoolMarlonMusic : MonoBehaviour
    {
        const string ClipResource = "Ermo/Audio/easteregg";
        const float StartSeconds = 45f;
        static readonly Vector3 CenterLocal = new Vector3(4f, 1.4f, -2f);
        AudioSource source;
        AudioLowPassFilter filter;
        SchoolDoor door;
        float volume, cutoff = 420f;

        public void Initialize()
        {
            var clip = Resources.Load<AudioClip>(ClipResource);
            if (clip == null)
            {
                Debug.LogWarning("Escola: música do laboratório ausente em Resources/Ermo/Audio/easteregg.");
                return;
            }
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.dopplerLevel = 0f;
            filter = gameObject.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = cutoff;
            filter.lowpassResonanceQ = .8f;
            if (clip.length > StartSeconds + .1f) source.time = StartSeconds;
            source.Play();
        }

        SchoolDoor FindDoor()
        {
            SchoolDoor best = null;
            float bestDistance = 36f;
            for (int i = 0; i < SchoolDoor.All.Count; i++)
            {
                var candidate = SchoolDoor.All[i];
                if (candidate == null) continue;
                float d = (candidate.LeafCenter - transform.position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = candidate; }
            }
            return best;
        }

        void Update()
        {
            if (source == null || filter == null) return;
            var world = SchoolWorld.Instance;
            if (world == null || world.Player == null)
            {
                source.volume = 0f;
                return;
            }
            if (door == null) door = FindDoor();

            Vector3 player = world.Player.position;
            Vector3 local = transform.InverseTransformPoint(player);
            bool inside = local.x > .45f && local.x < 7.75f &&
                          local.z > -5.75f && local.z < 1.75f &&
                          local.y > -.6f && local.y < 3.3f;
            float distance = Vector3.Distance(player, transform.TransformPoint(CenterLocal));
            float open = door != null ? Mathf.Clamp01(door.OpeningFraction) : 0f;
            float near = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(1f - Mathf.InverseLerp(2.5f, 30f, distance)));

            float targetVolume;
            float clarity;
            if (inside)
            {
                targetVolume = Mathf.Lerp(.20f, .92f, open);
                clarity = Mathf.Lerp(.18f, 1f, open);
            }
            else
            {
                targetVolume = Mathf.Lerp(.12f, .58f, open) * near;
                clarity = Mathf.Lerp(.08f, .90f, open) * near;
            }
            clarity = Mathf.Clamp01(clarity);
            float targetCutoff = 420f * Mathf.Pow(18000f / 420f, clarity);
            float t = 1f - Mathf.Exp(-6f * Time.deltaTime);
            volume = Mathf.Lerp(volume, targetVolume, t);
            cutoff = Mathf.Lerp(cutoff, targetCutoff, t);
            source.volume = volume;
            filter.cutoffFrequency = cutoff;
        }
    }
}
