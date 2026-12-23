using System.Numerics;
using AutoTailWag.Native;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace AutoTailWag.Services;

internal sealed class LeashDetector
{
    private static readonly string[] EndBones =
    [
        "j_leash_00", "j_leash_01", "j_leash_02", "j_leash_03",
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
    private float heldUntil;

    public LeashDetector(IObjectTable objects)
    {
        this.objects = objects;
    }

    public bool IsLeashed(IGameObject local, CharacterSkeleton localSkeleton, float now)
    {
        if (TryFindPair(local, localSkeleton, out var leash, out var holder))
        {
            latchedLeash = leash;
            latchedHolder = holder;
            heldUntil = now + 1.0f;
            return true;
        }

        if (LatchHolds(local, localSkeleton))
        {
            heldUntil = now + 1.0f;
            return true;
        }

        if (now < heldUntil)
            return true;

        latchedLeash = 0;
        latchedHolder = 0;
        return false;
    }

    public static bool IsLeash(CharacterSkeleton skeleton)
        => skeleton.HasBone("j_leash_00");

    private bool TryFindPair(IGameObject local, CharacterSkeleton localSkeleton, out nint leashAddress, out nint holderAddress)
    {
        leashAddress = 0;
        holderAddress = 0;
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0 || obj.Address == local.Address)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null || !IsLeash(leash))
                continue;
            if (!ClipOn(leash, localSkeleton, 0.48f))
                continue;

            var holder = HolderOf(obj);
            if (holder == null || holder.Address == 0 || holder.Address == local.Address)
                continue;

            leashAddress = obj.Address;
            holderAddress = holder.Address;
            return true;
        }

        return false;
    }

    private bool LatchHolds(IGameObject local, CharacterSkeleton localSkeleton)
    {
        if (latchedLeash == 0 || latchedHolder == 0 || latchedHolder == local.Address)
            return false;
        if (!ActorAlive(latchedLeash) || !ActorAlive(latchedHolder))
            return false;
        if (!SkeletonReader.TryRead(latchedLeash, out var leash) || leash == null || !IsLeash(leash))
            return ActorAlive(latchedLeash);

        return ClipOn(leash, localSkeleton, 0.7f);
    }

    private IGameObject? HolderOf(IGameObject leash)
    {
        IGameObject? best = null;
        var bestDistance = 1.6f;
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0 || obj.Address == leash.Address)
                continue;
            if (obj.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var skeleton) || skeleton == null || IsLeash(skeleton))
                continue;

            var dx = obj.Position.X - leash.Position.X;
            var dz = obj.Position.Z - leash.Position.Z;
            var distance = MathF.Sqrt(dx * dx + dz * dz);
            if (distance >= bestDistance)
                continue;
            bestDistance = distance;
            best = obj;
        }

        return best;
    }

    private bool ClipOn(CharacterSkeleton leash, CharacterSkeleton body, float reachScale)
    {
        var reach = reachScale * body.Size;
        return TryClosestEnd(leash, body, out _, out var distance) && distance <= reach;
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
    {
        var best = Vector3.Distance(point, body.RootPosition + Vector3.UnitY * (0.85f * body.Size));
        foreach (var name in BodyBones)
        {
            if (!body.TryFindBone(name, out _, out var bone))
                continue;
            best = Math.Min(best, Vector3.Distance(point, bone));
        }

        return best;
    }
}
