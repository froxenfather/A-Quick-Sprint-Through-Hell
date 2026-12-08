using System;
using System.Collections.Generic;
using UnityEngine;

// the one thing the game talks to about profiles: which one is active, and saving to it.
// a settings menu only needs List, Create, SetActive, SaveKeybinds and SaveSprintMode
public static class Profiles
{
    // the profile made for someone who has none yet
    public const string DefaultName = "Player";

    private static ProfileData current;
    private static bool hierarchyApplied;

    // raised after the active profile is switched or something in it is saved
    public static event Action Changed;

    // the active profile, loaded the first time it is asked for
    public static ProfileData Current
    {
        get
        {
            if (current == null)
                current = LoadStartingProfile();

            return current;
        }
    }

    public static List<string> List() => ProfileStore.List();

    // makes the profile if there isn't one by that name yet, and returns the name it got
    public static string Create(string name)
    {
        return LoadOrCreate(name).name;
    }

    public static void SetActive(string name)
    {
        current = LoadOrCreate(name);
        ProfileStore.SaveLastUsed(current.name);
        Changed?.Invoke();
    }

    // the name picked on Profile Config.
    // only the first one in a Play session counts, so going back to the lobby doesn't undo a switch made later
    public static void ApplyHierarchyChoice(string name)
    {
        if (hierarchyApplied)
            return;

        hierarchyApplied = true;

        if (!string.IsNullOrWhiteSpace(name))
            SetActive(name);
    }

    public static void RecordRun(RunRecord run)
    {
        ProfileData profile = Current;

        profile.runs++;
        profile.hasLastRun = true;
        profile.lastRun = run;
        profile.records.KeepBest(run);

        ProfileStore.Save(profile);
        Changed?.Invoke();
    }

    public static void SaveSprintMode(string name, SprintMode mode)
    {
        bool isCurrent = Application.isPlaying && current != null && current.name == name;
        ProfileData profile = isCurrent ? current : LoadOrCreate(name);

        profile.sprintMode = mode;
        ProfileStore.Save(profile);

        if (isCurrent)
            Changed?.Invoke();
    }

    // keys of null takes the profile back to the Player's own keybinds
    public static void SaveKeybinds(string name, PlayerKeybinds keys)
    {
        bool isCurrent = Application.isPlaying && current != null && current.name == name;
        ProfileData profile = isCurrent ? current : LoadOrCreate(name);

        profile.hasKeybinds = keys != null;
        profile.keybinds = keys != null ? keys.Copy() : new PlayerKeybinds();

        ProfileStore.Save(profile);

        if (isCurrent)
            Changed?.Invoke();
    }

    private static ProfileData LoadStartingProfile()
    {
        string name = ProfileStore.LastUsed();

        if (name.Length == 0 || ProfileStore.Load(name) == null)
        {
            List<string> names = ProfileStore.List();
            name = names.Count > 0 ? names[0] : DefaultName;
        }

        ProfileData profile = LoadOrCreate(name);
        ProfileStore.SaveLastUsed(profile.name);
        return profile;
    }

    private static ProfileData LoadOrCreate(string name)
    {
        name = ProfileStore.CleanName(name);

        if (name.Length == 0)
            name = DefaultName;

        ProfileData profile = ProfileStore.Load(name);

        if (profile == null)
        {
            profile = new ProfileData { name = name };
            ProfileStore.Save(profile);
        }

        return profile;
    }

    // the editor can keep static values from one Play session to the next, so every Play session starts clean
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        current = null;
        hierarchyApplied = false;
        Changed = null;
    }
}
