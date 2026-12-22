using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AutoTailWag.UI;

internal sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin) : base("Auto Tail Wag###AutoTailWagConfig")
    {
        this.plugin = plugin;
        Size = new System.Numerics.Vector2(460, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        var config = plugin.Configuration;
        ImGui.TextWrapped("When someone pets the top of a head with Slappy, including your own hand on your own head, that character's tail wags. A resting hand gives a slow wag. A moving hand makes it faster. Any Slappy kiss from another player starts a wag too. A kiss on the lips uses the fast wag.");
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

        var pets = config.ReactToPets;
        if (ImGui.Checkbox("React to pets on the top of the head", ref pets))
        {
            config.ReactToPets = pets;
            config.Save();
        }

        var kisses = config.ReactToKisses;
        if (ImGui.Checkbox("React to kisses", ref kisses))
        {
            config.ReactToKisses = kisses;
            config.Save();
        }

        var npcs = config.IncludeNpcs;
        if (ImGui.Checkbox("Also react when NPCs pet or kiss", ref npcs))
        {
            config.IncludeNpcs = npcs;
            config.Save();
        }

        ImGui.Separator();
        Slider("Slow wag speed", config.SlowFrequency, 0.4f, 2.2f, v => config.SlowFrequency = v);
        Slider("Fast wag speed", config.FastFrequency, 1.8f, 6f, v => config.FastFrequency = v);
        Slider("Slow wag size", config.SlowAmplitude, 4f, 28f, v => config.SlowAmplitude = v);
        Slider("Fast wag size", config.FastAmplitude, 12f, 48f, v => config.FastAmplitude = v);
        ImGui.Spacing();
        ImGui.TextWrapped("In Penumbra, enable Auto tail wag. The Slow wag and Fast wag options change how wide those two speeds look.");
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
