using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// the keybinds shown in the Inspector.
// click a slot, then press a key or a mouse button (see Assets/Editor/ActionBindsDrawer.cs)

// the mouse buttons an action can be bound to
public enum MouseBind
{
    None,
    Left,
    Right,
    Middle,
    Back,
    Forward
}

// one bound input: a keyboard key, a mouse button, or nothing
[Serializable]
public struct KeyBind
{
    public Key key;
    public MouseBind mouse;

    public KeyBind(Key key)
    {
        this.key = key;
        mouse = MouseBind.None;
    }

    public KeyBind(MouseBind mouse)
    {
        key = Key.None;
        this.mouse = mouse;
    }

    // the button to read, or null when nothing is bound or the device isn't there
    private ButtonControl Control
    {
        get
        {
            if (mouse != MouseBind.None)
            {
                Mouse device = Mouse.current;
                if (device == null) return null;

                switch (mouse)
                {
                    case MouseBind.Left: return device.leftButton;
                    case MouseBind.Right: return device.rightButton;
                    case MouseBind.Middle: return device.middleButton;
                    case MouseBind.Back: return device.backButton;
                    default: return device.forwardButton;
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || key == Key.None) return null;

            return keyboard[key];
        }
    }

    public bool IsHeld => Control?.isPressed ?? false;
    public bool WasPressed => Control?.wasPressedThisFrame ?? false;
}

// up to three inputs for one action, any of them works
[Serializable]
public class ActionBinds
{
    public KeyBind first;
    public KeyBind second;
    public KeyBind third;

    public ActionBinds()
    {
    }

    public ActionBinds(KeyBind first, KeyBind second = default, KeyBind third = default)
    {
        this.first = first;
        this.second = second;
        this.third = third;
    }

    public ActionBinds Copy() => new ActionBinds(first, second, third);

    public bool IsHeld => first.IsHeld || second.IsHeld || third.IsHeld;
    public bool WasPressed => first.WasPressed || second.WasPressed || third.WasPressed;
}
