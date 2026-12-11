using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder;

// main Driving Engine for the game!
// spawns rooms one after another.
// each new room is moved and rotated so its Entry gate lands exactly on the previous room's Exit gate, so the rooms connect no matter how they are shaped or how high their gates are
// which room comes next is decided by RoomPlanner: weighted picks from the room lists, up and down sections, and a check that a room never overlaps one that already exists
// the first room's Entry goes at this object's position and rotation.
// keep this object's scale at (1, 1, 1)
public class RoomChain : MonoBehaviour
{
    [Header("Start")]
    [SerializeField] private Room starterRoom;

    // the player starts this far (meters) straight up from the starter room's Entry gate...
    [SerializeField] private float spawnHeightAboveEntry = 100f;

    // ...and this far in front of it along the gate's blue arrow, facing the arrow and looking straight down
    [SerializeField] private float spawnDistanceInFront = 1f;

    [Header("Music")]
    [SerializeField] private MusicPlayer musicPlayer;

    [Header("Tutorial")]
    [SerializeField] private bool tutorialEnabled = true;
    
    [SerializeField] private Room[] tutorialRooms = new Room[0];
    
    [Header("Rooms (safe rooms)")]
    [SerializeField] private RoomEntry[] safeRooms;

   
    [Header("Safe room goals (0 = off)")]
    [Min(0)]
    [SerializeField] private int roomsToFirstSafeRoom = 0;

    [Min(0)]
    [SerializeField] private int extraRoomsPerSafeRoom = 5;

  
    [Header("Finale (needs safe room goals)")]
    [Min(0)]
    [SerializeField] private int finaleDoor = 100;

    [SerializeField] private Room finaleRoom;


    [Header("Hallway before safe room (needs safe room goals)")]
    [SerializeField] private Room safeRoomHallway;

    // each list has a weight box beside every room: 1 is normal, 0.5 is half as likely, 4 is four times as likely, 0 means never
    [Header("Rooms (normal level)")]
    [SerializeField] private RoomEntry[] forwardRooms;
    [SerializeField] private RoomEntry[] turnRooms;

    // a transition room starts an up or down section (its Exit gate should point up or down)
    [SerializeField] private RoomEntry[] upTransitions;
    [SerializeField] private RoomEntry[] downTransitions;

    [Header("Rooms (inside an up or down section)")]
    [SerializeField] private RoomEntry[] upRooms;

    [SerializeField] private RoomEntry[] upReturns;

    [SerializeField] private RoomEntry[] downRooms;
    [SerializeField] private RoomEntry[] downReturns;

    [Header("Up/Down Configuration")]
    [Min(1)]
    [SerializeField] private int sectionRoomsMin = 1;

    [Min(1)]
    [SerializeField] private int sectionRoomsMax = 3;

    // 0 means pick a new random seed every run (it is printed to the Console, so you can reuse it to repeat a run)
    [Header("Randomness")]
    [SerializeField] private int seed = 0;

    // chance that a room is flipped left-to-right (across its Entry gate's forward direction) when it is spawned
    // only rooms with Can Mirror turned on are ever flipped
    [Range(0f, 1f)]
    [SerializeField] private float mirrorChance = 0.5f;

    // how much of its weight a room loses when it is placed, so it is less likely to come back soon.
    // 0.9 leaves it a tenth of its weight, 0 turns this off
    [Range(0f, 1f)]
    [SerializeField] private float weightLostWhenPlaced = 0.9f;

    // how much of its weight it gets back for every room placed after it, never going above the weight in its list.
    // 0.03 means a room that lost 0.9 is back to normal 30 rooms later
    [Range(0f, 1f)]
    [SerializeField] private float weightRegainedPerRoom = 0.03f;

    // how far (meters) in front of a room's Exit door the next room's Entry door goes.
    // the gate frames are 1 m deep, so 1 makes them touch face to face and 0 puts them on the same spot
    [Header("Gate spacing")]
    [Min(0f)]
    [SerializeField] private float gateDepth = 1f;

    // a new room is only allowed if its footprint and this clear space in front of its Exit (width, height, length) are free
    // that way every room leaves space for at least one more, and the generator never paints itself into a corner
    [Header("Overlap safeguard")]
    [SerializeField] private Vector3 exitClearanceSize = new Vector3(30f, 30f, 30f);

    // how far (meters) a new room's footprint may reach back over the room it connects to (their gates meet and the frames overlap by design)
    // a new room is tested pushed forward by this much, so raise it if the footprints stick out far past the gates
    [Min(0f)]
    [SerializeField] private float gateTolerance = 5f;

    [Min(0f)]
    [SerializeField] private float overlapTolerance = 0.25f;

    [Min(0)]
    [SerializeField] private int maxBacktracks = 6;

    [Header("Streaming")]
    [SerializeField] private Transform player;

    [Min(1)]
    [SerializeField] private int roomsAhead = 3;

    [Min(0)]
    [SerializeField] private int roomsBehind = 1;

    [Header("Gate colors")]
    [SerializeField] private bool cautionGates = true;

    [SerializeField] private Material gateMaterial;

    [Header("Entry seal")]
    [SerializeField] private Material sealMaterial;

    [Min(0.01f)]
    [SerializeField] private float sealThickness = 1f;

    
    [Min(0)]
    [SerializeField] private int sealRoomsBehind = 1;


    [Min(0f)]
    [SerializeField] private float sealDistance = 2f;

    // experimental: the factory walls and floors get a little more worn with every room the player clears, starting clean each run.
    // only materials using the Factory Plates shader show it
    [Header("Experimental: factory wear")]
    [SerializeField] private bool wearOverTime = false;

    // how much is added per room counted, on top of what the material already has.
    // 0.004 is 0.12 after 30 rooms and 0.4 after 100
    [Min(0f)]
    [SerializeField] private float rustPerRoom = 0.003f;
    [Min(0f)]
    [SerializeField] private float grimePerRoom = 0.004f;
    [Min(0f)]
    [SerializeField] private float dripsPerRoom = 0.004f;

    [Min(0f)]
    [SerializeField] private float mostWearAdded = 1f;

    // read by the Factory Plates shader
    private static readonly int RustAdded = Shader.PropertyToID("_FactoryRustAdded");
    private static readonly int GrimeAdded = Shader.PropertyToID("_FactoryGrimeAdded");
    private static readonly int DripsAdded = Shader.PropertyToID("_FactoryDripsAdded");

    [Header("Debug")]
    [SerializeField] private bool debugMode = false;

    [Min(1f)]
    [SerializeField] private float debugTimerSeconds = 5f;

    [SerializeField] private bool drawFootprints = false;

    [SerializeField] private bool showGateGizmos = true;

    // how many rooms Simulate Rooms places (right-click the RoomChain component to run it)
    [Min(1)]
    [SerializeField] private int simulateRooms = 200;

    // the GUID of Assets/Materials/caution_stripes.mat
    private const string CautionMaterialGuid = "f5840fd810bb4eca8cab6144c5f23efc";

    // the most rooms one frame may try to spawn (including taking rooms back), see BuildAhead
    private const int MaxSpawnAttemptsPerFrame = 16;

    private readonly List<Room> rooms = new List<Room>();
    private RoomPlanner planner;
    private bool warnedAboutAttempts;

    // the last Simulate Rooms run, kept so its footprints can be drawn in the Scene view
    private RoomPlanner simulated;

    // how many rooms the player has gone all the way through (crossed the Exit gate of)
    // the room the player is in right now is rooms[passedCount]
    private int passedCount;

    // how many rooms the player has gone through in total, for the HUD.
    // unlike passedCount it never goes down when old rooms are deleted
    public int RoomsPassed { get; private set; }

    // debug mode (see the Debug section).
    // the countdown timer reads these when it starts
    public bool DebugMode => debugMode;
    public float DebugTimerSeconds => debugTimerSeconds;

    // fired the first time the player goes through the starter room's Exit (out of the chute)
    public event System.Action StarterExited;

    // fired when the run starts: the player left a safe room (or the starter room, when there is no tutorial).
    // the music, the countdown timer and Conseraph's hunt all start from this
    public event System.Action RunStarted;

    // fired when the player goes into a safe room.
    // the countdown timer says you're good and Conseraph is paused
    public event System.Action SafeRoomEntered;

    // fired every time the player goes into a room (the room they are now in).
    // the tutorial messages on the screen use this
    public event System.Action<Room> RoomEntered;

    // true while the run is going: from leaving a safe room until the next one is entered
    public bool RunActive { get; private set; }

    // fired every time the player clears a room (goes through its Exit), not counting the starter room.
    // the player's burn heals one level for each
    public event System.Action RoomCleared;

    // how many rooms have had their Entry sealed.
    // rooms are sealed in order, oldest first
    private int sealedCount;

    // the starter room is room 0 and does not count toward RoomsPassed
    private bool hasStarter;
    private bool starterPassed;

    // the room prefabs that have already been warned about having no footprint, so each warns once
    private readonly HashSet<Room> warnedNoBounds = new HashSet<Room>();

    // the tutorial is on and has at least one room, and how many of its rooms have been built so far
    private bool hasTutorial;
    private int nextTutorial;

    // the tutorial is off and there are safe rooms, so a safe room has to be built first.
    // it goes false once that room has been built (or couldn't be)
    private bool safeRoomPending;

    // the run waits for the player to leave a safe room.
    // false means there is nothing to wait for, so leaving the starter room starts it
    private bool startsAtSafeRoom;

    private void OnEnable()
    {
        RoomGate.ShowGizmos = showGateGizmos;
    }

    private void OnDisable()
    {
        // shader values outlive the scene, so they are cleared or the next one would start worn
        SetWear(0);
    }

    // the wear for this many rooms into the run
    private void SetWear(int roomsIn)
    {
        int rooms = wearOverTime ? roomsIn : 0;

        Shader.SetGlobalFloat(RustAdded, Mathf.Min(rooms * rustPerRoom, mostWearAdded));
        Shader.SetGlobalFloat(GrimeAdded, Mathf.Min(rooms * grimePerRoom, mostWearAdded));
        Shader.SetGlobalFloat(DripsAdded, Mathf.Min(rooms * dripsPerRoom, mostWearAdded));
    }

    private void OnValidate()
    {
        RoomGate.ShowGizmos = showGateGizmos;

#if UNITY_EDITOR
        // found by the material's GUID, so renaming or moving it is fine
        if (gateMaterial == null)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(CautionMaterialGuid);

            if (!string.IsNullOrEmpty(path))
                gateMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        }
#endif

        sectionRoomsMax = Mathf.Max(sectionRoomsMin, sectionRoomsMax);
    }

    private void Start()
    {
        // every run starts clean
        SetWear(0);

        int usedSeed = seed != 0 ? seed : System.Environment.TickCount;
        Debug.Log($"RoomChain seed: {usedSeed}");

        if (musicPlayer == null)
            musicPlayer = GetComponent<MusicPlayer>();

        if (musicPlayer == null)
            musicPlayer = FindAnyObjectByType<MusicPlayer>();

        if (musicPlayer == null)
            Debug.LogWarning("RoomChain can't find a MusicPlayer in this scene, so there is no music. Add one (Add Component > Music Player) to this object.", this);

        // so it is never left on by accident
        if (debugMode)
            Debug.LogWarning($"RoomChain debug mode is ON: the timer starts at {debugTimerSeconds} seconds and the song doesn't play. Untick Debug Mode on the RoomChain for the real game.", this);

        planner = CreatePlanner(new System.Random(usedSeed));

        if (roomsToFirstSafeRoom > 0 && finaleDoor > 0 && finaleRoom == null)
            Debug.LogWarning($"RoomChain has no Finale Room, so there is no finale at door {finaleDoor} and safe rooms carry on past it.", this);

        if (!planner.HasLevelRooms())
        {
            Debug.LogError("RoomChain has no rooms to pick from. Add rooms (with a weight above 0) to Forward Rooms, Turn Rooms or the transition lists.", this);
            enabled = false;
            return;
        }

        if (player == null)
        {
            CustomPlayerController controller = FindAnyObjectByType<CustomPlayerController>();

            if (controller != null)
                player = controller.transform;
        }

        if (starterRoom != null)
        {
            if (planner.PlanStarter(starterRoom, out PlannedRoom starterPlan) && SpawnPlanned(starterPlan))
                hasStarter = true;
            else
                Debug.LogError($"The starter room '{starterRoom.name}' could not be placed (does it have an Entry and an Exit gate?). Starting with a normal room instead.", this);
        }

        CheckTutorial();

        BuildAhead();

        if (hasStarter)
            PlacePlayerAtStart();
    }

    // works out how the game opens: the tutorial rooms, a guaranteed safe room (tutorial off), or neither.
    // it warns if the tutorial doesn't end in a safe room (the run would never start)
    private void CheckTutorial()
    {
        // the checkbox decides, unless the player took the tutorial orb in the lobby.
        // the orb only counts for this one load, and asking for it uses it up even if the checkbox was already on
        bool orbTaken = TutorialChoice.Consume();
        bool useTutorial = tutorialEnabled || orbTaken;

        if (orbTaken && !tutorialEnabled)
            Debug.Log("The tutorial orb was taken in the lobby, so the tutorial is on for this run.", this);

        Room last = null;

        if (useTutorial && tutorialRooms != null)
        {
            foreach (Room room in tutorialRooms)
            {
                if (room != null)
                    last = room;
            }
        }

        hasTutorial = last != null;

        if (hasTutorial && !last.IsSafeRoom)
            Debug.LogWarning($"The last tutorial room '{last.name}' is not a safe room, so the run will never start. Tick Safe Room on its Room component.", this);

        // with the tutorial off, the first room after the chute is a safe room
        if (!useTutorial)
        {
            safeRoomPending = HasSafeRooms();

            if (!safeRoomPending)
                Debug.LogWarning("The tutorial is off but the Safe Rooms list has no room with a weight above 0, so there is no safe room to start with. The run starts when the player leaves the starter room.", this);
        }

        startsAtSafeRoom = hasTutorial || safeRoomPending;
    }

    private bool HasSafeRooms()
    {
        if (safeRooms == null)
            return false;

        foreach (RoomEntry entry in safeRooms)
        {
            if (entry != null && entry.room != null && entry.weight > 0f)
                return true;
        }

        return false;
    }

    // swaps the material of every gate in a room for the gate material
    private void ApplyGateMaterial(Room room)
    {
        Material material = gateMaterial != null ? gateMaterial : BuiltinMaterials.defaultMaterial;

        foreach (RoomGate gate in room.GetComponentsInChildren<RoomGate>(true))
        {
            foreach (MeshRenderer meshRenderer in gate.GetComponentsInChildren<MeshRenderer>(true))
                meshRenderer.sharedMaterial = material;
        }
    }

    // puts the player above the starter room's Entry, facing along its blue arrow and looking straight down
    private void PlacePlayerAtStart()
    {
        RoomGate entry = rooms[0].Entry;
        Vector3 forward = entry.WorldForward;

        CustomPlayerController controller = player != null ? player.GetComponent<CustomPlayerController>() : null;

        if (controller == null)
        {
            Debug.LogWarning("No player found, so it was not moved to the start.", this);
            return;
        }

        controller.Teleport(entry.transform.position + Vector3.up * spawnHeightAboveEntry + forward * spawnDistanceInFront);

        PlayerLook look = player.GetComponent<PlayerLook>();

        if (look != null)
            look.SetLook(forward, 89f);
    }

    private void Update()
    {
        if (player == null || rooms.Count == 0)
            return;

        // a room counts as passed once the player is in front of its Exit gate
        while (passedCount < rooms.Count && HasPassed(rooms[passedCount].Exit))
        {
            Room left = rooms[passedCount];
            passedCount++;

            // the next room is always built ahead already, so this is the room the player just went into
            Room entered = passedCount < rooms.Count ? rooms[passedCount] : null;

            OnRoomPassed(left, entered);
        }

        // close the way back behind the player
        while (sealedCount < rooms.Count && ShouldSeal(sealedCount))
        {
            rooms[sealedCount].SealEntry(sealMaterial, sealThickness);
            sealedCount++;
        }

        BuildAhead();
        RemoveOldRooms();
    }

    // the player went through the Exit of left, and is now in entered
    private void OnRoomPassed(Room left, Room entered)
    {
        // the first room passed is the starter room (the chute), which is not counted and heals nothing
        if (hasStarter && !starterPassed)
        {
            starterPassed = true;
            StarterExited?.Invoke();

            // with no tutorial and no safe room to wait for, leaving the chute starts the run
            if (!startsAtSafeRoom)
                StartRun();
        }
        else
        {
            // only rooms of a running game count: never a tutorial room, and never a safe room
            if (RunActive && !left.IsSafeRoom)
            {
                RoomsPassed += left.RoomsCounted;
                SetWear(RoomsPassed);
            }

            RoomCleared?.Invoke();
        }

        // coming out of a safe room starts the run (or restarts it)
        if (left.IsSafeRoom)
            StartRun();

        // going into a safe room pauses it
        if (entered != null && entered.IsSafeRoom)
            PauseRun();

        if (entered != null)
            RoomEntered?.Invoke(entered);
    }

    // the run starts: the music, the timer, and Conseraph's hunt.
    // the same thing every time, whether it is the first safe room or a later one
    private void StartRun()
    {
        RunActive = true;

        // debug mode keeps the music quiet
        if (musicPlayer != null && !debugMode)
            musicPlayer.PlayRunMusic();

        RunStarted?.Invoke();
    }

    // the player is in a safe room: the timer says you're good and Conseraph is paused.
    // the run music fades out and stops
    private void PauseRun()
    {
        RunActive = false;

        if (musicPlayer != null)
            musicPlayer.StopRunMusic();

        SafeRoomEntered?.Invoke();
    }

    private bool ShouldSeal(int roomIndex)
    {
        if (sealRoomsBehind == 0)
            return IsPastBy(rooms[roomIndex].Entry, sealDistance);

        // passedCount is the room the player is in, so this is how many rooms behind the player this one is
        return passedCount - roomIndex >= sealRoomsBehind;
    }

    // true when the player is at least this far in front of the gate (on the side its arrow points to)
    private bool IsPastBy(RoomGate gate, float distance)
    {
        Vector3 toPlayer = player.position - gate.transform.position;

        return Vector3.Dot(toPlayer, gate.WorldForward) > distance;
    }

    // the footprint is a box for each piece of the room (walls, floors), so a point in the middle of the room is inside none of them.
    // the room's bounds are the one box around all of them, in the room's own space
    private void StoreBounds(Room room, RoomFootprint footprint)
    {
        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool any = false;

        foreach (BoxCollider box in footprint.GetComponentsInChildren<BoxCollider>(true))
        {
            Vector3 half = box.size * 0.5f;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = box.center + new Vector3(
                    (i & 1) == 0 ? -half.x : half.x,
                    (i & 2) == 0 ? -half.y : half.y,
                    (i & 4) == 0 ? -half.z : half.z);

                Vector3 inRoom = room.transform.InverseTransformPoint(box.transform.TransformPoint(corner));

                min = Vector3.Min(min, inRoom);
                max = Vector3.Max(max, inRoom);
                any = true;
            }
        }

        if (any)
            room.SetBounds(min, max);
    }

    // whether a point (the player) is inside the room they are in, or the one before or after it.
    // the neighbours are included so going through a gate, or back through an open entrance, never counts as leaving.
    // margin is extra space all round (meters).
    // if the room they are in has no bounds it can't be judged, so this says yes
    public bool IsInsideBounds(Vector3 point, float margin)
    {
        if (passedCount >= rooms.Count || !rooms[passedCount].HasBounds)
            return true;

        for (int i = passedCount - 1; i <= passedCount + 1; i++)
        {
            if (i < 0 || i >= rooms.Count)
                continue;

            if (rooms[i].HasBounds && rooms[i].Contains(point, margin))
                return true;
        }

        return false;
    }

    // in front of the gate means on the side its arrow points to
    private bool HasPassed(RoomGate gate)
    {
        Vector3 toPlayer = player.position - gate.transform.position;

        return Vector3.Dot(toPlayer, gate.WorldForward) > 0f;
    }

    private void BuildAhead()
    {
        int attempts = 0;

        // the finale room is the end of the chain, so nothing is built after it
        while (rooms.Count < passedCount + 1 + roomsAhead && !planner.FinalePlaced)
        {
            // a hard limit on the work done in one frame, so a layout that nothing fits (or a bug) can never freeze the editor
            // taking rooms back to find a better one can make this loop run more times than there are rooms to build
            if (attempts++ >= MaxSpawnAttemptsPerFrame)
            {
                if (!warnedAboutAttempts)
                {
                    warnedAboutAttempts = true;
                    Debug.LogWarning($"RoomChain tried {MaxSpawnAttemptsPerFrame} times in one frame and still has rooms to build ahead. It will keep trying on the next frames. The rooms and footprints may not fit together, run Simulate Rooms to see why.", this);
                }

                return;
            }

            // stop instead of looping forever if a room could not be spawned
            if (!SpawnNext())
            {
                enabled = false;
                return;
            }
        }
    }

    // the next tutorial room, placed exactly where the chain ends.
    // an empty slot is skipped
    private bool SpawnTutorial()
    {
        Room prefab = tutorialRooms[nextTutorial];
        nextTutorial++;

        if (prefab == null)
        {
            Debug.LogWarning($"Tutorial Rooms slot {nextTutorial - 1} is empty, so it is skipped.", this);
            return true;
        }

        if (!planner.PlanFixed(prefab, out PlannedRoom plan))
        {
            Debug.LogError($"The tutorial room '{prefab.name}' could not be placed (does it have an Entry and an Exit gate?).", this);
            return false;
        }

        return SpawnPlanned(plan);
    }

    // the first room after the chute when the tutorial is off: one of the safe rooms.
    // if it can't be placed the run falls back to starting at the chute exit, so it can never get stuck waiting for a safe room that isn't there
    private bool SpawnFirstSafeRoom()
    {
        safeRoomPending = false;

        if (!planner.TryPlanSafeRoom(out PlannedRoom plan))
        {
            Debug.LogError("RoomChain could not place a safe room as the first room, so the run starts when the player leaves the starter room.", this);
            startsAtSafeRoom = false;
            return true;
        }

        return SpawnPlanned(plan);
    }

    private bool SpawnNext()
    {
        // the tutorial rooms come first, in order, before anything random
        if (hasTutorial && nextTutorial < tutorialRooms.Length)
            return SpawnTutorial();

        // with the tutorial off, the first room is a safe room
        if (safeRoomPending)
            return SpawnFirstSafeRoom();

        // the planner never touches a room the player has reached: rooms after passedCount can be taken back if nothing fits
        if (!planner.TryPlanNext(passedCount, out PlannedRoom plan, out int removed))
        {
            Debug.LogError("RoomChain could not find any room to spawn next. Check that the lists for the current section have rooms with a weight above 0.", this);
            return false;
        }

        // the planner stepped back to find a room that fits, so take the same rooms away here
        for (int i = 0; i < removed; i++)
        {
            Room taken = rooms[rooms.Count - 1];
            rooms.RemoveAt(rooms.Count - 1);

            taken.gameObject.SetActive(false);
            Destroy(taken.gameObject);
        }

        return SpawnPlanned(plan);
    }

    // builds the room the planner worked out.
    // false if the prefab has no Entry or Exit (the planner then forgets it)
    private bool SpawnPlanned(PlannedRoom plan)
    {
        Room room = Instantiate(plan.prefab, transform);

        // the footprint boxes were only for the planner, they must not exist in the game
        RoomFootprint footprint = room.GetComponentInChildren<RoomFootprint>(true);

        if (footprint != null)
        {
            // the room's bounds come from the footprint, so they are worked out before it goes
            StoreBounds(room, footprint);

            footprint.gameObject.SetActive(false);
            Destroy(footprint.gameObject);
        }

        if (!room.HasBounds && warnedNoBounds.Add(plan.prefab))
            Debug.LogWarning($"Room '{plan.prefab.name}' has no footprint, so a player falling out of it can't be detected. Open it and use the Room's context menu: Create Footprint From Renderers.", plan.prefab);

        room.SetRoomsCounted(plan.roomsCounted);

        // Room.Awake has already looked for the gates, and logged the problem if there is one
        if (room.Entry == null || room.Exit == null)
        {
            Destroy(room.gameObject);
            planner.DropLast();
            return false;
        }

        // the planner worked out exactly where this room goes when it checked that it fits
        room.transform.SetPositionAndRotation(plan.rootPosition, plan.rootRotation);
        room.transform.localScale = plan.flip;

        // a room from the Safe Rooms list is a safe room, whatever its own box says
        if (plan.category == RoomCategory.SafeRooms)
            room.MarkAsSafe();

        if (cautionGates)
            ApplyGateMaterial(room);

        rooms.Add(room);

        return true;
    }

    private void RemoveOldRooms()
    {
        while (passedCount > roomsBehind)
        {
            Destroy(rooms[0].gameObject);
            rooms.RemoveAt(0);
            planner.RemoveOldest();
            passedCount--;
            sealedCount = Mathf.Max(0, sealedCount - 1);
        }
    }

    // ============================================================
    // PLANNER SETUP
    // ============================================================

    private RoomPlanner CreatePlanner(System.Random random)
    {
        RoomPlannerSettings settings = new RoomPlannerSettings();

        // one list per RoomCategory, in the same order as the enum
        settings.lists = new[]
        {
            forwardRooms, turnRooms, upTransitions, downTransitions,
            upRooms, downRooms, upReturns, downReturns,
            safeRooms,
            finaleRoom != null ? new[] { new RoomEntry { room = finaleRoom } } : new RoomEntry[0],
            safeRoomHallway != null ? new[] { new RoomEntry { room = safeRoomHallway } } : new RoomEntry[0]
        };

        settings.mirrorChance = mirrorChance;
        settings.weightLostWhenPlaced = weightLostWhenPlaced;
        settings.weightRegainedPerRoom = weightRegainedPerRoom;
        settings.sectionRoomsMin = sectionRoomsMin;
        settings.sectionRoomsMax = Mathf.Max(sectionRoomsMin, sectionRoomsMax);
        settings.exitClearanceSize = exitClearanceSize;
        settings.gateTolerance = gateTolerance;
        settings.overlapTolerance = overlapTolerance;
        settings.maxBacktracks = maxBacktracks;
        settings.gateDepth = gateDepth;
        settings.safeRoomGoal = roomsToFirstSafeRoom;
        settings.safeRoomGoalIncrease = extraRoomsPerSafeRoom;
        settings.finaleDoor = finaleDoor;

        return new RoomPlanner(settings, random, transform.position, transform.rotation);
    }

    // ============================================================
    // DEBUGGING
    // ============================================================

    // places a lot of rooms with the planner alone (nothing is spawned), so you can see how often the safeguard has to step in.
    // like the live game it forgets rooms far behind the newest one, so the numbers match what happens while playing
    [ContextMenu("Simulate Rooms")]
    private void Simulate()
    {
        int usedSeed = seed != 0 ? seed : System.Environment.TickCount;
        RoomPlanner test = CreatePlanner(new System.Random(usedSeed));

        if (!test.HasLevelRooms())
        {
            Debug.LogError("RoomChain has no rooms to simulate. Add rooms to the lists first.", this);
            return;
        }

        // the starter room goes first, like in the game
        if (starterRoom != null)
            test.PlanStarter(starterRoom, out PlannedRoom starterPlan);

        // the tutorial rooms follow it, like in the game (or a safe room, when the tutorial is off)
        if (tutorialEnabled && tutorialRooms != null)
        {
            foreach (Room tutorial in tutorialRooms)
            {
                if (tutorial != null)
                    test.PlanFixed(tutorial, out PlannedRoom tutorialPlan);
            }
        }
        else if (!tutorialEnabled && HasSafeRooms())
        {
            test.TryPlanSafeRoom(out PlannedRoom safePlan);
        }

        // counted from the rooms that stay (rooms that were taken back and replaced don't count)
        int[] counts = new int[11];

        // how many times each room prefab was used, most used first
        Dictionary<Room, int> perRoom = new Dictionary<Room, int>();

        int total = 0;
        int overlaps = 0;

        void Tally(RoomPlanner.Record record)
        {
            total++;
            counts[(int)record.category]++;
            perRoom.TryGetValue(record.prefab, out int used);
            perRoom[record.prefab] = used + 1;
        }

        // the most rooms that exist at once while playing
        int alive = Mathf.Max(2, roomsBehind + 1 + roomsAhead);

        for (int i = 0; i < simulateRooms && !test.FinalePlaced; i++)
        {
            // like the live game, only the newest few rooms can be taken back
            if (!test.TryPlanNext(Mathf.Max(0, test.Count - 1 - roomsAhead), out PlannedRoom plan, out int removed))
                break;

            while (test.Count > alive)
            {
                Tally(test.Records[0]);
                overlaps += test.CountOverlapsWithOldest();
                test.RemoveOldest();
            }
        }

        simulated = test;

        foreach (RoomPlanner.Record record in test.Records)
            Tally(record);

        overlaps += test.CountOverlaps();

        List<KeyValuePair<Room, int>> sorted = new List<KeyValuePair<Room, int>>(perRoom);
        sorted.Sort((a, b) => b.Value.CompareTo(a.Value));

        string perRoomText = "";

        foreach (KeyValuePair<Room, int> pair in sorted)
            perRoomText += $"\n    {pair.Key.name}: {pair.Value}  ({100f * pair.Value / Mathf.Max(1, total):F1}%)";

        Debug.Log(
            $"Simulated {total} rooms (seed {usedSeed}), keeping {alive} at a time like the game:\n" +
            $"  overlapping pairs: {overlaps}  (should be 0, except where a room was forced)\n" +
            $"  rooms thrown away before one fit: {test.RejectedCount}  ({test.RejectedByPrevious} ran into the room before, {test.RejectedByOlder} into older rooms, {test.RejectedByClearance} had their exit clearance blocked)\n" +
            $"  times a room was taken back: {test.BacktrackCount}\n" +
            $"  rooms forced in anyway: {test.ForcedCount}\n" +
            $"  forward {counts[0]}, turns {counts[1]}, up transitions {counts[2]}, down transitions {counts[3]}, " +
            $"up rooms {counts[4]}, down rooms {counts[5]}, up returns {counts[6]}, down returns {counts[7]}, safe rooms {counts[8]}, finale {counts[9]}, hallways {counts[10]}\n" +
            $"  per room (most used first, a room that was never picked is missing):{perRoomText}",
            this);
    }

    private void OnDrawGizmos()
    {
        if (!drawFootprints)
            return;

        RoomPlanner shown = planner != null ? planner : simulated;

        if (shown == null)
            return;

        Gizmos.color = new Color(0.2f, 1f, 0.4f, 1f);

        foreach (RoomPlanner.Record record in shown.Records)
        {
            foreach (OrientedBox box in record.boxes)
                box.DrawWire();
        }

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 1f);

        foreach (OrientedBox box in shown.RejectedBoxes)
            box.DrawWire();
    }
}
