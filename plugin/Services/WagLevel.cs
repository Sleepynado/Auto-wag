namespace AutoTailWag.Services;

public enum WagLevel
{
    Omit = 0,
    Slow = 1,
    Normal = 2,
    Hyped = 3,
}

internal static class WagLevels
{
    public static readonly string[] Names = ["Omit", "Slow", "Normal", "Hyped"];

    public static WagLevel Parse(string? name, WagLevel fallback)
    {
        if (string.IsNullOrWhiteSpace(name))
            return fallback;

        for (var i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i], name, StringComparison.OrdinalIgnoreCase))
                return (WagLevel)i;
        }

        return fallback;
    }

    public static WagLevel Max(WagLevel a, WagLevel b) => a >= b ? a : b;

    public static float Intensity(WagLevel level) => level switch
    {
        WagLevel.Slow => 0.18f,
        WagLevel.Normal => 0.55f,
        WagLevel.Hyped => 1f,
        _ => 0f,
    };
}
