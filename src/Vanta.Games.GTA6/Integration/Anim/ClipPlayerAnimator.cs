using System;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>Adapts an explicitly supplied clip to a preview entity's private skeleton.
/// The existing Level animator update and skeleton upload paths do the rendering.</summary>
public sealed class ClipPlayerAnimator : Animator, ILocalClothAnimator
{
    private readonly ClipPlayer player;
    private readonly Skeleton skeleton;
    private double lastTime = double.NaN;
    private readonly Vanta.Games.GTA6.Integration.Physics.LocalPedCloth cloth;
    public bool HasLocalCloth => cloth != null;
    public bool ClothEnabled { get; private set; }
    public void SetLocalClothEnabled(bool enabled)
    {
        if (!HasLocalCloth || ClothEnabled == enabled) return;
        ClothEnabled=enabled;
        cloth.Reset();
        lastTime=double.NaN;
        Update(0);
    }

    // Validate explicit rigid references before constructing or attaching a preview animator.
    // -1 is the existing unbound sentinel. Do not guess bindings from mesh order.
    internal static void ValidateRigidBindings(Piece piece)
    {
        int count = piece?.Skeleton?.Bones?.Length ?? 0;
        foreach (var model in piece?.AllModels ?? Array.Empty<Model>())
        foreach (var mesh in model?.Meshes ?? Array.Empty<Mesh>())
        {
            if (mesh == null || mesh.IsSkin) continue;
            int index = mesh.BoneIndex;
            if (index == -1)
            {
                // The default skeleton buffer with -1 is not an unbound draw.
                // Explicitly select the existing no-rig path; never mutate shared mesh state.
                if (mesh.RigMode == MeshRigMode.MeshRig && mesh.Rig == null) continue;
                throw new ArgumentException($"Unbound rigid mesh {mesh.Name} requires an explicit no-rig binding.");
            }
            var rig = mesh.RigMode switch
            {
                MeshRigMode.ModelRig => model.Rig,
                MeshRigMode.MeshRig => mesh.Rig,
                _ => null
            };
            if (index < 0 || (mesh.RigMode != MeshRigMode.Default &&
                (rig == null || rig.IsSkin || !ReferenceEquals(rig.Skeleton, piece.Skeleton))))
                throw new ArgumentException($"Invalid rigid bone binding on {mesh.Name}.");
            var palette = rig?.BoneIndexes;
            if (index >= (palette?.Length ?? count) ||
                (palette != null && (palette[index] < 0 || palette[index] >= count)))
                throw new ArgumentException($"Invalid rigid bone index on {mesh.Name}.");
        }
    }

    public ClipPlayerAnimator(Entity target, ClipPlayer player)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(player);
        if (target.Piece?.Skeleton?.Bones is not { Length: > 0 } bones ||
            !player.MatchesPreviewSkeleton(target.Piece.Skeleton) || player.MatchedBones == 0 || !float.IsFinite(player.Duration) || player.Duration <= 0)
            throw new ArgumentException("The preview requires a compatible skeleton and a non-empty clip.");
        ValidateRigidBindings(target.Piece);
        var initial = player.Evaluate(0);
        if (initial.World.Length != bones.Length || initial.Skin.Length != bones.Length)
            throw new ArgumentException("Clip skeleton does not match the preview piece.");
        this.player = player;
        Target = target;
        target.CreateSkeletonInstance();
        skeleton = target.Skeleton;
        cloth = Vanta.Games.GTA6.Integration.Physics.LocalPedCloth.TryCreate(target.Piece, skeleton);
        Playing = false;
        Update(0);
    }

    public override void Update(float elapsed)
    {
        if (!double.IsFinite(CurrentTime)) CurrentTime = 0;
        base.Update(float.IsFinite(elapsed) ? Math.Max(0, elapsed) : 0);
        if (Playing && CurrentTime >= player.Duration) CurrentTime %= player.Duration;
        else CurrentTime = Math.Clamp(CurrentTime, 0, player.Duration);
        if (lastTime == CurrentTime) return;
        var pose = player.Evaluate((float)CurrentTime);
        for (int i = 0; i < skeleton.Bones.Length; i++)
        {
            var bone = skeleton.Bones[i];
            bone.AnimTransform = pose.World[i];
            Matrix4x4.Invert(bone.AnimTransform, out bone.AnimTransformInv);
            bone.SkinTransform = pose.Skin[i];
        }
        if(ClothEnabled) cloth.Apply(player, (float)CurrentTime);
        skeleton.UpdateBoneTransforms(false);
        skeleton.UpdateThisFrame = true;
        lastTime = CurrentTime;
    }
}
