using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Ermo
{
    // The front screen: an old camera menu in a 4:3 frame. The top tabs pick
    // the page (camera = new game, play = load, gear = options); the MENU
    // corner at the bottom right is "Sair". "Novo jogo" starts the prologue at
    // the station with a fresh run; "Carregar" resumes the last remembered seed
    // directly in the Sítios. Options only changes the graphics preset and the
    // audio levels, which are persisted in PlayerPrefs.
    public sealed class MainMenu : MonoBehaviour
    {
        private enum Page { NewGame, Load, Options }

        private const float MenuMusicVolume = .22f;
        private Page page = Page.NewGame;
        private bool starting;
        private AudioSource music;
        private readonly bool[] tabs = new bool[6];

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
                MenuSkin.ResetFocus();
            }

            if (page == Page.Load && Event.current != null &&
                Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                page = Page.NewGame;
                MenuSkin.ResetFocus();
                Event.current.Use();
            }

            if (page == Page.NewGame) DrawNewGame();
            else if (page == Page.Load) DrawLoad();
            else if (DrawSettings())
            {
                page = Page.NewGame;
                MenuSkin.ResetFocus();
            }

            if (GameSession.ShowThanks) MenuSkin.Notice("Obrigado por jogar");
            if (MenuSkin.BottomBar(!starting)) Quit();
            MenuSkin.Credit();
            MenuSkin.Status();

            MenuSkin.End();
        }

        private static int TabIndex(Page value)
        {
            if (value == Page.Load) return 1;
            return value == Page.Options ? 2 : 0;
        }

        private void DrawNewGame()
        {
            MenuSkin.Title("Novo jogo");
            MenuSkin.Pager(1);

            if (MenuSkin.Nav(new Rect(56f, 124f, 888f, 56f), "Iniciar", !starting,
                    "Nova viagem", MenuSkin.Glyph.Camera))
            {
                GameSession.StartNewGame();
                StartGame(PhaseDestination.PrologoScene);
            }
        }

        private void DrawLoad()
        {
            MenuSkin.Title("Carregar");
            MenuSkin.Pager(2);

            if (MenuSkin.Nav(new Rect(56f, 124f, 888f, 56f), "Retomar",
                    !starting && GameSession.HasSave, "Última viagem", MenuSkin.Glyph.Play))
            {
                GameSession.LoadGame();
                StartGame(PhaseDestination.SitioScene);
            }
        }

        private bool DrawSettings()
        {
            MenuSkin.Title("Opções");
            MenuSkin.Pager(3);
            return MenuSkin.OptionsRows(false);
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
