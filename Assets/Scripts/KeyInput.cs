using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Small wrapper so the same code works with both the old and the new Unity input system.
public static class KeyInput
{
    // Hold E to search a container
    public static bool InteractHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.isPressed;
#else
        return Input.GetKey(KeyCode.E);
#endif
    }

    // E pressed this frame (van interactions)
    public static bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    // Esc pressed this frame (closes panels)
    public static bool CancelPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // Tab or I toggles the backpack window
    public static bool InventoryPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.iKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I);
#endif
    }

    // H uses the first consumable (bandage) in the backpack
    public static bool UseConsumablePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.H);
#endif
    }

    // F toggles the player's flashlight
    public static bool FlashlightTogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F);
#endif
    }

    // O or Tab repeats the mission briefing / objective banner
    public static bool ObjectiveHintPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && (Keyboard.current.oKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.O) || Input.GetKeyDown(KeyCode.Tab);
#endif
    }

    // Hold Space or Esc to skip cutscene to credits
    public static bool CutsceneSkipHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.escapeKey.isPressed);
#else
        return Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Escape);
#endif
    }

    // Any key held speeds up credits scroll
    public static bool AnyKeyHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.anyKey.isPressed;
#else
        return Input.anyKey;
#endif
    }

    // M toggles global audio mute
    public static bool MuteTogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.M);
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // F10 dev helper: grants keycard and raises barrier in Highway66Blockpost
    public static bool DevBlockpostSkipPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F10);
#endif
    }

    // F11 dev helper: triggers the ending cutscene from any scene
    public static bool DevCutsceneTriggerPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F11);
#endif
    }
#endif
}
