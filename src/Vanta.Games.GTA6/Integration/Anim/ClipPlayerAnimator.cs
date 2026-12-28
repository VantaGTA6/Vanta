using System;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>Adapts an explicitly supplied clip to a preview entity's private skeleton.
/// The existing Level animator update and skeleton upload paths do the rendering.</summary>
public sealed class ClipPlayerAnimator : Animator, ILocalClothAnimator, IAnimationPlaybackControl, IBoneOverlayAnimator, IFaceAnimator
{
    private readonly ClipPlayer player;
    private readonly Skeleton skeleton;
    private double lastTime = double.NaN;
    private readonly Gta6DecodedSkeleton overlaySource;
    private Entity overlay;
    private float speed = 1f;

    /// <summary>Facial expressions that go with the clip, or null.</summary>
    public Vanta.Games.GTA6.Integration.Face.FaceAnimation Face { get; set; }
    public bool FaceByScene { get; set; }
    public Vector3? FacePlace => Face == null ? null : skeleton.Bones[faceBone].AnimTransform.Translation;
    public void UpdateFace() => Face?.Apply((float)CurrentTime);
    private readonly int faceBone;

    /// <summary>Playback rate (1 = real time, negative = backwards).</summary>
    public float Speed { get => speed; set => speed = float.IsFinite(value) ? Math.Clamp(value, -16f, 16f) : 1f; }
    /// <summary>Wrap at the ends (default) or stop there.</summary>
    public bool Loop { get; set; } = true;
    public float Duration => player.Duration;
    public ClipPlayer Player => player;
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
                (rig == null || (rig.IsSkin && rig.BoneIndexes?.Length != 1) || !ReferenceEquals(rig.Skeleton, piece.Skeleton))))
                throw new ArgumentException($"Invalid rigid bone binding on {mesh.Name}.");
            var palette = rig?.BoneIndexes;
            if (index >= (palette?.Length ?? count) ||
                (palette != null && (palette[index] < 0 || palette[index] >= count)))
                throw new ArgumentException($"Invalid rigid bone index on {mesh.Name}.");
        }
    }

    public ClipPlayerAnimator(Entity target, ClipPlayer player) : this(target, player, null) { }

    /// <param name="overlaySkeleton">Skeleton the bone overlay is built from (the one the player poses); null = no overlay.</param>
    public ClipPlayerAnimator(Entity target, ClipPlayer player, Gta6DecodedSkeleton overlaySkeleton)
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
        faceBone = Math.Max(0, Array.FindIndex(bones, b => string.Equals(b.Name, "FB_Jaw", StringComparison.OrdinalIgnoreCase)));
        cloth = Vanta.Games.GTA6.Integration.Physics.LocalPedCloth.TryCreate(target.Piece, skeleton);
        overlaySource = overlaySkeleton != null && overlaySkeleton.Bones.Count == bones.Length ? overlaySkeleton : null;
        Playing = false;
        Update(0);
    }

    public Entity CreateBoneOverlay()
    {
        if (overlaySource == null) return null;
        var piece = BoneOverlay.Build(overlaySource);
        if (piece == null) return null;
        var e = new Entity(piece) { Position = Target.Position, Scale = Target.Scale };
        e.CreateSkeletonInstance();
        if (e.Skeleton?.Bones?.Length != skeleton.Bones.Length) return null;
        overlay = e;
        lastTime = double.NaN;
        Update(0);
        return e;
    }

    public void ReleaseBoneOverlay() => overlay = null;

    public override void Update(float elapsed)
    {
        ElapsedTime = float.IsFinite(elapsed) ? Math.Max(0, elapsed) : 0;
        (CurrentTime, Playing) = ClipPlaybackClock.Advance(CurrentTime, ElapsedTime, speed, Loop, player.Duration, Playing);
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
        if (overlay?.Skeleton is { } os && os.Bones.Length == pose.World.Length)
        {
            for (int i = 0; i < os.Bones.Length; i++)
            {
                os.Bones[i].AnimTransform = pose.World[i];
                Matrix4x4.Invert(pose.World[i], out os.Bones[i].AnimTransformInv);
                os.Bones[i].SkinTransform = pose.Skin[i];
            }
            os.UpdateBoneTransforms(false);
            os.UpdateThisFrame = true;
        }
        if (!FaceByScene) UpdateFace();
        lastTime = CurrentTime;
        Posed?.Invoke(ElapsedTime);
    }
}
