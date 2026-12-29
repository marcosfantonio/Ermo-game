using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Ermo
{
    // The front screen: an old camera menu in a 4:3 frame. The top tabs pick
    // the page (camera = new game, play = load, gear = options); the MENU
    // corner at the bottom right is "Sair". "Novo jogo" starts the prologue at
    // the station with a fresh random seed; "Carregar" resumes the last saved
    // phase with the same seed. Options only changes the graphics preset and
    // the audio levels, which are persisted in PlayerPrefs.
    public sealed class MainMenu : MonoBehaviour
    {
        private enum Page { NewGame, Load, Options, Credits }

        private struct CreditEntry
        {
            public string name, role;
            public string[] bullets;

            public CreditEntry(string name, string role, params string[] bullets)
            {
                this.name = name;
                this.role = role;
                this.bullets = bullets;
            }
        }

        private static readonly CreditEntry[] Credits =
        {
            new CreditEntry("Marcos Farias",
                "Lead Game Designer | Level Designer | Gameplay & Technical Development",
                "Direção de design e identidade visual do jogo.",
                "Game design e level design.",
                "Desenvolvimento da fase do sítio e do balneário (modelagem, programação e sonorização).",
                "Desenvolvimento da versão final do prólogo.",
                "Criação e implementação das transições entre fases.",
                "Correção de bugs e refinamento geral do jogo.",
                "Otimização de desempenho e aprimoramento técnico dos sistemas."),
            new CreditEntry("Samuel Junior",
                "Game Designer | Level Designer | Gameplay Programmer | QA Tester",
                "Level design e desenvolvimento de gameplay.",
                "Correção de bugs e refinamento geral do jogo.",
                "Desenvolvimento da fase da escola (modelagem e programação).",
                "Desenvolvimento da segunda versão da fase do atacarejo.",
                "Desenvolvimento da primeira versão do prólogo (animações e programação).",
                "Otimização de modelos do jogo."),
            new CreditEntry("Kesley Willie",
                "3D Artist | Level Designer",
                "Desenvolvimento do protótipo e da primeira versão da fase do atacarejo (modelagem e programação)."),
            new CreditEntry("José Wagner",
                "QA Tester | Beta Tester",
                "Testes de qualidade (QA) e identificação de bugs.",
                "Testes beta e avaliação de funcionalidades.",
                "Desenvolvimento de uma proposta de fase ambientada em um shopping (não integrada à versão final)."),
            new CreditEntry("Paulo Henrique",
                "3D Artist | Level Designer",
                "Modelagem do asset do banheiro da rodoviária.",
                "Desenvolvimento de uma proposta de fase ambientada em uma rodoviária (não integrada à versão final)."),
            new CreditEntry("Isaque Roque",
                "3D Artist | Level Designer",
                "Modelagem do asset da rodoviária infinita.",
                "Desenvolvimento de uma proposta de fase ambientada em uma rodoviária (não integrada à versão final).")
        };

        private const float MenuMusicVolume = .22f;
        private Page page = Page.NewGame;
        private bool starting;
        private AudioSource music;
        private readonly bool[] tabs = new bool[6];
        private float creditsScroll;
        private int creditsScrollFrame = -1;
        private GUIStyle creditName, creditRole, creditBody, creditFooter;

        private void Awake()
        {
            Time.timeScale = 1f;
            GraphicsPresets.Load();
        }

        private void Start()
        {
            FirstPersonWalker.LockCursor(false);

            var clip = Resources.Load<AudioClip>("Ermo/Audio/main_menu");
            if (clip != null)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.clip = clip;
                music.loop = true;
                music.playOnAwake = false;
                music.spatialBlend = 0f;
                music.volume = MenuMusicVolume;
                music.Play();
            }
        }

        private void OnGUI()
        {
            MenuSkin.Begin(1f);
            MenuSkin.Frame();

            tabs[0] = !starting;
            tabs[1] = !starting && GameSession.HasSave;
            tabs[2] = !starting;
            tabs[3] = tabs[4] = tabs[5] = false;

            int tab = MenuSkin.Tabs(TabIndex(page), tabs);
            if (tab >= 0)
            {
                page = tab == 0 ? Page.NewGame : tab == 1 ? Page.Load : Page.Options;
                creditsScroll = 0f;
                MenuSkin.ResetFocus();
            }

            if (page == Page.Load && MenuSkin.BackPressed)
            {
                page = Page.NewGame;
                MenuSkin.ResetFocus();
            }

            if (page == Page.NewGame) DrawNewGame();
            else if (page == Page.Load) DrawLoad();
            else if (page == Page.Options)
            {
                if (DrawSettings())
                {
                    page = Page.NewGame;
                    MenuSkin.ResetFocus();
                }
            }
            else if (DrawCredits())
            {
                page = Page.NewGame;
                MenuSkin.ResetFocus();
            }

            if (GameSession.ShowThanks) MenuSkin.Notice("Obrigado por jogar");
            if (MenuSkin.BottomBar(!starting)) Quit();
            if (page != Page.Credits && MenuSkin.CreditsButton(!starting))
            {
                page = Page.Credits;
                creditsScroll = 0f;
                MenuSkin.ResetFocus();
            }
            if (page == Page.Credits) MenuSkin.Credit();
            else MenuSkin.Credit(712f);
            MenuSkin.Status();

            MenuSkin.End();
        }

        private static int TabIndex(Page value)
        {
            if (value == Page.Load) return 1;
            if (value == Page.Options) return 2;
            return value == Page.Credits ? 5 : 0;
        }

        private void DrawNewGame()
        {
            MenuSkin.Title("Novo jogo");
            MenuSkin.Pager(1);

            if (MenuSkin.Nav(new Rect(56f, 124f, 888f, 56f), "Iniciar", !starting,
                    "Nova viagem", MenuSkin.Glyph.Camera))
            {
                GameSession.StartNewGame();
                StartGame(GameSession.RequestedPhase ?? PhaseDestination.PrologoScene);
            }
        }

        private void DrawLoad()
        {
            MenuSkin.Title("Carregar");
            MenuSkin.Pager(2);

            if (MenuSkin.Nav(new Rect(56f, 124f, 888f, 56f), "Retomar",
                    !starting && GameSession.HasSave, "Última viagem", MenuSkin.Glyph.Play))
            {
                string phase = GameSession.LoadGame();
                StartGame(phase);
            }
        }

        private bool DrawSettings()
        {
            MenuSkin.Title("Opções");
            MenuSkin.Pager(3);
            return MenuSkin.OptionsRows(false);
        }

        private bool DrawCredits()
        {
            if (MenuSkin.BackPressed)
            {
                creditsScroll = 0f;
                return true;
            }

            MenuSkin.Title("Créditos");
            MenuSkin.Pager(4);
            EnsureCreditStyles();

            const float x = 56f, width = 888f, viewY = 108f, viewHeight = 500f;
            const float contentPadding = 20f;
            var view = new Rect(x, viewY, width, viewHeight);
            float contentWidth = width - contentPadding;
            float contentHeight = MeasureCredits(contentWidth);
            float maxScroll = Mathf.Max(0f, contentHeight - viewHeight);

            if (Event.current != null && Event.current.type == EventType.KeyDown)
            {
                float step = viewHeight * .82f;
                if (Event.current.keyCode == KeyCode.PageDown)
                {
                    creditsScroll += step;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.PageUp)
                {
                    creditsScroll -= step;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.Home)
                {
                    creditsScroll = 0f;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.End)
                {
                    creditsScroll = maxScroll;
                    Event.current.Use();
                }
            }
            if (creditsScrollFrame != Time.frameCount)
            {
                creditsScrollFrame = Time.frameCount;
                float direction = (GameInput.MenuDownHeld() ? 1f : 0f) - (GameInput.MenuUpHeld() ? 1f : 0f);
                creditsScroll += direction * viewHeight * 1.6f * Time.unscaledDeltaTime;
            }
            creditsScroll = Mathf.Clamp(creditsScroll, 0f, maxScroll);

            MenuSkin.Fill(view, new Color(0f, 0f, 0f, .16f));
            MenuSkin.Border(view, new Color(.78f, .88f, .97f, .18f), 1f);

            Vector2 scroll = GUI.BeginScrollView(view, new Vector2(0f, creditsScroll),
                new Rect(0f, 0f, contentWidth, contentHeight), false, false,
                GUIStyle.none, GUIStyle.none);
            creditsScroll = scroll.y;

            float y = 10f;
            for (int i = 0; i < Credits.Length; i++)
            {
                if (i > 0) y += 14f;
                GUI.Label(new Rect(0f, y, contentWidth, 28f), Credits[i].name, creditName);
                y += 28f;
                GUI.Label(new Rect(0f, y, contentWidth, 20f), Credits[i].role, creditRole);
                y += 20f + 6f;

                for (int b = 0; b < Credits[i].bullets.Length; b++)
                {
                    string text = "•  " + Credits[i].bullets[b];
                    float height = Mathf.Ceil(creditBody.CalcHeight(new GUIContent(text), contentWidth - 10f));
                    GUI.Label(new Rect(10f, y, contentWidth - 10f, height), text, creditBody);
                    y += height + 3f;
                }
            }

            y += 16f;
            GUI.Label(new Rect(0f, y, contentWidth, 24f), "Made with love <3", creditFooter);
            GUI.EndScrollView();
            creditsScroll = Mathf.Clamp(creditsScroll, 0f, maxScroll);

            if (maxScroll > .5f)
            {
                var track = new Rect(view.xMax - 10f, view.y + 8f, 4f, view.height - 16f);
                MenuSkin.Fill(track, new Color(1f, 1f, 1f, .08f));
                float thumbHeight = Mathf.Max(28f, track.height * (viewHeight / contentHeight));
                float thumbY = track.y + (track.height - thumbHeight) * (creditsScroll / maxScroll);
                MenuSkin.Fill(new Rect(track.x, thumbY, track.width, thumbHeight),
                    new Color(1f, .80f, .27f, .85f));
            }

            bool back = MenuSkin.Nav(new Rect(56f, 616f, 888f, 48f), "Voltar", true, GameInput.BackPrompt,
                MenuSkin.Glyph.Back);
            if (back) creditsScroll = 0f;
            return back;
        }

        private float MeasureCredits(float width)
        {
            float y = 10f;
            for (int i = 0; i < Credits.Length; i++)
            {
                if (i > 0) y += 14f;
                y += 28f + 20f + 6f;
                for (int b = 0; b < Credits[i].bullets.Length; b++)
                {
                    string text = "•  " + Credits[i].bullets[b];
                    y += Mathf.Ceil(creditBody.CalcHeight(new GUIContent(text), width - 10f)) + 3f;
                }
            }
            return y + 16f + 24f + 12f;
        }

        private void EnsureCreditStyles()
        {
            if (creditName != null) return;

            creditName = CreditLabel(20, MenuSkin.Ink, TextAnchor.MiddleLeft);
            creditName.fontStyle = FontStyle.Bold;

            creditRole = CreditLabel(13, new Color(.58f, .76f, .92f, 1f), TextAnchor.MiddleLeft);
            creditRole.fontStyle = FontStyle.Bold;

            creditBody = CreditLabel(14, new Color(MenuSkin.Ink.r, MenuSkin.Ink.g, MenuSkin.Ink.b, .90f),
                TextAnchor.UpperLeft);
            creditBody.wordWrap = true;
            creditBody.padding = new RectOffset(0, 0, 0, 0);

            creditFooter = CreditLabel(15, new Color(1f, .80f, .27f, 1f), TextAnchor.MiddleCenter);
            creditFooter.fontStyle = FontStyle.Italic;
        }

        private static GUIStyle CreditLabel(int size, Color color, TextAnchor anchor)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = anchor,
                fontStyle = FontStyle.Normal,
                wordWrap = false,
                richText = false
            };
            style.normal.textColor = color;
            return style;
        }

        private void StartGame(string scenePath)
        {
            if (starting) return;
            starting = true;
            PhaseTransition.Go(new PhaseDestination
            {
                scenePath = scenePath,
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
    }
}
