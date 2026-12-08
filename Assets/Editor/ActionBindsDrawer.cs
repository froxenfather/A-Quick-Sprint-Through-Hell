using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

// draws an ActionBinds as one line with three slots.
// click a slot and press a key or mouse button to bind it, Escape cancels, x clears
[CustomPropertyDrawer(typeof(ActionBinds))]
public class ActionBindsDrawer : PropertyDrawer
{
    private static readonly string[] Slots = { "first", "second", "third" };
    private const float ClearWidth = 18f;
    private const float Gap = 4f;

    // the slot waiting for a press, if any
    private static Object listeningObject;
    private static string listeningPath;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        // keeps the pressed key from also firing an editor shortcut
        if (listeningPath != null && Event.current.type == EventType.KeyDown)
            Event.current.Use();

        EditorGUI.BeginProperty(position, label, property);
        position = EditorGUI.PrefixLabel(position, label);

        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;

        float width = position.width / Slots.Length;

        for (int i = 0; i < Slots.Length; i++)
        {
            Rect area = new Rect(position.x + width * i, position.y, width - Gap, position.height);
            DrawSlot(area, property.FindPropertyRelative(Slots[i]));
        }

        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }

    private static void DrawSlot(Rect area, SerializedProperty slot)
    {
        SerializedProperty key = slot.FindPropertyRelative("key");
        SerializedProperty mouse = slot.FindPropertyRelative("mouse");
        Object target = slot.serializedObject.targetObject;

        bool listening = listeningObject == target && listeningPath == slot.propertyPath;
        bool bound = key.intValue != (int)Key.None || mouse.intValue != (int)MouseBind.None;

        string text = "-";
        if (listening)
            text = "press...";
        else if (mouse.intValue != (int)MouseBind.None)
            text = "Mouse " + (MouseBind)mouse.intValue;
        else if (key.intValue != (int)Key.None)
            text = ((Key)key.intValue).ToString();

        Rect button = area;
        if (bound)
            button.width -= ClearWidth;

        if (GUI.Button(button, text, EditorStyles.miniButton))
        {
            GUIUtility.keyboardControl = 0;
            Listen(target, slot.propertyPath);
        }

        if (bound && GUI.Button(new Rect(button.xMax, area.y, ClearWidth, area.height), "x", EditorStyles.miniButton))
        {
            StopListening();
            key.intValue = (int)Key.None;
            mouse.intValue = (int)MouseBind.None;
        }
    }

    private static void Listen(Object target, string path)
    {
        StopListening();
        listeningObject = target;
        listeningPath = path;
        InputSystem.onEvent += OnInput;
    }

    private static void StopListening()
    {
        InputSystem.onEvent -= OnInput;
        listeningObject = null;
        listeningPath = null;
        InternalEditorUtility.RepaintAllViews();
    }

    // read from the Input System, because the Inspector's own events never report Shift or Ctrl by themselves
    private static void OnInput(InputEventPtr input, InputDevice device)
    {
        if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>()) return;
        if (!(device is Keyboard) && !(device is Mouse)) return;

        foreach (InputControl control in input.GetAllButtonPresses())
        {
            // only a button that was up until now counts
            if (!(control is ButtonControl button) || button.isPressed) continue;

            if (control is KeyControl keyControl)
            {
                if (keyControl.keyCode == Key.Escape)
                    StopListening();
                else
                    Bind(keyControl.keyCode, MouseBind.None);

                return;
            }

            if (device is Mouse mouse)
            {
                MouseBind pressed = MouseBind.None;
                if (control == mouse.leftButton) pressed = MouseBind.Left;
                else if (control == mouse.rightButton) pressed = MouseBind.Right;
                else if (control == mouse.middleButton) pressed = MouseBind.Middle;
                else if (control == mouse.backButton) pressed = MouseBind.Back;
                else if (control == mouse.forwardButton) pressed = MouseBind.Forward;

                if (pressed == MouseBind.None) continue;

                Bind(Key.None, pressed);
                return;
            }
        }
    }

    private static void Bind(Key key, MouseBind mouse)
    {
        if (listeningObject != null)
        {
            SerializedObject serialized = new SerializedObject(listeningObject);
            SerializedProperty slot = serialized.FindProperty(listeningPath);
            slot.FindPropertyRelative("key").intValue = (int)key;
            slot.FindPropertyRelative("mouse").intValue = (int)mouse;
            serialized.ApplyModifiedProperties();
        }

        StopListening();
    }
}
