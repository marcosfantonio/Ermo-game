using UnityEngine;
using UnityEngine.InputSystem;

namespace Ermo
{
    // A camera-style pause screen over the live image. Esc/F1 still toggle
    // it; the menu shares MenuSkin's 4:3 frame and survives the additive
    // Balneário transition because it lives on the player rig.
    public sealed class PauseMenu : MonoBehaviour
    {
        private FirstPersonWalker walker;
        private bool optionsOpen;
        private bool leaving;
        private readonly bool[] tabs = new bool[6];

        // Scripted moments (the opening film, the platform walk) own Esc, so
        // the pause screen stays closed until they hand control back.
        public bool Blocked { get; set; }

        public static PauseMenu Attach(GameObject host, FirstPersonWalker player, string phase = null)
        {
            if (host == null || player == null) return null;
            var menu = host.GetComponent<PauseMenu>();
            if (menu == null) menu = host.AddComponent<PauseMenu>();
            menu.walker = player;
            return menu;
        }

        private void Awake()
        {
            if (walker == null) walker = GetComponentInParent<FirstPersonWalker>();
        }

        private void Update()
        {
            if (walker == null) walker = GetComponentInParent<FirstPersonWalker>();
            if (walker == null) return;
            if (Blocked)
            {
                if (walker.MenuOpen) { walker.MenuOpen = false; FirstPersonWalker.LockCursor(true); }
                return;
            }
            if (optionsOpen)
            {
                if (GameInput.CancelPressed()) optionsOpen = false;
                return;
            }
            if (walker.MenuOpen)
            {
                if (!GameInput.CancelPressed()) return;
                walker.MenuOpen = false;
                FirstPersonWalker.LockCursor(true);
                return;
            }
            if (!GameInput.PausePressed()) return;
            walker.MenuOpen = true;
            FirstPersonWalker.LockCursor(false);
        }

        private void OnGUI()
        {
            if (walker == null || leaving || (!walker.MenuOpen && !optionsOpen)) return;
            if (Blocked) return;

            MenuSkin.Begin(optionsOpen ? .92f : .80f);
            if (optionsOpen)
            {
                if (MenuSkin.DrawOptions())
                {
                    optionsOpen = false;
                    MenuSkin.ResetFocus();
                }
            }
            else
            {
                // The pause screen lives under the case tab; the gear is the
                // only other tab that reacts, since settings are all there is.
                tabs[0] = tabs[1] = tabs[3] = tabs[4] = tabs[5] = false;
                tabs[2] = true;

                if (MenuSkin.Tabs(5, tabs) == 2)
                {
                    optionsOpen = true;
                    MenuSkin.ResetFocus();
                }

                MenuSkin.Title("Pausa");
                MenuSkin.Pager(1);

                const float x = 56f, width = 888f, height = 56f;

                if (MenuSkin.Nav(new Rect(x, 124f, width, height), "Continuar", true, GameInput.BackPrompt,
                        MenuSkin.Glyph.Play))
                    CloseMenu();

                if (MenuSkin.BottomBar(true)) QuitToMainMenu();
                MenuSkin.Credit();
                MenuSkin.Status();
            }
            MenuSkin.End();
        }

        private void CloseMenu()
        {
            optionsOpen = false;
            if (walker == null) return;
            walker.MenuOpen = false;
            FirstPersonWalker.LockCursor(true);
        }

        // The curved arrow by the MENU corner leaves the phase and returns to
        // the front screen (the run stays saved in PlayerPrefs).
        private void QuitToMainMenu()
        {
            if (leaving) return;
            leaving = true;
            CloseMenu();
            bool started = PhaseTransition.Go(new PhaseDestination
            {
                scenePath = PhaseDestination.MainMenuScene,
                useSceneSpawn = true
            }, Color.black);
            if (!started) leaving = false;
        }
    }
}
