using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // A school fixture: a weak, greenish fluorescent that breathes and very
    // rarely drops out. Deterministic per tile, so the same corridor always
    // flickers the same way.
    public sealed class SchoolLamp : MonoBehaviour
    {
        const float MinIntensity = .05f;

        static readonly List<SchoolLamp> lamps = new List<SchoolLamp>();
        public static IReadOnlyList<SchoolLamp> All => lamps;

        Light lamp;
        float baseIntensity;
        Color baseColor;
        float phase;
        float dropLength;
        float dropPeriod;
        float nextDrop;
        float dropUntil;

        public float CurrentLevel => lamp != null ? Mathf.Clamp01(lamp.intensity / Mathf.Max(.0001f, baseIntensity)) : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lamps.Clear();

        void OnEnable() => lamps.Add(this);
        void OnDisable() => lamps.Remove(this);

        public void Begin(Light light, uint hash)
        {
            lamp = light;
            baseIntensity = light.intensity;
            baseColor = light.color;
            phase = (hash % 628u) * .01f;
            dropLength = .05f + hash % 8u * .012f;
            dropPeriod = 9f + (hash >> 8) % 400u * .1f;
            nextDrop = Time.time + dropPeriod * .7f;
        }

        void Update()
        {
            if (lamp == null) return;
            float guide = SchoolGuide.Influence(transform.position, out float wave);
            if (guide > .01f)
            {
                // Pisca em degraus, não como um seno suave. A fase vem do
                // hash da lâmpada, então o corredor inteiro não apaga junto.
                float level = Mathf.Clamp01(guide * 1.35f);
                float t = Time.time * (4.5f + 13f * level) + phase;
                float signal = Mathf.Sin(t) * .60f +
                               Mathf.Sin(t * 2.17f + phase * .7f) * .30f +
                               (wave - .5f) * .35f;
                float lit = signal > .10f ? 1f : 0f;
                float flicker = Mathf.Lerp(.04f, 1.25f, lit);
                float blend = Mathf.Clamp01(level * 1.6f);
                float flickerBreath = .93f + .07f * Mathf.Sin(Time.time * 2.1f + phase);
                lamp.color = Color.Lerp(baseColor, new Color(.60f, .88f, 1f), blend * .8f);
                lamp.intensity = baseIntensity * Mathf.Lerp(flickerBreath, flicker, blend);
                return;
            }

            lamp.color = baseColor;
            float now = Time.time;
            if (now >= nextDrop)
            {
                dropUntil = now + dropLength;
                nextDrop = now + dropPeriod;
            }
            if (now < dropUntil)
            {
                lamp.intensity = MinIntensity;
                return;
            }
            float breath = .93f + .07f * Mathf.Sin(now * 2.1f + phase);
            lamp.intensity = baseIntensity * breath;
        }
    }
}
