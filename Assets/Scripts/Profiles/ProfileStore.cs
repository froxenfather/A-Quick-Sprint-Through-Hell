using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// the profile files, one .json per profile in the save folder (outside the project).
// only file work happens here, use Profiles for everything else
public static class ProfileStore
{
    private const int LongestName = 32;

    public static string Folder => Path.Combine(Application.persistentDataPath, "Profiles");

    private static string LastUsedFile => Path.Combine(Folder, "last-used.txt");

    public static string PathOf(string name) => Path.Combine(Folder, name + ".json");

    // a name that is safe to use as a file name, or empty if nothing is left of it
    public static string CleanName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        foreach (char bad in Path.GetInvalidFileNameChars())
            name = name.Replace(bad.ToString(), "");

        name = name.Trim().TrimEnd('.');

        return name.Length > LongestName ? name.Substring(0, LongestName).Trim() : name;
    }

    public static List<string> List()
    {
        List<string> names = new List<string>();

        if (!Directory.Exists(Folder))
            return names;

        foreach (string file in Directory.GetFiles(Folder, "*.json"))
            names.Add(Path.GetFileNameWithoutExtension(file));

        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    // null if there is no such profile, or its file can't be read
    public static ProfileData Load(string name)
    {
        string path = PathOf(name);

        if (!File.Exists(path))
            return null;

        try
        {
            ProfileData data = JsonUtility.FromJson<ProfileData>(File.ReadAllText(path));

            if (data == null)
                throw new InvalidDataException("the file is empty");

            // the file name is what counts, so renaming a file renames the profile
            data.name = name;
            return data;
        }
        catch (Exception error)
        {
            // kept to one side, so a new profile of the same name can't write over it
            string backup = path + ".broken-" + DateTime.Now.Ticks;
            File.Move(path, backup);
            Debug.LogWarning($"The profile '{name}' could not be read ({error.Message}). It was moved to {backup}.");
            return null;
        }
    }

    public static void Save(ProfileData data)
    {
        try
        {
            Directory.CreateDirectory(Folder);

            // written to the side first, so a crash halfway can't leave half a profile
            string path = PathOf(data.name);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));

            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        catch (Exception error)
        {
            Debug.LogError($"The profile '{data.name}' could not be saved: {error.Message}");
        }
    }

    public static string LastUsed()
    {
        return File.Exists(LastUsedFile) ? File.ReadAllText(LastUsedFile).Trim() : "";
    }

    public static void SaveLastUsed(string name)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(LastUsedFile, name);
        }
        catch (Exception error)
        {
            Debug.LogError($"The last used profile could not be saved: {error.Message}");
        }
    }
}
