using Dalamud.Configuration;
using Dalamud.Plugin;

namespace AutoTailWag;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public bool RequirePenumbraMod { get; set; } = true;
    public bool ReactToPets { get; set; } = true;
    public bool ReactToKisses { get; set; } = true;
    public bool IncludeNpcs { get; set; } = true;
    public float SlowFrequency { get; set; } = 1.15f;
    public float FastFrequency { get; set; } = 3.6f;
    public float SlowAmplitude { get; set; } = 14f;
    public float FastAmplitude { get; set; } = 30f;
    public float RestSpeed { get; set; } = 0.045f;
    public float FastSpeed { get; set; } = 0.28f;

    [NonSerialized]
    private IDalamudPluginInterface? pluginInterface;

    public void Initialize(IDalamudPluginInterface pi) => pluginInterface = pi;

    public void Save() => pluginInterface?.SavePluginConfig(this);
}
