using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>
/// Player API for native clips. The caller always names the target (skeleton or piece); nothing here picks a model
/// for a clip. Bone tracks bind by the 32-bit bone id = joaat(lowercase bone name), which is the skeleton's stored
/// bone hash (not checked on every skeleton).
/// Track values are absolute local values that replace the rest pose; bones without a track keep their rest pose.
/// The mover (root motion) is sampled by <see cref="ClipPlayer"/> but not applied to the entity.
/// </summary>
public static class NativeClipPlayback
{
    static readonly uint ScaleKind = NameHash.Joaat("bonescale");

    /// <summary>Skeleton of an engine piece for the player, bone ids from the bone names. Throws on an unusable rig.</summary>
    public static Gta6DecodedSkeleton SkeletonFromPiece(Piece piece)
    {
        var bones = piece?.Skeleton?.Bones;
        if (bones is not { Length: > 0 }) throw new ArgumentException("The target has no skeleton.");
        var rig = new Gta6DecodedSkeleton { Name = piece.Skeleton.Name ?? piece.Name ?? "skeleton" };
        for (int i = 0; i < bones.Length; i++)
        {
            var b = bones[i];
            int parent = b?.Parent?.Index ?? -1;
            if (b == null || b.Index != i || parent < -1 || parent >= bones.Length || parent == i)
                throw new InvalidDataException("Invalid target skeleton.");
            uint hash = NameHash.Joaat((b.Name ?? "").ToLowerInvariant());
            rig.Bones.Add(new Gta6DecodedBone
            {
                Index = i, Name = b.Name ?? "", Hash32 = hash, ParentIndex = parent,
                Position = b.Position, Rotation = b.Rotation, Scale = b.Scale, BindPoseInv = b.BindTransformInv,
            });
            rig.HashToIndex.TryAdd(hash, i); // a repeated id keeps its first bone (as the decoder's table)
        }
        return rig;
    }

    /// <summary>Clip by its index in the dictionary.</summary>
    /// <summary>True when a track of <paramref name="c"/> changes over time on a bone of <paramref name="skeleton"/>.</summary>
    public static bool MovesBones(ClipDictionary d, Clip c, Gta6DecodedSkeleton skeleton) =>
        ClipSampling.GetClipTracks(d, c).Any(t => skeleton.HashToIndex.ContainsKey(t.Bone) && t.Values.Count > 1
            && t.Values.Any(v => v.Zip(t.Values[0], (x, y) => Math.Abs(x - y)).Any(delta => delta > 0.0005f)));

    public static Clip ClipAt(ClipDictionary d, int index) =>
        d != null && index >= 0 && index < d.Clips.Count ? d.Clips[index] : throw new ArgumentOutOfRangeException(nameof(index));

    public static NativeClipSummary Summarize(ClipDictionary d, int index)
    {
        var c = ClipAt(d, index);
        int bones = 0, tracks = 0;
        if (c.Kind == 1)
        {
            bones = ClipSampling.GetClipTracks(d, c)
                .Where(t => t.Kind == TrackKind.Rotation || t.Kind == TrackKind.Translation || t.Kind == ScaleKind)
                .Select(t => t.Bone).Distinct().Count();
            tracks = ClipSampling.AllTracks(d, c).Count;
        }
        return new NativeClipSummary(index, c.Hash, c.ShortName, c.Duration, bones, tracks, c.Pending.Count == 0);
    }

    public static NativeClipDictionaryInfo Describe(ClipDictionary d, string source) =>
        new(d.Name, source, Enumerable.Range(0, d.Clips.Count).Select(i => Summarize(d, i)).ToArray());

    /// <summary>How the clip's bone tracks meet <paramref name="skel"/>.</summary>
    public static ClipTargetMatch Match(ClipDictionary d, Clip c, Gta6DecodedSkeleton skel)
    {
        if (c.Kind != 1) return new ClipTargetMatch(0, 0, skel?.Bones.Count ?? 0, "clip type is not decoded (only animation clips)");
        var p = new ClipPlayer(d, c, skel);
        string note = p.MatchedBones == 0 ? "no animated bone of the clip is in this skeleton"
            : p.MatchedBones < p.ClipBones ? $"{p.ClipBones - p.MatchedBones} animated bones are not in this skeleton (they are ignored)"
            : "every animated bone is in this skeleton";
        if (c.Pending.Count > 0) note += $"; {c.Pending.Count} windows are in section dictionaries that are not loaded";
        return new ClipTargetMatch(p.ClipBones, p.MatchedBones, skel.Bones.Count, note);
    }

    /// <summary>Player for the clip on <paramref name="skel"/>; throws when nothing of the clip applies.</summary>
    public static ClipPlayer CreatePlayer(ClipDictionary d, Clip c, Gta6DecodedSkeleton skel)
    {
        ArgumentNullException.ThrowIfNull(d);
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(skel);
        if (c.Kind != 1) throw new InvalidDataException("Only animation clips (type 1) are decoded.");
        if (!float.IsFinite(c.Duration) || c.Duration <= 0) throw new InvalidDataException("The clip has no duration.");
        var p = new ClipPlayer(d, c, skel);
        if (p.MatchedBones == 0) throw new InvalidDataException("No animated bone of the clip is in the target skeleton.");
        return p;
    }

    /// <summary>
    /// Preview clip for <paramref name="target"/>. <paramref name="skel"/> is the target's own decoded skeleton
    /// (or null: built from the piece's bone names). The animator also offers the bone overlay.
    /// </summary>
    public static PreviewClipInfo CreatePreview(ClipDictionary d, Clip c, Piece target, Gta6DecodedSkeleton skel = null)
    {
        skel ??= SkeletonFromPiece(target);
        var player = CreatePlayer(d, c, skel);
        if (!player.MatchesPreviewSkeleton(target.Skeleton))
            throw new InvalidDataException("The skeleton does not belong to the target piece.");
        ClipPlayerAnimator.ValidateRigidBindings(target);
        return new PreviewClipInfo(c.ShortName, player.Duration, e => new ClipPlayerAnimator(e, player, skel));
    }

    /// <summary>The clip sampled at <paramref name="fps"/> (and at its exact end) for the GLB writer.</summary>
    public static Gta6GltfConverter.GlbAnimation Sample(ClipDictionary d, Clip c, Gta6DecodedSkeleton skel, float fps = 30f, string dictionaryName = null)
    {
        var p = CreatePlayer(d, c, skel);
        var times = ClipPlaybackClock.SampleTimes(p.Duration, fps);
        return new Gta6GltfConverter.GlbAnimation
        {
            Name = c.ShortName,
            Times = times,
            World = times.Select(t => p.Evaluate(t).World).ToArray(),
            Extras = new Dictionary<string, object>
            {
                ["dictionary"] = dictionaryName ?? d.Name,
                ["clip"] = c.ShortName,
                ["clipHash"] = $"0x{c.Hash:x8}",
                ["duration"] = p.Duration,
                ["sampleRate"] = fps,
                ["animatedBones"] = p.ClipBones,
                ["matchedBones"] = p.MatchedBones,
                ["mover"] = "not applied (root motion is not baked into the joints)",
            },
        };
    }
}
