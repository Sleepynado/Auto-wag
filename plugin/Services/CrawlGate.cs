using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Penumbra.Api.Enums;
using Penumbra.Api.IpcSubscribers;

namespace AutoTailWag.Services;

internal sealed class CrawlGate
{
    public const string ModDirectory = "[Feri] Craaawl";
    public const string ModName = "[Feri] Craaawl";
    private const string Source = "Auto Tail Wag";
    private const int TempKey = 0;
    private const byte CrawlIdle = 0;

    private readonly IPluginLog log;
    private readonly GetCollectionForObject getCollectionForObject;
    private readonly GetCurrentModSettingsWithTemp getCurrentModSettings;
    private readonly SetTemporaryModSettingsPlayer setTemporaryModSettings;
    private readonly RemoveTemporaryModSettingsPlayer removeTemporaryModSettings;
    private readonly RedrawObject redrawObject;
    private bool applied;
    private bool poseSaved;
    private EmoteController.PoseType savedPoseType;
    private byte savedPose;
    private DateTime nextPoseCheck = DateTime.MinValue;
    private DateTime seenSince = DateTime.MinValue;
    private DateTime goneSince = DateTime.MinValue;

    public CrawlGate(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.log = log;
        getCollectionForObject = new GetCollectionForObject(pluginInterface);
        getCurrentModSettings = new GetCurrentModSettingsWithTemp(pluginInterface);
        setTemporaryModSettings = new SetTemporaryModSettingsPlayer(pluginInterface);
        removeTemporaryModSettings = new RemoveTemporaryModSettingsPlayer(pluginInterface);
        redrawObject = new RedrawObject(pluginInterface);
    }

    public string Status { get; private set; } = "Crawl on leash is waiting.";

    public void Update(IGameObject? local, bool leashed, bool enabled, bool gpose)
    {
        if (local == null || local.Address == 0 || gpose || !enabled)
        {
            seenSince = DateTime.MinValue;
            goneSince = DateTime.MinValue;
            Release(local);
            Status = enabled ? "Crawl on leash is waiting." : "Crawl on leash is turned off.";
            return;
        }

        var now = DateTime.UtcNow;
        if (leashed)
        {
            goneSince = DateTime.MinValue;
            if (seenSince == DateTime.MinValue)
                seenSince = now;
        }
        else
        {
            seenSince = DateTime.MinValue;
            if (goneSince == DateTime.MinValue)
                goneSince = now;
        }

        if (!applied)
        {
            if (!leashed || now - seenSince < TimeSpan.FromSeconds(0.25))
            {
                Status = "Not leashed.";
                return;
            }

            if (!EnableMod(local))
                return;
        }
        else if (!leashed && now - goneSince >= TimeSpan.FromSeconds(5.0))
        {
            Release(local);
            Status = "Not leashed.";
            return;
        }

        ForceIdle(local);
        Status = "Leashed: crawling.";
    }

    public void Release(IGameObject? local)
    {
        if (applied && local != null)
            DisableMod(local);
        applied = false;
        RestorePose(local);
    }

    private bool EnableMod(IGameObject local)
    {
        try
        {
            var collection = getCollectionForObject.Invoke(local.ObjectIndex);
            if (!collection.Item1 || collection.Item3.Item1 == Guid.Empty)
            {
                Status = "Penumbra has no collection for your character.";
                return false;
            }

            var (ec, settings) = ReadSettings(collection.Item3.Item1);
            if (ec == PenumbraApiEc.ModMissing || settings == null)
            {
                Status = "[Feri] Craaawl is not installed in Penumbra.";
                return false;
            }

            if (ec != PenumbraApiEc.Success)
            {
                Status = "Penumbra could not read [Feri] Craaawl.";
                return false;
            }

            var (_, priority, options, _, _) = settings.Value;
            var chosen = CopyOptions(options);
            EnsureIdle(chosen);
            var result = setTemporaryModSettings.Invoke(
                local.ObjectIndex,
                ModDirectory,
                false,
                true,
                Math.Max(priority, 99),
                chosen,
                Source,
                TempKey,
                ModName);
            if (result is not (PenumbraApiEc.Success or PenumbraApiEc.NothingChanged))
            {
                Status = $"Penumbra could not enable [Feri] Craaawl ({result}).";
                return false;
            }

            Redraw(local);
            applied = true;
            return true;
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Could not enable the crawl mod.");
            Status = "Penumbra is not loaded, so the crawl mod cannot turn on.";
            return false;
        }
    }

    private void DisableMod(IGameObject local)
    {
        try
        {
            removeTemporaryModSettings.Invoke(local.ObjectIndex, ModDirectory, TempKey, ModName);
            Redraw(local);
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Could not turn the crawl mod back off.");
        }
    }

    private void Redraw(IGameObject local)
        => redrawObject.Invoke(local.ObjectIndex, RedrawType.Redraw);

    private (PenumbraApiEc Ec, (bool Enabled, int Priority, Dictionary<string, List<string>> Settings, bool Inherited, bool Temporary)? Settings) ReadSettings(Guid collectionId)
    {
        foreach (var (directory, name) in new[] { (ModDirectory, ModName), (ModDirectory, ""), ("", ModName) })
        {
            var result = getCurrentModSettings.Invoke(collectionId, directory, name, false, true, TempKey);
            if (result.Item1 == PenumbraApiEc.ModMissing)
                continue;
            return result;
        }

        return (PenumbraApiEc.ModMissing, null);
    }

    private static Dictionary<string, IReadOnlyList<string>> CopyOptions(Dictionary<string, List<string>>? options)
    {
        var chosen = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (options == null)
            return chosen;

        foreach (var (group, selected) in options)
            chosen[group] = selected.ToList();
        return chosen;
    }

    private static void EnsureIdle(Dictionary<string, IReadOnlyList<string>> options)
    {
        const string group = "Craaaaawl";
        if (!options.TryGetValue(group, out var selected))
        {
            options[group] = ["Idle", "Crawl (Fast)"];
            return;
        }

        var next = selected.ToList();
        if (!next.Any(x => string.Equals(x, "Idle", StringComparison.OrdinalIgnoreCase)))
            next.Insert(0, "Idle");
        if (!next.Any(x => x.StartsWith("Crawl", StringComparison.OrdinalIgnoreCase)))
            next.Add("Crawl (Fast)");
        options[group] = next;
    }

    private unsafe void ForceIdle(IGameObject local)
    {
        if (DateTime.UtcNow < nextPoseCheck)
            return;
        nextPoseCheck = DateTime.UtcNow.AddMilliseconds(200);

        var character = (Character*)local.Address;
        if (character->Mode is CharacterModes.Mounted or CharacterModes.RidingPillion)
            return;

        if (!poseSaved)
        {
            savedPoseType = character->EmoteController.CurrentPoseType;
            savedPose = character->EmoteController.CPoseState;
            poseSaved = true;
        }

        if (character->EmoteController.CurrentPoseType == EmoteController.PoseType.Idle
            && character->EmoteController.CPoseState == CrawlIdle
            && character->Mode == CharacterModes.Normal)
            return;

        character->EmoteController.SetPose(EmoteController.PoseType.Idle, CrawlIdle);
    }

    private unsafe void RestorePose(IGameObject? local)
    {
        if (!poseSaved || local == null || local.Address == 0)
        {
            poseSaved = false;
            return;
        }

        try
        {
            var character = (Character*)local.Address;
            character->EmoteController.SetPose(savedPoseType, savedPose);
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Could not restore the previous idle pose.");
        }

        poseSaved = false;
    }
}
