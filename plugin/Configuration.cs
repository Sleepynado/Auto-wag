using AutoTailWag.Services;
using Dalamud.Configuration;
using Dalamud.Plugin;

namespace AutoTailWag;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 2;
    public bool Enabled { get; set; } = true;
    public bool RequirePenumbraMod { get; set; } = true;
    public bool IncludeNpcs { get; set; } = true;
    public WagLevel KissWag { get; set; } = WagLevel.Normal;
    public WagLevel RestWag { get; set; } = WagLevel.Slow;
    public WagLevel PetWag { get; set; } = WagLevel.Normal;
    public WagLevel HugWag { get; set; } = WagLevel.Normal;
    public float SlowFrequency { get; set; } = 1.25f;
    public float FastFrequency { get; set; } = 4.1f;
    public float SlowAmplitude { get; set; } = 22f;
    public float FastAmplitude { get; set; } = 48f;
    public float RestSpeed { get; set; } = 0.045f;
    public float FastSpeed { get; set; } = 0.28f;

    [NonSerialized]
    private IDalamudPluginInterface? pluginInterface;

    public void Initialize(IDalamudPluginInterface pi)
    {
        pluginInterface = pi;
        if (Version >= 2)
            return;

        Version = 2;
        if (SlowAmplitude <= 14.5f)
            SlowAmplitude = 22f;
        if (FastAmplitude <= 30.5f)
            FastAmplitude = 48f;
        if (SlowFrequency <= 1.16f)
            SlowFrequency = 1.25f;
        if (FastFrequency <= 3.65f)
            FastFrequency = 4.1f;
        Save();
    }

    public void Save() => pluginInterface?.SavePluginConfig(this);
}
