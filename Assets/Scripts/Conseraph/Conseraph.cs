using UnityEngine;

// Can you feel your sins crawling down your back?
[RequireComponent(typeof(SphereCollider))]
public class Conseraph : MonoBehaviour
{
    [Header("AI")]
    [SerializeField] private bool aiEnabled = true;

    [Header("Distances (meters)")]
    [Min(0f)]
    [SerializeField] private float catchUpDistance = 150f;

    [Min(0f)]
    [SerializeField] private float closeDistance = 60f;

    [Header("Speeds (meters per second)")]
    [Min(0f)]
    [SerializeField] private float normalSpeed = 25f;

    [Min(0f)]
    [SerializeField] private float closeSpeed = 20f;

    [Header("Catching up")]
    // how fast his speed grows each second while he is further than catchUpDistance.
    // 1 means it doubles about every 0.7 seconds
    [Min(0f)]
    [SerializeField] private float catchUpGrowth = 1f;

    [Min(0f)]
    [SerializeField] private float maxCatchUpSpeed = 80f;

    [Header("Changing speed (meters per second, every second)")]
    [Min(0f)]
    [SerializeField] private float acceleration = 20f;

    [Min(0f)]
    [SerializeField] private float slowdownRate = 100f;

    [Header("Run start")]
    [Min(0f)]
    [SerializeField] private float startDistanceBelow = 1500f;

    [Header("Fade")]
    [Min(0.01f)]
    [SerializeField] private float fadeSeconds = 1f;

    [Header("Enraged")]
    // when the timer reaches 00:00 he becomes enraged.
    // his speed drops to Enraged Start Speed and then climbs with no top, and the screen turns red.
    // it ends when the timer says you're good.
    // untick this to turn all of that off
    [SerializeField] private bool enragedEnabled = true;

    [Min(0f)]
    [SerializeField] private float enragedStartSpeed = 1f;

    // how much faster he gets each step.
    // every time he is parried this goes up by Parry Step Growth, so it is 1, then 2, then 3...
    [Min(0f)]
    [SerializeField] private float enragedSpeedStep = 1f;

    // how much the step goes up each time he is parried.
    // 1 is 1, 2, 3...  2 is 1, 3, 5...  0 means parries don't change the step
    [Range(0f, 10f)]
    [SerializeField] private float parryStepGrowth = 1f;

    [Min(0.01f)]
    [SerializeField] private float enragedStepSeconds = 0.2f;

    [Min(0.01f)]
    [SerializeField] private float redFadeSeconds = 1f;

    [Range(0f, 1f)]
    [SerializeField] private float rageIntensity = 1f;

    // the red is built up by parrying him, not by time.
    // how red the screen is the moment he becomes enraged, in percent of full red.
    // (Rage Intensity above is still the most it can ever reach)
    [Range(0f, 100f)]
    [SerializeField] private float redStartPercent = 10f;

    // how much redder the screen gets for every time he is parried, in percent of full red.
    // 10 means 10% when he enrages, 20% after the first parry, 30% after the second, and so on up to 100%.
    // the parries add up for the whole run, like his speed step does
    [Range(0f, 100f)]
    [SerializeField] private float redPerParryPercent = 10f;

    [Header("Looking")]
    // how much slower he moves (percent) while you are looking at him.
    // 0 is no change, 50 is half speed, 100 stops him.
    // looking at him is measured the same way as for the parry: how far he is from the middle of the screen
    [Min(0f)]
    [SerializeField] private float lookSlowdownPercent = 0f;

    [Range(0f, 90f)]
    [SerializeField] private float lookSlowdownDegrees = 20f;

    // how much faster he moves (percent) while you are looking the opposite way, with your back to him.
    // 0 is no change, 50 is one and a half times his speed, 100 is double
    [Min(0f)]
    [SerializeField] private float lookAwaySpeedupPercent = 0f;

    // how far from directly opposite him (degrees) you can be looking and still count as looking away, for the speedup.
    // 0 is looking exactly away from him, 90 is anything that isn't facing him at all.
    // bigger is easier to do
    [Range(0f, 90f)]
    [SerializeField] private float lookAwayDegrees = 45f;

    [Header("Mania")]
    // some time after he becomes enraged he goes manic, on his own: every step of his climb is Manic Speed instead of his usual step, and "DIE!!!!!" shows in the middle of the screen (see Conseraph Warnings).
    // it doesn't depend on the music, the music only follows him: with Mania Mode the enrage song plays through once and then loops its final seconds (see MusicPlayer).
    // unticked: he never goes manic, so he can be parried forever
    [SerializeField] private bool maniaMode = true;

    [Min(0f)]
    [SerializeField] private float maniaStartSeconds = 160f;

    // how much faster he gets each step while he is manic, instead of Enraged Speed Step (and its parry growth).
    // the climb carries on from the speed he already had
    [Min(0f)]
    [SerializeField] private float manicSpeed = 100f;

    // how long (seconds) a parry throws him back while he is manic, instead of Knockback Seconds.
    // it only changes him, the player is still thrown at his real speed
    [Min(0.01f)]
    [SerializeField] private float manicKnockbackSeconds = 1f;

    [Header("Parry")]
    // while he is enraged, a dash straight at him makes you immune to him for a moment.
    // if he touches you in that moment he is parried instead of killing you: he is thrown back the way he came and slows to a stop, and you are thrown the way he was moving at the same speed.
    // untick this to turn the parry off
    [SerializeField] private bool parryEnabled = true;

    [Min(0f)]
    [SerializeField] private float parryMinSpeed = 26f;

    [Range(0f, 90f)]
    [SerializeField] private float lookToleranceDegrees = 20f;

    [Range(0f, 90f)]
    [SerializeField] private float dashToleranceDegrees = 25f;

    [Min(0f)]
    [SerializeField] private float parryGraceSeconds = 0.5f;

    // how long he takes to stop after being parried (seconds).
    // he is thrown back at the speed he had and slows in a straight line to 0 over this time, so the faster he was, the further he goes. then his speed starts over and the enraged climb with it
    [Min(0.01f)]
    [SerializeField] private float knockbackSeconds = 1f;

    // how many times harder he is thrown.
    // 1 throws him at the speed he had, 5 throws him five times as fast, so five times as far in the same time.
    // it only changes him, the player is still thrown at his real speed
    [Min(0f)]
    [SerializeField] private float knockbackMultiplier = 1f;

    // the fastest he can be thrown back, however fast he was going and however big the multiplier is.
    // it only changes him, the player is still thrown at his real speed
    [Min(0f)]
    [SerializeField] private float maxKnockbackSpeed = 1000f;
    [SerializeField] private AudioClip parrySound;
    [Range(0f, 1f)]
    [SerializeField] private float parryVolume = 1f;

    [Header("Debug")]
    [SerializeField] private bool testEnrageOnSpawn = false;
    [SerializeField] private bool testAlwaysParried = false;
    [Min(0f)]
    [SerializeField] private float debugStartDistanceBelow = 100f;

    [Header("Live (read only)")]
    [SerializeField] private float currentSpeed;
    [SerializeField] private float distanceToPlayer;
    public event System.Action TouchedPlayer;
    public event System.Action Parried;

    private CustomPlayerController player;
    private CapsuleCollider playerCapsule;
    private CountdownTimerHUD timer;
    private bool hasTimer;

    // the room chain tells him when the run starts, so he can be put below the player
    private RoomChain roomChain;

    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private float visibility;

    // the global number the red full-screen shader reads
    private static readonly int RageAmountId = Shader.PropertyToID("_RageAmount");

    private bool enraged;
    private float enragedElapsed;
    private float enrageSeconds;
    private int parryCount;
    private float climbSpeed;
    private float knockDuration = 1f;
    private int climbSteps;
    private float rage;
    private const float MinFlatAimDistance = 0.5f;
    private Camera playerCamera;
    private bool hasCamera;
    private AudioSource parrySource;
    private bool parrySoundPending;
    private float parryTimeLeft;
    private bool knockedBack;
    private Vector3 knockDirection;
    private float knockSpeed;
    private float knockElapsed;
    private Vector3 lastMoveDirection = Vector3.up;
    private Vector3 PlayerCenter => player.transform.TransformPoint(playerCapsule.center);
    
    public bool Hunting => !aiEnabled || !hasTimer || timer.IsCounting;

    // 1 is fully visible, 0 is invisible
    public float Visibility => visibility;

    public float DistanceToPlayer => Vector3.Distance(transform.position, PlayerCenter);

    public float Speed => currentSpeed;

    // the two distances his speed depends on, so other scripts (the heartbeat) can follow them
    public float CatchUpDistance => catchUpDistance;
    public float CloseDistance => closeDistance;

    // true from the moment the timer reaches 00:00 until it says you're good again
    public bool Enraged => enraged;

    private void Awake()
    {
        GetComponent<SphereCollider>().isTrigger = true;

        // start with a clear screen, whatever a last run left behind
        Shader.SetGlobalFloat(RageAmountId, 0f);

        player = FindAnyObjectByType<CustomPlayerController>();

        if (player == null)
        {
            Debug.LogWarning("Conseraph can't find a CustomPlayerController, so he is switched off.", this);
            enabled = false;
            return;
        }

        // CustomPlayerController requires a capsule collider, so it is always there
        playerCapsule = player.GetComponent<CapsuleCollider>();

        timer = FindAnyObjectByType<CountdownTimerHUD>();
        hasTimer = timer != null;

        roomChain = FindAnyObjectByType<RoomChain>();

        // the camera sits under the player, so he can tell whether the player is looking at him
        playerCamera = player.GetComponentInChildren<Camera>();

        if (playerCamera == null)
            playerCamera = Camera.main;

        hasCamera = playerCamera != null;

        if (parryEnabled && !hasCamera)
            Debug.LogWarning("Conseraph can't find the player's camera, so the parry is switched off.", this);

        if (parrySound != null)
            parrySource = AudioKit.Create2DSource(gameObject, null, false, 1f);

        if (aiEnabled && !hasTimer)
            Debug.LogWarning("Conseraph can't find the countdown timer in this scene, so he hunts from the start. Untick Ai Enabled to keep him still.", this);

        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
            baseColors[i] = renderers[i].color;

        // start in the right state with no fade
        visibility = Hunting ? 1f : 0f;
        ApplyVisibility();
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        Vector3 target = PlayerCenter;
        float distance = Vector3.Distance(transform.position, target);

        distanceToPlayer = distance;

        bool hunting = Hunting;

        UpdateVisibility(hunting, deltaTime);
        UpdateEnraged(deltaTime);
        UpdateRage(deltaTime);

        // the immunity from a dash runs out
        if (parryTimeLeft > 0f)
            parryTimeLeft = Mathf.Max(0f, parryTimeLeft - deltaTime);

        if (!aiEnabled || !hunting)
        {
            currentSpeed = 0f;
            CancelParry();
        }
        else if (knockedBack)
            Knockback(deltaTime);
        else if (enraged)
            Rampage(target, deltaTime);
        else
            Chase(target, distance, deltaTime);
    }

    private void OnEnable()
    {
        if (roomChain != null)
            roomChain.RunStarted += OnRunStarted;

        if (player != null)
            player.Dashed += OnPlayerDashed;
    }

    private void OnDisable()
    {
        if (roomChain != null)
            roomChain.RunStarted -= OnRunStarted;

        if (player != null)
            player.Dashed -= OnPlayerDashed;

        // never leave the screen red
        Shader.SetGlobalFloat(RageAmountId, 0f);
    }
    
    private void OnRunStarted()
    {
        float distanceBelow = roomChain != null && roomChain.DebugMode ? debugStartDistanceBelow : startDistanceBelow;

        transform.position = PlayerCenter + Vector3.down * distanceBelow;
        currentSpeed = 0f;
        CancelParry();
    }

    // enraged from the moment the timer reaches 00:00 until it says you're good again.
    private void UpdateEnraged(float deltaTime)
    {
        bool timerRanOut = testEnrageOnSpawn ? Hunting : hasTimer && timer.IsFinished && timer.IsCounting;
        bool shouldBeEnraged = enragedEnabled && aiEnabled && timerRanOut;

        if (shouldBeEnraged && !enraged)
        {
            enraged = true;
            enrageSeconds = 0f;
            ResetClimb();
        }
        else if (!shouldBeEnraged && enraged)
        {
            // back to normal wherever he is.
            enraged = false;
            enrageSeconds = 0f;
            currentSpeed = normalSpeed;

            // the parry only exists while he is enraged
            CancelParry();
        }

        if (enraged)
        {
            enragedElapsed += deltaTime;
            enrageSeconds += Time.unscaledDeltaTime;
        }
    }
    private void UpdateRage(float deltaTime)
    {
        // while he is enraged the red is Red Start Percent, plus Red Per Parry Percent for every parry so far (never more than full).
        // the screen is clear while he isn't enraged
        float goal = enraged ? Mathf.Clamp01((redStartPercent + parryCount * redPerParryPercent) / 100f) : 0f;

        // it moves toward the goal over Red Fade Seconds, so each parry makes the red climb smoothly
        rage = Mathf.MoveTowards(rage, goal, deltaTime / redFadeSeconds);

        // sent every frame, so a change to Rage Intensity in the Inspector shows even while the screen is fully red
        Shader.SetGlobalFloat(RageAmountId, rage * rageIntensity);
    }

    private void UpdateVisibility(bool hunting, float deltaTime)
    {
        float goal = hunting ? 1f : 0f;

        if (Mathf.Approximately(visibility, goal))
            return;

        visibility = Mathf.MoveTowards(visibility, goal, deltaTime / fadeSeconds);
        ApplyVisibility();
    }

    // every part keeps the color it has in the scene, with its alpha scaled by the fade
    private void ApplyVisibility()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Color color = baseColors[i];
            color.a *= visibility;
            renderers[i].color = color;
        }
    }

    private void Chase(Vector3 target, float distance, float deltaTime)
    {
        if (distance > catchUpDistance)
        {
            // exponential: the faster he goes, the faster he speeds up.
            // it starts from at least his normal speed, so he never creeps from a standstill
            float grown = Mathf.Max(currentSpeed, normalSpeed) * Mathf.Exp(catchUpGrowth * deltaTime);
            currentSpeed = Mathf.Min(maxCatchUpSpeed, grown);
        }
        else
        {
            float targetSpeed = distance < closeDistance ? closeSpeed : normalSpeed;
            float rate = currentSpeed < targetSpeed ? acceleration : slowdownRate;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * deltaTime);
        }

        MoveToward(target, deltaTime);
    }

    // enraged: a stepped climb with no top, one step more every enragedStepSeconds.
    // the zone speeds are ignored, they would fight the climb
    private void Rampage(Vector3 target, float deltaTime)
    {
        // manic: every step is Manic Speed.
        // otherwise each parry makes the step bigger: 1, then 2, then 3...
        float step = Manic ? manicSpeed : enragedSpeedStep + parryCount * parryStepGrowth;

        // only the steps that came due since the last frame are added, so switching to manic carries on from the speed he already has
        int stepsDue = Mathf.FloorToInt(enragedElapsed / enragedStepSeconds);

        climbSpeed += (stepsDue - climbSteps) * step;
        climbSteps = stepsDue;

        currentSpeed = climbSpeed;

        MoveToward(target, deltaTime);
    }

    // the climb starts over: from Enraged Start Speed, with no steps taken
    private void ResetClimb()
    {
        enragedElapsed = 0f;
        climbSteps = 0;
        climbSpeed = enragedStartSpeed;
    }

    // Mania Mode is on
    public bool ManiaMode => maniaMode;
    public int ParryCount => parryCount;
    public float EnrageSeconds => enrageSeconds;
    public bool Manic => enraged && maniaMode && enrageSeconds >= maniaStartSeconds;
    
    private void MoveToward(Vector3 target, float deltaTime)
    {
        Vector3 toTarget = target - transform.position;

        // remember which way he is heading, it is his velocity direction for a parry
        if (toTarget.sqrMagnitude > 0f)
            lastMoveDirection = toTarget.normalized;

        // looking at him slows him, looking away speeds him.
        // it only changes how far he moves, currentSpeed itself stays his real speed for the parry
        transform.position = Vector3.MoveTowards(transform.position, target, currentSpeed * LookSpeedFactor() * deltaTime);
    }

    // 1 normally, below 1 while the player looks at him, above 1 while they look away from him
    private float LookSpeedFactor()
    {
        if (!hasCamera)
            return 1f;

        Transform cameraTransform = playerCamera.transform;
        float angle = Vector3.Angle(cameraTransform.forward, transform.position - cameraTransform.position);

        if (lookSlowdownPercent > 0f && angle <= lookSlowdownDegrees)
            return Mathf.Max(0f, 1f - lookSlowdownPercent / 100f);

        if (lookAwaySpeedupPercent > 0f && angle >= 180f - lookAwayDegrees)
            return 1f + lookAwaySpeedupPercent / 100f;

        return 1f;
    }

    // a dash while he is enraged: if it was aimed at him, you are immune for the glide plus the grace time.
    // both checks are made now, at the moment of the dash
    private void OnPlayerDashed()
    {
        if (!parryEnabled || !hasCamera || !enraged)
            return;

        // too slow: the parry needs real speed behind it
        if (player.DashStartSpeed < parryMinSpeed)
            return;

        // looking at him: he is close to the middle of the screen
        Transform cameraTransform = playerCamera.transform;
        Vector3 fromCamera = transform.position - cameraTransform.position;

        if (Vector3.Angle(cameraTransform.forward, fromCamera) > lookToleranceDegrees)
            return;

        // dashing at him: flattened, the dash points at him.
        // straight above or below him there is no sideways direction, so that passes
        Vector3 flatToHim = transform.position - PlayerCenter;
        flatToHim.y = 0f;

        if (flatToHim.sqrMagnitude > MinFlatAimDistance * MinFlatAimDistance && Vector3.Angle(player.DashDirection, flatToHim) > dashToleranceDegrees)
            return;

        parryTimeLeft = player.DashHangTime + parryGraceSeconds;
    }

    // Knuckle sandwich.
    // The way to fight back against the Lie
    // Parries throw both you and him back!
    private void Parry()
    {
        knockSpeed = Mathf.Min(currentSpeed * knockbackMultiplier, maxKnockbackSpeed);
        knockDirection = -lastMoveDirection;

        // decided now, so it can't change halfway through the flight
        knockDuration = Manic ? manicKnockbackSeconds : knockbackSeconds;
        knockElapsed = 0f;
        knockedBack = true;
        parryTimeLeft = 0f;

        // the next climb has a bigger step
        parryCount++;

        // the player is thrown exactly the way he was moving, up or down included, at his speed.
        // it replaces their whole velocity
        player.SetVelocity(lastMoveDirection * currentSpeed);

        parrySoundPending = true;

        Parried?.Invoke();
    }

    private void Knockback(float deltaTime)
    {
        // time is stopped (the freeze frame): wait.
        // the frame that stopped it still has its old deltaTime, so the scale itself is checked
        if (Time.timeScale <= 0f)
            return;

        // the sound waits for the first step that really moves him, which is the first after the freeze
        if (parrySoundPending && deltaTime > 0f)
        {
            parrySoundPending = false;

            if (parrySource != null)
                parrySource.PlayOneShot(parrySound, parryVolume);
        }

        knockElapsed += deltaTime;

        float progress = Mathf.Clamp01(knockElapsed / knockDuration);
        currentSpeed = knockSpeed * (1f - progress);
        transform.position += knockDirection * currentSpeed * deltaTime;

        if (progress >= 1f)
        {
            knockedBack = false;
            currentSpeed = 0f;
            ResetClimb();
        }
    }

    private void CancelParry()
    {
        parryTimeLeft = 0f;
        knockedBack = false;
        parrySoundPending = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        HandleTouch(other);
    }

    // he can be harmless while the player is already inside him (the parry, the flight), and no new Enter comes when that ends.
    // so staying inside counts as touching too
    private void OnTriggerStay(Collider other)
    {
        HandleTouch(other);
    }

    private void HandleTouch(Collider other)
    {
        if (!Hunting)
            return;

        if (other.GetComponentInParent<CustomPlayerController>() == null)
            return;

        // dashed at him while he is enraged: he is parried instead of killing
        // (Test Always Parried skips the dash: touching him is enough, but not again while he is flying back)
        if (enraged && (parryTimeLeft > 0f || (testAlwaysParried && !knockedBack)))
        {
            Parry();
            return;
        }

        // flying back from a parry he can't hurt anyone
        if (knockedBack)
            return;

        TouchedPlayer?.Invoke();
    }
}
