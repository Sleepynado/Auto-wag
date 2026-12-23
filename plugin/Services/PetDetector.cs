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

    private static readonly string[] BreastBones =
    [
        "j_mune_l", "j_mune_r", "iv_c_mune_l", "iv_c_mune_r",
    ];

    private static readonly string[] GroinBones =
    [
        "iv_omanko", "iv_ochinko_a", "iv_ochinko_b", "iv_ochinko_c", "iv_kurrito",
        "iv_kougan_l", "iv_kougan_r", "iv_inshin_l", "iv_inshin_r",
    ];

    private readonly IObjectTable objects;
    private readonly SlappyInput slappy;
    private readonly Dictionary<nint, Dictionary<(nint Actor, int Side), Vector3>> lastHands = [];
    private readonly Dictionary<nint, HoldState> holds = [];
    private bool localSelfLatch;

    public PetDetector(IObjectTable objects, SlappyInput slappy)
    {
        this.objects = objects;
        this.slappy = slappy;
    }

    public TouchState Measure(IGameObject target, CharacterSkeleton targetSkeleton, Configuration config, ModTune tune, float dt, float now)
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
        var lipKiss = false;
        var hugged = false;
        var breast = false;
        var breastKiss = false;
        var groin = false;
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
            if (LeashDetector.IsLeash(otherSkeleton))
                continue;

            if (tune.Rest != WagLevel.Omit || tune.Pet != WagLevel.Omit)
            {
                ConsiderHand(otherSkeleton, other.Address, 0, "j_te_l", head, headTop, handReach, size, nowHands, ref resting);
                ConsiderHand(otherSkeleton, other.Address, 1, "j_te_r", head, headTop, handReach, size, nowHands, ref resting);
            }

            var hugging = IsHugging(otherSkeleton, targetSkeleton, other.Position, target.Position, size)
                || IsHugging(targetSkeleton, otherSkeleton, target.Position, other.Position, otherSkeleton.Size);
            if (tune.Hug != WagLevel.Omit && hugging)
                hugged = true;

            if (otherSkeleton.TryMouth(out var otherMouth))
            {
                if (tune.Kiss != WagLevel.Omit)
                {
                    var lipsReach = hugging ? 0.06f * size : lipReach;
                    var lipsClose = hasTargetMouth && Vector3.Distance(otherMouth, targetMouth) <= lipsReach;
                    if (lipsClose)
                    {
                        kissed = true;
                        kissing = true;
                        lipKiss = true;
                    }
                    else if (!hugging && MouthTouchesBody(targetSkeleton, otherMouth, kissReach, headTop))
                        kissed = true;

                    if (!hugging && hasTargetMouth && otherSkeleton.TryHeadTop(out var otherHeadTop)
                        && MouthTouchesBody(otherSkeleton, targetMouth, kissReach, otherHeadTop))
                        kissing = true;
                }

                if (tune.Breast != WagLevel.Omit && MouthTouchesBreast(otherMouth, targetSkeleton, size, headTop, hasTargetMouth ? targetMouth : headTop))
                {
                    breast = true;
                    breastKiss = true;
                }
            }

            if (tune.Breast != WagLevel.Omit && !hugging && HandTouchesBreast(otherSkeleton, targetSkeleton, size))
                breast = true;

            if (tune.Groin != WagLevel.Omit && HandTouchesGroin(otherSkeleton, targetSkeleton, size))
                groin = true;
        }

        var local = objects.LocalPlayer?.Address == target.Address;
        if (local && slappy.SelfTouchAllowed)
            localSelfLatch = true;

        var allowSelf = local && localSelfLatch;
        var selfBreast = false;
        var selfGroin = false;
        var selfHead = false;
        if (allowSelf)
        {
            if (tune.Breast != WagLevel.Omit && HandTouchesBreast(targetSkeleton, targetSkeleton, size))
            {
                breast = true;
                selfBreast = true;
            }

            if (tune.Groin != WagLevel.Omit && HandTouchesGroin(targetSkeleton, targetSkeleton, size))
            {
                groin = true;
                selfGroin = true;
            }

            if (tune.Rest != WagLevel.Omit || tune.Pet != WagLevel.Omit)
            {
                var selfReach = 0.22f * size;
                ConsiderHand(targetSkeleton, target.Address, 0, "j_te_l", head, headTop, selfReach, size, nowHands, ref resting, 0.08f);
                ConsiderHand(targetSkeleton, target.Address, 1, "j_te_r", head, headTop, selfReach, size, nowHands, ref resting, 0.08f);
                selfHead = nowHands.ContainsKey((target.Address, 0)) || nowHands.ContainsKey((target.Address, 1));
            }
        }

        if (local && !slappy.SelfTouchAllowed && !selfBreast && !selfGroin && !selfHead)
            localSelfLatch = false;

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

        if (!holds.TryGetValue(target.Address, out var hold))
        {
            hold = new HoldState();
            holds[target.Address] = hold;
        }

        if (breast)
            hold.BreastUntil = now + 0.28f;
        else if (now < hold.BreastUntil)
            breast = true;

        if (hugged)
            hold.HugUntil = now + 0.28f;
        else if (now < hold.HugUntil)
            hugged = true;

        if (hugged && !selfBreast && !breastKiss)
        {
            breast = false;
            hold.BreastUntil = 0f;
        }

        if (hugged && !lipKiss)
        {
            kissed = false;
            kissing = false;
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
        if (breast)
            level = WagLevels.Max(level, tune.Breast);
        if (groin)
            level = WagLevels.Max(level, tune.Groin);

        if (level == WagLevel.Omit)
            return TouchState.None;

        return new TouchState(true, WagLevels.Intensity(level), level, resting, petting, kissed, kissing, hugged, breast, groin);
    }

    public void ForgetGone(HashSet<nint> alive)
    {
        foreach (var key in lastHands.Keys.Where(k => !alive.Contains(k)).ToList())
            lastHands.Remove(key);
        foreach (var key in holds.Keys.Where(k => !alive.Contains(k)).ToList())
            holds.Remove(key);
    }

    private static bool HandTouchesBreast(CharacterSkeleton hands, CharacterSkeleton target, float size)
    {
        var reach = 0.11f * size;
        var foundBone = false;
        foreach (var bone in BreastBones)
        {
            if (!target.TryFindBone(bone, out _, out var breast))
                continue;
            foundBone = true;
            if (HandOnBreast(hands, target, breast, reach, size))
                return true;
        }

        if (foundBone || !target.TryFindBone("j_sebo_c", out _, out var chest))
            return false;

        var forward = Vector3.Transform(Vector3.UnitZ, target.RootRotation);
        var estimated = chest + forward * (0.09f * size);
        return HandOnBreast(hands, target, estimated, reach, size);
    }

    private static bool MouthTouchesBreast(Vector3 mouth, CharacterSkeleton target, float size, Vector3 headTop, Vector3 targetMouth)
    {
        if (Vector3.Distance(mouth, headTop) <= 0.15f * size || Vector3.Distance(mouth, targetMouth) <= 0.12f * size)
            return false;

        var reach = 0.10f * size;
        var foundBone = false;
        foreach (var bone in BreastBones)
        {
            if (!target.TryFindBone(bone, out _, out var breast))
                continue;
            foundBone = true;
            if (PointOnBreast(mouth, target, breast, reach, size))
                return true;
        }

        if (foundBone || !target.TryFindBone("j_sebo_c", out _, out var chest))
            return false;

        var forward = Vector3.Transform(Vector3.UnitZ, target.RootRotation);
        var estimated = chest + forward * (0.09f * size);
        return PointOnBreast(mouth, target, estimated, reach, size);
    }

    private static bool HandOnBreast(CharacterSkeleton hands, CharacterSkeleton target, Vector3 breast, float reach, float size)
    {
        if (hands.TryFindBone("j_te_l", out _, out var left) && PointOnBreast(left, target, breast, reach, size))
            return true;
        return hands.TryFindBone("j_te_r", out _, out var right) && PointOnBreast(right, target, breast, reach, size);
    }

    private static bool PointOnBreast(Vector3 point, CharacterSkeleton target, Vector3 breast, float reach, float size)
    {
        if (Vector3.Distance(point, breast) > reach)
            return false;

        var forward = Vector3.Transform(Vector3.UnitZ, target.RootRotation);
        if (Vector3.Dot(point - breast, forward) < -0.02f * size)
            return false;

        if (target.TryFindBone("j_sebo_c", out _, out var chest)
            && Vector3.Distance(point, chest) + 0.01f * size < Vector3.Distance(point, breast))
            return false;

        return true;
    }

    private static bool HandTouchesGroin(CharacterSkeleton hands, CharacterSkeleton target, float size)
    {
        var reach = 0.11f * size;
        foreach (var bone in GroinBones)
        {
            if (target.TryFindBone(bone, out _, out var groin) && HandNearFront(hands, target, groin, reach, size))
                return true;
        }

        Vector3 crotch;
        if (target.TryFindBone("j_asi_a_l", out _, out var leftLeg) && target.TryFindBone("j_asi_a_r", out _, out var rightLeg))
            crotch = (leftLeg + rightLeg) * 0.5f;
        else if (target.TryFindBone("j_kosi", out _, out var hips))
        {
            var down = Vector3.Transform(-Vector3.UnitY, target.RootRotation);
            var forward = Vector3.Transform(Vector3.UnitZ, target.RootRotation);
            crotch = hips + down * (0.08f * size) + forward * (0.03f * size);
        }
        else
            return false;

        return HandNearFront(hands, target, crotch, reach, size) && HandNearCenter(hands, target, size);
    }

    private static bool HandNear(CharacterSkeleton hands, Vector3 point, float reach)
    {
        if (hands.TryFindBone("j_te_l", out _, out var left) && Vector3.Distance(left, point) <= reach)
            return true;
        return hands.TryFindBone("j_te_r", out _, out var right) && Vector3.Distance(right, point) <= reach;
    }

    private static bool HandNearFront(CharacterSkeleton hands, CharacterSkeleton target, Vector3 point, float reach, float size)
    {
        var forward = Vector3.Transform(Vector3.UnitZ, target.RootRotation);
        if (hands.TryFindBone("j_te_l", out _, out var left)
            && Vector3.Distance(left, point) <= reach
            && Vector3.Dot(left - target.RootPosition, forward) > 0.01f * size)
            return true;
        return hands.TryFindBone("j_te_r", out _, out var right)
            && Vector3.Distance(right, point) <= reach
            && Vector3.Dot(right - target.RootPosition, forward) > 0.01f * size;
    }

    private static bool HandNearCenter(CharacterSkeleton hands, CharacterSkeleton target, float size)
    {
        if (!target.TryFindBone("j_kosi", out _, out var hips))
            return true;

        var rightAxis = Vector3.Transform(Vector3.UnitX, target.RootRotation);
        var limit = 0.09f * size;
        if (hands.TryFindBone("j_te_l", out _, out var left) && Math.Abs(Vector3.Dot(left - hips, rightAxis)) <= limit)
            return true;
        return hands.TryFindBone("j_te_r", out _, out var right) && Math.Abs(Vector3.Dot(right - hips, rightAxis)) <= limit;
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
    bool Hugged,
    bool Breast,
    bool Groin)
{
    public static TouchState None { get; } = new(false, 0f, WagLevel.Omit, false, false, false, false, false, false, false);
}

internal sealed class HoldState
{
    public float BreastUntil;
    public float HugUntil;
}
