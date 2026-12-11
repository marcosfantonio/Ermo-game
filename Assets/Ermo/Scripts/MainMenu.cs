using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Ermo
{
    // The front screen: a black screen with the blocky ERMO logo and the
    // four choices. "Novo jogo" starts the Sítios with a fresh run;
    // "Carregar" resumes the last remembered seed. Options only changes the
    // graphics preset, which is persisted in PlayerPrefs.
    public sealed class MainMenu : MonoBehaviour
    {
        private enum Page { Root, Options }

        private Page page = Page.Root;
        private Texture2D logo;
        private bool starting;
        private GUIStyle title, subtitle, button, small, option, optionSelected;

        private void Awake()
        {
            Time.timeScale = 1f;
            GraphicsPresets.Load();
        }

        private void Start()
        {
            FirstPersonWalker.LockCursor(false);
            logo = PixelLetters.BuildTexture("ERMO", new Color(.93f, .96f, .82f, 1f),
                new Color(0f, 0f, 0f, 0f), 18, 2);
        }

        private void OnDestroy()
        {
            if (logo != null) Destroy(logo);
        }

        private void OnGUI()
        {
            EnsureStyles();
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Screen.width / scale, height = Screen.height / scale;

            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            DrawLogo(width, height);

            if (page == Page.Root) DrawRoot(width, height);
            else DrawOptions(width, height);

            GUI.matrix = Matrix4x4.identity;
        }

        private void DrawLogo(float width, float height)
        {
            if (logo == null) return;
            float logoWidth = Mathf.Min(width * .5f, 470f);
            float logoHeight = logoWidth * logo.height / Mathf.Max(1f, logo.width);
            var rect = new Rect((width - logoWidth) * .5f, height * .2f, logoWidth, logoHeight);
            GUI.color = new Color(1f, 1f, 1f, .97f);
            GUI.DrawTexture(rect, logo, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            GUI.Label(new Rect(0, rect.yMax + 18, width, 26),
                "Há lugares dos quais nunca saímos.", subtitle);
        }

        private void DrawRoot(float width, float height)
        {
            float buttonWidth = Mathf.Min(300f, width - 48f);
            float buttonHeight = 44f, gap = 12f;
            float y = height * .53f;
            float x = (width - buttonWidth) * .5f;

            GUI.enabled = !starting;
            if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), "Novo jogo", button))
            {
                GameSession.StartNewGame();
                StartGame();
            }
            y += buttonHeight + gap;

            GUI.enabled = !starting && GameSession.HasSave;
            if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), "Carregar", button))
            {
                GameSession.LoadGame();
                StartGame();
            }
            y += buttonHeight + gap;

            GUI.enabled = !starting;
            if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), "Opções", button))
                page = Page.Options;
            y += buttonHeight + gap;

            if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), "Sair", button))
                Quit();
            GUI.enabled = true;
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
                page = Page.Root;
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

        private void StartGame()
        {
            if (starting) return;
            starting = true;
            PhaseTransition.Go(new PhaseDestination
            {
                scenePath = PhaseDestination.SitioScene,
                useSceneSpawn = true
            }, Color.black);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void EnsureStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
            };
            subtitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13, alignment = TextAnchor.MiddleCenter
            };
            subtitle.normal.textColor = new Color(.72f, .75f, .72f, .9f);
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
            small.normal.textColor = new Color(.72f, .75f, .72f, .92f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
            option = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 0, 0) };
            optionSelected = new GUIStyle(option);
            optionSelected.fontStyle = FontStyle.Bold;
        }
    }
}
