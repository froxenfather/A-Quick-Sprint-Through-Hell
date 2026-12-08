using UnityEngine;

// one death message: the big title, the smaller tip under it, and the title's color.
// the block font (Anton) is used when UseVoidFont is true, otherwise the scary font from PlayerDeath's Stats screen.
// ShrinkToFit (true unless a message says otherwise): a title or tip too long for its box shrinks until it fits.
// give a message shrinkToFit: false and its text keeps its full size and runs over the screen
public struct DeathMessage
{
    public string Title;
    public Color Color;
    public string Tip;
    public bool UseVoidFont;
    public bool ShrinkToFit;

    public DeathMessage(string title, Color color, string tip, bool useVoidFont = false, bool shrinkToFit = true)
    {
        Title = title;
        Color = color;
        Tip = tip;
        UseVoidFont = useVoidFont;
        ShrinkToFit = shrinkToFit;
    }
}

// to add a death: add a name below, add a case for it in Get, and make PlayerDeath.PickConseraphDeath return the name when it should happen.
// the titles, tips and colors are not in the Inspector, change them here
public static class DeathMessages
{
 

    public const string Void = "Void";                 
    public const string Mania = "Mania";               
    public const string Parried10 = "Parried10";       
    public const string Parried8 = "Parried8";
    public const string Parried5 = "Parried5";         
    public const string Parried3 = "Parried3";
    public const string Parried1 = "Parried1";         
    public const string Enraged = "Enraged";           
    public const string Singed = "Singed";             
    public const string Normal = "Normal";           
    
    private static readonly Color Red = Color.red;
    private static readonly Color Purple = new Color(0.6f, 0.2f, 1f);
    

    public static DeathMessage Get(string deathName)
    {
        switch (deathName)
        {
            case Void:
                return new DeathMessage(
                    "The Void consumes you.",
                    Purple,
                    "Make sure to stay inside the Eternal Factory and avoid holes!",
                    true);

            // the title and tip are long ON PURPOSE and do not shrink (shrinkToFit: false): they keep their full size and run over the whole screen
            case Mania:
                return new DeathMessage(
                    "IHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOUIHATEYOU",
                    Red,
                    "NOWHERETORUNNOWRETORUNOOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUNNOWHERETORUN",
                    shrinkToFit: false);

            case Parried10:
                return new DeathMessage(
                    "STAY DEAD THIS TIME",
                    Red,
                    "YOUR STRUGGLE MAKES ME ENJOY THIS MORE");

            case Parried8:
                return new DeathMessage(
                    "SILENCE",
                    Red,
                    "does your heart not grow heavy with the weight of your sins");

            case Parried5:
                return new DeathMessage(
                    "You little rat.",
                    Red,
                    "there is such little use in fighting this");

            case Parried3:
                return new DeathMessage(
                    "Conseraph is SICK of you",
                    Red,
                    "do you think you are clever");

            case Parried1:
                return new DeathMessage(
                    "Conseraph Killed You.",
                    Red,
                    "...how");

            case Enraged:
                return new DeathMessage(
                    "You were torn asunder by Conseraph.",
                    Red,
                    "You were alive too long anyway");

            case Singed:
                return new DeathMessage(
                    "You succumbed to Conseraph",
                    Red,
                    "When singed or in lava, slide bouncing and dashing is the best way to keep speed and get out!");

            case Normal:
                return new DeathMessage(
                    "You gave in to Conseraph",
                    Red,
                    "Try taking your time to ensure you do not need to backtrack or slow down!");

            default:
                Debug.LogWarning($"DeathMessages has no death called '{deathName}', so the normal Conseraph death is used. Add a case for it in DeathMessages.Get.");
                return Get(Normal);
        }
    }
    
    public static readonly string[] ManiaPhrases =
    {
        "HATRED",
        "IHATEYOU",
        "LIAR",
        "DECIEVER",
        "YOUAREALONE",
        "ANGER",
        "PERISH",
        "FOREVERALONE",
        "USELESS",
        "ISEEYOURSINS",
        "NOLOVE",
        "ABSENCE",
        "SUBMIT",
        "FALL",
        "DIE",
        "NO GOD NOW"
    };
}
