using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SunfallHaven.UI
{
    /// <summary>
    /// Input abstraction so UI scripts work with both the new Input System
    /// (this project's default) and the legacy Input Manager.
    /// </summary>
    public static class UIInput
    {
        public static bool CancelPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            bool keyboard = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool gamepad = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            return keyboard || gamepad;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        /// <summary>Pointer position normalised to -1..1 (0 = screen centre).</summary>
        public static Vector2 NormalizedPointer()
        {
            Vector2 position;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return Vector2.zero;
            position = Mouse.current.position.ReadValue();
#else
            position = Input.mousePosition;
#endif
            if (Screen.width <= 0 || Screen.height <= 0) return Vector2.zero;

            float x = position.x / Screen.width * 2f - 1f;
            float y = position.y / Screen.height * 2f - 1f;
            return new Vector2(Mathf.Clamp(x, -1f, 1f), Mathf.Clamp(y, -1f, 1f));
        }
    }
}

