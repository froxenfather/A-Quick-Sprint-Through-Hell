using UnityEngine;

// put this on an empty object in the lobby to choose the active profile.
// its Inspector shows the profile's stats and keys (see Assets/Editor/ProfileConfigEditor.cs)
[DefaultExecutionOrder(-100)]
public class ProfileConfig : MonoBehaviour
{
    // leave empty to carry on with the last profile played
    [SerializeField] private string activeProfile = "";

    private void Awake()
    {
        Profiles.ApplyHierarchyChoice(activeProfile);
    }
}
