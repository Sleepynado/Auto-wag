using System.Numerics;
using System.Runtime.InteropServices;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace AutoTailWag.Native;

internal readonly record struct BoneRef(int Partial, int Index, string Name);

internal unsafe sealed class CharacterSkeleton
{
    public required nint Actor { get; init; }
    public required Skeleton* Skeleton { get; init; }
    public required Vector3 RootPosition { get; init; }
    public required Quaternion RootRotation { get; init; }
    public required Vector3 RootScale { get; init; }
    public required List<PartialPose> Partials { get; init; }

    public float Size => Math.Max(0.35f, RootScale.Y);

    public Vector3 ToWorld(Vector3 model)
        => RootPosition + Vector3.Transform(model * RootScale, RootRotation);

    public bool HasBone(string name)
    {
        foreach (var partial in Partials)
        {
            if (partial.TryIndex(name, out _))
                return true;
        }

        return false;
    }

    public bool TryFindBone(string name, out BoneRef bone, out Vector3 world)
        => TryFindBone(name, out bone, out world, out _);

    public bool TryFindBone(string name, out BoneRef bone, out Vector3 world, out Quaternion worldRotation)
    {
        bone = default;
        world = default;
        worldRotation = Quaternion.Identity;
        foreach (var partial in Partials)
        {
            if (!partial.TryIndex(name, out var index))
                continue;
            if (!partial.TryModel(index, out var model, out var modelRotation))
                continue;
            bone = new BoneRef(partial.PartialIndex, index, name);
            world = ToWorld(model);
            worldRotation = Quaternion.Normalize(RootRotation * modelRotation);
            return true;
        }

        return false;
    }

    public bool TryMouth(out Vector3 mouth)
    {
        mouth = default;
        if (TryFindBone("j_f_dlip", out _, out var lower) && TryFindBone("j_f_ulip", out _, out var upper))
        {
            mouth = (lower + upper) * 0.5f;
            return float.IsFinite(mouth.X);
        }

        if (TryFindBone("j_f_dlip", out _, out mouth) || TryFindBone("j_ago", out _, out mouth))
            return float.IsFinite(mouth.X);

        if (!TryFindBone("j_kao", out _, out var head, out var headTurn))
            return false;

        mouth = head + Vector3.Transform(new Vector3(0f, 0.022f, 0.098f) * Size, headTurn);
        return float.IsFinite(mouth.X);
    }

    public bool TryHeadTop(out Vector3 top)
    {
        top = default;
        if (!TryFindBone("j_kao", out _, out var head))
            return false;

        var up = Vector3.Transform(Vector3.UnitY, RootRotation);
        top = head + up * (0.11f * Size);
        return float.IsFinite(top.X);
    }
}

internal unsafe sealed class PartialPose
{
    public required int PartialIndex { get; init; }
    public required hkaPose* Pose { get; init; }
    public required nint[] PoseAddresses { get; init; }
    public required Dictionary<string, int> Bones { get; init; }
    public required short[] Parents { get; init; }

    public bool TryIndex(string name, out int index) => Bones.TryGetValue(name, out index);

    public bool TryModel(int index, out Vector3 translation, out Quaternion rotation)
        => TryModel(Pose, index, out translation, out rotation);

    public void WriteModel(int index, Vector3 translation, Quaternion rotation)
    {
        foreach (var address in PoseAddresses)
            WriteModel((hkaPose*)address, index, translation, rotation);
    }

    public void FinishWrites()
    {
        foreach (var address in PoseAddresses)
        {
            var pose = (hkaPose*)address;
            if (pose == null)
                continue;
            pose->ModelInSync = 1;
            pose->LocalInSync = 0;
            pose->SyncLocalSpace();
        }
    }

    private static bool TryModel(hkaPose* pose, int index, out Vector3 translation, out Quaternion rotation)
    {
        translation = default;
        rotation = Quaternion.Identity;
        if (!BoneInRange(pose, index))
            return false;

        var bonePtr = pose->AccessBoneModelSpace(index, hkaPose.PropagateOrNot.DontPropagate);
        if (bonePtr == null)
            return false;

        var bone = *bonePtr;
        translation = new Vector3(bone.Translation.X, bone.Translation.Y, bone.Translation.Z);
        rotation = new Quaternion(bone.Rotation.X, bone.Rotation.Y, bone.Rotation.Z, bone.Rotation.W);
        return float.IsFinite(translation.X) && float.IsFinite(rotation.W);
    }

    private static void WriteModel(hkaPose* pose, int index, Vector3 translation, Quaternion rotation)
    {
        if (!BoneInRange(pose, index))
            return;

        var bonePtr = pose->AccessBoneModelSpace(index, hkaPose.PropagateOrNot.DontPropagate);
        if (bonePtr == null)
            return;

        var bone = *bonePtr;
        bone.Translation.X = translation.X;
        bone.Translation.Y = translation.Y;
        bone.Translation.Z = translation.Z;
        bone.Rotation.X = rotation.X;
        bone.Rotation.Y = rotation.Y;
        bone.Rotation.Z = rotation.Z;
        bone.Rotation.W = rotation.W;
        *bonePtr = bone;
        pose->ModelInSync = 1;
        pose->LocalInSync = 0;
        if (pose->BoneFlags.Data != null && index < pose->BoneFlags.Length)
            pose->BoneFlags.Data[index] = (uint)hkaPose.BoneFlag.BoneLocalDirty;
    }

    private static bool BoneInRange(hkaPose* pose, int index)
    {
        if (pose == null || pose->Skeleton == null || index < 0)
            return false;
        return index < pose->ModelPose.Length
            && index < pose->LocalPose.Length
            && index < pose->Skeleton->Bones.Length;
    }

    public List<int> Subtree(int root)
    {
        var list = new List<int>();
        if (root < 0 || root >= Parents.Length)
            return list;

        for (var i = 0; i < Parents.Length; i++)
        {
            var current = i;
            var guard = 0;
            while (current >= 0 && guard++ < Parents.Length)
            {
                if (current == root)
                {
                    list.Add(i);
                    break;
                }

                current = Parents[current];
            }
        }

        return list;
    }
}

internal static unsafe class SkeletonReader
{
    public static bool TryRead(nint actor, out CharacterSkeleton? skeleton)
    {
        skeleton = null;
        if (actor == 0)
            return false;

        try
        {
            var gameObject = (GameObject*)actor;
            var draw = gameObject->DrawObject;
            if (draw == null || draw->GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase)
                return false;

            var characterBase = (CharacterBase*)draw;
            var native = characterBase->Skeleton;
            if (native == null || native->PartialSkeletons == null || native->PartialSkeletonCount == 0)
                return false;

            var transform = native->Transform;
            if (!float.IsFinite(transform.Position.X) || transform.Scale.Y <= 0.001f)
                return false;

            var partials = new List<PartialPose>();
            var count = Math.Min((int)native->PartialSkeletonCount, 8);
            for (var p = 0; p < count; p++)
            {
                hkaPose* pose = null;
                var poseAddresses = new List<nint>(4);
                for (var poseIndex = 0; poseIndex < 4; poseIndex++)
                {
                    var candidate = native->PartialSkeletons[p].GetHavokPose(poseIndex);
                    if (candidate == null || candidate->Skeleton == null || candidate->ModelPose.Data == null)
                        continue;
                    poseAddresses.Add((nint)candidate);
                    if (pose == null)
                        pose = candidate;
                }

                if (pose == null || poseAddresses.Count == 0)
                    continue;

                var boneCount = Math.Min(pose->Skeleton->Bones.Length, pose->ModelPose.Length);
                if (boneCount <= 0 || boneCount > 1024)
                    continue;

                var names = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var i = 0; i < boneCount; i++)
                {
                    var name = ReadBoneName(pose->Skeleton, i);
                    if (!string.IsNullOrEmpty(name))
                        names.TryAdd(name, i);
                }

                var parents = new short[boneCount];
                Array.Fill(parents, (short)-1);
                if (pose->Skeleton->ParentIndices.Data != null)
                {
                    var parentCount = Math.Min(boneCount, pose->Skeleton->ParentIndices.Length);
                    for (var i = 0; i < parentCount; i++)
                        parents[i] = pose->Skeleton->ParentIndices.Data[i];
                }

                partials.Add(new PartialPose
                {
                    PartialIndex = p,
                    Pose = pose,
                    PoseAddresses = poseAddresses.ToArray(),
                    Bones = names,
                    Parents = parents,
                });
            }

            if (partials.Count == 0)
                return false;

            skeleton = new CharacterSkeleton
            {
                Actor = actor,
                Skeleton = native,
                RootPosition = transform.Position,
                RootRotation = transform.Rotation,
                RootScale = transform.Scale,
                Partials = partials,
            };
            return true;
        }
        catch
        {
            skeleton = null;
            return false;
        }
    }

    public static bool IsCharacter(nint actor)
    {
        if (actor == 0)
            return false;
        var kind = ((GameObject*)actor)->ObjectKind;
        return kind is ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc;
    }

    private static string? ReadBoneName(hkaSkeleton* skeleton, int index)
    {
        if (skeleton == null || skeleton->Bones.Data == null || index < 0 || index >= skeleton->Bones.Length)
            return null;

        var ptr = skeleton->Bones.Data[index].Name.StringAndFlag;
        if (ptr == null)
            return null;

        var text = Marshal.PtrToStringUTF8((nint)((ulong)ptr & ~1LU));
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
