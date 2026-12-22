using System.Numerics;
using AutoTailWag.Native;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace AutoTailWag.Services;

internal sealed class PetDetector
{
    private static readonly string[] BodyBones =
    [
        "j_kao", "j_kubi", "j_sebo_c", "j_sebo_b", "j_sebo_a", "j_kosi",
        "j_ude_a_l", "j_ude_a_r", "j_te_l", "j_te_r",
        "j_asi_a_l", "j_asi_a_r", "j_asi_c_l", "j_asi_c_r",
        "n_sippo_a", "n_sippo_b",
    ];

    private readonly IObjectTable objects;
    private readonly Dictionary<nint, Dictionary<(nint Actor, int Side), Vector3>> lastHands = [];

    public PetDetector(IObjectTable objects)
    {
        this.objects = objects;
    }

    public TouchState Measure(IGameObject target, CharacterSkeleton targetSkeleton, Configuration config, ModTune tune, float dt)
    {
        if (!targetSkeleton.TryHeadTop(out var headTop) || !targetSkeleton.TryFindBone("j_kao", out _, out var head))
            return TouchState.None;

        var size = targetSkeleton.Size;
        var handReach = 0.18f * size;
        var kissReach = 0.15f * size;
        var lipReach = 0.11f * size;
        var nowHands = new Dictionary<(nint Actor, int Side), Vector3>();
        var petted = false;
        var kissed = false;
        var lipKissed = false;
        var hasTargetMouth = targetSkeleton.TryMouth(out var targetMouth);

        foreach (var other in objects)
        {
            if (other == null || other.Address == 0 || other.Address == target.Address)
                continue;
            if (!config.IncludeNpcs && other.ObjectKind != ObjectKind.Pc)
                continue;
            if (other.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                continue;
            if (Vector3.Distance(other.Position, target.Position) > 2.4f)
                continue;
            if (!SkeletonReader.TryRead(other.Address, out var otherSkeleton) || otherSkeleton == null)
                continue;

            if (tune.Pets)
            {
                ConsiderHand(otherSkeleton, other.Address, 0, "j_te_l", head, headTop, handReach, size, nowHands, ref petted);
                ConsiderHand(otherSkeleton, other.Address, 1, "j_te_r", head, headTop, handReach, size, nowHands, ref petted);
            }

            if (tune.Kisses && otherSkeleton.TryMouth(out var otherMouth))
            {
                if (hasTargetMouth && Vector3.Distance(otherMouth, targetMouth) <= lipReach)
                {
                    kissed = true;
                    lipKissed = true;
                    continue;
                }

                if (MouthTouchesBody(targetSkeleton, otherMouth, kissReach, headTop))
                    kissed = true;
            }
        }

        if (tune.Pets)
        {
            var selfReach = 0.22f * size;
            ConsiderHand(targetSkeleton, target.Address, 0, "j_te_l", head, headTop, selfReach, size, nowHands, ref petted, 0.08f);
            ConsiderHand(targetSkeleton, target.Address, 1, "j_te_r", head, headTop, selfReach, size, nowHands, ref petted, 0.08f);
        }

        lastHands.TryGetValue(target.Address, out var previous);
        lastHands[target.Address] = nowHands;

        if (!petted && !kissed)
            return TouchState.None;

        var speed = 0f;
        if (previous != null && dt > 0.0001f)
        {
            foreach (var (key, pos) in nowHands)
            {
                if (previous.TryGetValue(key, out var last))
                    speed = Math.Max(speed, Vector3.Distance(pos, last) / dt);
            }
        }

        var intensity = 0f;
        if (petted)
        {
            var span = Math.Max(0.01f, config.FastSpeed - config.RestSpeed);
            intensity = Math.Clamp((speed - config.RestSpeed) / span, 0f, 1f);
        }

        if (lipKissed)
            intensity = 1f;
        else if (kissed)
            intensity = Math.Max(intensity, 0.18f);

        return new TouchState(true, intensity, petted, kissed, lipKissed);
    }

    public void ForgetGone(HashSet<nint> alive)
    {
        foreach (var key in lastHands.Keys.Where(k => !alive.Contains(k)).ToList())
            lastHands.Remove(key);
    }

    private static bool MouthTouchesBody(CharacterSkeleton target, Vector3 mouth, float reach, Vector3 headTop)
    {
        if (Vector3.Distance(mouth, headTop) <= reach)
            return true;

        foreach (var bone in BodyBones)
        {
            if (target.TryFindBone(bone, out _, out var at) && Vector3.Distance(mouth, at) <= reach)
                return true;
        }

        return false;
    }

    private static void ConsiderHand(
        CharacterSkeleton other,
        nint actor,
        int side,
        string bone,
        Vector3 head,
        Vector3 headTop,
        float reach,
        float size,
        Dictionary<(nint Actor, int Side), Vector3> nowHands,
        ref bool petted,
        float belowHead = 0.03f)
    {
        if (!other.TryFindBone(bone, out _, out var hand))
            return;

        var onTop = hand.Y >= head.Y - belowHead * size;
        var near = Math.Min(Vector3.Distance(hand, headTop), Vector3.Distance(hand, head));
        if (!onTop || near > reach)
            return;

        petted = true;
        nowHands[(actor, side)] = hand;
    }
}

internal readonly record struct TouchState(bool Active, float Intensity, bool Petted, bool Kissed, bool LipKissed)
{
    public static TouchState None { get; } = new(false, 0f, false, false, false);
}
