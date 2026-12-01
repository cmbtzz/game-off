using UnityEngine;
using UnityEngine.InputSystem;

// Read once per Update. Release, recapture and reset consume the whole frame.
internal sealed class CourtInput
{
    private bool captured;
    private bool ignoreNextLook;
    public bool Captured => captured && (Application.isBatchMode || Cursor.lockState == CursorLockMode.Locked);
    public bool ResetPressed { get; private set; }
    public bool ContinuePressed { get; private set; }
    public bool AlignHeld { get; private set; }
    public bool ShiftPressed { get; private set; }
    public Vector3 Move { get; private set; }
    public Vector2 Look { get; private set; }

    public void Capture()
    {
        captured = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        IgnoreNextLook();
    }

    public void IgnoreNextLook() => ignoreNextLook = true;

    public void Release()
    {
        captured = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public bool Read()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return false;
        if (keys.escapeKey.wasPressedThisFrame)
        {
            Release();
            return false;
        }

        Mouse mouse = Mouse.current;
        if (!Captured)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer && keys.qKey.wasPressedThisFrame) Application.Quit();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Capture();
            return false;
        }

        ResetPressed = keys.rKey.wasPressedThisFrame;
        ContinuePressed = keys.eKey.wasPressedThisFrame;
        AlignHeld = keys.fKey.isPressed;
        ShiftPressed = keys.leftShiftKey.wasPressedThisFrame || keys.rightShiftKey.wasPressedThisFrame;
        Look = mouse != null && !ignoreNextLook ? mouse.delta.ReadValue() : Vector2.zero;
        ignoreNextLook = false;
        Move = new Vector3(
            (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f), 0f,
            (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f)).normalized;
        return true;
    }
}
