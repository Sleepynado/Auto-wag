using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace AutoTailWag.Services;

internal sealed class ExpressionGate
{
    private const ushort StraightFace = 68;
    private const float RefreshSeconds = 3.4f;

    private readonly IPluginLog log;
    private FaceChoice applied = FaceChoice.None;
    private ushort savedEmote;
    private bool holding;
    private float nextRefresh;

    public ExpressionGate(IPluginLog log)
    {
        this.log = log;
    }

    public string Status { get; private set; } = "No expression right now.";

    public void Update(IGameObject? local, TouchState touch, Configuration config, float now, bool gpose)
    {
        if (local == null || local.Address == 0 || !config.ExpressionsEnabled)
        {
            Release(local);
            Status = config.ExpressionsEnabled ? "No expression right now." : "Expressions are turned off.";
            return;
        }

        var choice = ChoiceFor(touch, config);
        if (choice == FaceChoice.None)
        {
            Release(local);
            Status = "No expression right now.";
            return;
        }

        if (IsMounted(local))
        {
            Status = "Expressions wait until you are off the mount.";
            return;
        }

        if (!holding)
            savedEmote = CurrentEmote(local);

        if (!holding || applied != choice || now >= nextRefresh)
        {
            if (!Play(choice))
            {
                Status = "The game could not apply that expression.";
                return;
            }

            applied = choice;
            holding = true;
            nextRefresh = now + RefreshSeconds;
        }

        Status = $"Expression: {FaceChoices.Name(choice)}.";
        _ = gpose;
    }

    public void Release(IGameObject? local)
    {
        if (!holding)
            return;

        holding = false;
        applied = FaceChoice.None;
        nextRefresh = 0f;
        if (local == null || local.Address == 0)
            return;

        var restore = IsFacial(savedEmote) ? savedEmote : StraightFace;
        PlayEmote(restore);
        savedEmote = 0;
    }

    public static FaceChoice ChoiceFor(TouchState touch, Configuration config)
    {
        if (!touch.Active)
            return FaceChoice.None;
        if (touch.Groin)
            return config.GroinFace;
        if (touch.Breast)
            return config.BreastFace;
        if (touch.Hugged)
            return config.HugFace;
        if (touch.Kissed || touch.Kissing)
            return config.KissFace;
        if (touch.Petting)
            return config.PetFace;
        if (touch.Resting)
            return config.RestFace;
        return FaceChoice.None;
    }

    private bool Play(FaceChoice choice)
    {
        var emote = FaceChoices.EmoteId(choice);
        return emote != 0 && PlayEmote(emote);
    }

    private unsafe bool PlayEmote(ushort emoteId)
    {
        try
        {
            var agent = AgentEmote.Instance();
            if (agent == null)
                return false;

            EmoteController.PlayEmoteOption option = default;
            option.DisableLogMessage = true;
            agent->ExecuteEmote(emoteId, &option, false, false);
            return true;
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Could not apply a facial expression.");
            return false;
        }
    }

    private static unsafe ushort CurrentEmote(IGameObject local)
    {
        try
        {
            var character = (Character*)local.Address;
            return character->EmoteController.EmoteId;
        }
        catch
        {
            return 0;
        }
    }

    private static unsafe bool IsMounted(IGameObject local)
    {
        try
        {
            var character = (Character*)local.Address;
            return character->Mode is CharacterModes.Mounted or CharacterModes.RidingPillion;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsFacial(ushort emoteId)
        => emoteId is 4 or 68 or 69 or 70 or 71 or 72 or 73 or 74 or 75 or 76 or 77 or 78 or 79 or 80
            or 81 or 82 or 83 or 84 or 133 or 141 or 152 or 160 or 161 or 162 or 163 or 183 or 184
            or 190 or 228 or 236;
}
