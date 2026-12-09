using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// the Inspector for Profile Config: pick or make a profile, read its stats and set its keys
[CustomEditor(typeof(ProfileConfig))]
public class ProfileConfigEditor : Editor
{
    // holds a profile's keys while they are edited, so the keybind rows have something to write to and nothing is stored in the scene
    private class KeysHolder : ScriptableObject
    {
        public PlayerKeybinds keys = new PlayerKeybinds();
    }

    private static readonly string[] Actions = { "forward", "left", "right", "back", "sprint", "jump", "slide", "dash" };
    private const string LastUsedOption = "(last used)";

    private string newName = "";

    // the profile being shown, read again only when its name or file changes
    private ProfileData shown;
    private System.DateTime shownStamp;

    private KeysHolder holder;
    private SerializedObject holderObject;

    private void OnDisable()
    {
        if (holder != null)
            DestroyImmediate(holder);

        holder = null;
        shown = null;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty active = serializedObject.FindProperty("activeProfile");

        DrawPicker(active);
        serializedObject.ApplyModifiedProperties();

        string name = active.stringValue.Length > 0 ? active.stringValue : ProfileStore.LastUsed();

        // while playing, the profile in use is the one to show
        if (Application.isPlaying)
            name = Profiles.Current.name;

        Refresh(name);

        if (shown == null)
        {
            EditorGUILayout.HelpBox("No profile yet. Make one above, or press Play.", MessageType.Info);
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"{shown.name}: {shown.runs} runs recorded", EditorStyles.boldLabel);
        DrawStats();

        EditorGUILayout.Space();
        DrawSprint();

        EditorGUILayout.Space();
        DrawKeys();
    }

    private void DrawPicker(SerializedProperty active)
    {
        List<string> options = Profiles.List();

        if (active.stringValue.Length > 0 && !options.Contains(active.stringValue))
            options.Add(active.stringValue);

        options.Insert(0, LastUsedOption);

        int index = Mathf.Max(0, options.IndexOf(active.stringValue));
        int picked = EditorGUILayout.Popup("Active Profile", index, options.ToArray());

        if (picked != index)
            Select(active, picked == 0 ? "" : options[picked]);

        EditorGUILayout.BeginHorizontal();
        newName = EditorGUILayout.TextField("New Profile", newName);

        using (new EditorGUI.DisabledScope(ProfileStore.CleanName(newName).Length == 0))
        {
            if (GUILayout.Button("Create", GUILayout.Width(70f)))
            {
                Select(active, Profiles.Create(newName));
                newName = "";
                GUIUtility.keyboardControl = 0;
            }
        }

        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Open save folder"))
        {
            Directory.CreateDirectory(ProfileStore.Folder);
            EditorUtility.RevealInFinder(ProfileStore.Folder);
        }
    }

    private static void Select(SerializedProperty active, string name)
    {
        active.stringValue = name;

        if (Application.isPlaying && name.Length > 0)
            Profiles.SetActive(name);
    }

    private void Refresh(string name)
    {
        string path = name.Length > 0 ? ProfileStore.PathOf(name) : "";

        if (path.Length == 0 || !File.Exists(path))
        {
            shown = null;
            return;
        }

        System.DateTime stamp = File.GetLastWriteTimeUtc(path);

        if (shown != null && shown.name == name && stamp == shownStamp)
            return;

        shown = ProfileStore.Load(name);
        shownStamp = stamp;

        if (shown == null)
            return;

        if (holder == null)
        {
            holder = CreateInstance<KeysHolder>();
            holder.hideFlags = HideFlags.DontSave;
        }

        holder.keys = shown.keybinds.Copy();
        holderObject = new SerializedObject(holder);
    }

    private void DrawStats()
    {
        RunRecord last = shown.lastRun;
        RunRecord best = shown.records;
        bool has = shown.hasLastRun;

        Row("", "Last run", "Record", EditorStyles.miniBoldLabel);
        Row("Rooms cleared", has ? last.rooms.ToString() : "-", has ? best.rooms.ToString() : "-");
        Row("Top speed (m/s)", has ? $"{last.topSpeed:0}" : "-", has ? $"{best.topSpeed:0}" : "-");
        Row("Time survived", has ? Clock(last.secondsSurvived) : "-", has ? Clock(best.secondsSurvived) : "-");
        Row("Distance run (m)", has ? $"{last.distance:0}" : "-", has ? $"{best.distance:0}" : "-");
        Row("Jumps", has ? last.jumps.ToString() : "-", has ? best.jumps.ToString() : "-");
        Row("Wall jumps", has ? last.wallJumps.ToString() : "-", has ? best.wallJumps.ToString() : "-");
        Row("Dashes", has ? last.dashes.ToString() : "-", has ? best.dashes.ToString() : "-");
        Row("Wall running (s)", has ? $"{last.wallRunSeconds:0.0}" : "-", has ? $"{best.wallRunSeconds:0.0}" : "-");
        Row("Sliding (s)", has ? $"{last.slideSeconds:0.0}" : "-", has ? $"{best.slideSeconds:0.0}" : "-");
        Row("Times burned", has ? last.timesBurned.ToString() : "-", "");

        if (has)
            EditorGUILayout.LabelField("Last death", $"{last.death}, {last.date}");
    }

    private static void Row(string label, string last, string record, GUIStyle style = null)
    {
        style = style ?? EditorStyles.label;

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, style, GUILayout.Width(EditorGUIUtility.labelWidth));
        EditorGUILayout.LabelField(last, style, GUILayout.Width(80f));
        EditorGUILayout.LabelField(record, style, GUILayout.Width(80f));
        EditorGUILayout.EndHorizontal();
    }

    private static string Clock(float seconds)
    {
        int whole = Mathf.FloorToInt(seconds);
        return $"{whole / 60:00}:{whole % 60:00}";
    }

    private void DrawSprint()
    {
        SprintMode picked = (SprintMode)EditorGUILayout.EnumPopup("Sprint", shown.sprintMode);

        if (picked == shown.sprintMode)
            return;

        Profiles.SaveSprintMode(shown.name, picked);
        shown = null;
        GUIUtility.ExitGUI();
    }

    private void DrawKeys()
    {
        EditorGUILayout.LabelField("Keybinds", EditorStyles.boldLabel);

        if (!shown.hasKeybinds)
        {
            EditorGUILayout.HelpBox("This profile uses the Player's keybinds.", MessageType.None);
            CustomPlayerController player = FindAnyObjectByType<CustomPlayerController>();

            using (new EditorGUI.DisabledScope(player == null))
            {
                if (GUILayout.Button("Give this profile its own keys"))
                {
                    Profiles.SaveKeybinds(shown.name, player.DefaultKeybinds);
                    shown = null;
                    Repaint();
                }
            }

            return;
        }

        holderObject.Update();

        foreach (string action in Actions)
            EditorGUILayout.PropertyField(holderObject.FindProperty("keys." + action));

        holderObject.ApplyModifiedProperties();

        // a key press arrives between repaints, so the change is found by comparing with what is saved
        if (JsonUtility.ToJson(holder.keys) != JsonUtility.ToJson(shown.keybinds))
        {
            Profiles.SaveKeybinds(shown.name, holder.keys);
            shown.keybinds = holder.keys.Copy();
            shownStamp = File.GetLastWriteTimeUtc(ProfileStore.PathOf(shown.name));
        }

        if (GUILayout.Button("Use Player defaults"))
        {
            Profiles.SaveKeybinds(shown.name, null);
            shown = null;
            Repaint();
        }
    }
}
