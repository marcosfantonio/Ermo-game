using UnityEngine;

namespace Ermo
{
    // iluminação de festa do laboratório: luzes coloridas e lâmpadas que
    // pulsam no ritmo detectado em SchoolMarlonBeat.
    public sealed class SchoolMarlonPartyLights : MonoBehaviour
    {
        SchoolMarlonBeat beat;
        Light[] lights;
        Material[] bulbs;
        Color[] colors;
        Light roomLight;
        float roomBaseIntensity;
        float pulse;

        public void Initialize(SchoolMarlonBeat beatSource, Light[] lightArray,
                               Material[] bulbMaterials, Color[] colorArray, Light roomFluorescent)
        {
            beat = beatSource;
            lights = lightArray;
            bulbs = bulbMaterials;
            colors = colorArray;
            roomLight = roomFluorescent;
            roomBaseIntensity = roomLight != null ? roomLight.intensity : 0f;
        }

        void Update()
        {
            if (lights == null) return;
            float target = beat != null ? beat.Pulse : 0f;
            pulse = Mathf.Lerp(pulse, target, 1f - Mathf.Exp(-24f * Time.deltaTime));
            float energy = beat != null ? Mathf.Clamp01(beat.Energy) : 0f;
            float time = Time.time;
            for (int i = 0; i < lights.Length; i++)
            {
                var light = lights[i];
                if (light == null) continue;
                float chase = .5f + .5f * Mathf.Sin(time * 7.4f + i * 1.9f);
                light.intensity = .32f + chase * .18f + pulse * 4.4f + energy * 1.5f;
                Color c = Color.Lerp(colors[i], Color.Lerp(colors[i], Color.white, .30f),
                                     Mathf.Clamp01(pulse));
                light.color = c;
                if (bulbs != null && i < bulbs.Length && bulbs[i] != null)
                {
                    float k = .45f + pulse * 1.75f + chase * .25f;
                    Color bc = new Color(c.r * k, c.g * k, c.b * k, 1f);
                    if (bulbs[i].HasProperty("_BaseColor")) bulbs[i].SetColor("_BaseColor", bc);
                    if (bulbs[i].HasProperty("_Color")) bulbs[i].SetColor("_Color", bc);
                }
            }
            if (roomLight != null)
                roomLight.intensity = roomBaseIntensity * Mathf.Lerp(.60f, .82f, Mathf.Clamp01(pulse));
        }
    }
}
