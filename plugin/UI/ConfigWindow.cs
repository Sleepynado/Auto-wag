using AutoTailWag.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AutoTailWag.UI;

internal sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin) : base("Auto Tail Wag###AutoTailWagConfig")
    {
        this.plugin = plugin;
        Size = new System.Numerics.Vector2(500, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        var config = plugin.Configuration;
        ImGui.TextWrapped("Tails wag for Slappy kisses, head pets, and hugs. A livelier wag also lifts the tail. The person who starts a kiss wags too.");
        ImGui.Spacing();
        ImGui.TextWrapped(plugin.PenumbraStatus);
        ImGui.TextWrapped(plugin.LastTouchStatus);
        ImGui.TextWrapped(plugin.LastTailStatus);
        ImGui.Separator();

        var enabled = config.Enabled;
        if (ImGui.Checkbox("Enable tail wagging", ref enabled))
        {
            config.Enabled = enabled;
            config.Save();
        }

        var requireMod = config.RequirePenumbraMod;
        if (ImGui.Checkbox("Only wag while the Auto tail wag Penumbra mod is enabled", ref requireMod))
        {
            config.RequirePenumbraMod = requireMod;
            config.Save();
        }

        var npcs = config.IncludeNpcs;
        if (ImGui.Checkbox("Also react when NPCs pet, kiss, or hug", ref npcs))
        {
            config.IncludeNpcs = npcs;
            config.Save();
        }

        ImGui.Separator();
        Combo("Tail wag when kissing", config.KissWag, v => config.KissWag = v);
        Combo("Tail wag when hand resting on head", config.RestWag, v => config.RestWag = v);
        Combo("Tail wag when hand petting head", config.PetWag, v => config.PetWag = v);
        Combo("Tail wag when hugging", config.HugWag, v => config.HugWag = v);

        ImGui.Separator();
        Slider("Slow wag speed", config.SlowFrequency, 0.4f, 2.4f, v => config.SlowFrequency = v);
        Slider("Fast wag speed", config.FastFrequency, 1.8f, 6.5f, v => config.FastFrequency = v);
        Slider("Slow wag size", config.SlowAmplitude, 8f, 40f, v => config.SlowAmplitude = v);
        Slider("Fast wag size", config.FastAmplitude, 18f, 70f, v => config.FastAmplitude = v);
        ImGui.Spacing();
        ImGui.TextWrapped("If the Penumbra mod is enabled, its Omit / Slow / Normal / Hyped options are used for that character.");
    }

    private void Combo(string label, WagLevel value, Action<WagLevel> set)
    {
        var current = (int)value;
        if (ImGui.Combo(label, ref current, WagLevels.Names, WagLevels.Names.Length))
        {
            set((WagLevel)current);
            plugin.Configuration.Save();
        }
    }

    private void Slider(string label, float value, float min, float max, Action<float> set)
    {
        if (ImGui.SliderFloat(label, ref value, min, max))
        {
            set(value);
            plugin.Configuration.Save();
        }
    }
}
