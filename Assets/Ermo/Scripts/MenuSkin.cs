using UnityEngine;
using UnityEngine.InputSystem;

namespace Ermo
{
    // The front screen and the pause screen use the menu language of an old
    // Sony Cyber-shot: a deep blue LCD, a strip of icon tabs, a numbered pager,
    // plain bold type, a red selected row and a quiet bottom bar. Everything is
    // composed in a 4:3 canvas so a wide window only adds side bars, never
    // stretches the UI. Rows follow the mouse, the arrow keys and the gamepad
    // (d-pad or left stick); A/Enter picks the focused row, left/right changes
    // the option values, LB/RB cycle tabs and B/Esc goes back.
    public static class MenuSkin
    {
        public enum Glyph { None, Camera, Gear, Wireless, Grid, Play, Case, Back, Battery, Cross }

        public const float CanvasWidth = 1000f;
        public const float CanvasHeight = 750f;

        public static readonly Color Ink = new Color(.94f, .96f, .99f, 1f);
        public static readonly Color InkDim = new Color(.94f, .96f, .99f, .46f);
        static readonly Color Line = new Color(.78f, .88f, .97f, .20f);
        static readonly Color Accent = new Color(1f, .80f, .27f, 1f);
        static readonly Color Red = new Color(.84f, .11f, .15f, 1f);
        static readonly Color Steel = new Color(.58f, .76f, .92f, 1f);
        static readonly Color Deep = new Color(.012f, .014f, .024f, 1f);

        const float Margin = 56f;

        static Matrix4x4 previousMatrix;
        static Vector2 canvasOffset;
        static float canvasScale;
        static Vector2 mouseCanvas, lastMouse;
        static bool mouseKnown, mouseMoved;
        static int focus, rowCursor, rowCount;
        static bool enterPressed, backPressed, menuLeftPressed, menuRightPressed;
        static int tabStep, inputFrame = int.MinValue;

        static GUIStyle title, rowLabel, rowValue, pagerOn, pagerOff, signature, metaRight, metaCenter, bottomOption;
        static GUIStyle hiddenSlider, hiddenThumb;
        static Texture2D glow, vignette, grain;
        static AudioClip menuClick;
        static AudioSource menuSource;
        static float lastClickTime = -1f;

        // On the pause options page only the case tab reacts (returns to pause).
        static readonly bool[] OptionTabs = { false, false, false, false, false, true };

        // ---------------------------------------------------------------- frame

        public static void Begin(float dim)
        {
            previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = new Color(Deep.r, Deep.g, Deep.b, Mathf.Clamp01(dim));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            rowCursor = 0;
            mouseMoved = false;
            canvasScale = 0f;

            if (Screen.width <= 0 || Screen.height <= 0) return;
            float scale = Mathf.Min(Screen.width / CanvasWidth, Screen.height / CanvasHeight);
            if (scale <= 0f) return;
            float width = CanvasWidth * scale, height = CanvasHeight * scale;
            canvasOffset = new Vector2((Screen.width - width) * .5f, (Screen.height - height) * .5f);
            canvasScale = scale;
            GUI.matrix = Matrix4x4.TRS(canvasOffset, Quaternion.identity, Vector3.one * scale);

            ReadMouse();
            ReadInput();
        }

        public static void End()
        {
            rowCount = rowCursor;
            focus = rowCount <= 0 ? 0 : Mathf.Clamp(focus, 0, rowCount - 1);
            // The snapshot is shared by every OnGUI pass in a frame; clear it
            // after the first pass so one press never activates twice.
            enterPressed = backPressed = false;
            menuLeftPressed = menuRightPressed = false;
            tabStep = 0;
            GUI.matrix = previousMatrix;
            GUI.color = Color.white;
        }

        // Called when a page changes so the red bar starts on the first row.
        public static void ResetFocus()
        {
            focus = 0;
            enterPressed = false;
        }

        // True while Esc/F1/Start or B was pressed this frame. Read once per
        // frame in Begin so the pages can share the same back action.
        public static bool BackPressed => backPressed;

        // The cold blue camera screen: light from the top, grain and vignette.
        public static void Frame()
        {
            EnsureStyles();
            const int bands = 64;
            var stripTint = new Color(.075f, .085f, .215f, 1f);
            var bodyTop = new Color(.040f, .042f, .080f, 1f);
            var bodyBottom = new Color(.026f, .027f, .048f, 1f);
            for (int i = 0; i < bands; i++)
            {
                float t = i / (float)(bands - 1);
                Color color = t <= .10f
                    ? Color.Lerp(stripTint, bodyTop, t / .10f)
                    : Color.Lerp(bodyTop, bodyBottom, (t - .10f) / .90f);
                Fill(new Rect(0f, CanvasHeight * i / bands, CanvasWidth,
                    CanvasHeight / bands + 1f), color);
            }

            GUI.color = new Color(.30f, .45f, .80f, .06f);
            GUI.DrawTexture(new Rect(CanvasWidth * .5f - 430f, -280f, 860f, 780f), Glow());
            GUI.color = new Color(1f, 1f, 1f, .040f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, CanvasWidth, CanvasHeight), Grain(),
                new Rect(0f, 0f, 10f, 7.5f));
            GUI.color = new Color(0f, 0f, 0f, .42f);
            GUI.DrawTexture(new Rect(0f, 0f, CanvasWidth, CanvasHeight), Vignette());
            GUI.color = Color.white;

            Border(new Rect(10f, 10f, CanvasWidth - 20f, CanvasHeight - 20f),
                new Color(.72f, .85f, .97f, .16f), 1.5f);
        }

        // --------------------------------------------------------------- header

        // Six icon tabs, like the camera's top page selector. Only the tabs
        // marked in "enabled" react; the others stay grey and inert. Returns
        // the clicked tab, or -1. Tab/Shift+Tab also cycle the enabled tabs.
        public static int Tabs(int active, bool[] enabled = null)
        {
            EnsureStyles();
            var strip = new Rect(Margin, 16f, CanvasWidth - Margin * 2f, 46f);
            Fill(strip, new Color(.070f, .080f, .200f, .55f));
            Border(strip, new Color(Line.r, Line.g, Line.b, .60f), 1f);

            float width = strip.width / 6f;
            int clicked = -1;
            for (int i = 0; i < 6; i++)
            {
                var tab = new Rect(strip.x + width * i, strip.y, width, strip.height);
                bool interactive = enabled != null && i < enabled.Length && enabled[i];
                bool on = i == active;
                bool hover = interactive && Hover(tab);

                if (on)
                {
                    Fill(new Rect(tab.x + 1f, tab.y + 1f, tab.width - 2f, tab.height - 2f),
                        new Color(Steel.r, Steel.g, Steel.b, .30f));
                    Fill(new Rect(tab.x + 1f, tab.yMax - 4f, tab.width - 2f, 3f), Accent);
                }
                else if (hover)
                {
                    Fill(new Rect(tab.x + 1f, tab.y + 1f, tab.width - 2f, tab.height - 2f),
                        new Color(Steel.r, Steel.g, Steel.b, .12f));
                }

                if (i > 0)
                    Hairline(tab.x, tab.y + 8f, 1f, tab.height - 16f,
                        new Color(Line.r, Line.g, Line.b, .55f));

                Color glyph = Ink;
                if (on) glyph = Ink;
                else if (enabled != null && !interactive) glyph = new Color(Ink.r, Ink.g, Ink.b, .20f);
                else glyph = new Color(Ink.r, Ink.g, Ink.b, hover ? .92f : .40f);

                DrawGlyph(TabGlyph(i), new Rect(tab.center.x - 16f, tab.center.y - 11f, 32f, 22f),
                    glyph);

                if (interactive && GUI.Button(tab, GUIContent.none, GUIStyle.none)) clicked = i;
            }

            if (enabled != null && clicked < 0 && tabStep != 0)
            {
                int direction = tabStep;
                tabStep = 0;
                for (int step = 1; step <= 6; step++)
                {
                    int next = ((active + direction * step) % 6 + 6) % 6;
                    if (next < enabled.Length && enabled[next])
                    {
                        clicked = next;
                        break;
                    }
                }
            }

            if (clicked >= 0 && clicked != active) PlayClick();
            return clicked;
        }

        // Title on the left, numbered pager on the right (page is 1-based).
        public static void Title(string text)
        {
            EnsureStyles();
            GUI.Label(new Rect(Margin, 62f, 480f, 36f), text.ToUpperInvariant(), title);
        }

        public static void Pager(int page)
        {
            EnsureStyles();
            const int count = 7;
            const float cell = 30f;
            float x = CanvasWidth - Margin - cell * count;
            for (int i = 0; i < count; i++)
            {
                bool on = i == page - 1;
                var rect = new Rect(x + cell * i, 70f, cell, 26f);
                GUI.Label(rect, (i + 1).ToString(), on ? pagerOn : pagerOff);
                if (on) Fill(new Rect(rect.center.x - 8f, 96f, 16f, 3f), Red);
            }
        }

        // ------------------------------------------------------------ bottom bar

        // The bottom strip. On the front screen the MENU corner (word + curved
        // arrow) is the quit button and joins the keyboard focus order.
        public static bool BottomBar(bool quit = false)
        {
            EnsureStyles();
            Hairline(Margin, 676f, CanvasWidth - Margin * 2f, 1.5f,
                new Color(Line.r, Line.g, Line.b, .55f));

            GUI.color = new Color(1f, 1f, 1f, .45f);
            GUI.DrawTexture(new Rect(Margin, 686f, 24f, 24f), Glow());
            GUI.color = Color.white;
            Fill(new Rect(Margin + 10f, 695f, 4f, 6f), Deep);
            DrawGlyph(Glyph.Battery, new Rect(Margin + 30f, 690f, 26f, 20f),
                new Color(Ink.r, Ink.g, Ink.b, .55f));

            var menuBox = new Rect(CanvasWidth - Margin - 96f, 686f, 62f, 24f);
            var arrow = new Rect(CanvasWidth - Margin - 28f, 684f, 28f, 28f);
            var hit = new Rect(arrow.x - 5f, arrow.y - 4f, arrow.width + 10f, arrow.height + 8f);

            bool activated = false, focused = false, hover = false;
            if (quit)
            {
                int index = rowCursor++;
                hover = Hover(hit);
                if (hover && mouseMoved) SetFocus(index);
                focused = index == focus;
                if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) activated = true;
                if (hover && Event.current != null && Event.current.type == EventType.MouseDown) SetFocus(index);
                if (focused && enterPressed)
                {
                    enterPressed = false;
                    activated = true;
                }
                if (activated) PlayClick();

                if (focused || hover)
                    Fill(hit, focused ? Red : new Color(Steel.r, Steel.g, Steel.b, .18f));
            }

            Border(menuBox, new Color(Line.r, Line.g, Line.b, .70f), 1f);
            GUI.Label(menuBox, "MENU", metaCenter);
            Color arrowInk = quit && (focused || hover)
                ? Color.white
                : new Color(Ink.r, Ink.g, Ink.b, quit ? .78f : .60f);
            DrawGlyph(Glyph.Back, arrow, arrowInk);

            return activated;
        }

        // Centered bottom-bar option for the front screen's credits page.
        public static bool CreditsButton(bool enabled = true)
        {
            EnsureStyles();
            var rect = new Rect(CanvasWidth * .5f - 78f, 686f, 156f, 24f);

            bool focused = false, hover = false, activated = false;
            if (enabled)
            {
                int index = rowCursor++;
                hover = Hover(rect);
                if (hover && mouseMoved) SetFocus(index);
                focused = index == focus;
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) activated = true;
                if (hover && Event.current != null && Event.current.type == EventType.MouseDown) SetFocus(index);
                if (focused && enterPressed)
                {
                    enterPressed = false;
                    activated = true;
                }
                if (activated) PlayClick();
            }

            if (focused) Fill(rect, Red);
            else if (hover) Fill(rect, new Color(Steel.r, Steel.g, Steel.b, .18f));
            Border(rect, new Color(Line.r, Line.g, Line.b, .70f), 1f);

            bottomOption.normal.textColor = enabled
                ? (focused ? Color.white : new Color(Ink.r, Ink.g, Ink.b, .72f))
                : new Color(Ink.r, Ink.g, Ink.b, .24f);
            GUI.Label(rect, "CRÉDITOS", bottomOption);
            return activated;
        }

        public static void Credit(float y = 684f)
        {
            EnsureStyles();
            GUI.Label(new Rect(Margin, y, CanvasWidth - Margin * 2f, 24f), "dptm team", signature);
        }

        public static void Status()
        {
            EnsureStyles();
            GUI.Label(new Rect(CanvasWidth - Margin - 200f, CanvasHeight - 30f, 200f, 20f),
                "640 × 480", metaRight);
        }

        public static void Notice(string text)
        {
            EnsureStyles();
            var style = Label(20, Accent, TextAnchor.MiddleCenter);
            style.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(Margin, 612f, CanvasWidth - Margin * 2f, 34f), text.ToUpperInvariant(), style);
        }

        // --------------------------------------------------------------- buttons

        // One camera-menu row: icon, label and the value on the right. The
        // focused row is the red bar; the mouse only highlights what it is over.
        public static bool Nav(Rect rect, string label, bool enabled = true, string value = null,
            Glyph icon = Glyph.None)
        {
            EnsureStyles();
            int index = rowCursor++;
            bool hover = enabled && Hover(rect);
            if (hover && mouseMoved) SetFocus(index);
            bool focused = index == focus;

            bool clicked = enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (hover && Event.current != null && Event.current.type == EventType.MouseDown) SetFocus(index);

            bool activated = false;
            if (focused && enterPressed)
            {
                enterPressed = false;
                activated = enabled;
            }
            if (clicked || activated) PlayClick();

            DrawRow(rect, label, value, icon, enabled, focused, hover);
            return clicked || activated;
        }

        static void DrawRow(Rect rect, string label, string value, Glyph icon, bool enabled, bool focused,
            bool hover)
        {
            if (focused)
                Fill(rect, enabled ? Red : new Color(1f, 1f, 1f, .05f));
            else if (hover) Fill(rect, new Color(Steel.r, Steel.g, Steel.b, .10f));
            if (hover && !focused) Fill(new Rect(rect.x, rect.y, 3f, rect.height), Accent);

            Color ink = enabled
                ? (focused ? Color.white : Ink)
                : new Color(Ink.r, Ink.g, Ink.b, .24f);
            Color secondary = enabled
                ? new Color(1f, 1f, 1f, focused ? .92f : .66f)
                : new Color(Ink.r, Ink.g, Ink.b, .18f);

            if (icon != Glyph.None)
                DrawGlyph(icon, new Rect(rect.x + 16f, rect.center.y - 9f, 26f, 18f),
                    new Color(ink.r, ink.g, ink.b, ink.a * .92f));

            rowLabel.normal.textColor = ink;
            GUI.Label(new Rect(rect.x + 52f, rect.y, rect.width - 52f - 340f, rect.height),
                label.ToUpperInvariant(), rowLabel);

            if (string.IsNullOrEmpty(value)) return;
            rowValue.normal.textColor = secondary;
            GUI.Label(new Rect(rect.x + rect.width - 330f, rect.y, 314f, rect.height),
                value.ToUpperInvariant(), rowValue);
        }

        // --------------------------------------------------------------- options

        // The pause version of the page (full chrome): the gear marks it, the
        // case tab is the only one that reacts and takes you back to the pause
        // screen. There is no "Voltar" row down there any more.
        public static bool DrawOptions()
        {
            EnsureStyles();
            bool back = Tabs(2, OptionTabs) == 5;
            Title("Opções");
            Pager(2);
            if (OptionsRows(false)) back = true;
            BottomBar();
            Credit();
            Status();
            return back;
        }

        // Graphics preset and the two volume lines, with Enter/left/right on
        // the keyboard and click/drag on the mouse. Returns true on "Voltar"
        // (or Esc); the front screen hides that row since its tabs already go
        // back to the other pages.
        public static bool OptionsRows(bool showBack = true)
        {
            const float x = Margin, width = CanvasWidth - Margin * 2f, height = 56f, gap = 4f;
            float y = 124f;

            string preset = GraphicsPresets.Current == GraphicsPreset.Ermos
                ? "Ermos"
                : GraphicsPresets.Label(GraphicsPresets.Current);
            int step = OptionRow(new Rect(x, y, width, height), "Gráficos", preset, Glyph.Grid);
            if (step != 0) GraphicsPresets.Set(Shift(GraphicsPresets.Current, step));
            y += height + gap;

            float music = VolumeRow(new Rect(x, y, width, height), "Música", GameAudio.MusicVolume);
            if (!Mathf.Approximately(music, GameAudio.MusicVolume)) GameAudio.MusicVolume = music;
            y += height + gap;

            float effects = VolumeRow(new Rect(x, y, width, height), "Efeitos", GameAudio.SfxVolume);
            if (!Mathf.Approximately(effects, GameAudio.SfxVolume)) GameAudio.SfxVolume = effects;
            y += height + gap;

            bool back = false;
            if (showBack)
                back = Nav(new Rect(x, y, width, height), "Voltar", true, GameInput.BackPrompt, Glyph.Back);

            if (backPressed)
            {
                backPressed = false;
                back = true;
            }

            return back;
        }

        // Returns +1/-1 when the row changes the preset by click, Enter or the
        // left/right arrows.
        static int OptionRow(Rect rect, string label, string value, Glyph icon)
        {
            int index = rowCursor++;
            bool hover = Hover(rect);
            if (hover && mouseMoved) SetFocus(index);
            bool focused = index == focus;

            int step = 0;
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) step = 1;
            if (hover && Event.current != null && Event.current.type == EventType.MouseDown) SetFocus(index);

            if (focused)
            {
                if (enterPressed)
                {
                    enterPressed = false;
                    step = 1;
                }

                if (menuLeftPressed)
                {
                    menuLeftPressed = false;
                    step = -1;
                }
                else if (menuRightPressed)
                {
                    menuRightPressed = false;
                    step = 1;
                }
            }

            if (step != 0) PlayClick();
            DrawRow(rect, label, value, icon, true, focused, hover);
            return step;
        }

        static float VolumeRow(Rect rect, string label, float value)
        {
            int index = rowCursor++;
            bool hover = Hover(rect);
            if (hover && mouseMoved) SetFocus(index);
            bool focused = index == focus;

            float updated = value;
            if (focused)
            {
                enterPressed = false;
                if (menuLeftPressed)
                {
                    menuLeftPressed = false;
                    updated = Mathf.Clamp01(updated - .05f);
                }
                else if (menuRightPressed)
                {
                    menuRightPressed = false;
                    updated = Mathf.Clamp01(updated + .05f);
                }
            }

            var slider = new Rect(rect.x + 360f, rect.center.y - 12f, rect.width - 360f - 130f, 24f);
            updated = GUI.HorizontalSlider(slider, updated, 0f, 1f, hiddenSlider, hiddenThumb);

            if (focused) Fill(rect, Red);
            else if (hover) Fill(rect, new Color(Steel.r, Steel.g, Steel.b, .10f));
            if (hover && !focused) Fill(new Rect(rect.x, rect.y, 3f, rect.height), Accent);

            rowLabel.normal.textColor = focused ? Color.white : Ink;
            GUI.Label(new Rect(rect.x + 52f, rect.y, 300f, rect.height), label.ToUpperInvariant(), rowLabel);

            float center = slider.y + slider.height * .5f;
            float usable = slider.width - 10f;
            var track = new Rect(slider.x + 5f, center - 1.5f, usable, 3f);
            Fill(track, new Color(1f, 1f, 1f, focused ? .45f : .22f));
            Fill(new Rect(track.x, track.y, usable * updated, 3f), focused ? Color.white : Steel);
            Fill(new Rect(track.x + usable * updated - 3f, center - 7f, 6f, 14f),
                focused ? Accent : Steel);

            rowValue.normal.textColor = focused ? Color.white : new Color(Ink.r, Ink.g, Ink.b, .70f);
            GUI.Label(new Rect(rect.x + rect.width - 330f, rect.y, 314f, rect.height),
                Mathf.RoundToInt(updated * 100f) + "%", rowValue);

            if (!Mathf.Approximately(updated, value)) PlayClick();
            return updated;
        }

        static GraphicsPreset Shift(GraphicsPreset preset, int step)
        {
            const int count = 3;
            int index = (int)preset + (step > 0 ? 1 : count - 1);
            return (GraphicsPreset)(((index % count) + count) % count);
        }

        // ---------------------------------------------------------------- pieces

        public static void Hairline(float x, float y, float width, float thickness, Color color)
        {
            Fill(new Rect(x, y, width, thickness), color);
        }

        public static void Border(Rect rect, Color color, float thickness)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        public static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // ---------------------------------------------------------------- glyphs

        static void DrawGlyph(Glyph glyph, Rect rect, Color color)
        {
            var rows = Pattern(glyph);
            if (rows == null) return;
            int columns = rows[0].Length;
            float cell = Mathf.Min(rect.width / columns, rect.height / (float)rows.Length);
            float ox = rect.x + (rect.width - cell * columns) * .5f;
            float oy = rect.y + (rect.height - cell * rows.Length) * .5f;

            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                int c = 0;
                while (c < row.Length)
                {
                    if (row[c] != '#')
                    {
                        c++;
                        continue;
                    }

                    int start = c;
                    while (c < row.Length && row[c] == '#') c++;
                    Fill(new Rect(ox + start * cell, oy + r * cell, (c - start) * cell + .5f, cell + .5f),
                        color);
                }
            }
        }

        static Glyph TabGlyph(int index)
        {
            switch (index)
            {
                case 1: return Glyph.Play;
                case 2: return Glyph.Gear;
                case 3: return Glyph.Wireless;
                case 4: return Glyph.Grid;
                case 5: return Glyph.Case;
                default: return Glyph.Camera;
            }
        }

        static string[] Pattern(Glyph glyph)
        {
            switch (glyph)
            {
                case Glyph.Camera: return CameraGlyph;
                case Glyph.Gear: return GearGlyph;
                case Glyph.Wireless: return WirelessGlyph;
                case Glyph.Grid: return GridGlyph;
                case Glyph.Play: return PlayGlyph;
                case Glyph.Case: return CaseGlyph;
                case Glyph.Back: return BackGlyph;
                case Glyph.Battery: return BatteryGlyph;
                case Glyph.Cross: return CrossGlyph;
                default: return null;
            }
        }

        static readonly string[] CameraGlyph =
        {
            "....###.....",
            ".##########.",
            ".#........#.",
            ".#..####..#.",
            ".#.#....#.#.",
            ".#.#....#.#.",
            ".#..####..#.",
            ".#........#.",
            ".##########."
        };

        static readonly string[] GearGlyph =
        {
            "....####....",
            "..#.####.#..",
            ".##########.",
            "..########..",
            "###..##..###",
            "###..##..###",
            "..########..",
            ".##########.",
            "....####...."
        };

        static readonly string[] WirelessGlyph =
        {
            ".....##.....",
            "....####....",
            "...##..##...",
            "..##....##..",
            ".##..##..##.",
            ".#..####..#.",
            "....####....",
            ".....##.....",
            "............"
        };

        static readonly string[] GridGlyph =
        {
            "............",
            ".#####.#####",
            ".#####.#####",
            ".#####.#####",
            "............",
            ".#####.#####",
            ".#####.#####",
            ".#####.#####",
            "............"
        };

        static readonly string[] PlayGlyph =
        {
            "............",
            "..##........",
            "..####......",
            "..######....",
            "..########..",
            "..######....",
            "..####......",
            "..##........",
            "............"
        };

        static readonly string[] CaseGlyph =
        {
            "............",
            "....####....",
            ".##########.",
            ".#........#.",
            ".#..####..#.",
            ".#..#..#..#.",
            ".#..####..#.",
            ".#........#.",
            ".##########."
        };

        // The U-turn return arrow: fat triangle pointing left, thick loop to
        // the right and the arm coming back underneath (referencias/seta.png).
        static readonly string[] BackGlyph =
        {
            "........#...........",
            ".......##...........",
            ".....####...........",
            "....#####...........",
            "..#################.",
            ".###################",
            ".###################",
            "..##################",
            "....#####.......####",
            ".....####.......####",
            ".......##.......####",
            "........#.......####",
            "................####",
            "................####",
            "........############",
            "........############",
            "........############",
            "........###########."
        };

        static readonly string[] BatteryGlyph =
        {
            "............",
            "............",
            ".#########..",
            ".#.......#.#",
            ".#.......#.#",
            ".#.......#.#",
            ".#########..",
            "............",
            "............"
        };

        static readonly string[] CrossGlyph =
        {
            "............",
            ".##......##.",
            "..##....##..",
            "...##..##...",
            "....####....",
            "...##..##...",
            "..##....##..",
            ".##......##.",
            "............"
        };

        // ---------------------------------------------------------------- input

        static void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || canvasScale <= 0f) return;

            var point = mouse.position.ReadValue();
            mouseCanvas = new Vector2((point.x - canvasOffset.x) / canvasScale,
                (Screen.height - point.y - canvasOffset.y) / canvasScale);

            if (!mouseKnown)
            {
                lastMouse = mouseCanvas;
                mouseKnown = true;
                return;
            }

            mouseMoved = (mouseCanvas - lastMouse).sqrMagnitude > 9f;
            if (mouseMoved) lastMouse = mouseCanvas;
        }

        static bool Hover(Rect rect) =>
            !GameInput.UsingGamepad && rect.Contains(mouseCanvas);

        // Snapshots the menu edges once per frame. OnGUI runs several passes
        // (Layout, Repaint, input events) in the same frame; consuming the
        // buttons in a shared snapshot avoids moving twice or activating twice.
        static void ReadInput()
        {
            if (inputFrame == Time.frameCount) return;
            inputFrame = Time.frameCount;

            enterPressed = GameInput.SubmitPressed();
            backPressed = GameInput.CancelPressed();
            menuLeftPressed = GameInput.MenuLeftPressed();
            menuRightPressed = GameInput.MenuRightPressed();
            tabStep = GameInput.MenuTabPrevPressed() ? -1 : GameInput.MenuTabNextPressed() ? 1 : 0;

            if (GameInput.MenuUpPressed())
            {
                if (rowCount > 0) SetFocus((focus - 1 + rowCount) % rowCount);
            }
            else if (GameInput.MenuDownPressed())
            {
                if (rowCount > 0) SetFocus((focus + 1) % rowCount);
            }
        }

        // ---------------------------------------------------------------- sound

        static void SetFocus(int index)
        {
            if (focus == index) return;
            focus = index;
            PlayClick();
        }

        // Short piezo click in the spirit of the Cyber-shot option switch: a
        // tiny noise contact, a quick high chirp and a softer release snap.
        static void PlayClick()
        {
            if (GameAudio.SfxVolume <= .001f) return;
            if (lastClickTime >= 0f && Time.unscaledTime - lastClickTime < .045f) return;
            lastClickTime = Time.unscaledTime;
            if (menuSource == null)
            {
                var go = new GameObject("Menu click") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                menuSource = go.AddComponent<AudioSource>();
                menuSource.playOnAwake = false;
                menuSource.spatialBlend = 0f;
                menuSource.ignoreListenerPause = true;
            }
            if (menuClick == null) menuClick = MakeMenuClick();
            menuSource.PlayOneShot(menuClick, .5f);
        }

        static AudioClip MakeMenuClick()
        {
            const int rate = 44100;
            const float length = .06f;
            int samples = Mathf.CeilToInt(rate * length);
            var data = new float[samples];
            var random = new System.Random(1999);
            float phase = 0f, lowPass = 0f, peak = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float frequency = 2450f - 9500f * t;
                phase += 2f * Mathf.PI * frequency / rate;
                float tone = (Mathf.Sin(phase) + .28f * Mathf.Sin(2f * phase)) *
                    (1f - Mathf.Exp(-t * 1100f)) * Mathf.Exp(-t * 46f) * .42f;

                float white = (float)random.NextDouble() * 2f - 1f;
                lowPass += (white - lowPass) * .32f;
                float high = white - lowPass;
                float transient = high * Mathf.Exp(-t * 650f);
                float snap = t - .012f;
                if (snap > 0f) transient += high * .45f * Mathf.Exp(-snap * 900f);

                float sample = transient * .55f + tone;
                data[i] = sample * Mathf.Clamp01((length - t) / .006f);
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            if (peak > .0001f)
            {
                float gain = .85f / peak;
                for (int i = 0; i < data.Length; i++) data[i] *= gain;
            }
            var clip = AudioClip.Create("Menu click", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------------------------------------------------------- styles

        static void EnsureStyles()
        {
            if (rowLabel != null) return;

            title = Label(24, Ink, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;

            rowLabel = Label(20, Ink, TextAnchor.MiddleLeft);
            rowLabel.fontStyle = FontStyle.Bold;

            rowValue = Label(18, Ink, TextAnchor.MiddleRight);
            rowValue.fontStyle = FontStyle.Bold;

            pagerOn = Label(18, Ink, TextAnchor.MiddleCenter);
            pagerOn.fontStyle = FontStyle.Bold;

            pagerOff = Label(18, new Color(Ink.r, Ink.g, Ink.b, .42f), TextAnchor.MiddleCenter);

            signature = Label(13, new Color(Ink.r, Ink.g, Ink.b, .42f), TextAnchor.MiddleCenter);
            signature.fontStyle = FontStyle.Italic;

            metaRight = Label(12, new Color(Ink.r, Ink.g, Ink.b, .50f), TextAnchor.MiddleRight);
            metaCenter = Label(11, new Color(Ink.r, Ink.g, Ink.b, .72f), TextAnchor.MiddleCenter);
            metaCenter.fontStyle = FontStyle.Bold;

            bottomOption = Label(11, new Color(Ink.r, Ink.g, Ink.b, .72f), TextAnchor.MiddleCenter);
            bottomOption.fontStyle = FontStyle.Bold;

            hiddenSlider = new GUIStyle(GUI.skin.horizontalSlider)
            {
                fixedHeight = 2f,
                border = new RectOffset(),
                margin = new RectOffset(),
                padding = new RectOffset()
            };
            hiddenSlider.normal.background = Clear();
            hiddenSlider.hover.background = Clear();
            hiddenSlider.active.background = Clear();

            hiddenThumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
            {
                fixedWidth = 8f,
                fixedHeight = 8f,
                border = new RectOffset(),
                margin = new RectOffset(),
                padding = new RectOffset()
            };
            hiddenThumb.normal.background = Clear();
            hiddenThumb.hover.background = Clear();
            hiddenThumb.active.background = Clear();
        }

        static GUIStyle Label(int size, Color color, TextAnchor anchor)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = anchor,
                fontStyle = FontStyle.Normal,
                wordWrap = false
            };
            style.normal.textColor = color;
            return style;
        }

        static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixel(0, 0, color);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D Clear()
        {
            return Solid(new Color(0f, 0f, 0f, 0f));
        }

        static Texture2D Glow()
        {
            if (glow != null) return glow;
            const int size = 128;
            var texture = SoftTexture(size, "Camera menu glow");
            var pixels = new Color32[size * size];
            float half = size * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(half, half)) / half;
                float alpha = Mathf.Clamp01(1f - distance);
                alpha = alpha * alpha * (3f - 2f * alpha);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return glow = texture;
        }

        static Texture2D Vignette()
        {
            if (vignette != null) return vignette;
            const int size = 128;
            var texture = SoftTexture(size, "Camera menu vignette");
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = ((x + .5f) / size) * 2f - 1f;
                float ny = ((y + .5f) / size) * 2f - 1f;
                float distance = Mathf.Sqrt(nx * nx + ny * ny) / 1.4142f;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, distance));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return vignette = texture;
        }

        static Texture2D Grain()
        {
            if (grain != null) return grain;
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            var random = new System.Random(1307);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)random.Next(0, 256));
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return grain = texture;
        }

        static Texture2D SoftTexture(int size, string name)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }
    }
}
