using UnityEngine;
using UnityEngine.UI;
// DENY THE LIE
[RequireComponent(typeof(Conseraph))]
public class ParryImpact : MonoBehaviour
{
    [Header("Freeze")]
    [Min(0f)]
    [SerializeField] private float freezeSeconds = 0.15f;

    [Header("Sound")]
    [SerializeField] private AudioClip hitSound;

    [Range(0f, 1f)]
    [SerializeField] private float hitVolume = 1f;

    [Header("Flash")]
    // the colour of the flash (its own opacity is ignored, the strength below decides)
    [SerializeField] private Color flashColor = Color.white;

    [Range(0f, 1f)]
    [SerializeField] private float flashStrength = 0.85f;

    [Min(0.01f)]
    [SerializeField] private float flashFadeSeconds = 0.25f;

    private Conseraph conseraph;

    // a flat 2D source for the hit sound, made at the start if there is a sound
    private AudioSource hitSource;

    private GameObject flashCanvas;
    private CanvasGroup flashGroup;

    // true while time is stopped
    private bool frozen;
    private float freezeTimeLeft;

    // the frame the parry landed in has already run, so the countdown starts on the next one
    private bool freezeJustStarted;

    // the game's speed before the freeze, put back when it ends
    private float previousTimeScale = 1f;

    private void Awake()
    {
        conseraph = GetComponent<Conseraph>();

        if (hitSound != null)
            hitSource = AudioKit.Create2DSource(gameObject, null, false, 1f);

        BuildFlash();
    }

    private void OnEnable()
    {
        conseraph.Parried += OnParried;
    }

    private void OnDisable()
    {
        conseraph.Parried -= OnParried;

        // never leave the game stopped, whatever happens to this object during a freeze
        EndFreeze();
    }

    private void OnDestroy()
    {
        if (flashCanvas != null)
            Destroy(flashCanvas);
    }

    private void OnParried()
    {
        if (hitSource != null)
            hitSource.PlayOneShot(hitSound, hitVolume);

        flashGroup.alpha = flashStrength;

        if (freezeSeconds <= 0f || frozen)
            return;

        frozen = true;
        freezeJustStarted = true;
        freezeTimeLeft = freezeSeconds;

        // a timeScale of 0 would be a paused game if it were already 0, so that is never the speed to come back to
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
    }

    // everything here runs on real time, the game's own time is stopped during the freeze
    private void Update()
    {
        float deltaTime = Time.unscaledDeltaTime;

        if (frozen)
        {
            if (freezeJustStarted)
            {
                freezeJustStarted = false;
                return;
            }

            freezeTimeLeft -= deltaTime;

            if (freezeTimeLeft <= 0f)
                EndFreeze();

            // the flash holds at full while time is stopped and starts to fade once it runs again
            return;
        }

        if (flashGroup.alpha > 0f)
            flashGroup.alpha = Mathf.MoveTowards(flashGroup.alpha, 0f, flashStrength / flashFadeSeconds * deltaTime);
    }

    private void EndFreeze()
    {
        if (!frozen)
            return;

        frozen = false;
        Time.timeScale = previousTimeScale;
    }

    // a full-screen overlay of one flat colour, invisible until a parry.
    // it is its own object, not a child of Conseraph, so his position and size can't touch it
    private void BuildFlash()
    {
        // above the HUD, the burn overlay and the messages, below only the death sequence.
        // it is one flat colour over the whole screen, so it has nothing to scale
        flashGroup = UiKit.BuildOverlay(null, "Parry Flash Canvas", 110, false);
        flashCanvas = flashGroup.gameObject;

        Color color = flashColor;
        color.a = 1f;

        Image image = flashCanvas.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
