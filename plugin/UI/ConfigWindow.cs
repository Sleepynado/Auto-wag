using System.Numerics;
using AutoTailWag.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AutoTailWag.UI;

internal sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private string sharePaste = string.Empty;

    public ConfigWindow(Plugin plugin) : base("Auto Tail Wag###AutoTailWagConfig")
    {
        this.plugin = plugin;
        Size = new Vector2(440, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(340, 360),
            MaximumSize = new Vector2(900, 1200),
        };
    }

    public override void Draw()
    {
        var config = plugin.Configuration;
        var scale = Math.Max(1f, ImGui.GetFontSize() / 17f);

        ImGui.TextWrapped("These settings apply to your character. Tails wag for kisses, head pets, hugs, breast grabs, and touches below. Your own idle poses do not start a wag. Touching yourself counts while you use Slappy. Choose how each reaction looks, then open Slow, Normal, or Hyped to set the motion. Press Apply settings when you are done.");
        ImGui.Spacing();
        DrawStatus(plugin.LastTouchStatus);
        DrawStatus(plugin.LastTailStatus);
        DrawStatus(plugin.LastCrawlStatus);
        DrawStatus(plugin.LastLeashHolder);
        DrawStatus(plugin.LastLeashedPlayer);
        DrawStatus(plugin.LastLeashCarry);
        DrawStatus(plugin.LastLeashRole);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        var enabled = config.Enabled;
        if (ImGui.Checkbox("Enable tail wagging", ref enabled))
        {
            config.Enabled = enabled;
            config.Save();
        }

        var npcs = config.IncludeNpcs;
        if (ImGui.Checkbox("Also react when NPCs pet, kiss, hug, or touch", ref npcs))
        {
            config.IncludeNpcs = npcs;
            config.Save();
        }

        var crawlWhenLeashed = config.CrawlWhenLeashed;
        if (ImGui.Checkbox("Crawl while leashed by Slappy", ref crawlWhenLeashed))
        {
            config.CrawlWhenLeashed = crawlWhenLeashed;
            config.Save();
        }

        ImGui.TextWrapped("Crawl turns on only when a Leash Holder and a different Leashed player are both marked. Carrying the leash in both hands does not start crawl. The holder never crawls. The leashed player keeps crawling until the clip has been off their body for more than 5 seconds. A Slappy touch from the holder does not change those roles. The lines above show the current marks.");
        ImGui.Spacing();

        var whitelistOnly = config.WhitelistOnly;
        if (ImGui.Checkbox("Only wag selected players", ref whitelistOnly))
        {
            config.WhitelistOnly = whitelistOnly;
            config.Save();
        }

        ImGui.TextWrapped(whitelistOnly
            ? "Your own tail always uses your settings. Other players wag only if they are on this list."
            : "Your own tail always uses your settings. Other players still wag on your screen with default or shared settings.");
        ImGui.Spacing();
        DrawStatus(plugin.TargetLabel);
        if (ImGui.Button("Add target to selected players", new Vector2(-1, 0)))
            plugin.AddTargetToWhitelist();

        if (config.Whitelist.Count > 0)
        {
            ImGui.Spacing();
            foreach (var key in config.Whitelist.ToList())
            {
                var at = key.IndexOf('@');
                ImGui.TextUnformatted(at > 0 ? key[..at] : key);
                ImGui.SameLine();
                if (ImGui.SmallButton($"Remove##white-{key}"))
                    plugin.RemoveWhitelist(key);
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextUnformatted("Reactions");
        ImGui.Spacing();
        Combo("Kissing", config.KissWag, v => config.KissWag = v);
        Combo("Hand resting on head", config.RestWag, v => config.RestWag = v);
        Combo("Hand petting head", config.PetWag, v => config.PetWag = v);
        Combo("Hugging", config.HugWag, v => config.HugWag = v);
        Combo("Breasts grabbed or kissed", config.BreastWag, v => config.BreastWag = v);
        Combo("Touched below", config.GroinWag, v => config.GroinWag = v);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextUnformatted("Wag styles");
        ImGui.Spacing();

        StyleSection("Slow", config.SlowSpeed, config.SlowWidth, config.SlowLift, config.SlowCurl,
            speed => config.SlowSpeed = speed,
            width => config.SlowWidth = width,
            lift => config.SlowLift = lift,
            curl => config.SlowCurl = curl,
            scale);
        StyleSection("Normal", config.NormalSpeed, config.NormalWidth, config.NormalLift, config.NormalCurl,
            speed => config.NormalSpeed = speed,
            width => config.NormalWidth = width,
            lift => config.NormalLift = lift,
            curl => config.NormalCurl = curl,
            scale);
        StyleSection("Hyped", config.HypedSpeed, config.HypedWidth, config.HypedLift, config.HypedCurl,
            speed => config.HypedSpeed = speed,
            width => config.HypedWidth = width,
            lift => config.HypedLift = lift,
            curl => config.HypedCurl = curl,
            scale);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextUnformatted("Share settings");
        ImGui.Spacing();
        ImGui.TextWrapped("Copy your share link and send it to a friend. They can target your character, paste the link, and apply it. This stores a snapshot. If you change your settings later, send a new link.");
        ImGui.Spacing();
        if (ImGui.Button("Copy my share link", new Vector2(-1, 0)))
        {
            ImGui.SetClipboardText(plugin.CreateShareLink());
            plugin.CopyShareLink();
        }

        ImGui.Spacing();
        DrawStatus(plugin.TargetLabel);
        ImGui.SetNextItemWidth(-1);
        ImGui.InputText("##SharePaste", ref sharePaste, 2048);
        if (ImGui.Button("Apply share link to target", new Vector2(-1, 0)))
            plugin.ApplyShareLinkToTarget(sharePaste);

        ImGui.Spacing();
        DrawStatus(plugin.LastShareStatus);

        if (config.SharedProfiles.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted("Saved character settings");
            ImGui.Spacing();
            foreach (var key in config.SharedProfiles.Keys.ToList())
            {
                ImGui.TextUnformatted(key);
                ImGui.SameLine();
                if (ImGui.SmallButton($"Remove##{key}"))
                    plugin.RemoveSharedProfile(key);
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        if (ImGui.Button("Apply settings", new Vector2(-1, 0)))
            plugin.ApplySettings();
        ImGui.Spacing();
        DrawStatus(plugin.LastApplyStatus);
    }

    private static void DrawStatus(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.82f, 0.86f, 0.92f, 1f));
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    private void Combo(string label, WagLevel value, Action<WagLevel> set)
    {
        ImGui.TextUnformatted(label);
        ImGui.SetNextItemWidth(-1);
        var current = (int)value;
        if (ImGui.Combo($"##{label}", ref current, WagLevels.Names, WagLevels.Names.Length))
        {
            set((WagLevel)current);
            plugin.Configuration.Save();
        }

        ImGui.Spacing();
    }

    private void StyleSection(
        string title,
        float speed,
        float width,
        float lift,
        float curl,
        Action<float> setSpeed,
        Action<float> setWidth,
        Action<float> setLift,
        Action<float> setCurl,
        float scale)
    {
        ImGui.PushID(title);
        if (!ImGui.CollapsingHeader(title))
        {
            ImGui.PopID();
            return;
        }

        ImGui.Indent(8f * scale);
        Slider("Wag speed", speed, 0.3f, 7f, setSpeed);
        Slider("Left to right", width, 4f, 80f, setWidth);
        Slider("Tail height", lift, 0f, 40f, setLift);
        Slider("Tail curl", curl, 0f, 40f, setCurl);
        ImGui.Unindent(8f * scale);
        ImGui.Spacing();
        ImGui.PopID();
    }

    private void Slider(string label, float value, float min, float max, Action<float> set)
    {
        ImGui.TextUnformatted(label);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderFloat($"##{label}", ref value, min, max, "%.2f"))
        {
            set(value);
            plugin.Configuration.Save();
        }

        ImGui.Spacing();
    }
}
