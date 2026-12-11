using UnityEngine;
using UnityEngine.InputSystem;

namespace Ermo
{
    // One global pause menu for every phase: the phase name, "Esc continuar"
    // and an Opções button in the lower-left corner. Options only expose the
    // graphics presets. The menu is drawn on the player rig, so it survives
    // the additive Balneário transition when the rural scene is unloaded.
    public sealed class PauseMenu : MonoBehaviour
    {
        private FirstPersonWalker walker;
        private string phaseFallback;
        private bool optionsOpen;
        private GUIStyle title, text, button, small, option, optionSelected;

        public static PauseMenu Attach(GameObject host, FirstPersonWalker player, string phase = null)
        {
            if (host == null || player == null) return null;
            var menu = host.GetComponent<PauseMenu>();
            if (menu == null) menu = host.AddComponent<PauseMenu>();
            menu.walker = player;
            menu.phaseFallback = phase;
            return menu;
        }

        private void Awake()
        {
            if (walker == null) walker = GetComponentInParent<FirstPersonWalker>();
        }

        private void Update()
        {
            if (walker == null) walker = GetComponentInParent<FirstPersonWalker>();
            if (walker == null || Keyboard.current == null) return;
            var keyboard = Keyboard.current;
            if (!keyboard.escapeKey.wasPressedThisFrame && !keyboard.f1Key.wasPressedThisFrame) return;

            if (optionsOpen) { optionsOpen = false; return; }
            walker.MenuOpen = !walker.MenuOpen;
            FirstPersonWalker.LockCursor(!walker.MenuOpen);
            if (!walker.MenuOpen) optionsOpen = false;
        }

        private string CurrentPhase()
        {
            var passage = GetComponentInParent<WaterPassage>();
            if (passage != null && passage.InWaterWorld) return "B A L N E Á R I O";
            if (AtacarejoWorld.Instance != null) return "A T A C A R E J O";
            return string.IsNullOrEmpty(phaseFallback) ? "S Í T I O S" : phaseFallback;
        }

        private void OnGUI()
        {
            if (walker == null || (!walker.MenuOpen && !optionsOpen)) return;
            EnsureStyles();
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;

            GUI.color = new Color(0f, 0f, 0f, .62f);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(0, height * .36f, width, 40), CurrentPhase(), title);
            GUI.Label(new Rect(0, height * .36f + 46, width, 24), "Esc  continuar", text);

            if (!optionsOpen)
            {
                if (GUI.Button(new Rect(24, height - 64, 170, 44), "Opções", button)) optionsOpen = true;
            }
            else DrawOptions(width, height);

            GUI.matrix = Matrix4x4.identity;
        }

        private void DrawOptions(float width, float height)
        {
            float panelWidth = Mathf.Min(580f, width - 48f);
            float panelHeight = 356f;
            var panel = new Rect((width - panelWidth) * .5f, (height - panelHeight) * .5f, panelWidth, panelHeight);
            GUI.color = new Color(.035f, .042f, .04f, .96f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(panel.x, panel.y + 16, panel.width, 32), "OPÇÕES", title);
            GUI.Label(new Rect(panel.x, panel.y + 52, panel.width, 20), "GRÁFICOS", small);

            float y = panel.y + 84;
            DrawPresetRow(new Rect(panel.x + 24, y, panel.width - 48, 40), GraphicsPreset.Baixo); y += 70;
            DrawPresetRow(new Rect(panel.x + 24, y, panel.width - 48, 40), GraphicsPreset.Medio); y += 70;
            DrawPresetRow(new Rect(panel.x + 24, y, panel.width - 48, 40), GraphicsPreset.Ermos);

            if (GUI.Button(new Rect(panel.x + 24, panel.y + panelHeight - 58, panel.width - 48, 40), "Voltar", button))
                optionsOpen = false;
        }

        private void DrawPresetRow(Rect rect, GraphicsPreset preset)
        {
            bool selected = GraphicsPresets.Current == preset;
            var style = selected ? optionSelected : option;
            if (GUI.Button(rect, (selected ? "●  " : "○  ") + GraphicsPresets.Label(preset), style))
                GraphicsPresets.Set(preset);
            GUI.Label(new Rect(rect.x + 10, rect.yMax + 1, rect.width - 20, 20),
                GraphicsPresets.Description(preset), small);
        }

        private void EnsureStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
            };
            text = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
            small.normal.textColor = new Color(.72f, .75f, .72f, .92f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            option = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 0, 0) };
            optionSelected = new GUIStyle(option);
            optionSelected.fontStyle = FontStyle.Bold;
        }
    }
}
