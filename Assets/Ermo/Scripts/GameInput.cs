using UnityEngine;
using UnityEngine.InputSystem;

namespace Ermo
{
    public enum ControlScheme { KeyboardMouse, Gamepad }

    // Shared keyboard/mouse and gamepad bindings for every phase. Keeping the
    // mapping here means movement, interaction and the pause menus all agree
    // on the same buttons:
    //   left stick / WASD      walk
    //   right stick / mouse    look
    //   A / Space              jump, confirm in menus
    //   Ctrl / C               crouch; underwater it dives (Space rises)
    //   X / E                  interact
    //   LB / Shift             run
    //   Start / Esc / F1       pause, back out of menus
    //   B                      back out of menus
    //   Y / H                  toggle the interface hints
    // The prompts below follow whichever device was used last, so a controller
    // session shows pad buttons and a keyboard session shows keys.
    public static class GameInput
    {
        public const float StickDeadzone = .18f;
        private const float LookDegreesPerSecond = 170f;

        private static ControlScheme scheme = ControlScheme.KeyboardMouse;
        private static int trackedFrame = int.MinValue;
        private static int interactConsumedFrame = int.MinValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            scheme = ControlScheme.KeyboardMouse;
            trackedFrame = int.MinValue;
            interactConsumedFrame = int.MinValue;
        }

        public static ControlScheme Scheme
        {
            get { TrackScheme(); return scheme; }
        }

        public static bool UsingGamepad => Scheme == ControlScheme.Gamepad;

        public static string MovePrompt => UsingGamepad ? "Analógico esq." : "WASD";
        public static string LookPrompt => UsingGamepad ? "Analógico dir." : "Mouse";
        public static string RunPrompt => UsingGamepad ? "LB" : "Shift";
        public static string JumpPrompt => UsingGamepad ? "A" : "Espaço";
        public static string CrouchPrompt => UsingGamepad ? "R3" : "Ctrl";
        public static string InteractPrompt => UsingGamepad ? "X" : "E";
        public static string ClimbUpPrompt => UsingGamepad ? "Analógico ↑" : "W";
        public static string ClimbDownPrompt => UsingGamepad ? "Analógico ↓" : "S";
        public static string PausePrompt => UsingGamepad ? "Start" : "Esc";
        public static string InfoPrompt => UsingGamepad ? "Y" : "H";
        public static string ConfirmPrompt => UsingGamepad ? "A" : "Enter";
        public static string BackPrompt => UsingGamepad ? "B" : "Esc";
        public static string MenuPrompt => UsingGamepad ? "Direcional" : "Setas";

        public static bool HasAnyDevice()
        {
            TrackScheme();
            return Keyboard.current != null || Mouse.current != null || Gamepad.current != null;
        }

        public static Vector2 Move()
        {
            TrackScheme();
            var keyboard = Keyboard.current;
            var keys = keyboard != null
                ? new Vector2(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f))
                : Vector2.zero;
            var stick = Gamepad.current != null
                ? Deadzone(Gamepad.current.leftStick.ReadValue())
                : Vector2.zero;
            return Vector2.ClampMagnitude(keys + stick, 1f);
        }

        public static Vector2 LookDelta(float deltaTime)
        {
            TrackScheme();
            var mouse = Mouse.current != null
                ? Mouse.current.delta.ReadValue() * .075f
                : Vector2.zero;
            var stick = Gamepad.current != null
                ? Deadzone(Gamepad.current.rightStick.ReadValue()) *
                    (LookDegreesPerSecond * Mathf.Clamp(deltaTime, 0f, .05f))
                : Vector2.zero;
            return mouse + stick;
        }

        public static bool RunHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
                   (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);
        }

        public static bool JumpPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        }

        public static bool JumpHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
                   (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
        }

        public static bool CrouchHeld()
        {
            TrackScheme();
            return (Keyboard.current != null &&
                    (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed)) ||
                   (Gamepad.current != null && Gamepad.current.rightStickButton.isPressed);
        }

        public static bool InteractPressed()
        {
            TrackScheme();
            if (interactConsumedFrame == Time.frameCount) return false;
            return (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
        }

        // The moto claims the interaction key on the frame it mounts or
        // dismounts, so nearby house/water/market prompts don't also fire.
        public static bool ConsumeInteract()
        {
            if (!InteractPressed()) return false;
            interactConsumedFrame = Time.frameCount;
            return true;
        }

        public static bool InteractHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.eKey.isPressed) ||
                   (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);
        }

        public static bool PausePressed()
        {
            TrackScheme();
            return (Keyboard.current != null &&
                    (Keyboard.current.escapeKey.wasPressedThisFrame ||
                     Keyboard.current.f1Key.wasPressedThisFrame)) ||
                   (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        }

        public static bool CancelPressed()
        {
            TrackScheme();
            return PausePressed() ||
                   (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        }

        public static bool InfoPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
        }

        public static bool SubmitPressed()
        {
            TrackScheme();
            return (Keyboard.current != null &&
                    (Keyboard.current.enterKey.wasPressedThisFrame ||
                     Keyboard.current.spaceKey.wasPressedThisFrame)) ||
                   (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        }

        public static bool MenuUpPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.upArrowKey.wasPressedThisFrame) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.up.wasPressedThisFrame ||
                     Gamepad.current.leftStick.up.wasPressedThisFrame));
        }

        public static bool MenuDownPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.downArrowKey.wasPressedThisFrame) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.down.wasPressedThisFrame ||
                     Gamepad.current.leftStick.down.wasPressedThisFrame));
        }

        public static bool MenuLeftPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.leftArrowKey.wasPressedThisFrame) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.left.wasPressedThisFrame ||
                     Gamepad.current.leftStick.left.wasPressedThisFrame));
        }

        public static bool MenuRightPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.rightArrowKey.wasPressedThisFrame) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.right.wasPressedThisFrame ||
                     Gamepad.current.leftStick.right.wasPressedThisFrame));
        }

        public static bool MenuUpHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.upArrowKey.isPressed) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.up.isPressed || Gamepad.current.leftStick.up.isPressed));
        }

        public static bool MenuDownHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.downArrowKey.isPressed) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.down.isPressed || Gamepad.current.leftStick.down.isPressed));
        }

        public static bool MenuLeftHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.leftArrowKey.isPressed) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.left.isPressed || Gamepad.current.leftStick.left.isPressed));
        }

        public static bool MenuRightHeld()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.rightArrowKey.isPressed) ||
                   (Gamepad.current != null &&
                    (Gamepad.current.dpad.right.isPressed || Gamepad.current.leftStick.right.isPressed));
        }

        public static bool MenuTabPrevPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame &&
                    (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)) ||
                   (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);
        }

        public static bool MenuTabNextPressed()
        {
            TrackScheme();
            return (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame &&
                    !Keyboard.current.leftShiftKey.isPressed) ||
                   (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);
        }

        // Remembers the device that produced input this frame. Keyboard keys,
        // mouse motion and any mapped pad button or stick count; an idle
        // connected controller never steals the prompts from the keyboard.
        private static void TrackScheme()
        {
            if (trackedFrame == Time.frameCount) return;
            trackedFrame = Time.frameCount;

            var pad = Gamepad.current;
            if (pad != null &&
                (OffStick(pad.leftStick.ReadValue()) ||
                 OffStick(pad.rightStick.ReadValue()) ||
                 pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                 pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                 pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                 pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                 pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame ||
                 pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame ||
                 pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                 pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame))
            {
                scheme = ControlScheme.Gamepad;
                return;
            }

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if ((keyboard != null && keyboard.anyKey.wasPressedThisFrame) ||
                (mouse != null &&
                 (mouse.delta.ReadValue().sqrMagnitude > .01f ||
                  mouse.leftButton.wasPressedThisFrame ||
                  mouse.rightButton.wasPressedThisFrame ||
                  mouse.middleButton.wasPressedThisFrame)))
                scheme = ControlScheme.KeyboardMouse;
        }

        private static bool OffStick(Vector2 value) =>
            value.sqrMagnitude > StickDeadzone * StickDeadzone;

        private static Vector2 Deadzone(Vector2 value)
        {
            float magnitude = value.magnitude;
            if (magnitude <= StickDeadzone) return Vector2.zero;
            float normalized = Mathf.InverseLerp(StickDeadzone, 1f, magnitude);
            return value / magnitude * normalized;
        }
    }
}
