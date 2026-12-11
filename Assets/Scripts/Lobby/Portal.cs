using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

[RequireComponent(typeof(Collider))]
public class Portal : MonoBehaviour
{
    // the scene to go to.
    // it has to be in Build Settings (File > Build Profiles, or Build Settings)
    [SerializeField] private string nextSceneName = "TheFactory";

    // one of these is picked at random each time and played full screen, with sound, while the next scene loads
    // empty slots are ignored.
    // leave them all empty to skip the video
    [SerializeField] private VideoClip[] introVideos = new VideoClip[5];

    [Min(0f)]
    [SerializeField] private float fadeInSeconds = 1f;

    private bool triggered;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    // a random video from the filled slots, or none if they are all empty
    private VideoClip PickVideo()
    {
        List<VideoClip> filled = new List<VideoClip>();

        if (introVideos != null)
        {
            foreach (VideoClip clip in introVideos)
            {
                if (clip != null)
                    filled.Add(clip);
            }
        }

        return filled.Count > 0 ? filled[Random.Range(0, filled.Count)] : null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered)
            return;

        CustomPlayerController player = other.GetComponentInParent<CustomPlayerController>();

        if (player == null)
            return;

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError($"Portal can't load scene '{nextSceneName}'. Add it to Build Settings (File > Build Profiles) and check the name.", this);
            return;
        }

        triggered = true;

        // freeze the player where they are, they are about to be replaced by the next scene's player
        player.enabled = false;

        PlayerLook look = player.GetComponent<PlayerLook>();

        if (look != null)
            look.enabled = false;

        // this object is in the lobby, which gets unloaded, so the rest runs on an object that survives the scene change
        GameStartSequence.Begin(nextSceneName, PickVideo(), fadeInSeconds);
    }
}
