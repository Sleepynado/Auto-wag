using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Penumbra.Api.Enums;
using Penumbra.Api.IpcSubscribers;

namespace AutoTailWag.Services;

internal sealed class PenumbraGate
{
    public const string ModDirectory = "Auto tail wag";
    public const string ModName = "Auto tail wag";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IPluginLog log;
    private readonly ApiVersion apiVersion;
    private readonly GetCollection getCollection;
    private readonly GetCollectionForObject getCollectionForObject;
    private readonly GetCurrentModSettings getCurrentModSettings;
    private DateTime nextProbe = DateTime.MinValue;
    private DateTime nextMissingLog = DateTime.MinValue;
    private bool penumbraAvailable;

    public PenumbraGate(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.log = log;
        apiVersion = new ApiVersion(pluginInterface);
        getCollection = new GetCollection(pluginInterface);
        getCollectionForObject = new GetCollectionForObject(pluginInterface);
        getCurrentModSettings = new GetCurrentModSettings(pluginInterface);
    }

    private PenumbraGate(IPluginLog log)
    {
        pluginInterface = null!;
        this.log = log;
        apiVersion = null!;
        getCollection = null!;
        getCollectionForObject = null!;
        getCurrentModSettings = null!;
        Status = "Penumbra could not be reached.";
    }

    public static PenumbraGate Unavailable(IPluginLog log) => new(log);

    public string Status { get; private set; } = "Penumbra has not been checked yet.";

    public bool PenumbraAvailable => penumbraAvailable;

    public void Probe()
    {
        if (apiVersion == null)
            return;
        if (DateTime.UtcNow < nextProbe)
            return;

        nextProbe = DateTime.UtcNow.AddSeconds(2);
        try
        {
            apiVersion.Invoke();
            penumbraAvailable = true;
            Status = "Penumbra is available.";
        }
        catch
        {
            penumbraAvailable = false;
            Status = "Penumbra is not loaded.";
        }
    }

    public ModTune TuneFor(int objectIndex, Configuration config)
    {
        _ = objectIndex;
        Probe();
        Status = config.Enabled ? "Using the Auto Tail Wag settings." : "Tail wagging is turned off.";
        return ModTune.Default(config);
    }

    private bool TryTune(int objectIndex, Configuration config, out ModTune tune, out bool decided)
    {
        tune = ModTune.Disabled;
        decided = false;
        var collection = getCollectionForObject.Invoke(objectIndex);
        if (!collection.Item1)
            return false;

        return TryRead(collection.Item3.Id, config, out tune, out decided);
    }

    private bool TryCollectionTune(ApiCollectionType type, Configuration config, out ModTune tune)
    {
        tune = ModTune.Disabled;
        if (getCollection == null)
            return false;

        var collection = getCollection.Invoke(type);
        if (collection == null)
            return false;

        return TryRead(collection.Value.Id, config, out tune, out _);
    }

    private bool TryRead(Guid collectionId, Configuration config, out ModTune tune, out bool decided)
    {
        tune = ModTune.Disabled;
        decided = false;
        if (collectionId == Guid.Empty)
            return false;

        foreach (var (directory, name) in new[] { (ModDirectory, ModName), (ModDirectory, ""), ("", ModName) })
        {
            var (ec, settings) = getCurrentModSettings.Invoke(collectionId, directory, name, false);
            if (ec == PenumbraApiEc.ModMissing)
                continue;
            if (ec != PenumbraApiEc.Success || settings == null)
                continue;

            decided = true;
            var (enabled, _, options, _) = settings.Value;
            if (!enabled)
            {
                Status = "The Auto tail wag Penumbra mod is disabled.";
                tune = ModTune.Disabled;
                return true;
            }

            Status = "The Auto tail wag Penumbra mod is enabled.";
            tune = ModTune.FromOptions(config, options);
            return true;
        }

        return false;
    }
}

internal readonly record struct ModTune(
    bool Enabled,
    WagLevel Kiss,
    WagLevel Rest,
    WagLevel Pet,
    WagLevel Hug,
    WagLevel Breast,
    WagLevel Groin,
    WagStyle Slow,
    WagStyle Normal,
    WagStyle Hyped)
{
    public static ModTune Disabled { get; } = new(false, WagLevel.Omit, WagLevel.Omit, WagLevel.Omit, WagLevel.Omit, WagLevel.Omit, WagLevel.Omit, default, default, default);

    public static ModTune SharedDefault { get; } = Default(new Configuration());

    public WagStyle StyleFor(WagLevel level) => level switch
    {
        WagLevel.Slow => Slow,
        WagLevel.Hyped => Hyped,
        _ => Normal,
    };

    public static ModTune Default(Configuration config) => new(
        config.Enabled,
        config.KissWag,
        config.RestWag,
        config.PetWag,
        config.HugWag,
        config.BreastWag,
        config.GroinWag,
        config.StyleFor(WagLevel.Slow),
        config.StyleFor(WagLevel.Normal),
        config.StyleFor(WagLevel.Hyped));

    public static ModTune FromShared(SharedWagSettings settings) => new(
        settings.Enabled,
        settings.KissWag,
        settings.RestWag,
        settings.PetWag,
        settings.HugWag,
        settings.BreastWag,
        settings.GroinWag,
        settings.StyleFor(WagLevel.Slow),
        settings.StyleFor(WagLevel.Normal),
        settings.StyleFor(WagLevel.Hyped));

    public static ModTune FromOptions(Configuration config, IReadOnlyDictionary<string, List<string>> options)
    {
        if (!config.Enabled)
            return Disabled;

        if (Has(options, "Head pets and kisses", "Off"))
            return Disabled;

        var kiss = ReadLevel(options, "Tail wag when kissing", config.KissWag);
        var rest = ReadLevel(options, "Tail wag when hand resting on head", config.RestWag);
        var pet = ReadLevel(options, "Tail wag when hand petting head", config.PetWag);
        var hug = ReadLevel(options, "Tail wag when hugging", config.HugWag);
        var breast = ReadLevel(options, "Tail wag when breasts are grabbed", config.BreastWag);
        var groin = ReadLevel(options, "Tail wag when touched below", config.GroinWag);
        var enabled = kiss != WagLevel.Omit || rest != WagLevel.Omit || pet != WagLevel.Omit || hug != WagLevel.Omit
            || breast != WagLevel.Omit || groin != WagLevel.Omit;
        return new ModTune(
            enabled,
            kiss,
            rest,
            pet,
            hug,
            breast,
            groin,
            config.StyleFor(WagLevel.Slow),
            config.StyleFor(WagLevel.Normal),
            config.StyleFor(WagLevel.Hyped));
    }

    private static WagLevel ReadLevel(IReadOnlyDictionary<string, List<string>> options, string group, WagLevel fallback)
    {
        if (!options.TryGetValue(group, out var selected) || selected.Count == 0)
            return fallback;
        return WagLevels.Parse(selected[0], fallback);
    }

    private static bool Has(IReadOnlyDictionary<string, List<string>> options, string group, string option)
        => options.TryGetValue(group, out var selected) && selected.Any(x => string.Equals(x, option, StringComparison.OrdinalIgnoreCase));
}
