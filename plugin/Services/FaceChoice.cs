namespace AutoTailWag.Services;

public enum FaceChoice
{
    None = 0,
    Smile = 1,
    Grin = 2,
    BigGrin = 3,
    Beam = 4,
    Simper = 5,
    Content = 6,
    Smirk = 7,
    Blush = 8,
    ShutEyes = 9,
    Sad = 10,
    Scared = 11,
    Amazed = 12,
    Ouch = 13,
    Annoyed = 14,
    Alert = 15,
    Worried = 16,
    Reflect = 17,
    Furrow = 18,
    Scoff = 19,
    WinkRight = 20,
    WinkLeft = 21,
    Sneer = 22,
    PuckerUp = 23,
    Concentrate = 24,
    Confused = 25,
    Ponder = 26,
    Endure = 27,
    FakeSmile = 28,
    Taunt = 29,
}

internal static class FaceChoices
{
    public static readonly string[] Names =
    [
        "None",
        "Smile",
        "Grin",
        "Big Grin",
        "Beam",
        "Simper",
        "Content",
        "Smirk",
        "Blush",
        "Shut Eyes",
        "Sad",
        "Scared",
        "Amazed",
        "Ouch",
        "Annoyed",
        "Alert",
        "Worried",
        "Reflect",
        "Furrow",
        "Scoff",
        "Wink (Right)",
        "Wink (Left)",
        "Sneer",
        "Pucker Up",
        "Concentrate",
        "Confused",
        "Ponder",
        "Endure",
        "Fake Smile",
        "Taunt",
    ];

    public static ushort EmoteId(FaceChoice choice) => choice switch
    {
        FaceChoice.Smile => 69,
        FaceChoice.Grin => 70,
        FaceChoice.BigGrin => 81,
        FaceChoice.Beam => 163,
        FaceChoice.Simper => 162,
        FaceChoice.Content => 236,
        FaceChoice.Smirk => 71,
        FaceChoice.Blush => 4,
        FaceChoice.ShutEyes => 73,
        FaceChoice.Sad => 74,
        FaceChoice.Scared => 75,
        FaceChoice.Amazed => 76,
        FaceChoice.Ouch => 77,
        FaceChoice.Annoyed => 78,
        FaceChoice.Alert => 79,
        FaceChoice.Worried => 80,
        FaceChoice.Reflect => 82,
        FaceChoice.Furrow => 83,
        FaceChoice.Scoff => 84,
        FaceChoice.WinkRight => 133,
        FaceChoice.WinkLeft => 184,
        FaceChoice.Sneer => 141,
        FaceChoice.PuckerUp => 152,
        FaceChoice.Concentrate => 160,
        FaceChoice.Confused => 161,
        FaceChoice.Ponder => 183,
        FaceChoice.Endure => 190,
        FaceChoice.FakeSmile => 228,
        FaceChoice.Taunt => 72,
        _ => 0,
    };

    public static string Name(FaceChoice choice)
    {
        var index = (int)choice;
        return index >= 0 && index < Names.Length ? Names[index] : "None";
    }
}
