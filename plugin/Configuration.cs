using AutoTailWag.Services;
using Dalamud.Configuration;
using Dalamud.Plugin;

namespace AutoTailWag;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 8;
    public bool Enabled { get; set; } = true;
    public bool RequirePenumbraMod { get; set; }
    public bool IncludeNpcs { get; set; } = true;
    public bool WhitelistOnly { get; set; } = true;
    public bool CrawlWhenLeashed { get; set; } = true;
    public bool ExpressionsEnabled { get; set; } = true;
    public FaceChoice KissFace { get; set; } = FaceChoice.None;
    public FaceChoice RestFace { get; set; } = FaceChoice.None;
    public FaceChoice PetFace { get; set; } = FaceChoice.None;
    public FaceChoice HugFace { get; set; } = FaceChoice.None;
    public FaceChoice BreastFace { get; set; } = FaceChoice.None;
    public FaceChoice GroinFace { get; set; } = FaceChoice.None;
    public List<string> Whitelist { get; set; } = [];
    public WagLevel KissWag { get; set; } = WagLevel.Normal;
    public WagLevel RestWag { get; set; } = WagLevel.Slow;
    public WagLevel PetWag { get; set; } = WagLevel.Normal;
    public WagLevel HugWag { get; set; } = WagLevel.Normal;
    public WagLevel BreastWag { get; set; } = WagLevel.Normal;
    public WagLevel GroinWag { get; set; } = WagLevel.Normal;
    public float SlowSpeed { get; set; } = 0.7f;
    public float SlowWidth { get; set; } = 12f;
    public float SlowLift { get; set; } = 6f;
    public float SlowCurl { get; set; } = 5f;
    public float NormalSpeed { get; set; } = 1.15f;
    public float NormalWidth { get; set; } = 18f;
    public float NormalLift { get; set; } = 12f;
    public float NormalCurl { get; set; } = 10f;
    public float HypedSpeed { get; set; } = 1.9f;
    public float HypedWidth { get; set; } = 26f;
    public float HypedLift { get; set; } = 20f;
    public float HypedCurl { get; set; } = 16f;
    public float SlowFrequency { get; set; } = 1.25f;
    public float FastFrequency { get; set; } = 4.1f;
    public float SlowAmplitude { get; set; } = 22f;
    public float FastAmplitude { get; set; } = 48f;
    public float RestSpeed { get; set; } = 0.045f;
    public float FastSpeed { get; set; } = 0.28f;
    public Dictionary<string, SharedWagSettings> SharedProfiles { get; set; } = [];

    [NonSerialized]
    private IDalamudPluginInterface? pluginInterface;

    public void Initialize(IDalamudPluginInterface pi)
    {
        pluginInterface = pi;
        SharedProfiles ??= [];
        Whitelist ??= [];
        if (Version >= 8)
            return;

        if (Version >= 7)
        {
            ExpressionsEnabled = true;
            Version = 8;
            Save();
            return;
        }

        if (Version >= 6)
        {
            CrawlWhenLeashed = true;
            Version = 8;
            Save();
            return;
        }

        if (Version >= 5)
        {
            SlowCurl = SlowLift;
            NormalCurl = NormalLift;
            HypedCurl = HypedLift;
            foreach (var profile in SharedProfiles.Values)
            {
                if (profile.SlowCurl == 0f && profile.NormalCurl == 0f && profile.HypedCurl == 0f)
                {
                    profile.SlowCurl = profile.SlowLift;
                    profile.NormalCurl = profile.NormalLift;
                    profile.HypedCurl = profile.HypedLift;
                }
            }

            CrawlWhenLeashed = true;
            Version = 8;
            Save();
            return;
        }

        if (Version >= 4)
        {
            WhitelistOnly = true;
            SlowCurl = SlowLift;
            NormalCurl = NormalLift;
            HypedCurl = HypedLift;
            CrawlWhenLeashed = true;
            Version = 8;
            Save();
            return;
        }

        if (Version >= 3)
        {
            BreastWag = WagLevel.Normal;
            GroinWag = WagLevel.Normal;
            WhitelistOnly = true;
            SlowCurl = SlowLift;
            NormalCurl = NormalLift;
            HypedCurl = HypedLift;
            CrawlWhenLeashed = true;
            ExpressionsEnabled = true;
            Version = 8;
            Save();
            return;
        }

        if (Version < 2)
        {
            if (SlowAmplitude <= 14.5f)
                SlowAmplitude = 22f;
            if (FastAmplitude <= 30.5f)
                FastAmplitude = 48f;
            if (SlowFrequency <= 1.16f)
                SlowFrequency = 1.25f;
            if (FastFrequency <= 3.65f)
                FastFrequency = 4.1f;
        }

        SlowSpeed = SlowFrequency;
        SlowWidth = SlowAmplitude;
        SlowLift = 8f;
        HypedSpeed = FastFrequency;
        HypedWidth = FastAmplitude;
        HypedLift = 26f;
        NormalSpeed = (SlowSpeed + HypedSpeed) * 0.5f;
        NormalWidth = (SlowWidth + HypedWidth) * 0.5f;
        NormalLift = 16f;
        RequirePenumbraMod = false;
        BreastWag = WagLevel.Normal;
        GroinWag = WagLevel.Normal;
        WhitelistOnly = true;
        SlowCurl = SlowLift;
        NormalCurl = NormalLift;
        HypedCurl = HypedLift;
        CrawlWhenLeashed = true;
        ExpressionsEnabled = true;
        Version = 8;
        Save();
    }

    public WagStyle StyleFor(WagLevel level) => level switch
    {
        WagLevel.Slow => new WagStyle(SlowSpeed, SlowWidth, SlowLift, SlowCurl),
        WagLevel.Hyped => new WagStyle(HypedSpeed, HypedWidth, HypedLift, HypedCurl),
        _ => new WagStyle(NormalSpeed, NormalWidth, NormalLift, NormalCurl),
    };

    public void Save() => pluginInterface?.SavePluginConfig(this);
}

public readonly record struct WagStyle(float Speed, float Width, float Lift, float Curl);
