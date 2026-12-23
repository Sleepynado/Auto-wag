using System.Numerics;
using AutoTailWag.Native;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace AutoTailWag.Services;

internal sealed class LeashDetector
{
    private const float LeashGoneSeconds = 5f;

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
    private float clipSeenAt;
    private bool markedLeashed;
    private bool markedHolder;

    public LeashDetector(IObjectTable objects)
    {
        this.objects = objects;
    }

    public bool IsLeashed(IGameObject local, CharacterSkeleton localSkeleton, float now)
    {
        if (TryReadRoles(local, localSkeleton, out var leash, out var holder, out var leashed, out var carrying))
        {
            if (carrying || holder == local.Address)
            {
                markedHolder = holder == local.Address || carrying;
                markedLeashed = false;
                latchedLeash = leash;
                latchedHolder = holder;
                return false;
            }

            if (leashed == local.Address)
            {
                markedLeashed = true;
                markedHolder = false;
                latchedLeash = leash;
                latchedHolder = holder;
                clipSeenAt = now;
                return true;
            }
        }

        if (markedHolder && latchedLeash != 0 && ActorAlive(latchedLeash))
            return false;

        if (markedLeashed)
        {
            if (ClipStillOn(localSkeleton))
            {
                clipSeenAt = now;
                return true;
            }

            if (now - clipSeenAt < LeashGoneSeconds)
                return true;
        }

        ClearMarks();
        return false;
    }

    public static bool IsLeash(CharacterSkeleton skeleton)
        => skeleton.HasBone("j_leash_00");

    private bool TryReadRoles(
        IGameObject local,
        CharacterSkeleton localSkeleton,
        out nint leashAddress,
        out nint holderAddress,
        out nint leashedAddress,
        out bool carrying)
    {
        leashAddress = 0;
        holderAddress = 0;
        leashedAddress = 0;
        carrying = false;

        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0 || obj.Address == local.Address)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null || !IsLeash(leash))
                continue;
            if (!leash.TryFindBone("j_leash_15", out _, out var handle))
                continue;
            if (!TryClosestEnd(leash, localSkeleton, out _, out _) && !ClipNearAnyone(leash))
                continue;

            var holder = ClosestHands(handle, out var holderDistance, out var holderSize);
            var leashed = ClosestBody(leash, out var leashedDistance, out var leashedSize);
            if (holder == null || leashed == null)
                continue;

            var holderReach = 0.35f * holderSize;
            var leashedReach = 0.55f * leashedSize;
            if (holderDistance > holderReach || leashedDistance > leashedReach)
                continue;

            leashAddress = obj.Address;
            holderAddress = holder.Address;
            leashedAddress = leashed.Address;
            carrying = holder.Address == leashed.Address;
            return true;
        }

        return false;
    }

    private bool ClipStillOn(CharacterSkeleton localSkeleton)
    {
        if (latchedLeash == 0 || !ActorAlive(latchedLeash))
            return false;
        if (!SkeletonReader.TryRead(latchedLeash, out var leash) || leash == null || !IsLeash(leash))
            return ActorAlive(latchedLeash);
        return TryClosestEnd(leash, localSkeleton, out _, out var distance) && distance <= 0.7f * localSkeleton.Size;
    }

    private bool ClipNearAnyone(CharacterSkeleton leash)
        => ClosestBody(leash, out var distance, out _) != null && distance < 1.2f;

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

    private bool ActorAlive(nint address)
    {
        foreach (var obj in objects)
        {
            if (obj != null && obj.Address == address)
                return true;
        }

        return false;
    }

    private void ClearMarks()
    {
        markedLeashed = false;
        markedHolder = false;
        latchedLeash = 0;
        latchedHolder = 0;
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
