using UnityEngine;

namespace Ermo
{
    // The first moments in the Sítios: five centered prompts that fade out, one
    // at a time, once the player performs the action each one asks for.
    public sealed class SitiosTutorialHints : MonoBehaviour
    {
        private const int HintCount = 5;
        private const float StartDelay = 3f;
        private const float AppearSeconds = .8f;
        private const float FadeSeconds = 2.2f;
        private const float GapSeconds = 1.4f;

        private FirstPersonWalker walker;
        private PrologoFall fall;
        private GUIStyle style;
        private float readyAt = -1f;
        private float nextAt;
        private float showAt;
        private float fade;
        private float walked;
        private Vector3 lastPosition;
        private bool started;
        private bool hintsHidden;
        private bool triggered;
        private int index;

        public void Initialize(FirstPersonWalker player)
        {
            walker = player;
            if (walker != null)
            {
                lastPosition = walker.transform.position;
                fall = walker.GetComponent<PrologoFall>();
            }
        }

        private void Update()
        {
            if (walker == null) return;
            if (!started)
            {
                lastPosition = walker.transform.position;
                if (walker.WakingUp || walker.TraversalActive || walker.MenuOpen ||
                    (fall != null && !fall.Finished))
                {
                    readyAt = -1f;
                    return;
                }
                if (readyAt < 0f) readyAt = Time.unscaledTime + StartDelay;
                if (Time.unscaledTime < readyAt) return;
                started = true;
                index = 0;
                fade = 1f;
                walked = 0f;
                triggered = false;
                nextAt = Time.unscaledTime;
                showAt = Time.unscaledTime;
                return;
            }
            if (index >= HintCount || walker.MenuOpen) return;
            if (GameInput.InfoPressed()) hintsHidden = !hintsHidden;

            Vector3 position = walker.transform.position;
            Vector3 step = position - lastPosition;
            lastPosition = position;
            step.y = 0f;
            if (Time.unscaledTime < nextAt) return;
            if (step.sqrMagnitude < 4f) walked += step.magnitude;

            if (!triggered)
            {
                switch (index)
                {
                    case 0:
                        if (walker.LookDeltaDegrees.sqrMagnitude > .0001f) triggered = true;
                        break;
                    case 1:
                        if (walked > .35f) triggered = true;
                        break;
                    case 2:
                        if (walker.IsCrouching) triggered = true;
                        break;
                    case 3:
                        if (GameInput.InteractPressed()) triggered = true;
                        break;
                    case 4:
                        if (walker.IsRunning) triggered = true;
                        break;
                }
            }

            if (!triggered || Time.unscaledTime < nextAt) return;
            fade -= Time.unscaledDeltaTime / FadeSeconds;
            if (fade > 0f) return;
            index++;
            fade = 1f;
            walked = 0f;
            triggered = false;
            nextAt = Time.unscaledTime + GapSeconds;
            showAt = nextAt;
        }

        private static string HintText(int index)
        {
            switch (index)
            {
                case 0: return $"Mova a câmera com {GameInput.LookPrompt}";
                case 1: return $"Mova-se com {GameInput.MovePrompt}";
                case 2: return $"Agache com {GameInput.CrouchPrompt}";
                case 3: return $"Interaja com {GameInput.InteractPrompt}";
                default: return $"Corra com {GameInput.RunPrompt}";
            }
        }

        private void OnGUI()
        {
            if (!started || hintsHidden || walker == null || walker.MenuOpen ||
                index >= HintCount || Time.unscaledTime < nextAt) return;
            if (fade <= 0f) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
            }

            float alpha = fade * Mathf.Clamp01((Time.unscaledTime - showAt) / AppearSeconds);
            if (alpha <= 0f) return;
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;
            float boxWidth = Mathf.Min(560f, width - 40f);
            var box = new Rect((width - boxWidth) * .5f, height * .5f - 24f, boxWidth, 48f);
            GUI.color = new Color(.95f, .93f, .82f, alpha);
            GUI.Label(box, HintText(index), style);
            GUI.color = Color.white;
            GUI.matrix = previous;
        }
    }
}
