using UnityEngine;
using UnityEngine.Serialization;

// what a time to be alive
[RequireComponent(typeof(Conseraph))]
public class ConseraphSound : MonoBehaviour
{
    [Header("Toll")]
    [SerializeField] private AudioClip tollClip;

    // the volume when he is right on top of the player
    [FormerlySerializedAs("maxVolume")]
    [Range(0f, 1f)]
    [SerializeField] private float tollMaxVolume = 1f;

    // the volume at the very edge of the hearing range, where the player first begins to hear him
    [FormerlySerializedAs("minVolume")]
    [Range(0f, 1f)]
    [SerializeField] private float tollMinVolume = 0.05f;

    // further from the player than this (meters) he can't be heard at all.
    // between here and the player the volume rises in a straight line from Toll Min Volume to Toll Max Volume
    [FormerlySerializedAs("hearingRange")]
    [Min(0.1f)]
    [SerializeField] private float tollHearingRange = 120f;

    // ENRAGED: while he is enraged he can be heard from much further away, and you can set how loud he is.
    // the hearing distance (meters): the volume still rises in a straight line from Toll Min Volume at this distance to the volume below on top of the player
    [FormerlySerializedAs("enragedHearingRange")]
    [Range(0.1f, 5000f)]
    [SerializeField] private float tollEnragedHearingRange = 600f;

    // the volume when he is right on top of the player, while he is enraged (instead of Toll Max Volume)
    [Range(0f, 1f)]
    [SerializeField] private float tollEnragedMaxVolume = 1f;

    // MANIC (Mania Mode): the same two settings, while he is manic
    [FormerlySerializedAs("manicHearingRange")]
    [Range(0.1f, 20000f)]
    [SerializeField] private float tollManicHearingRange = 10000f;

    // the volume when he is right on top of the player, while he is manic (instead of Toll Max Volume)
    [Range(0f, 1f)]
    [SerializeField] private float tollManicMaxVolume = 1f;
    
    [Min(0f)]
    [SerializeField] private float tollRampSeconds = 3f;

    [Header("Manic warning")]
    [SerializeField] private AudioClip manicSound;

    [Range(0f, 1f)]
    [SerializeField] private float manicMaxVolume = 1f;

    [SerializeField] private bool manicLoopSound = true;

    [Header("Taunt letters")]
    [SerializeField] private AudioClip tauntLetterSound;

    [Range(0f, 1f)]
    [SerializeField] private float tauntLetterVolume = 1f;

    private Conseraph conseraph;

    // the toll: a 3D source, only there if there is a toll clip
    private AudioSource toll;
    private bool hasToll;

    private AudioKit.LevelSound manicSoundPlayer;
    private AudioSource letterSource;

    // the hearing distance and volume in use right now, on their way to the ones for his mode
    private readonly Ramp rangeRamp = new Ramp();
    private readonly Ramp volumeRamp = new Ramp();

    private void Awake()
    {
        conseraph = GetComponent<Conseraph>();

        manicSoundPlayer = new AudioKit.LevelSound(gameObject, manicSound, manicLoopSound);

        if (tauntLetterSound != null)
            letterSource = AudioKit.Create2DSource(gameObject, tauntLetterSound, false, 1f);

        if (tollClip == null)
        {
            Debug.LogWarning("ConseraphSound has no toll clip, so there is no toll sound.", this);
            return;
        }

        hasToll = true;
        toll = CreateTollSource();

        rangeRamp.Set(tollHearingRange);
        volumeRamp.Set(tollMaxVolume);
    }

    private void OnDisable()
    {
        manicSoundPlayer.Stop();
    }

    public void SetManicLevel(float level)
    {
        manicSoundPlayer.Set(level, manicMaxVolume);
    }

    // one letter of a taunt appeared
    public void PlayTauntLetter()
    {
        if (letterSource != null)
            letterSource.PlayOneShot(tauntLetterSound, tauntLetterVolume);
    }

    private void Start()
    {
        if (!conseraph.enabled)
        {
            enabled = false;
            return;
        }

        if (hasToll)
            toll.Play();
    }

    private void Update()
    {
        if (!hasToll)
            return;

        float distance = conseraph.DistanceToPlayer;

        float range = tollHearingRange;
        float maxVolume = tollMaxVolume;

        if (conseraph.Manic)
        {
            range = tollManicHearingRange;
            maxVolume = tollManicMaxVolume;
        }
        else if (conseraph.Enraged)
        {
            range = tollEnragedHearingRange;
            maxVolume = tollEnragedMaxVolume;
        }

        range = rangeRamp.Toward(range, tollRampSeconds, Time.deltaTime);
        maxVolume = volumeRamp.Toward(maxVolume, tollRampSeconds, Time.deltaTime);

        float rangeVolume = distance >= range
            ? 0f
            : Mathf.Lerp(tollMinVolume, maxVolume, 1f - distance / range);

        toll.volume = rangeVolume * conseraph.Visibility;
    }

    // a 3D source on Conseraph, so the sound comes from him and pans toward him
    private AudioSource CreateTollSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = tollClip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.volume = 0f;

        // a flat curve, so Unity doesn't also fade the sound by distance.
        // the doppler effect is off so his speed doesn't bend the pitch
        source.rolloffMode = AudioRolloffMode.Custom;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
        source.dopplerLevel = 0f;

        return source;
    }

    // a number that climbs to a higher target over a set time, and drops to a lower one at once
    private class Ramp
    {
        private float current;
        private float target;
        private float speed;

        public void Set(float value)
        {
            current = value;
            target = value;
        }

        public float Toward(float newTarget, float seconds, float deltaTime)
        {
            if (newTarget <= current || seconds <= 0f)
            {
                Set(newTarget);
                return current;
            }

            // the speed is worked out when the target changes, so the whole climb takes the set time
            if (!Mathf.Approximately(newTarget, target))
            {
                target = newTarget;
                speed = (target - current) / seconds;
            }

            current = Mathf.MoveTowards(current, target, speed * deltaTime);

            return current;
        }
    }
}
