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
    private float heldUntil;

    public LeashDetector(IObjectTable objects)
    {
        this.objects = objects;
    }

    public bool IsLeashed(IGameObject local, CharacterSkeleton localSkeleton, float now)
    {
        var seen = SeesLeash(local, localSkeleton);
        if (seen)
            heldUntil = now + 1.0f;
        return seen || now < heldUntil;
    }

    public static bool IsLeash(CharacterSkeleton skeleton)
        => skeleton.HasBone("j_leash_00");

    private bool SeesLeash(IGameObject local, CharacterSkeleton localSkeleton)
    {
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0 || obj.Address == local.Address)
                continue;
            if (!SkeletonReader.TryRead(obj.Address, out var leash) || leash == null)
                continue;
            if (!IsLeash(leash))
                continue;
            if (ClipOnLocal(leash, local, localSkeleton))
                return true;
        }

        return false;
    }

    private bool ClipOnLocal(CharacterSkeleton leash, IGameObject local, CharacterSkeleton localSkeleton)
    {
        var size = localSkeleton.Size;
        var reach = 0.48f * size;
        if (!TryClosestEnd(leash, localSkeleton, out var end, out var localDistance) || localDistance > reach)
            return false;
        if (!leash.TryFindBone("j_leash_15", out _, out var handle))
            return false;

        var handleOnLocal = DistanceToBody(handle, localSkeleton);
        if (handleOnLocal <= reach)
            return false;

        var handleOnOther = float.MaxValue;
        foreach (var other in objects)
        {
            if (other == null || other.Address == 0 || other.Address == local.Address)
                continue;
            if (other.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                continue;
            if (Vector3.Distance(other.Position, local.Position) > 6f)
                continue;
            if (!SkeletonReader.TryRead(other.Address, out var otherSkeleton) || otherSkeleton == null)
                continue;
            if (IsLeash(otherSkeleton))
                continue;

            handleOnOther = Math.Min(handleOnOther, DistanceToBody(handle, otherSkeleton));
            if (DistanceToBody(end, otherSkeleton) + 0.04f * size < localDistance)
                return false;
        }

        return handleOnOther + 0.08f * size < handleOnLocal;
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
