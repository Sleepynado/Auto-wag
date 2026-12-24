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
        Size = new Vector2(460, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(360, 360),
            MaximumSize = new Vector2(900, 1200),
        };
    }

    public override void Draw()
    {
        var scale = Math.Max(1f, ImGui.GetFontSize() / 17f);
        if (!ImGui.BeginTabBar("AutoTailWagTabs"))
            return;

        if (ImGui.BeginTabItem("General"))
        {
            DrawGeneral();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Auto wag"))
        {
            DrawAutoWag(scale);
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Leash"))
        {
            DrawLeash();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Expressions"))
        {
            DrawExpressions();
            ImGui.EndTabItem();
        }

        ImGui.EndTabBar();
    }

    private void DrawGeneral()
    {
        var config = plugin.Configuration;
        ImGui.TextWrapped("These settings apply to your character. The dashboard shows what the plugin sees right now. Other tabs hold the wag, leash, and expression choices.");
        ImGui.Spacing();
        DrawStatus(plugin.LastTouchStatus);
        DrawStatus(plugin.LastTailStatus);
        DrawStatus(plugin.LastCrawlStatus);
        DrawStatus(plugin.LastExpressionStatus);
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

        DrawCrawlToggle(config);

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

    private void DrawAutoWag(float scale)
    {
        var config = plugin.Configuration;
        ImGui.TextWrapped("Choose how each touch makes the tail wag. Open Slow, Normal, or Hyped to set the motion. Idle poses do not start a wag. Touching yourself counts while you use Slappy.");
        ImGui.Spacing();
        DrawStatus(plugin.LastTouchStatus);
        DrawStatus(plugin.LastTailStatus);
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
    }

    private void DrawLeash()
    {
        var config = plugin.Configuration;
        DrawCrawlToggle(config);
        ImGui.TextWrapped("Crawl turns on only when a Leash Holder and a different Leashed player are both marked. Carrying the leash in both hands does not start crawl. The holder never crawls. The leashed player keeps crawling until the clip has been off their body for more than 5 seconds. A Slappy touch from the holder does not change those roles. When the leash comes off, the crawl mod and your previous pose go back.");
        ImGui.Spacing();
        DrawStatus(plugin.LastCrawlStatus);
        DrawStatus(plugin.LastLeashHolder);
        DrawStatus(plugin.LastLeashedPlayer);
        DrawStatus(plugin.LastLeashCarry);
        DrawStatus(plugin.LastLeashRole);
    }

    private void DrawExpressions()
    {
        var config = plugin.Configuration;
        ImGui.TextWrapped("Pick a facial expression for each touch. The expression stays on while that touch lasts, then your previous face returns. These choices apply to your character.");
        ImGui.Spacing();
        DrawStatus(plugin.LastTouchStatus);
        DrawStatus(plugin.LastExpressionStatus);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        var expressionsEnabled = config.ExpressionsEnabled;
        if (ImGui.Checkbox("Enable expressions on touch", ref expressionsEnabled))
        {
            config.ExpressionsEnabled = expressionsEnabled;
            config.Save();
        }

        ImGui.Spacing();
        FaceCombo("Kissing", config.KissFace, v => config.KissFace = v);
        FaceCombo("Hand resting on head", config.RestFace, v => config.RestFace = v);
        FaceCombo("Hand petting head", config.PetFace, v => config.PetFace = v);
        FaceCombo("Hugging", config.HugFace, v => config.HugFace = v);
        FaceCombo("Breasts grabbed or kissed", config.BreastFace, v => config.BreastFace = v);
        FaceCombo("Touched below", config.GroinFace, v => config.GroinFace = v);
    }

    private void DrawCrawlToggle(Configuration config)
    {
        var crawlWhenLeashed = config.CrawlWhenLeashed;
        if (ImGui.Checkbox("Enable auto crawl while leashed", ref crawlWhenLeashed))
        {
            config.CrawlWhenLeashed = crawlWhenLeashed;
            config.Save();
        }

        ImGui.TextWrapped(crawlWhenLeashed
            ? "Auto crawl is on. Uncheck this to disable it."
            : "Auto crawl is disabled.");
        ImGui.Spacing();
    }

    private static void DrawStatus(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.82f, 0.86f, 0.92f, 1f));
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    private void Combo(string label, WagLevel value, Action<WagLevel> set)
    {
        ImGui.PushID(label);
        ImGui.TextUnformatted(label);
        ImGui.SetNextItemWidth(-1);
        var current = (int)value;
        if (ImGui.Combo("##wag", ref current, WagLevels.Names, WagLevels.Names.Length))
        {
            set((WagLevel)current);
            plugin.Configuration.Save();
        }

        ImGui.PopID();
        ImGui.Spacing();
    }

    private void FaceCombo(string label, FaceChoice value, Action<FaceChoice> set)
    {
        ImGui.PushID(label);
        ImGui.TextUnformatted(label);
        ImGui.SetNextItemWidth(-1);
        var current = (int)value;
        if (ImGui.Combo("##face", ref current, FaceChoices.Names, FaceChoices.Names.Length))
        {
            set((FaceChoice)current);
            plugin.Configuration.Save();
        }

        ImGui.PopID();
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
