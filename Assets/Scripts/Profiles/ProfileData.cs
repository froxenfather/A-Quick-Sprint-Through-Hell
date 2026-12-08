using System;
using UnityEngine;

// everything one profile saves.
// plain data only, so it can be written to a file as it is.
// a new thing to save is a new field here: older files just keep its starting value
// hold: sprint while the button is down.
// toggle: one press turns sprinting on, the next turns it off
public enum SprintMode
{
    PlayerDefault,
    Hold,
    Toggle
}

[Serializable]
public class ProfileData
{
    public int version = 1;
    public string name = "";

    // how many runs have been recorded
    public int runs;

    public bool hasLastRun;
    public RunRecord lastRun = new RunRecord();

    // the best of each stat, they can come from different runs
    public RunRecord records = new RunRecord();

    // how sprint works for this profile, PlayerDefault follows the Toggle Sprint box on the Player
    public SprintMode sprintMode;

    // false: this profile uses the Player's own keybinds
    public bool hasKeybinds;
    public PlayerKeybinds keybinds = new PlayerKeybinds();
}

// the numbers of one run
[Serializable]
public class RunRecord
{
    public int rooms;
    public float topSpeed;
    public float secondsSurvived;
    public float distance;
    public int jumps;
    public int wallJumps;
    public int dashes;
    public float wallRunSeconds;
    public float slideSeconds;
    public int timesBurned;

    // how it ended and when
    public string death = "";
    public string date = "";

    // keeps the higher number of each stat.
    // times burned is left out: more is not better
    public void KeepBest(RunRecord run)
    {
        rooms = Mathf.Max(rooms, run.rooms);
        topSpeed = Mathf.Max(topSpeed, run.topSpeed);
        secondsSurvived = Mathf.Max(secondsSurvived, run.secondsSurvived);
        distance = Mathf.Max(distance, run.distance);
        jumps = Mathf.Max(jumps, run.jumps);
        wallJumps = Mathf.Max(wallJumps, run.wallJumps);
        dashes = Mathf.Max(dashes, run.dashes);
        wallRunSeconds = Mathf.Max(wallRunSeconds, run.wallRunSeconds);
        slideSeconds = Mathf.Max(slideSeconds, run.slideSeconds);
    }
}

// the keys for every action a player can rebind
[Serializable]
public class PlayerKeybinds
{
    public ActionBinds forward = new ActionBinds();
    public ActionBinds left = new ActionBinds();
    public ActionBinds right = new ActionBinds();
    public ActionBinds back = new ActionBinds();
    public ActionBinds sprint = new ActionBinds();
    public ActionBinds jump = new ActionBinds();
    public ActionBinds slide = new ActionBinds();
    public ActionBinds dash = new ActionBinds();

    // a separate copy, so changing it never changes the original
    public PlayerKeybinds Copy()
    {
        return new PlayerKeybinds
        {
            forward = forward.Copy(),
            left = left.Copy(),
            right = right.Copy(),
            back = back.Copy(),
            sprint = sprint.Copy(),
            jump = jump.Copy(),
            slide = slide.Copy(),
            dash = dash.Copy()
        };
    }
}
