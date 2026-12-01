using UnityEngine;
public static class Taunt
{

    private static readonly string[] Close =
    {
        "behind you...",
        "so close!..",
        "just give in...",
        "its not that bad after all",
        "you did what was best for you...",
        "im here for you...",
        "dont run",
        "where are you going?",
        "why the rush?",
        "no need to panic",
        "He wouldn't save you at this point..",
        "His love isnt infinite",
        "He isnt here but I AM",
        "i am your friend",
        "look into my eyes...",
        "no need be be scared",
    };

    private static readonly string[] Enraged =
    {
        "AGAIN.",
        "YOU DARE",
        "THAT WILL NOT SAVE YOU",
        "DELAY THE INEVITABLE",
        "FOR WHAT?",
        "RAT",
        "WHAT WOULD HE THINK OF YOU",
        "RAGE",
        
        
    };
    public static string PickClose()
    {
        return Pick(Close);
    }
    public static string PickEnraged()
    {
        return Pick(Enraged);
    }

    private static string Pick(string[] phrases)
    {
        return phrases.Length > 0 ? phrases[Random.Range(0, phrases.Length)] : string.Empty;
    }
}
