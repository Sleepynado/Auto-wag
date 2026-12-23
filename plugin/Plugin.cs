using System.Diagnostics;
using AutoTailWag.Native;
using AutoTailWag.Services;
using AutoTailWag.UI;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;

namespace AutoTailWag;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/autotailwag";
    private const string UpdateAnimationsSignature = "E8 ?? ?? ?? ?? 48 8B 0D ?? ?? ?? ?? 48 8B 6C 24 58";
    private const string RenderSignature = "E8 ?? ?? ?? ?? 48 81 C3 ?? ?? ?? ?? BF ?? ?? ?? ?? 33 ED";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly IFramework framework;
    private readonly IObjectTable objects;
    private readonly ITargetManager targets;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly WindowSystem windows = new("AutoTailWag");
    private readonly ConfigWindow configWindow;
    private readonly PenumbraGate penumbra;
    private readonly PetDetector detector;
    private readonly LeashDetector leashDetector;
    private readonly CrawlGate crawl;
    private readonly ExpressionGate expressions;
    private readonly TailWagger wagger = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Dictionary<nint, TouchState> lastTouches = [];
    private Hook<UpdateAnimationsDelegate>? updateHook;
    private Hook<RenderDelegate>? renderHook;
    private float lastApplyTime;
    private float lastDetectTime;
    private bool appliedThisFrame;
    private bool poseFresh = true;
    private bool detectedThisFrame;
    private bool lastLocalLeashed;

    private unsafe delegate void UpdateAnimationsDelegate(Skeleton* first, float deltaTime);

    private delegate nint RenderDelegate(nint a1, nint a2, nint a3, int a4);

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IFramework framework,
        IObjectTable objects,
        ITargetManager targets,
        IClientState clientState,
        IGameInteropProvider interop,
        ISigScanner scanner,
        IKeyState keyState,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.framework = framework;
        this.objects = objects;
        this.targets = targets;
        this.clientState = clientState;
        this.log = log;

        Configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Configuration.Initialize(pluginInterface);
        try
        {
            penumbra = new PenumbraGate(pluginInterface, log);
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Penumbra could not be reached, so tail wagging will use the plugin settings.");
            Configuration.RequirePenumbraMod = false;
            penumbra = PenumbraGate.Unavailable(log);
        }
        detector = new PetDetector(objects, new SlappyInput(keyState, pluginInterface));
        leashDetector = new LeashDetector(objects);
        crawl = new CrawlGate(pluginInterface, log);
        expressions = new ExpressionGate(log);
        configWindow = new ConfigWindow(this);
        windows.AddWindow(configWindow);

        commandManager.AddHandler(Command, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Auto Tail Wag settings.",
        });

        pluginInterface.UiBuilder.Draw += OnDraw;
        pluginInterface.UiBuilder.OpenConfigUi += ToggleConfig;
        pluginInterface.UiBuilder.OpenMainUi += ToggleConfig;
        framework.Update += OnFramework;

        TryHook(interop, scanner);
        log.Information("Auto Tail Wag loaded.");
    }

    public Configuration Configuration { get; }

    public string PenumbraStatus => penumbra.Status;

    public string LastTouchStatus { get; private set; } = "No pet, kiss, hug, or touch right now.";

    public string LastCrawlStatus => crawl.Status;

    public string LastLeashHolder => leashDetector.HolderLabel;

    public string LastLeashedPlayer => leashDetector.LeashedLabel;

    public string LastLeashCarry => leashDetector.CarryLabel;

    public string LastLeashRole => leashDetector.LocalRoleLabel;

    public string LastExpressionStatus => expressions.Status;

    public string LastTailStatus { get; private set; } = "Tail bones have not been checked yet.";

    public string LastShareStatus { get; private set; } = "Copy your share link, or paste a friend's link and apply it to your target.";

    public string LastApplyStatus { get; private set; } = "Change the settings, then press Apply settings.";

    public int SettingsRevision { get; private set; }

    public string TargetLabel
    {
        get
        {
            var target = ShareTarget();
            return target == null ? "No other player targeted." : $"Target: {target.Name}";
        }
    }

    public string CreateShareLink() => ShareLink.Create(Configuration);

    public void CopyShareLink()
    {
        LastShareStatus = "Share link copied. Send it to a friend so they can apply it to your character.";
    }

    public bool ApplyShareLinkToTarget(string text)
    {
        var target = ShareTarget();
        if (target == null)
        {
            LastShareStatus = "Target another player first, then apply their share link.";
            return false;
        }

        if (!ShareLink.TryParse(text, out var settings))
        {
            LastShareStatus = "That share link could not be read.";
            return false;
        }

        var key = CharacterKey(target);
        Configuration.SharedProfiles[key] = settings;
        if (!Configuration.Whitelist.Contains(key))
            Configuration.Whitelist.Add(key);
        Configuration.Save();
        SettingsRevision++;
        LastShareStatus = $"Applied share link to {target.Name}.";
        return true;
    }

    public bool AddTargetToWhitelist()
    {
        var target = ShareTarget();
        if (target == null)
        {
            LastApplyStatus = "Target another player first, then add them to the list.";
            return false;
        }

        var key = CharacterKey(target);
        if (!Configuration.Whitelist.Contains(key))
            Configuration.Whitelist.Add(key);
        Configuration.Save();
        LastApplyStatus = $"Added {target.Name} to the selected players.";
        return true;
    }

    public void RemoveWhitelist(string key)
    {
        if (!Configuration.Whitelist.Remove(key))
            return;
        Configuration.Save();
        LastApplyStatus = "Removed that player from the selected list.";
    }

    public void ApplySettings()
    {
        Configuration.Save();
        SettingsRevision++;
        LastApplyStatus = "Settings applied.";
    }

    public void RemoveSharedProfile(string key)
    {
        if (!Configuration.SharedProfiles.Remove(key))
            return;
        Configuration.Save();
        LastShareStatus = "Removed that shared profile.";
    }

    public void Dispose()
    {
        framework.Update -= OnFramework;
        pluginInterface.UiBuilder.Draw -= OnDraw;
        pluginInterface.UiBuilder.OpenConfigUi -= ToggleConfig;
        pluginInterface.UiBuilder.OpenMainUi -= ToggleConfig;
        crawl.Release(objects.LocalPlayer);
        expressions.Release(objects.LocalPlayer);
        commandManager.RemoveHandler(Command);
        windows.RemoveAllWindows();
        updateHook?.Disable();
        updateHook?.Dispose();
        renderHook?.Disable();
        renderHook?.Dispose();
        Configuration.Save();
    }

    private void OnCommand(string command, string args) => ToggleConfig();

    private void ToggleConfig() => configWindow.Toggle();

    private void OnFramework(IFramework framework)
    {
        appliedThisFrame = false;
        poseFresh = true;
        detectedThisFrame = false;
        if (renderHook == null && updateHook == null)
            ApplyWags();
    }

    private void OnDraw()
    {
        windows.Draw();
        DetectTouches();
    }

    private unsafe void TryHook(IGameInteropProvider interop, ISigScanner scanner)
    {
        try
        {
            var address = ResolveCall(scanner, UpdateAnimationsSignature);
            if (address == nint.Zero)
            {
                log.Warning("Could not find the animation update, so tail wagging will use the bone render update.");
            }
            else
            {
                updateHook = interop.HookFromAddress<UpdateAnimationsDelegate>(address, OnUpdateAnimations);
                updateHook.Enable();
            }
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Animation hook failed, so tail wagging will run on the framework tick.");
            updateHook = null;
        }

        try
        {
            var renderAddress = ResolveCall(scanner, RenderSignature);
            if (renderAddress == nint.Zero)
            {
                log.Warning("Could not find the bone render update, so pets will be checked while the UI draws.");
                return;
            }

            renderHook = interop.HookFromAddress<RenderDelegate>(renderAddress, OnRender);
            renderHook.Enable();
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Bone render hook failed, so pets will be checked while the UI draws.");
            renderHook = null;
        }
    }

    private nint OnRender(nint a1, nint a2, nint a3, int a4)
    {
        ApplyWags();
        var result = renderHook!.Original(a1, a2, a3, a4);
        DetectTouches();
        return result;
    }

    private unsafe void OnUpdateAnimations(Skeleton* first, float deltaTime)
    {
        updateHook!.Original(first, deltaTime);
        poseFresh = true;
        if (renderHook == null)
            ApplyWags();
    }

    private void ApplyWags()
    {
        if (appliedThisFrame && !poseFresh)
            return;

        var advance = !appliedThisFrame;
        appliedThisFrame = true;
        poseFresh = false;

        try
        {
            var now = (float)clock.Elapsed.TotalSeconds;
            var dt = lastApplyTime > 0f ? Math.Clamp(now - lastApplyTime, 0.001f, 0.05f) : 1f / 60f;
            if (advance)
                lastApplyTime = now;
            penumbra.Probe();

            var alive = new HashSet<nint>();
            foreach (var obj in objects)
            {
                if (obj == null || obj.Address == 0)
                    continue;
                if (obj.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                    continue;
                if (!SkeletonReader.IsCharacter(obj.Address))
                    continue;
                if (!SkeletonReader.TryRead(obj.Address, out var skeleton) || skeleton == null)
                    continue;
                if (LeashDetector.IsLeash(skeleton))
                    continue;

                alive.Add(obj.Address);
                var tune = TuneFor(obj);
                lastTouches.TryGetValue(obj.Address, out var touch);
                if (!tune.Enabled)
                    touch = TouchState.None;
                var wagging = wagger.Apply(obj.Address, skeleton, touch, tune, dt, now, advance, SettingsRevision);

                if (objects.LocalPlayer?.Address == obj.Address)
                {
                    if (!wagger.HasTail(skeleton))
                        LastTailStatus = "No tail bones found on this character.";
                    else if (wagging)
                        LastTailStatus = "Tail bones found. Wagging.";
                    else
                        LastTailStatus = "Tail bones found.";
                }
            }

            detector.ForgetGone(alive);
            wagger.ForgetGone(alive);
            foreach (var key in lastTouches.Keys.Where(k => !alive.Contains(k)).ToList())
                lastTouches.Remove(key);
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Tail wag update failed.");
        }
    }

    private void DetectTouches()
    {
        if (detectedThisFrame)
            return;
        detectedThisFrame = true;

        try
        {
            var now = (float)clock.Elapsed.TotalSeconds;
            var dt = lastDetectTime > 0f ? Math.Clamp(now - lastDetectTime, 0.001f, 0.05f) : 1f / 60f;
            lastDetectTime = now;
            penumbra.Probe();

            var localTouched = false;
            var localChecked = false;
            var localLeashed = lastLocalLeashed;
            foreach (var obj in objects)
            {
                if (obj == null || obj.Address == 0)
                    continue;
                if (obj.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                    continue;
                if (!SkeletonReader.IsCharacter(obj.Address))
                    continue;
                if (!SkeletonReader.TryRead(obj.Address, out var skeleton) || skeleton == null)
                    continue;
                if (LeashDetector.IsLeash(skeleton))
                    continue;

                if (objects.LocalPlayer?.Address == obj.Address)
                {
                    localChecked = true;
                    localLeashed = leashDetector.IsLeashed(obj, skeleton, now);
                    lastLocalLeashed = localLeashed;
                }

                var tune = TuneFor(obj);
                var local = objects.LocalPlayer?.Address == obj.Address;
                var touch = tune.Enabled || (local && Configuration.ExpressionsEnabled)
                    ? detector.Measure(obj, skeleton, Configuration, tune, dt, now)
                    : TouchState.None;
                lastTouches[obj.Address] = touch;

                if (touch.Active && local)
                {
                    localTouched = true;
                    LastTouchStatus = StatusFor(touch);
                }

                if (local)
                    expressions.Update(obj, touch, Configuration, now, clientState.IsGPosing);
            }

            if (!localTouched)
                LastTouchStatus = "No pet, kiss, hug, or touch right now.";

            if (objects.LocalPlayer == null)
            {
                lastLocalLeashed = false;
                localLeashed = false;
                expressions.Release(null);
            }
            else if (!localChecked)
            {
                localLeashed = lastLocalLeashed;
            }

            crawl.Update(objects.LocalPlayer, localLeashed, Configuration.CrawlWhenLeashed, clientState.IsGPosing);
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Pet detection failed.");
        }
    }

    private ModTune TuneFor(IGameObject obj)
    {
        if (objects.LocalPlayer?.Address == obj.Address)
            return ModTune.Default(Configuration);
        if (obj is not IPlayerCharacter player)
            return ModTune.Disabled;

        var key = CharacterKey(player);
        if (Configuration.WhitelistOnly && !Configuration.Whitelist.Contains(key))
            return ModTune.Disabled;
        if (Configuration.SharedProfiles.TryGetValue(key, out var shared))
            return ModTune.FromShared(shared);
        return ModTune.SharedDefault;
    }

    private IPlayerCharacter? ShareTarget()
    {
        if (targets.Target is not IPlayerCharacter player || player.Address == 0)
            return null;
        if (objects.LocalPlayer?.Address == player.Address)
            return null;
        return player;
    }

    internal static string CharacterKey(IPlayerCharacter player)
        => $"{player.Name}@{player.HomeWorld.RowId}";

    private static string StatusFor(TouchState touch)
    {
        var pace = touch.Level switch
        {
            WagLevel.Omit => "no wag",
            WagLevel.Slow => "slow wag",
            WagLevel.Hyped => "hyped wag",
            _ => "normal wag",
        };

        if (touch.Groin)
            return $"Touched below: {pace}.";
        if (touch.Breast)
            return $"Breasts touched: {pace}.";
        if (touch.Hugged)
            return $"Being hugged: {pace}.";
        if (touch.Kissing && touch.Kissed)
            return $"Kissing: {pace}.";
        if (touch.Kissing)
            return $"Kissing: {pace}.";
        if (touch.Kissed)
            return $"Kissed: {pace}.";
        if (touch.Petting)
            return $"Hand petting the head: {pace}.";
        return $"Hand resting on the head: {pace}.";
    }

    private static nint ResolveCall(ISigScanner scanner, string signature)
    {
        if (!scanner.TryScanText(signature, out var address) || address == nint.Zero)
            return nint.Zero;

        unsafe
        {
            var ptr = (byte*)address;
            if (*ptr != 0xE8)
                return address;
            var relative = *(int*)(ptr + 1);
            return address + 5 + relative;
        }
    }
}
