using UnityEngine;

namespace Ermo
{
    // The earbuds put on inside the bus are still in the player's ears when
    // the Sítios wake-up starts. This small residue keeps the low-pass on the
    // new listener and offers one quiet prompt to take them out; doing so lets
    // the rural sound open up again.
    public sealed class PrologoResidue : MonoBehaviour
    {
        private FirstPersonWalker walker;
        private PrologoFall fall;
        private AudioLowPassFilter filter;
        private float startedAt;
        private float removal;
        private bool removed;
        private GUIStyle style;

        public void Initialize(FirstPersonWalker player, WorldSettings settings)
        {
            walker = player;
            fall = GetComponent<PrologoFall>();
            startedAt = Time.unscaledTime;
            if (walker == null || walker.View == null) return;
            filter = walker.View.gameObject.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 560f;
            filter.lowpassResonanceQ = 1f;
        }

        private void Update()
        {
            if (walker == null) return;
            // Assim que o zumbido da surdez acaba, a audição volta sozinha.
            if (!removed && fall != null && fall.DeafeningFinished)
            {
                removed = true;
                removal = 0f;
            }
            // Wait for the scripted wake-up to hand control over before the
            // removal prompt and its countdown start.
            if (walker.InputLocked && !removed)
            {
                startedAt = Time.unscaledTime;
                return;
            }
            if (!removed)
            {
                if (Time.unscaledTime - startedAt > 11f)
                {
                    removed = true;
                    removal = 0f;
                    return;
                }
                if (Time.unscaledTime - startedAt < 2.5f || walker.MenuOpen) return;
                if (GameInput.InteractPressed())
                {
                    removed = true;
                    removal = 0f;
                }
                return;
            }

            if (filter == null) return;
            removal = Mathf.MoveTowards(removal, 1f, Time.deltaTime / 1.1f);
            filter.cutoffFrequency = Mathf.Lerp(560f, 22000f, removal);
            if (removal >= 1f) filter.enabled = false;
        }

        private void OnGUI()
        {
            if (walker == null || removed || walker.MenuOpen) return;
            if (Time.unscaledTime - startedAt < 2.5f) return;
            if (style == null)
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold
                };
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            float alpha = .62f * Mathf.Clamp01((Time.unscaledTime - startedAt - 2.5f) / 1.4f);
            GUI.color = new Color(.90f, .90f, .80f, alpha);
            GUI.Label(new Rect(28f, height - 52f, 320f, 22f),
                GameInput.InteractPrompt + "   tirar os fones", style);
            GUI.color = Color.white;
        }

        private void OnDestroy()
        {
            if (filter != null) filter.enabled = false;
        }
    }
}
