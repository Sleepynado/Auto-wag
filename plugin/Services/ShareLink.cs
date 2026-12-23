using System.Text;
using System.Text.Json;

namespace AutoTailWag.Services;

using AutoTailWag;

internal static class ShareLink
{
    private const string Prefix = "ATW1.";

    public static string Create(Configuration config)
    {
        var payload = SharedWagSettings.From(config);
        var json = JsonSerializer.Serialize(payload);
        return Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(json))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryParse(string? text, out SharedWagSettings settings)
    {
        settings = new SharedWagSettings();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();
        var start = trimmed.IndexOf(Prefix, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            return false;

        var encoded = trimmed[(start + Prefix.Length)..].Trim();
        var end = encoded.IndexOfAny([' ', '\r', '\n', '\t']);
        if (end >= 0)
            encoded = encoded[..end];

        try
        {
            var padded = encoded.Replace('-', '+').Replace('_', '/');
            padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            var parsed = JsonSerializer.Deserialize<SharedWagSettings>(json);
            if (parsed == null)
                return false;
            settings = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }
}

[Serializable]
public sealed class SharedWagSettings
{
    public bool Enabled { get; set; } = true;
    public WagLevel KissWag { get; set; } = WagLevel.Normal;
    public WagLevel RestWag { get; set; } = WagLevel.Slow;
    public WagLevel PetWag { get; set; } = WagLevel.Normal;
    public WagLevel HugWag { get; set; } = WagLevel.Normal;
    public WagLevel BreastWag { get; set; } = WagLevel.Normal;
    public WagLevel GroinWag { get; set; } = WagLevel.Normal;
    public float SlowSpeed { get; set; } = 0.7f;
    public float SlowWidth { get; set; } = 12f;
    public float SlowLift { get; set; } = 6f;
    public float NormalSpeed { get; set; } = 1.15f;
    public float NormalWidth { get; set; } = 18f;
    public float NormalLift { get; set; } = 12f;
    public float HypedSpeed { get; set; } = 1.9f;
    public float HypedWidth { get; set; } = 26f;
    public float HypedLift { get; set; } = 20f;

    public static SharedWagSettings From(Configuration config) => new()
    {
        Enabled = config.Enabled,
        KissWag = config.KissWag,
        RestWag = config.RestWag,
        PetWag = config.PetWag,
        HugWag = config.HugWag,
        BreastWag = config.BreastWag,
        GroinWag = config.GroinWag,
        SlowSpeed = config.SlowSpeed,
        SlowWidth = config.SlowWidth,
        SlowLift = config.SlowLift,
        NormalSpeed = config.NormalSpeed,
        NormalWidth = config.NormalWidth,
        NormalLift = config.NormalLift,
        HypedSpeed = config.HypedSpeed,
        HypedWidth = config.HypedWidth,
        HypedLift = config.HypedLift,
    };

    public WagStyle StyleFor(WagLevel level) => level switch
    {
        WagLevel.Slow => new WagStyle(SlowSpeed, SlowWidth, SlowLift),
        WagLevel.Hyped => new WagStyle(HypedSpeed, HypedWidth, HypedLift),
        _ => new WagStyle(NormalSpeed, NormalWidth, NormalLift),
    };
}
