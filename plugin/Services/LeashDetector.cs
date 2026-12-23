using System.Numerics;
using AutoTailWag.Native;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace AutoTailWag.Services;

internal sealed class LeashDetector
{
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
    private float heldUntil;

    public LeashDetector(IObjectTable objects)
    {
        this.objects = objects;
    }

    public bool IsLeashed(IGameObject local, CharacterSkeleton localSkeleton, float now)
    {
        if (HoldingLeash(local, localSkeleton))
        {
            ClearLatch();
            return false;
        }

        if (TryFindLeashOn(local, localSkeleton, out var leash, requireHandleOffBody: true))
        {
            latchedLeash = leash;
            heldUntil = now + 1.0f;
            return true;
        }

        if (LatchHolds(local, localSkeleton))
        {
            heldUntil = now + 1.0f;
            return true;
        }

        if (now < heldUntil && latchedLeash != 0)
            return true;

        ClearLatch();
        return false;
    }

    public static bool IsLeash(CharacterSkeleton skeleton)
        => skeleton.HasBone("j_leash_00");

    private bool HoldingLeash(IGameObject local, CharacterSkeleton localSkeleton)
    {
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0 || obj.Address == local.Address)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null || !IsLeash(leash))
                continue;
            if (HandleInHands(leash, localSkeleton))
                return true;
        }

        return false;
    }

    private bool TryFindLeashOn(IGameObject local, CharacterSkeleton localSkeleton, out nint leashAddress, bool requireHandleOffBody)
    {
        leashAddress = 0;
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0 || obj.Address == local.Address)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null || !IsLeash(leash))
                continue;
            if (!ClipOnBody(leash, localSkeleton, 0.48f))
                continue;
            if (requireHandleOffBody && HandleOnBody(leash, localSkeleton, 0.48f))
                continue;

            leashAddress = obj.Address;
            return true;
        }

        return false;
    }

    private bool LatchHolds(IGameObject local, CharacterSkeleton localSkeleton)
    {
        if (latchedLeash == 0 || !ActorAlive(latchedLeash))
            return false;
        if (!SkeletonReader.TryRead(latchedLeash, out var leash) || leash == null || !IsLeash(leash))
            return ActorAlive(latchedLeash);
        if (HandleInHands(leash, localSkeleton))
            return false;
        return ClipOnBody(leash, localSkeleton, 0.7f);
    }

    private bool HandleInHands(CharacterSkeleton leash, CharacterSkeleton body)
    {
        if (!leash.TryFindBone("j_leash_15", out _, out var handle))
            return false;
        return DistanceToBones(handle, body, HandBones) <= 0.28f * body.Size;
    }

    private bool HandleOnBody(CharacterSkeleton leash, CharacterSkeleton body, float reachScale)
    {
        if (!leash.TryFindBone("j_leash_15", out _, out var handle))
            return false;
        return DistanceToBody(handle, body) <= reachScale * body.Size;
    }

    private bool ClipOnBody(CharacterSkeleton leash, CharacterSkeleton body, float reachScale)
        => TryClosestEnd(leash, body, out _, out var distance) && distance <= reachScale * body.Size;

    private bool ActorAlive(nint address)
    {
        foreach (var obj in objects)
        {
            if (obj != null && obj.Address == address)
                return true;
        }

        return false;
    }

    private void ClearLatch()
    {
        latchedLeash = 0;
        heldUntil = 0f;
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
        var best = Vector3.Distance(point, body.RootPosition + Vector3.UnitY * (0.85f * body.Size));
        foreach (var name in bones)
        {
            if (!body.TryFindBone(name, out _, out var bone))
                continue;
            best = Math.Min(best, Vector3.Distance(point, bone));
        }

        return best;
    }
}
