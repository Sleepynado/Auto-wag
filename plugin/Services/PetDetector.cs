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

    private static readonly string[] TorsoBones =
    [
        "j_kubi", "j_sebo_c", "j_sebo_b", "j_sebo_a", "j_kosi",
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
        var resting = false;
        var petting = false;
        var kissed = false;
        var kissing = false;
        var hugged = false;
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

            if (tune.Rest != WagLevel.Omit || tune.Pet != WagLevel.Omit)
            {
                ConsiderHand(otherSkeleton, other.Address, 0, "j_te_l", head, headTop, handReach, size, nowHands, ref resting);
                ConsiderHand(otherSkeleton, other.Address, 1, "j_te_r", head, headTop, handReach, size, nowHands, ref resting);
            }

            if (tune.Kiss != WagLevel.Omit && otherSkeleton.TryMouth(out var otherMouth))
            {
                if (hasTargetMouth && Vector3.Distance(otherMouth, targetMouth) <= lipReach)
                {
                    kissed = true;
                    kissing = true;
                }
                else if (MouthTouchesBody(targetSkeleton, otherMouth, kissReach, headTop))
                    kissed = true;

                if (hasTargetMouth && MouthTouchesBody(otherSkeleton, targetMouth, kissReach, headTop))
                    kissing = true;
                else if (hasTargetMouth && otherSkeleton.TryHeadTop(out var otherHeadTop)
                    && Vector3.Distance(targetMouth, otherHeadTop) <= kissReach)
                    kissing = true;
            }

            if (tune.Hug != WagLevel.Omit && IsHugging(otherSkeleton, targetSkeleton, other.Position, target.Position, size))
                hugged = true;
        }

        if (tune.Rest != WagLevel.Omit || tune.Pet != WagLevel.Omit)
        {
            var selfReach = 0.22f * size;
            ConsiderHand(targetSkeleton, target.Address, 0, "j_te_l", head, headTop, selfReach, size, nowHands, ref resting, 0.08f);
            ConsiderHand(targetSkeleton, target.Address, 1, "j_te_r", head, headTop, selfReach, size, nowHands, ref resting, 0.08f);
        }

        lastHands.TryGetValue(target.Address, out var previous);
        lastHands[target.Address] = nowHands;

        var speed = 0f;
        if (previous != null && dt > 0.0001f)
        {
            foreach (var (key, pos) in nowHands)
            {
                if (previous.TryGetValue(key, out var last))
                    speed = Math.Max(speed, Vector3.Distance(pos, last) / dt);
            }
        }

        if (resting && speed > config.RestSpeed)
        {
            petting = true;
            resting = false;
        }

        var level = WagLevel.Omit;
        if (resting)
            level = WagLevels.Max(level, tune.Rest);
        if (petting)
            level = WagLevels.Max(level, tune.Pet);
        if (kissed || kissing)
            level = WagLevels.Max(level, tune.Kiss);
        if (hugged)
            level = WagLevels.Max(level, tune.Hug);

        if (level == WagLevel.Omit)
            return TouchState.None;

        return new TouchState(true, WagLevels.Intensity(level), level, resting, petting, kissed, kissing, hugged);
    }

    public void ForgetGone(HashSet<nint> alive)
    {
        foreach (var key in lastHands.Keys.Where(k => !alive.Contains(k)).ToList())
            lastHands.Remove(key);
    }

    private static bool IsHugging(
        CharacterSkeleton hugger,
        CharacterSkeleton target,
        Vector3 huggerPosition,
        Vector3 targetPosition,
        float size)
    {
        if (Vector3.Distance(huggerPosition, targetPosition) > 1.45f * Math.Max(size, 0.7f))
            return false;
        if (!hugger.TryFindBone("j_te_l", out _, out var left) || !hugger.TryFindBone("j_te_r", out _, out var right))
            return false;
        if (!NearTorso(target, left, size) || !NearTorso(target, right, size))
            return false;

        var rightAxis = Vector3.Transform(Vector3.UnitX, target.RootRotation);
        var leftSide = Vector3.Dot(left - target.RootPosition, rightAxis);
        var rightSide = Vector3.Dot(right - target.RootPosition, rightAxis);
        return leftSide * rightSide < 0f;
    }

    private static bool NearTorso(CharacterSkeleton target, Vector3 hand, float size)
    {
        var reach = 0.30f * size;
        foreach (var bone in TorsoBones)
        {
            if (target.TryFindBone(bone, out _, out var at) && Vector3.Distance(hand, at) <= reach)
                return true;
        }

        return false;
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
        ref bool resting,
        float belowHead = 0.03f)
    {
        if (!other.TryFindBone(bone, out _, out var hand))
            return;

        var onTop = hand.Y >= head.Y - belowHead * size;
        var near = Math.Min(Vector3.Distance(hand, headTop), Vector3.Distance(hand, head));
        if (!onTop || near > reach)
            return;

        resting = true;
        nowHands[(actor, side)] = hand;
    }
}

internal readonly record struct TouchState(
    bool Active,
    float Intensity,
    WagLevel Level,
    bool Resting,
    bool Petting,
    bool Kissed,
    bool Kissing,
    bool Hugged)
{
    public static TouchState None { get; } = new(false, 0f, WagLevel.Omit, false, false, false, false, false);
}
