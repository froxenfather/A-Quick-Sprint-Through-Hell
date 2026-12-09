using System.Collections.Generic;
using UnityEngine;

// which list a room comes from.
// the first four are what the generator picks from normally, the next four are used inside an up or down section.
// SafeRooms is only used when a safe room has to be placed (the first room after the chute when the tutorial is off, and safe room goals).
// Finale holds the one finale room, which takes a goal safe room's place.
// Hallway holds the one hallway that comes right before a goal safe room or the finale
public enum RoomCategory
{
    Forward,
    Turns,
    UpTransitions,
    DownTransitions,
    UpRooms,
    DownRooms,
    UpReturns,
    DownReturns,
    SafeRooms,
    Finale,
    Hallway
}

// where the generator is: building the normal level, or inside an up or down section
public enum ChainMode
{
    Level,
    Up,
    Down
}

// one slot in a room list: the room, how likely it is to be picked, and how many rooms it counts as
// weight: 1 is normal, 0.5 is half as likely, 4 is four times as likely, 0 means never
[System.Serializable]
public class RoomEntry
{
    public Room room;

    [Range(0f, 10f)]
    public float weight = 1f;

    // how many rooms this one counts as on the Rooms counter when the player goes through it.
    // 1 is normal, 3 makes the counter go up by 3
    [Min(1)]
    public int roomsCounted = 1;
}

// what a new room should be and where it goes, worked out before anything is spawned
public struct PlannedRoom
{
    public Room prefab;
    public RoomCategory category;
    public bool mirror;
    public Vector3 rootPosition;
    public Quaternion rootRotation;
    public Vector3 flip;

    // how many rooms it counts as on the Rooms counter (from its list entry)
    public int roomsCounted;

    // true if nothing fit and this room was placed anyway, as a last resort
    public bool forced;
}

public class RoomPlannerSettings
{
    // one list per RoomCategory, in the same order as the enum
    public RoomEntry[][] lists;

    public float mirrorChance;

    // a placed room loses this share of its weight, and gets this share back for every room placed after it
    public float weightLostWhenPlaced;
    public float weightRegainedPerRoom;
    public int sectionRoomsMin;
    public int sectionRoomsMax;
    public Vector3 exitClearanceSize;

    // how far boxes are allowed to overlap before it counts: next to the room just before it (their gates meet and the frames overlap by design), and everywhere else
    public float gateTolerance;
    public float overlapTolerance;

    // how many rooms in a row it may take back while looking for a room that fits
    public int maxBacktracks;

    // how far in front of the previous room's Exit gate the next room's Entry gate goes, so the two door frames touch instead of overlapping
    public float gateDepth;

    // safe room goals (set on RoomChain): the door number of the first safe room, counted from the last safe room.
    // 30 means 29 rooms and then the safe room behind door 30.
    // counted like the Rooms counter: each room counts as its "rooms counted" number, and safe, tutorial and starter rooms don't count.
    // 0 turns goals off, which is the normal chain
    public int safeRoomGoal;

    // how many more rooms each goal asks for than the goal before it
    public int safeRoomGoalIncrease;

    // the first stretch whose safe room door would reach this number ends at this door with the finale room instead.
    // 0 means no finale
    public int finaleDoor;
}

// decides which room comes next and where it goes, without spawning anything:
//   1. every room in the lists for the current state (times its mirrored and unmirrored version) is a candidate
//   2. a candidate is dropped if its footprint, or the clear space in front of its Exit, overlaps a room that already exists
//   3. one of the candidates that are left is picked, by weight (a room placed recently counts for less, see Freshness)
//   4. if none are left, the last room is taken back and a different one is tried there
//   5. if even that fails, the best room is placed anyway (and a warning is logged), so the run never stops
// all pure geometry, so RoomChain uses it while playing and can also run it with no scene at all (Simulate Rooms)
public class RoomPlanner
{
    public struct ChainState
    {
        public ChainMode mode;

        // in an up or down section: how many rooms are left before the return transition
        public int roomsLeft;
    }

    // a room that has been placed
    public class Record
    {
        public Room prefab;
        public RoomCategory category;
        public bool mirror;
        public bool forced;

        // its footprint, in world space
        public List<OrientedBox> boxes;
        public Vector3 boundsCenter;
        public float boundsRadius;

        // where its Exit gate is, which is where the next room's Entry goes
        public Vector3 exitPosition;
        public Quaternion exitRotation;

        public ChainState stateAfter;

        // for safe room goals: how many rooms (as counted) have been placed since the last safe room, this one included,
        // and how many goal safe rooms have been placed so far.
        // kept on each room, so taking rooms back (or deleting old ones) can never put the count wrong
        public int roomsSinceSafe;
        public int safeGoalsPlaced;
    }

    private class Candidate
    {
        public RoomEntry entry;
        public RoomCategory category;
        public RoomBlueprint blueprint;
        public bool mirror;
        public float weight;
        public Vector3 rootPosition;
        public Quaternion rootRotation;
        public Vector3 flip;
        public Matrix4x4 matrix;
        public List<OrientedBox> boxes;
        public Vector3 boundsCenter;
    }

    private struct Ban
    {
        public int index;
        public Room prefab;
        public bool mirror;
    }

    // why a candidate was thrown away
    private enum BlockReason
    {
        None,

        // it runs into the room it connects to (more than the join between the two gates allows)
        Previous,

        // it runs into an older room (a turn folding back on itself, for example)
        Older,

        // the clear space in front of its Exit is blocked
        Clearance
    }

    private static readonly RoomCategory[] LevelPool = { RoomCategory.Forward, RoomCategory.Turns, RoomCategory.UpTransitions, RoomCategory.DownTransitions };
    private static readonly RoomCategory[] UpPool = { RoomCategory.UpRooms };
    private static readonly RoomCategory[] DownPool = { RoomCategory.DownRooms };
    private static readonly RoomCategory[] UpReturnPool = { RoomCategory.UpReturns };
    private static readonly RoomCategory[] DownReturnPool = { RoomCategory.DownReturns };
    private static readonly RoomCategory[] SafePool = { RoomCategory.SafeRooms };
    private static readonly RoomCategory[] FinalePool = { RoomCategory.Finale };
    private static readonly RoomCategory[] HallwayPool = { RoomCategory.Hallway };

    private readonly RoomPlannerSettings settings;
    private readonly System.Random random;
    private readonly Vector3 startPosition;
    private readonly Quaternion startRotation;

    private readonly List<Record> records = new List<Record>();

    // every room placed this run, oldest first, kept even after the room itself is deleted behind the player
    private readonly List<Room> history = new List<Room>();
    private readonly Dictionary<Room, RoomBlueprint> blueprints = new Dictionary<Room, RoomBlueprint>();
    private readonly List<Candidate> candidates = new List<Candidate>();
    private readonly List<Ban> bans = new List<Ban>();
    private readonly List<OrientedBox> rejectedBoxes = new List<OrientedBox>();

    // the rooms placed so far, oldest first.
    // same order as RoomChain's rooms
    public IReadOnlyList<Record> Records => records;
    public int Count => records.Count;

    // the footprint of the last candidate that was thrown away, for drawing in the Scene view
    public IReadOnlyList<OrientedBox> RejectedBoxes => rejectedBoxes;

    // how often each thing happened, for the Simulate Rooms report
    public int RejectedCount { get; private set; }
    public int RejectedByPrevious { get; private set; }
    public int RejectedByOlder { get; private set; }
    public int RejectedByClearance { get; private set; }
    public int BacktrackCount { get; private set; }
    public int ForcedCount { get; private set; }
    public int[] CategoryCounts { get; } = new int[11];

    // true once the finale room has been placed, which is the end of the chain
    public bool FinalePlaced { get; private set; }

    // how many times the goal room that is due now has failed to fit (0 again once it is placed)
    private int goalRoomMisses;

    // the same three reasons, for the search that is running right now (used in the warning when a room has to be forced)
    private int searchPrevious;
    private int searchOlder;
    private int searchClearance;

    public RoomPlanner(RoomPlannerSettings settings, System.Random random, Vector3 startPosition, Quaternion startRotation)
    {
        this.settings = settings;
        this.random = random;
        this.startPosition = startPosition;
        this.startRotation = startRotation;

        if (settings.safeRoomGoal > 0 && !HasUsable(RoomCategory.SafeRooms))
            Debug.LogError("Safe room goals are on, but the Safe Rooms list has no room with a weight above 0, so no safe room (and no finale) can ever be placed. Add a room to Safe Rooms.");
    }

    // true if the normal level has at least one room it could pick
    public bool HasLevelRooms()
    {
        foreach (RoomCategory category in LevelPool)
        {
            if (HasUsable(category))
                return true;
        }

        return false;
    }

    // places a fixed first room (the starter room) with its Entry on the start of the chain, so every later room is checked against it
    // it is committed as forced, so backtracking never takes it back.
    // it doesn't come from a list, so it is left out of the per-list counts
    public bool PlanStarter(Room prefab, out PlannedRoom planned)
    {
        planned = default;

        if (prefab == null || records.Count > 0)
            return false;

        return PlanFixed(prefab, out planned);
    }

    // places a room that has to be there (the starter room, a tutorial room) with its Entry on the end of the chain.
    // it is never flipped and always committed as forced, so backtracking never takes it back.
    // it doesn't come from a list, so it is left out of the per-list counts.
    // if it runs into the rooms before it, that is only a warning: the order is fixed, so it is placed anyway
    public bool PlanFixed(Room prefab, out PlannedRoom planned)
    {
        planned = default;

        if (prefab == null)
            return false;

        RoomBlueprint blueprint = GetBlueprint(prefab);

        if (blueprint == null)
            return false;

        GetTarget(out Vector3 position, out Quaternion rotation);

        RoomEntry entry = new RoomEntry { room = prefab };
        Candidate candidate = MakeCandidate(entry, RoomCategory.Forward, blueprint, false, 1f, position, rotation);

        // the exit clearance is left out of this check, since the next fixed room is meant to be right there
        if (records.Count > 0)
        {
            BlockReason reason = GetBlockReason(candidate, rotation);

            if (reason == BlockReason.Previous || reason == BlockReason.Older)
                Debug.LogWarning($"The room '{prefab.name}' overlaps the rooms before it. It is placed anyway, because its place in the order is fixed. Check its footprint, or move the room.", prefab);
        }

        // a fixed room (starter, tutorial) doesn't count toward a safe room goal
        planned = Commit(candidate, CurrentState, true, false);
        CategoryCounts[(int)RoomCategory.Forward]--;

        return true;
    }

    // plans the next room.
    // lastLockedIndex is the newest room that must stay (the one the player is in), anything after it can be taken back
    // removed is how many rooms were taken back from the end first, the caller has to remove the same number of spawned rooms
    public bool TryPlanNext(int lastLockedIndex, out PlannedRoom planned, out int removed)
    {
        removed = 0;
        bans.Clear();

        searchPrevious = 0;
        searchOlder = 0;
        searchClearance = 0;

        while (true)
        {
            GetTarget(out Vector3 position, out Quaternion rotation);
            ChainState state = CurrentState;

            BuildCandidates(state, position, rotation);

            if (candidates.Count > 0)
            {
                planned = Commit(Draw(), state, false);
                return true;
            }

            // a goal room (safe room or finale) or its hallway that doesn't fit: taking rooms back lets a different one lead up to it, but only so many times,
            // or it could swap the same couple of rooms for ever and never get there. after that it is placed anyway, so it always arrives
            if ((GoalDue || HallwayDue) && ++goalRoomMisses > settings.maxBacktracks)
                return TryForce(out planned);

            // nothing fits: take the last room back and try something else there
            // (never a room the player has reached, never a room that was forced in, and only so many in a row)
            // a forced room staying put is what stops this from taking back and forcing the same rooms forever
            if (removed < settings.maxBacktracks && records.Count - 1 > lastLockedIndex && !records[records.Count - 1].forced)
            {
                Record last = records[records.Count - 1];

                // bans for positions after the one we are stepping back to no longer apply
                bans.RemoveAll(ban => ban.index >= records.Count);

                records.RemoveAt(records.Count - 1);
                history.RemoveAt(history.Count - 1);
                bans.Add(new Ban { index = records.Count, prefab = last.prefab, mirror = last.mirror });

                removed++;
                BacktrackCount++;
                continue;
            }

            return TryForce(out planned);
        }
    }

    // plans the next room from the Safe Rooms list only (the first room after the chute when the tutorial is off).
    // it is picked by weight like any other room, can be mirrored, and has to fit.
    // it is committed as forced, so backtracking never takes it back.
    // a safe room is guaranteed, so if none fits the heaviest one is placed anyway, with a warning.
    // false only if the list has nothing usable
    public bool TryPlanSafeRoom(out PlannedRoom planned)
    {
        planned = default;

        if (!HasUsable(RoomCategory.SafeRooms))
            return false;

        bans.Clear();
        searchPrevious = 0;
        searchOlder = 0;
        searchClearance = 0;

        GetTarget(out Vector3 position, out Quaternion rotation);
        ChainState state = CurrentState;

        candidates.Clear();
        rejectedBoxes.Clear();
        AddListCandidates(RoomCategory.SafeRooms, position, rotation);

        if (candidates.Count > 0)
        {
            planned = Commit(Draw(), state, true);
            return true;
        }

        // nothing fits: the heaviest safe room goes in anyway
        RoomEntry best = null;

        foreach (RoomEntry entry in settings.lists[(int)RoomCategory.SafeRooms])
        {
            if (IsUsable(entry) && (best == null || entry.weight > best.weight) && GetBlueprint(entry.room) != null)
                best = entry;
        }

        if (best == null)
            return false;

        Candidate forcedCandidate = MakeCandidate(best, RoomCategory.SafeRooms, GetBlueprint(best.room), false, best.weight, position, rotation);

        ForcedCount++;
        Debug.LogWarning($"No safe room fit as the first room, so '{best.room.name}' was placed anyway and overlaps something. Check the footprints of the safe rooms and the chute.", best.room);

        planned = Commit(forcedCandidate, state, true);
        return true;
    }

    // how many rooms the oldest one overlaps, for Simulate Rooms to count before it forgets it
    public int CountOverlapsWithOldest()
    {
        int overlaps = 0;

        for (int i = 1; i < records.Count; i++)
        {
            if (RecordsOverlap(records[0], records[i], i == 1))
                overlaps++;
        }

        return overlaps;
    }

    // forgets the oldest room, because RoomChain deleted it behind the player
    public void RemoveOldest()
    {
        if (records.Count > 0)
            records.RemoveAt(0);
    }

    // forgets the newest room, if it could not be spawned
    public void DropLast()
    {
        if (records.Count == 0)
            return;

        records.RemoveAt(records.Count - 1);
        history.RemoveAt(history.Count - 1);
    }

    // how many pairs of rooms overlap, checked every room against every other (the live game only checks the rooms that exist)
    public int CountOverlaps()
    {
        int overlaps = 0;

        for (int i = 0; i < records.Count; i++)
        {
            for (int j = i + 1; j < records.Count; j++)
            {
                if (RecordsOverlap(records[i], records[j], j == i + 1))
                    overlaps++;
            }
        }

        return overlaps;
    }

    // ============================================================
    // STATE
    // ============================================================

    private ChainState CurrentState
    {
        get
        {
            if (records.Count == 0)
                return new ChainState { mode = ChainMode.Level, roomsLeft = 0 };

            return records[records.Count - 1].stateAfter;
        }
    }

    // the Exit of the last room, or the start of the chain if there are no rooms yet
    private void GetTarget(out Vector3 position, out Quaternion rotation)
    {
        if (records.Count == 0)
        {
            position = startPosition;
            rotation = startRotation;
            return;
        }

        Record last = records[records.Count - 1];
        position = last.exitPosition;
        rotation = last.exitRotation;
    }

    // which lists the next room may come from
    private static RoomCategory[] PoolFor(ChainState state)
    {
        switch (state.mode)
        {
            case ChainMode.Up:
                return state.roomsLeft > 0 ? UpPool : UpReturnPool;

            case ChainMode.Down:
                return state.roomsLeft > 0 ? DownPool : DownReturnPool;

            default:
                return LevelPool;
        }
    }

    // the state after a room from this list is placed.
    // longestSection is the most rooms a section starting here may last
    private ChainState NextState(ChainState state, RoomCategory category, int longestSection)
    {
        if (state.mode == ChainMode.Level)
        {
            // a transition room starts a section, and rolls how many rooms it lasts
            if (category == RoomCategory.UpTransitions)
                return new ChainState { mode = ChainMode.Up, roomsLeft = RollSectionLength(longestSection) };

            if (category == RoomCategory.DownTransitions)
                return new ChainState { mode = ChainMode.Down, roomsLeft = RollSectionLength(longestSection) };

            return state;
        }

        // inside a section: each room uses one up, and the return transition after the last one ends it
        if (state.roomsLeft > 0)
            return new ChainState { mode = state.mode, roomsLeft = state.roomsLeft - 1 };

        return new ChainState { mode = ChainMode.Level, roomsLeft = 0 };
    }

    private int RollSectionLength(int longest)
    {
        return random.Next(settings.sectionRoomsMin, longest + 1);
    }

    private static bool IsUsable(RoomEntry entry)
    {
        return entry != null && entry.room != null && entry.weight > 0f;
    }

    private bool HasUsable(RoomCategory category)
    {
        RoomEntry[] list = settings.lists[(int)category];

        if (list == null)
            return false;

        foreach (RoomEntry entry in list)
        {
            if (IsUsable(entry))
                return true;
        }

        return false;
    }

    // a transition room is only worth picking if there are rooms for the section and a way back out of it
    private bool CanStartSection(RoomCategory transition)
    {
        if (transition == RoomCategory.UpTransitions)
            return HasUsable(RoomCategory.UpRooms) && HasUsable(RoomCategory.UpReturns);

        if (transition == RoomCategory.DownTransitions)
            return HasUsable(RoomCategory.DownRooms) && HasUsable(RoomCategory.DownReturns);

        return true;
    }

    // ============================================================
    // SAFE ROOM GOALS (only when settings.safeRoomGoal is above 0)
    // ============================================================

    private bool GoalsOn => settings.safeRoomGoal > 0 && HasUsable(RoomCategory.SafeRooms);

    // the door number the stretch after this many goal safe rooms would end on, if there were no finale
    private int PlainGoalDoor(int goalSafeRooms)
    {
        return settings.safeRoomGoal + settings.safeRoomGoalIncrease * goalSafeRooms;
    }

    // true if that stretch ends with the finale instead of a safe room, because its door would reach the finale door.
    // with no finale room set, safe rooms just carry on
    private bool IsFinaleStretch(int goalSafeRooms)
    {
        return settings.finaleDoor > 0 && HasUsable(RoomCategory.Finale) && PlainGoalDoor(goalSafeRooms) >= settings.finaleDoor;
    }

    // how many counted rooms come before the goal door: door 30 has 29 rooms in front of it.
    // never less than 1, or one safe room would follow another for ever
    private int RoomsBeforeGoal(int goalSafeRooms)
    {
        int door = IsFinaleStretch(goalSafeRooms) ? settings.finaleDoor : PlainGoalDoor(goalSafeRooms);

        return Mathf.Max(1, door - 1);
    }

    // how many more counted rooms fit before the goal door
    private int RoomsToGo()
    {
        if (records.Count == 0)
            return RoomsBeforeGoal(0);

        Record last = records[records.Count - 1];

        return RoomsBeforeGoal(last.safeGoalsPlaced) - last.roomsSinceSafe;
    }

    private bool HallwayOn => HasUsable(RoomCategory.Hallway);

    // how many counted rooms in front of the goal door are kept for the hallway
    private int HallwayCount => HallwayOn ? CheapestCount(RoomCategory.Hallway) : 0;

    // true when the next room has to be the goal room (a safe room, or the finale):
    // right after the hallway, or with no hallway set, once the goal has been reached.
    // never in the middle of an up or down section: the section is finished first, so the level comes back to its own height
    private bool GoalDue
    {
        get
        {
            if (!GoalsOn || records.Count == 0)
                return false;

            Record last = records[records.Count - 1];

            if (last.stateAfter.mode != ChainMode.Level)
                return false;

            return HallwayOn ? last.category == RoomCategory.Hallway : RoomsToGo() <= 0;
        }
    }

    // true when the next room has to be the hallway, because only its place is left in front of the goal door
    private bool HallwayDue
    {
        get
        {
            if (!GoalsOn || !HallwayOn || records.Count == 0)
                return false;

            Record last = records[records.Count - 1];

            return last.category != RoomCategory.Hallway && last.stateAfter.mode == ChainMode.Level && RoomsToGo() <= HallwayCount;
        }
    }

    // the list the goal room comes from
    private RoomCategory[] GoalPool => IsFinaleStretch(records[records.Count - 1].safeGoalsPlaced) ? FinalePool : SafePool;

    // the lists the next room may come from: only the goal room or its hallway when one is due, the usual ones otherwise
    private RoomCategory[] NextPool(ChainState state)
    {
        if (GoalDue)
            return GoalPool;

        return HallwayDue ? HallwayPool : PoolFor(state);
    }

    // true if a safe room (or the finale) would fit after this hallway, so the two are only placed as a pair
    private bool GoalRoomFitsAfter(Candidate hallway)
    {
        RoomCategory category = GoalPool[0];
        RoomEntry[] list = settings.lists[(int)category];

        // the hallway is put at the end of the chain just long enough to test against
        Record test = new Record();
        SetShape(test, hallway);
        records.Add(test);

        GetTarget(out Vector3 position, out Quaternion rotation);

        bool fits = false;

        foreach (RoomEntry entry in list)
        {
            if (fits || !IsUsable(entry) || GetBlueprint(entry.room) == null)
                continue;

            RoomBlueprint blueprint = GetBlueprint(entry.room);
            bool plainAllowed = !entry.room.CanMirror || settings.mirrorChance < 1f;
            bool mirrorAllowed = entry.room.CanMirror && settings.mirrorChance > 0f;

            fits = (plainAllowed && GetBlockReason(MakeCandidate(entry, category, blueprint, false, 1f, position, rotation), rotation) == BlockReason.None)
                || (mirrorAllowed && GetBlockReason(MakeCandidate(entry, category, blueprint, true, 1f, position, rotation), rotation) == BlockReason.None);
        }

        records.RemoveAt(records.Count - 1);

        return fits;
    }

    private static bool IsTransition(RoomCategory category)
    {
        return category == RoomCategory.UpTransitions || category == RoomCategory.DownTransitions;
    }

    // the smallest "rooms counted" number in a list
    private int CheapestCount(RoomCategory category)
    {
        int cheapest = int.MaxValue;
        RoomEntry[] list = settings.lists[(int)category];

        if (list != null)
        {
            foreach (RoomEntry entry in list)
            {
                if (IsUsable(entry))
                    cheapest = Mathf.Min(cheapest, Mathf.Max(1, entry.roomsCounted));
            }
        }

        return cheapest == int.MaxValue ? 1 : cheapest;
    }

    // the fewest counted rooms that still have to follow a room from this list: the rest of its up or down section, and the way back
    private int CountStillNeededAfter(RoomCategory category, ChainState state)
    {
        if (state.mode == ChainMode.Level)
        {
            if (category == RoomCategory.UpTransitions)
                return settings.sectionRoomsMin * CheapestCount(RoomCategory.UpRooms) + CheapestCount(RoomCategory.UpReturns);

            if (category == RoomCategory.DownTransitions)
                return settings.sectionRoomsMin * CheapestCount(RoomCategory.DownRooms) + CheapestCount(RoomCategory.DownReturns);

            return 0;
        }

        // the return itself ends the section
        if (state.roomsLeft <= 0)
            return 0;

        bool up = state.mode == ChainMode.Up;

        return (state.roomsLeft - 1) * CheapestCount(up ? RoomCategory.UpRooms : RoomCategory.DownRooms)
            + CheapestCount(up ? RoomCategory.UpReturns : RoomCategory.DownReturns);
    }

    // true if this room, and everything that has to follow it, still ends in front of the goal door
    private bool FitsBeforeGoal(RoomEntry entry, RoomCategory category, ChainState state)
    {
        return Mathf.Max(1, entry.roomsCounted) + CountStillNeededAfter(category, state) <= RoomsToGo() - HallwayCount;
    }

    // the longest an up or down section starting with this transition may last and still finish in front of the goal door
    private int LongestSection(RoomEntry entry, RoomCategory category)
    {
        if (!GoalsOn || !IsTransition(category))
            return settings.sectionRoomsMax;

        bool up = category == RoomCategory.UpTransitions;
        int spare = RoomsToGo() - HallwayCount - Mathf.Max(1, entry.roomsCounted) - CheapestCount(up ? RoomCategory.UpReturns : RoomCategory.DownReturns);
        int fits = spare / CheapestCount(up ? RoomCategory.UpRooms : RoomCategory.DownRooms);

        return Mathf.Clamp(fits, settings.sectionRoomsMin, settings.sectionRoomsMax);
    }

    // close to a goal, some rooms would push the goal room past its door.
    // an up or down section that can't finish in time is never started.
    // anything else that would jump past it (a 3-room with 1 to go) is dropped, as long as something else is left to pick
    private void DropRoomsThatOvershootTheGoal(ChainState state)
    {
        if (!GoalsOn || GoalDue || HallwayDue)
            return;

        candidates.RemoveAll(candidate => IsTransition(candidate.category) && !FitsBeforeGoal(candidate.entry, candidate.category, state));

        if (candidates.Exists(candidate => FitsBeforeGoal(candidate.entry, candidate.category, state)))
            candidates.RemoveAll(candidate => !FitsBeforeGoal(candidate.entry, candidate.category, state));
    }

    // ============================================================
    // CANDIDATES
    // ============================================================

    private void BuildCandidates(ChainState state, Vector3 position, Quaternion rotation)
    {
        candidates.Clear();
        rejectedBoxes.Clear();

        foreach (RoomCategory category in NextPool(state))
        {
            if (!CanStartSection(category))
                continue;

            AddListCandidates(category, position, rotation);
        }

        // a hallway is only a choice if the goal room fits after it
        if (HallwayDue)
            candidates.RemoveAll(candidate => !GoalRoomFitsAfter(candidate));

        DropRoomsThatOvershootTheGoal(state);
    }

    // every usable room in one list, plain and mirrored, added as a candidate if it fits
    private void AddListCandidates(RoomCategory category, Vector3 position, Quaternion rotation)
    {
        RoomEntry[] list = settings.lists[(int)category];

        if (list == null)
            return;

        foreach (RoomEntry entry in list)
        {
            if (!IsUsable(entry))
                continue;

            RoomBlueprint blueprint = GetBlueprint(entry.room);

            if (blueprint == null)
                continue;

            // a room that can't mirror only has the one version.
            // one that can has both, split by mirrorChance
            float plainWeight = entry.room.CanMirror ? 1f - settings.mirrorChance : 1f;
            float mirroredWeight = entry.room.CanMirror ? settings.mirrorChance : 0f;

            TryAddCandidate(entry, category, blueprint, false, entry.weight * plainWeight, position, rotation);
            TryAddCandidate(entry, category, blueprint, true, entry.weight * mirroredWeight, position, rotation);
        }
    }

    private void TryAddCandidate(RoomEntry entry, RoomCategory category, RoomBlueprint blueprint, bool mirror, float weight, Vector3 position, Quaternion rotation)
    {
        if (weight <= 0f)
            return;

        // a pick that was already tried here and led nowhere
        foreach (Ban ban in bans)
        {
            if (ban.index == records.Count && ban.prefab == entry.room && ban.mirror == mirror)
                return;
        }

        Candidate candidate = MakeCandidate(entry, category, blueprint, mirror, weight, position, rotation);

        BlockReason reason = GetBlockReason(candidate, rotation);

        if (reason != BlockReason.None)
        {
            RejectedCount++;

            if (reason == BlockReason.Previous)
            {
                RejectedByPrevious++;
                searchPrevious++;
            }
            else if (reason == BlockReason.Older)
            {
                RejectedByOlder++;
                searchOlder++;
            }
            else
            {
                RejectedByClearance++;
                searchClearance++;
            }

            rejectedBoxes.Clear();
            rejectedBoxes.AddRange(candidate.boxes);

            return;
        }

        candidates.Add(candidate);
    }

    private Candidate MakeCandidate(RoomEntry entry, RoomCategory category, RoomBlueprint blueprint, bool mirror, float weight, Vector3 position, Quaternion rotation)
    {
        // the target is the previous Exit gate, and the Entry goes gateDepth further along the way the Exit points (the first room has nothing before it)
        if (records.Count > 0)
            position += rotation * Vector3.forward * settings.gateDepth;

        Candidate candidate = new Candidate();
        candidate.entry = entry;
        candidate.category = category;
        candidate.blueprint = blueprint;
        candidate.mirror = mirror;
        candidate.weight = weight;

        RoomBlueprint.ComputePlacement(
            blueprint.entryPosition, blueprint.entryRotation, position, rotation, mirror,
            out candidate.rootPosition, out candidate.rootRotation, out candidate.flip);

        candidate.matrix = Matrix4x4.TRS(candidate.rootPosition, candidate.rootRotation, candidate.flip);
        candidate.boundsCenter = candidate.matrix.MultiplyPoint3x4(blueprint.boundsCenter);

        candidate.boxes = new List<OrientedBox>(blueprint.boxes.Count);

        foreach (OrientedBox box in blueprint.boxes)
            candidate.boxes.Add(box.Transformed(candidate.matrix));

        return candidate;
    }

    private RoomBlueprint GetBlueprint(Room prefab)
    {
        if (!blueprints.TryGetValue(prefab, out RoomBlueprint blueprint))
        {
            blueprint = RoomBlueprint.Build(prefab);

            // stored even when null, so a broken room only complains once
            blueprints[prefab] = blueprint;
        }

        return blueprint;
    }

    // why the candidate can't go here: its footprint, or the clear space in front of its Exit, runs into a room that already exists
    // BlockReason.None means it fits
    private BlockReason GetBlockReason(Candidate candidate, Quaternion targetRotation)
    {
        OrientedBox clearance = candidate.blueprint.ExitClearanceBox(settings.exitClearanceSize).Transformed(candidate.matrix);
        float clearanceRadius = clearance.Radius;

        // the room we connect to has its end walls and gate frame right on the join, and so does this one
        // so before testing against it, this room's boxes are pushed forward (the way the player travels) by the gate tolerance
        // the join stops counting, but a room that runs alongside or back over the one before it still does
        Vector3 joinShift = targetRotation * Vector3.forward * settings.gateTolerance;

        for (int r = 0; r < records.Count; r++)
        {
            Record record = records[r];

            if (record.boxes.Count == 0)
                continue;

            bool isPrevious = r == records.Count - 1;
            Vector3 shift = isPrevious ? joinShift : Vector3.zero;

            bool nearFootprint = Vector3.Distance(candidate.boundsCenter + shift, record.boundsCenter) <= candidate.blueprint.boundsRadius + record.boundsRadius;
            bool nearClearance = Vector3.Distance(clearance.center, record.boundsCenter) <= clearanceRadius + record.boundsRadius;

            if (!nearFootprint && !nearClearance)
                continue;

            foreach (OrientedBox box in record.boxes)
            {
                OrientedBox existing = box.Shrunk(settings.overlapTolerance);

                if (nearClearance && existing.Overlaps(clearance))
                    return BlockReason.Clearance;

                if (!nearFootprint)
                    continue;

                foreach (OrientedBox own in candidate.boxes)
                {
                    OrientedBox moved = own;
                    moved.center += shift;

                    if (existing.Overlaps(moved))
                        return isPrevious ? BlockReason.Previous : BlockReason.Older;
                }
            }
        }

        return BlockReason.None;
    }

    // adjacent is true for two rooms that connect to each other, which get the same join allowance as in GetBlockReason
    private bool RecordsOverlap(Record older, Record newer, bool adjacent)
    {
        Vector3 shift = adjacent ? older.exitRotation * Vector3.forward * settings.gateTolerance : Vector3.zero;

        if (Vector3.Distance(older.boundsCenter, newer.boundsCenter + shift) > older.boundsRadius + newer.boundsRadius)
            return false;

        foreach (OrientedBox box in older.boxes)
        {
            OrientedBox shrunk = box.Shrunk(settings.overlapTolerance);

            foreach (OrientedBox other in newer.boxes)
            {
                OrientedBox moved = other;
                moved.center += shift;

                if (shrunk.Overlaps(moved))
                    return true;
            }
        }

        return false;
    }

    // the share of its weight a room has right now: 1 if it hasn't been placed lately.
    // right after being placed it is down by weightLostWhenPlaced, and it climbs back with every room placed after it
    private float Freshness(Room prefab)
    {
        int last = history.LastIndexOf(prefab);

        if (last < 0)
            return 1f;

        int roomsSince = history.Count - 1 - last;

        return Mathf.Clamp01(1f - settings.weightLostWhenPlaced + settings.weightRegainedPerRoom * roomsSince);
    }

    // one weighted pick from the candidates that fit
    private Candidate Draw()
    {
        float total = 0f;

        foreach (Candidate candidate in candidates)
            total += candidate.weight * Freshness(candidate.entry.room);

        // if every choice is down to nothing (only one room fits, say), the plain weights decide
        bool useFreshness = total > 0f;

        if (!useFreshness)
        {
            foreach (Candidate candidate in candidates)
                total += candidate.weight;
        }

        double roll = random.NextDouble() * total;

        foreach (Candidate candidate in candidates)
        {
            float weight = useFreshness ? candidate.weight * Freshness(candidate.entry.room) : candidate.weight;
            roll -= weight;

            if (weight > 0f && roll <= 0.0)
                return candidate;
        }

        return candidates[candidates.Count - 1];
    }

    // makes the candidate a real room in the list, and works out the state after it
    private PlannedRoom Commit(Candidate candidate, ChainState state, bool forced, bool countsTowardGoal = true)
    {
        // for safe room goals, worked out before this room is added.
        // a safe room starts the count again, and one placed because the goal was reached raises the next goal
        bool isSafeRoom = candidate.category == RoomCategory.SafeRooms || candidate.entry.room.IsSafeRoom;
        bool isFinale = candidate.category == RoomCategory.Finale;
        bool isGoalSafeRoom = isSafeRoom && !isFinale && GoalDue;
        int longestSection = LongestSection(candidate.entry, candidate.category);
        int sinceSafe = records.Count > 0 ? records[records.Count - 1].roomsSinceSafe : 0;
        int goalsPlaced = records.Count > 0 ? records[records.Count - 1].safeGoalsPlaced : 0;

        Record record = new Record();
        record.prefab = candidate.entry.room;
        record.category = candidate.category;
        record.mirror = candidate.mirror;

        // a goal safe room, the finale and the hallway before them are guaranteed, so backtracking never takes them back
        record.forced = forced || isGoalSafeRoom || isFinale || candidate.category == RoomCategory.Hallway;

        record.roomsSinceSafe = isSafeRoom ? 0 : sinceSafe + (countsTowardGoal ? Mathf.Max(1, candidate.entry.roomsCounted) : 0);
        record.safeGoalsPlaced = goalsPlaced + (isGoalSafeRoom ? 1 : 0);

        if (isGoalSafeRoom || isFinale)
            goalRoomMisses = 0;

        if (isFinale)
            FinalePlaced = true;

        SetShape(record, candidate);

        record.stateAfter = NextState(state, candidate.category, longestSection);

        records.Add(record);
        history.Add(record.prefab);
        CategoryCounts[(int)candidate.category]++;

        PlannedRoom planned = new PlannedRoom();
        planned.prefab = record.prefab;
        planned.category = candidate.category;
        planned.mirror = candidate.mirror;
        planned.rootPosition = candidate.rootPosition;
        planned.rootRotation = candidate.rootRotation;
        planned.flip = candidate.flip;
        planned.roomsCounted = Mathf.Max(1, candidate.entry.roomsCounted);
        planned.forced = forced;

        return planned;
    }

    // where a placed room is: its footprint, and where its Exit gate ends up
    private void SetShape(Record record, Candidate candidate)
    {
        Matrix4x4 exitWorld = candidate.matrix * candidate.blueprint.exitMatrix;

        record.boxes = candidate.boxes;
        record.boundsCenter = candidate.boundsCenter;
        record.boundsRadius = candidate.blueprint.boundsRadius;
        record.exitPosition = exitWorld.MultiplyPoint3x4(Vector3.zero);

        // the same direction RoomGate.WorldRotation gives for a spawned gate
        record.exitRotation = Quaternion.LookRotation(
            exitWorld.MultiplyVector(Vector3.forward).normalized,
            exitWorld.MultiplyVector(Vector3.up).normalized);
    }

    // the last resort: place the most likely room for this state, even though it overlaps something
    private bool TryForce(out PlannedRoom planned)
    {
        planned = default;

        GetTarget(out Vector3 position, out Quaternion rotation);
        ChainState state = CurrentState;

        RoomEntry best = null;
        RoomCategory bestCategory = RoomCategory.Forward;
        bool bestFits = false;

        foreach (RoomCategory category in NextPool(state))
        {
            RoomEntry[] list = settings.lists[(int)category];

            if (list == null)
                continue;

            foreach (RoomEntry entry in list)
            {
                if (!IsUsable(entry) || GetBlueprint(entry.room) == null)
                    continue;

                // a room that keeps the goal room on its door beats a heavier one that doesn't
                bool fits = !GoalsOn || GoalDue || HallwayDue || FitsBeforeGoal(entry, category, state);

                if (best == null || (fits && !bestFits) || (fits == bestFits && entry.weight > best.weight))
                {
                    best = entry;
                    bestCategory = category;
                    bestFits = fits;
                }
            }
        }

        if (best == null)
            return false;

        Candidate candidate = MakeCandidate(best, bestCategory, GetBlueprint(best.room), false, best.weight, position, rotation);

        ForcedCount++;

        // only the first few, so a layout nothing fits can't flood the Console
        if (ForcedCount <= 5)
        {
            Debug.LogWarning(
                $"No room fit, so '{best.room.name}' was placed anyway and overlaps something. " +
                $"This search threw away {searchPrevious} picks that ran into the room before, {searchOlder} that ran into older rooms, and {searchClearance} whose exit clearance was blocked. " +
                "Mostly 'the room before' means the footprints stick out past the gates (raise Gate Tolerance, or shrink the footprints near the gates). " +
                "Mostly 'older rooms' or 'clearance' means the lists need more variety (turns that go the other way, more forward rooms).",
                best.room);
        }

        planned = Commit(candidate, state, true);
        return true;
    }
}
