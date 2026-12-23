using System.Numerics;
using AutoTailWag.Native;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace AutoTailWag.Services;

internal sealed class LeashDetector
{
    private const float LeashGoneSeconds = 5f;
    private const float HandleReach = 0.55f;
    private const float ClipReach = 0.62f;
    private const float ClipStayReach = 0.78f;

    private static readonly string[] EndBones =
    [
        "j_leash_00", "j_leash_01", "j_leash_02", "j_leash_03",
    ];

    private static readonly string[] HandBones =
    [
        "j_te_l", "j_te_r", "j_ude_b_l", "j_ude_b_r",
    ];

    private static readonly string[] BodyBones =
    [
        "j_kao", "j_kubi", "j_sebo_c", "j_sebo_b", "j_sebo_a", "j_kosi",
        "j_ude_a_l", "j_ude_a_r", "j_ude_b_l", "j_ude_b_r", "j_te_l", "j_te_r",
        "j_asi_a_l", "j_asi_a_r", "j_asi_b_l", "j_asi_b_r", "j_asi_c_l", "j_asi_c_r", "j_asi_d_l", "j_asi_d_r",
        "n_sippo_a", "n_sippo_b",
        "j_mune_l", "j_mune_r", "iv_c_mune_l", "iv_c_mune_r",
        "iv_omanko", "iv_ochinko_a", "iv_ochinko_b", "iv_ochinko_c", "iv_kurrito",
        "iv_kougan_l", "iv_kougan_r", "iv_inshin_l", "iv_inshin_r",
    ];

    private readonly IObjectTable objects;
    private nint latchedLeash;
    private nint latchedHolder;
    private nint latchedLeashed;
    private float clipSeenAt;
    private bool pairEstablished;
    private bool carrying;

    public LeashDetector(IObjectTable objects)
    {
        this.objects = objects;
    }

    public string HolderLabel { get; private set; } = "Leash Holder: none";

    public string LeashedLabel { get; private set; } = "Leashed: none";

    public string CarryLabel { get; private set; } = "Carrying the leash: no";

    public string LocalRoleLabel { get; private set; } = "Your leash role: none";

    public bool IsLeashed(IGameObject local, CharacterSkeleton localSkeleton, float now)
    {
        _ = localSkeleton;
        Refresh(now);

        var crawl = pairEstablished
            && latchedHolder != 0
            && latchedLeashed != 0
            && latchedHolder != latchedLeashed
            && latchedLeashed == local.Address;

        UpdateLabels(local);
        return crawl;
    }

    public static bool IsLeash(CharacterSkeleton skeleton)
        => skeleton.HasBone("j_leash_00");

    private void Refresh(float now)
    {
        if (pairEstablished && ClipStillOn(latchedLeashed))
        {
            clipSeenAt = now;
            if (TrySeePair(out var seenLeash, out var seenHolder, out var seenLeashed)
                && seenLeash == latchedLeash)
            {
                latchedHolder = seenHolder.Address;
                latchedLeashed = seenLeashed.Address;
            }

            carrying = false;
            return;
        }

        if (TrySeePair(out var leash, out var holder, out var leashed))
        {
            pairEstablished = true;
            carrying = false;
            latchedLeash = leash;
            latchedHolder = holder.Address;
            latchedLeashed = leashed.Address;
            clipSeenAt = now;
            return;
        }

        if (pairEstablished && now - clipSeenAt < LeashGoneSeconds && ActorAlive(latchedLeash))
            return;

        if (TrySeeCarry(out var carryLeash, out var carrier))
        {
            pairEstablished = false;
            carrying = true;
            latchedLeash = carryLeash;
            latchedHolder = carrier.Address;
            latchedLeashed = 0;
            clipSeenAt = 0f;
            return;
        }

        if (carrying && latchedLeash != 0 && ActorAlive(latchedLeash) && HandleNear(latchedHolder))
            return;

        Clear();
    }

    private bool TrySeePair(out nint leashAddress, out IGameObject holder, out IGameObject leashed)
    {
        leashAddress = 0;
        holder = null!;
        leashed = null!;

        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null || !IsLeash(leash))
                continue;
            if (!leash.TryFindBone("j_leash_15", out _, out var handle))
                continue;

            var handleHolder = ClosestHands(handle, out var holderDistance, out var holderSize);
            if (handleHolder == null || holderDistance > HandleReach * holderSize)
                continue;

            var clipOwner = ClosestBody(leash, out var clipDistance, out var clipSize);
            if (clipOwner == null || clipOwner.Address == handleHolder.Address)
                continue;
            if (clipDistance > ClipReach * clipSize)
                continue;

            var holderClip = ClipDistance(leash, handleHolder);
            if (clipDistance + 0.04f >= holderClip)
                continue;

            leashAddress = obj.Address;
            holder = handleHolder;
            leashed = clipOwner;
            return true;
        }

        return false;
    }

    private bool TrySeeCarry(out nint leashAddress, out IGameObject carrier)
    {
        leashAddress = 0;
        carrier = null!;

        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null || !IsLeash(leash))
                continue;
            if (!leash.TryFindBone("j_leash_15", out _, out var handle))
                continue;

            var handleHolder = ClosestHands(handle, out var holderDistance, out var holderSize);
            if (handleHolder == null || holderDistance > HandleReach * holderSize)
                continue;

            var clipOwner = ClosestBody(leash, out var clipDistance, out var clipSize);
            var holderClip = ClipDistance(leash, handleHolder);
            var clipOnCarrier = holderClip <= ClipReach * holderSize;
            var clipOnOther = clipOwner != null
                && clipOwner.Address != handleHolder.Address
                && clipDistance <= ClipReach * clipSize
                && clipDistance + 0.04f < holderClip;
            if (clipOnOther)
                continue;
            if (!clipOnCarrier && clipOwner != null && clipOwner.Address != handleHolder.Address)
                continue;

            leashAddress = obj.Address;
            carrier = handleHolder;
            return true;
        }

        return false;
    }

    private bool ClipStillOn(nint playerAddress)
    {
        if (latchedLeash == 0 || playerAddress == 0 || !ActorAlive(latchedLeash))
            return false;
        if (!SkeletonReader.TryRead(latchedLeash, out var leash) || leash == null || !IsLeash(leash))
            return ActorAlive(latchedLeash);
        if (!TrySkeleton(playerAddress, out var body) || body == null)
            return ActorAlive(playerAddress);
        return TryClosestEnd(leash, body, out _, out var distance) && distance <= ClipStayReach * body.Size;
    }

    private bool HandleNear(nint playerAddress)
    {
        if (latchedLeash == 0 || playerAddress == 0)
            return false;
        if (!SkeletonReader.TryRead(latchedLeash, out var leash) || leash == null || !IsLeash(leash))
            return ActorAlive(latchedLeash);
        if (!leash.TryFindBone("j_leash_15", out _, out var handle))
            return false;
        if (!TrySkeleton(playerAddress, out var body) || body == null)
            return false;
        return DistanceToBones(handle, body, HandBones) <= HandleReach * body.Size;
    }

    private float ClipDistance(CharacterSkeleton leash, IGameObject player)
    {
        if (!TrySkeleton(player.Address, out var body) || body == null)
            return float.MaxValue;
        return TryClosestEnd(leash, body, out _, out var distance) ? distance : float.MaxValue;
    }

    private IGameObject? ClosestHands(Vector3 handle, out float distance, out float size)
    {
        IGameObject? best = null;
        distance = float.MaxValue;
        size = 1f;
        foreach (var (obj, skeleton) in Players())
        {
            var next = DistanceToBones(handle, skeleton, HandBones);
            if (next >= distance)
                continue;
            distance = next;
            size = skeleton.Size;
            best = obj;
        }

        return best;
    }

    private IGameObject? ClosestBody(CharacterSkeleton leash, out float distance, out float size)
    {
        IGameObject? best = null;
        distance = float.MaxValue;
        size = 1f;
        foreach (var (obj, skeleton) in Players())
        {
            if (!TryClosestEnd(leash, skeleton, out _, out var next) || next >= distance)
                continue;
            distance = next;
            size = skeleton.Size;
            best = obj;
        }

        return best;
    }

    private IEnumerable<(IGameObject Obj, CharacterSkeleton Skeleton)> Players()
    {
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0)
                continue;
            if (obj.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var skeleton) || skeleton == null || IsLeash(skeleton))
                continue;
            yield return (obj, skeleton);
        }
    }

    private bool TrySkeleton(nint address, out CharacterSkeleton? skeleton)
    {
        skeleton = null;
        return address != 0 && SkeletonReader.TryRead(address, out skeleton) && skeleton != null;
    }

    private bool ActorAlive(nint address)
    {
        foreach (var obj in objects)
        {
            if (obj != null && obj.Address == address)
                return true;
        }

        return false;
    }

    private void UpdateLabels(IGameObject local)
    {
        HolderLabel = "Leash Holder: " + NameOf(pairEstablished ? latchedHolder : carrying ? latchedHolder : 0);
        LeashedLabel = "Leashed: " + NameOf(pairEstablished ? latchedLeashed : 0);
        CarryLabel = carrying ? "Carrying the leash: yes" : "Carrying the leash: no";

        if (carrying && latchedHolder == local.Address)
            LocalRoleLabel = "Your leash role: carrying";
        else if (pairEstablished && latchedHolder == local.Address)
            LocalRoleLabel = "Your leash role: Leash Holder";
        else if (pairEstablished && latchedLeashed == local.Address)
            LocalRoleLabel = "Your leash role: Leashed";
        else
            LocalRoleLabel = "Your leash role: none";
    }

    private string NameOf(nint address)
    {
        if (address == 0)
            return "none";

        foreach (var obj in objects)
        {
            if (obj == null || obj.Address != address)
                continue;
            var name = obj.Name.ToString();
            return string.IsNullOrWhiteSpace(name) ? "unknown" : name;
        }

        return "none";
    }

    private void Clear()
    {
        pairEstablished = false;
        carrying = false;
        latchedLeash = 0;
        latchedHolder = 0;
        latchedLeashed = 0;
        clipSeenAt = 0f;
    }

    private static bool TryClosestEnd(CharacterSkeleton leash, CharacterSkeleton body, out Vector3 end, out float distance)
    {
        end = default;
        distance = float.MaxValue;
        var found = false;
        foreach (var name in EndBones)
        {
            if (!leash.TryFindBone(name, out _, out var point))
                continue;
            var next = DistanceToBody(point, body);
            if (next >= distance)
                continue;
            distance = next;
            end = point;
            found = true;
        }

        return found;
    }

    private static float DistanceToBody(Vector3 point, CharacterSkeleton body)
        => DistanceToBones(point, body, BodyBones);

    private static float DistanceToBones(Vector3 point, CharacterSkeleton body, string[] bones)
    {
        var best = float.MaxValue;
        foreach (var name in bones)
        {
            if (!body.TryFindBone(name, out _, out var bone))
                continue;
            best = Math.Min(best, Vector3.Distance(point, bone));
        }

        if (best < float.MaxValue)
            return best;

        return Vector3.Distance(point, body.RootPosition + Vector3.UnitY * (0.85f * body.Size));
    }
}
