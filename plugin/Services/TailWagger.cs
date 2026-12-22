using System.Numerics;
using AutoTailWag.Native;

namespace AutoTailWag.Services;

internal sealed class TailWagger
{
    private static readonly string[] TailBones =
    [
        "n_sippo_a", "n_sippo_b", "n_sippo_c", "n_sippo_d", "n_sippo_e",
        "n_sippo_f", "j_sippo_a", "j_sippo_b", "n_tail_a", "n_tail_b",
    ];

    private readonly Dictionary<nint, WagState> states = [];

    public bool HasTail(CharacterSkeleton skeleton)
    {
        foreach (var partial in skeleton.Partials)
        {
            if (TailChain(partial).Count > 0)
                return true;
        }

        return false;
    }

    public bool Apply(nint actor, CharacterSkeleton skeleton, TouchState touch, ModTune tune, float dt, float now, bool advance)
    {
        if (!states.TryGetValue(actor, out var state))
        {
            state = new WagState();
            states[actor] = state;
        }

        if (advance)
        {
            var targetWeight = touch.Active && tune.Enabled ? 1f : 0f;
            var ease = 1f - MathF.Exp(-dt / 0.18f);
            state.Weight += (targetWeight - state.Weight) * ease;
            state.Intensity += ((touch.Active ? touch.Intensity : 0f) - state.Intensity) * ease;

            if (state.Weight < 0.01f)
            {
                state.Weight = 0f;
                state.Intensity = 0f;
            }
            else
            {
                var frequency = Lerp(tune.SlowFrequency, tune.FastFrequency, state.Intensity);
                state.Phase += frequency * MathF.Tau * dt;
            }
        }

        _ = now;
        if (state.Weight < 0.01f)
            return false;

        var amplitude = Lerp(tune.SlowAmplitude, tune.FastAmplitude, state.Intensity) * state.Weight;
        var lift = Lerp(8f, 26f, state.Intensity) * state.Weight;
        var wrote = false;
        foreach (var partial in skeleton.Partials)
        {
            var chain = TailChain(partial);
            if (chain.Count == 0)
                continue;

            RaiseTail(partial, chain, lift);

            var partialWrote = false;
            for (var i = 0; i < chain.Count; i++)
            {
                var index = chain[i];
                if (!partial.TryModel(index, out var pivot, out _))
                    continue;

                var along = chain.Count == 1 ? 1f : i / (float)(chain.Count - 1);
                var yaw = MathF.Sin(state.Phase - along * 0.95f) * amplitude * (0.42f + 0.78f * along);
                yaw += MathF.Sin(state.Phase * 1.7f - along * 1.3f) * amplitude * 0.16f * along * state.Intensity;
                var roll = MathF.Sin(state.Phase * 0.55f - along) * amplitude * 0.22f * along;
                var bounce = MathF.Sin(state.Phase * 2f - along) * lift * 0.18f * along;
                var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * MathF.PI / 180f)
                    * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll * MathF.PI / 180f)
                    * Quaternion.CreateFromAxisAngle(Vector3.UnitX, bounce * MathF.PI / 180f);
                RotateSubtree(partial, index, pivot, turn);
                partialWrote = true;
            }

            if (partialWrote)
            {
                partial.FinishWrites();
                wrote = true;
            }
        }

        return wrote;
    }

    public void ForgetGone(HashSet<nint> alive)
    {
        foreach (var key in states.Keys.Where(k => !alive.Contains(k)).ToList())
            states.Remove(key);
    }

    private static void RaiseTail(PartialPose partial, List<int> chain, float liftDegrees)
    {
        if (liftDegrees < 0.2f || chain.Count == 0)
            return;
        if (!partial.TryModel(chain[0], out var pivot, out _))
            return;

        var tipIndex = chain[^1];
        if (!partial.TryModel(tipIndex, out var tip, out _))
            tip = pivot + Vector3.UnitZ;

        var along = tip - pivot;
        if (along.LengthSquared() < 0.0001f)
            along = Vector3.UnitZ;

        var axis = Vector3.Cross(along, Vector3.UnitY);
        if (axis.LengthSquared() < 0.0001f)
            axis = Vector3.UnitX;
        axis = Vector3.Normalize(axis);

        var angle = liftDegrees * MathF.PI / 180f;
        var raised = pivot + Vector3.Transform(tip - pivot, Quaternion.CreateFromAxisAngle(axis, angle));
        if (raised.Y < tip.Y)
            angle = -angle;

        RotateSubtree(partial, chain[0], pivot, Quaternion.CreateFromAxisAngle(axis, angle));
    }

    private static List<int> TailChain(PartialPose partial)
    {
        var named = new List<(int Index, int Order)>();
        for (var i = 0; i < TailBones.Length; i++)
        {
            if (partial.TryIndex(TailBones[i], out var index))
                named.Add((index, i));
        }

        if (named.Count > 0)
            return named.OrderBy(x => x.Order).Select(x => x.Index).ToList();

        return partial.Bones
            .Where(pair => pair.Key.Contains("sippo", StringComparison.OrdinalIgnoreCase)
                || pair.Key.Contains("tail", StringComparison.OrdinalIgnoreCase))
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Value)
            .ToList();
    }

    private static void RotateSubtree(PartialPose partial, int root, Vector3 pivot, Quaternion turn)
    {
        if (!float.IsFinite(turn.W))
            return;

        foreach (var index in partial.Subtree(root))
        {
            if (!partial.TryModel(index, out var position, out var rotation))
                continue;

            var moved = pivot + Vector3.Transform(position - pivot, turn);
            var turned = Quaternion.Normalize(turn * rotation);
            partial.WriteModel(index, moved, turned);
        }
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private sealed class WagState
    {
        public float Weight;
        public float Intensity;
        public float Phase;
    }
}
