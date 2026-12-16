using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.RPF9;

public partial class Rpf9FileManager : IPreviewClipSetProvider
{
    // Deliberately limited to a user-selected, self-contained local JSON clip.
    // No archive, resource loader, external references or automatic lookup.
    public Func<Entity, Animator> ReadPreviewClip(Piece piece, string localPath) =>
        ReadPreviewClipInfo(piece, localPath).CreateAnimator;

    public PreviewClipInfo ReadPreviewClipInfo(Piece piece, string localPath)
    {
        if (piece?.Skeleton?.Bones is not { Length: > 0 and <= 256 } bones ||
            string.IsNullOrEmpty(localPath) || !localPath.EndsWith(".vanta-clip.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select a .vanta-clip.json file for a single skeletal prop.");
        ClipPlayerAnimator.ValidateRigidBindings(piece);
        using var stream = File.OpenRead(localPath);
        if (stream.Length > 4 * 1024 * 1024) throw new InvalidDataException("Preview clip exceeds 4 MiB.");
        var input = JsonSerializer.Deserialize<PreviewClipDocument>(stream, new JsonSerializerOptions { IncludeFields = true });
        if (input?.Version != 1 || !string.Equals(input.Model, piece.Name, StringComparison.Ordinal))
            throw new InvalidDataException("Clip version or model name does not match the preview.");
        var dict = input.Dictionary;
        if (dict?.Clips?.Count != 1 || dict.Animations?.Count != 1)
            throw new InvalidDataException("Select a single self-contained clip and animation.");
        var clip = dict.Clips[0];
        var anim = dict.Animations[0];
        if (clip == null || anim == null || clip.Kind != 1 || !float.IsFinite(clip.Duration) ||
            clip.Duration <= 0 || clip.Duration > 120 || clip.Bindings?.Count != 1 ||
            clip.Pending?.Count != 0 || anim.Frames < 2 || anim.Frames > 4096 ||
            anim.Duration != clip.Duration || anim.Tracks == null || anim.Tracks.Count == 0 || anim.Tracks.Count > 512)
            throw new InvalidDataException("Unsupported preview clip structure.");
        var binding = clip.Bindings[0];
        if (binding == null || binding.Animation != 0 || binding.Start != 0 || binding.End != clip.Duration ||
            binding.Offset != 0 || binding.Rate != 1)
            throw new InvalidDataException("Preview clip requires one full-length binding.");
        var rig = new Gta6DecodedSkeleton { Name = piece.Skeleton.Name };
        for (int i = 0; i < bones.Length; i++)
        {
            var bone = bones[i];
            int parent = bone?.Parent?.Index ?? -1;
            if (bone == null || bone.Index != i || string.IsNullOrWhiteSpace(bone.Name) ||
                parent < -1 || parent >= bones.Length || parent == i ||
                (parent >= 0 && !ReferenceEquals(bones[parent], bone.Parent)))
                throw new InvalidDataException("Invalid preview rig.");
            // Resolve only actual names; no guessed aliases or positional retargeting.
            uint hash = NameHash.Joaat(bone.Name);
            if (hash == 0 || !rig.HashToIndex.TryAdd(hash, i))
                throw new InvalidDataException("Ambiguous preview bone names.");
            rig.Bones.Add(new Gta6DecodedBone { Index = i, Name = bone.Name, Hash32 = hash,
                ParentIndex = parent, Position = bone.Position, Rotation = bone.Rotation,
                Scale = bone.Scale, BindPoseInv = bone.BindTransformInv });
        }
        for (int i = 0; i < bones.Length; i++)
        {
            int parent = rig.Bones[i].ParentIndex;
            for (int hops = 0; parent >= 0; hops++)
            {
                if (hops >= bones.Length || parent == i) throw new InvalidDataException("Cyclic preview rig.");
                parent = rig.Bones[parent].ParentIndex;
            }
        }
        var seen = new System.Collections.Generic.HashSet<(uint,uint)>();
        foreach (var tr in anim.Tracks)
        {
            if (tr == null || !rig.HashToIndex.ContainsKey(tr.Bone) ||
                !seen.Add((tr.Bone, tr.Kind)) || tr.Frames?.Count != anim.Frames ||
                !((tr.Kind == TrackKind.Rotation && tr.Value == TrackValueType.Quaternion) ||
                  (tr.Kind == TrackKind.Translation && tr.Value == TrackValueType.Vector3)) ||
                tr.Frames.Any(f => f == null || f.Length != 4 || f.Any(v => !float.IsFinite(v))))
                throw new InvalidDataException("Invalid or incompatible preview animation track.");
            // Local JSON quaternions may be scaled equivalents. Normalize each key in double
            // before interpolation so float dot products, differences and normalization cannot overflow.
            // Explicit local translation is bounded for preview framing and hierarchy arithmetic.
            foreach (var frame in tr.Frames)
            {
                if (tr.Kind == TrackKind.Rotation)
                {
                    double length = Math.Sqrt(frame.Sum(value => (double)value * value));
                    if (length < 1e-6)
                        throw new InvalidDataException("Local preview rotation key has zero length.");
                    for (int c=0;c<4;c++) frame[c]=(float)(frame[c]/length);
                }
                else if (Math.Abs(frame[0])>1_000_000f || Math.Abs(frame[1])>1_000_000f || Math.Abs(frame[2])>1_000_000f)
                    throw new InvalidDataException("Local preview translation exceeds 1000000 units.");
                else frame[3]=0; // reserved Vector3 component; not part of translation.
            }
        }
        var player = new ClipPlayer(dict, clip, rig);
        if (player.MatchedBones == 0 || !player.MatchesPreviewSkeleton(piece.Skeleton))
            throw new InvalidDataException("Clip does not match the selected skeleton.");
        return new PreviewClipInfo(string.IsNullOrWhiteSpace(clip.Name) ? Path.GetFileName(localPath) : clip.Name,
            player.Duration, entity => new ClipPlayerAnimator(entity, player));
    }

    public sealed class PreviewClipDocument
    {
        public int Version;
        public string Model;
        public ClipDictionary Dictionary;
    }
}
