using UnityEngine;
using UnityEngine.UI;


public class HeartbeatHUD : MonoBehaviour
{
    [SerializeField] private RawImage heart;

    [Min(1)]
    [SerializeField] private int frames = 3;

    [Header("Beat (at normal speed)")]
    [Min(0.01f)]
    [SerializeField] private float animationSeconds = 0.25f;

    [Min(0f)]
    [SerializeField] private float restSeconds = 0.75f;

    [Header("Speeding up")]
    [Min(1f)]
    [SerializeField] private float maxSpeedMultiplier = 3.5f;

    private Conseraph conseraph;
    private bool hasConseraph;

    // how far through the beat we are, from 0 to 1.
    // adding to it each frame (rather than working it out from the time) means a change of speed never makes the heart jump
    private float beat;

    private void Awake()
    {
        if (heart == null)
            heart = GetComponent<RawImage>();

        if (heart == null)
        {
            Debug.LogWarning("HeartbeatHUD needs a Raw Image (put this script on one, or drag one into Heart), so there is no heartbeat.", this);
            enabled = false;
            return;
        }

        conseraph = FindAnyObjectByType<Conseraph>();
        hasConseraph = conseraph != null;
    }

    private void Update()
    {
        // the heart only shows while he is hunting.
        // it starts again from the first heart each time he begins
        bool visible = !hasConseraph || conseraph.Hunting;

        if (heart.enabled != visible)
        {
            heart.enabled = visible;
            beat = 0f;
        }

        if (!visible)
            return;

        beat = (beat + Time.deltaTime * SpeedMultiplier() / (animationSeconds + restSeconds)) % 1f;

        // the first part of the beat plays the hearts in order, the rest rests on the first
        float position = beat * (animationSeconds + restSeconds);
        int frame = 0;

        if (position < animationSeconds)
            frame = Mathf.Min(frames - 1, Mathf.FloorToInt(position / animationSeconds * frames));

        heart.uvRect = new Rect(frame / (float)frames, 0f, 1f / frames, 1f);
    }

    // normal while he isn't hunting or is far away, then faster the closer he gets.
    // 1 at his catch-up distance, maxSpeedMultiplier at his close distance
    private float SpeedMultiplier()
    {
        if (!hasConseraph || !conseraph.Hunting)
            return 1f;

        float closeness = Mathf.InverseLerp(conseraph.CatchUpDistance, conseraph.CloseDistance, conseraph.DistanceToPlayer);

        return Mathf.Lerp(1f, maxSpeedMultiplier, closeness);
    }
}
