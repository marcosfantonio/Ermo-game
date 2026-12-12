using UnityEngine;

namespace Ermo
{
    // Luz fria da porta da sala bagunçada. Pisca enquanto a sala existe para
    // o jogador achar o vão sem HUD; depois da entrada volta ao tom normal.
    public sealed class SchoolDoorGlow : MonoBehaviour
    {
        Light lamp;
        float baseIntensity;
        Color baseColor;

        public void Begin(Light light)
        {
            lamp = light;
            baseIntensity = light.intensity;
            baseColor = light.color;
        }

        void Update()
        {
            if (lamp == null) return;
            bool active = SchoolWorld.Instance != null && SchoolWorld.Instance.SpecialActive;
            if (!active)
            {
                lamp.color = baseColor;
                lamp.intensity = .25f;
                return;
            }
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 6.1f);
            lamp.color = Color.Lerp(new Color(.48f, .84f, 1f), Color.white, .2f + .35f * pulse);
            lamp.intensity = baseIntensity * (.45f + .95f * pulse);
        }
    }
}
