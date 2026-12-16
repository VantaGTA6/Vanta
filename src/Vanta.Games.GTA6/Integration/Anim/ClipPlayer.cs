using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>Pose de um esqueleto num instante do clipe.</summary>
public sealed class SkeletonPose
{
    public Quaternion[] LocalRotation;
    public Vector3[] LocalPosition;
    /// <summary>Transformacao de cada osso no espaco do modelo (convencao System.Numerics: v * M).</summary>
    public Matrix4x4[] World;
    /// <summary>BindPoseInv * World: matriz de skinning de cada osso (identidade na pose de repouso).</summary>
    public Matrix4x4[] Skin;
    /// <summary>Movimento do mover desde o inicio do clipe (translacao, rotacao x y z w).</summary>
    public Vector3 MoverTranslation;
    public Quaternion MoverRotation = Quaternion.Identity;
}

/// <summary>
/// Aplica um clipe a um <see cref="Gta6DecodedSkeleton"/>: as tracks de osso (hash = joaat do nome em minusculas, igual ao
/// <c>Hash32</c> do osso) trocam a rotacao e a translacao locais de repouso; o resto fica na pose de repouso.
/// </summary>
public sealed class ClipPlayer
{
    static readonly uint ScaleKind = NameHash.Joaat("bonescale");

    readonly Gta6DecodedSkeleton _skel;
    readonly ClipTrack[] _rot;   // por indice de osso, ou null
    readonly ClipTrack[] _pos;
    readonly ClipTrack[] _scl;
    readonly List<ClipTrack> _mover;

    public Clip Clip { get; }
    public float Duration => Clip.Duration;

    // A same-length skeleton is not necessarily the same rig.
    internal bool MatchesPreviewSkeleton(Vanta.Core.Engine.Skeleton skeleton)
    {
        var bones = skeleton?.Bones;
        if (bones == null || bones.Length != _skel.Bones.Count) return false;
        for (int i = 0; i < bones.Length; i++)
        {
            var b = bones[i]; var expected = _skel.Bones[i];
            if (b == null || b.Name != expected.Name ||
                (b.Parent?.Index ?? -1) != expected.ParentIndex ||
                b.Position != expected.Position || b.Rotation != expected.Rotation ||
                b.Scale != expected.Scale || b.BindTransformInv != expected.BindPoseInv) return false;
        }
        return true;
    }
    /// <summary>Ossos distintos (osso != 0) com track de rotacao, translacao ou escala no clipe.</summary>
    public int ClipBones { get; }
    /// <summary>Quantos desses ossos existem no esqueleto.</summary>
    public int MatchedBones { get; }
    public int RotationTracks { get; }
    public int TranslationTracks { get; }
    public int ScaleTracks { get; }
    /// <summary>Tipos de track que o clipe tem e que nao sao aplicados (o SixNG tambem os ignora), por hash do tipo.</summary>
    public IReadOnlyDictionary<uint, int> SkippedKinds { get; }

    public ClipPlayer(ClipDictionary dict, Clip clip, Gta6DecodedSkeleton skeleton)
    {
        Clip = clip;
        _skel = skeleton;
        int n = skeleton.Bones.Count;
        _rot = new ClipTrack[n];
        _pos = new ClipTrack[n];
        _scl = new ClipTrack[n];
        var bones = new HashSet<uint>();
        var matched = new HashSet<uint>();
        var skipped = new Dictionary<uint, int>();
        // Como o SixNG (outfit.rs, clip_channels): so os tipos bonerotation, bonetranslation e bonescale viram movimento de osso.
        foreach (var t in ClipSampling.GetClipTracks(dict, clip))
        {
            ClipTrack[] slot = t.Kind == TrackKind.Rotation ? _rot : t.Kind == TrackKind.Translation ? _pos : t.Kind == ScaleKind ? _scl : null;
            if (slot == null) { skipped[t.Kind] = skipped.GetValueOrDefault(t.Kind) + 1; continue; }
            bones.Add(t.Bone);
            if (!skeleton.HashToIndex.TryGetValue(t.Bone, out int bi)) continue;
            matched.Add(t.Bone);
            slot[bi] = t;
        }
        ClipBones = bones.Count;
        MatchedBones = matched.Count;
        RotationTracks = _rot.Count(x => x != null);
        TranslationTracks = _pos.Count(x => x != null);
        ScaleTracks = _scl.Count(x => x != null);
        SkippedKinds = skipped;
        _mover = ClipSampling.GetClipMover(dict, clip);
    }
    public SkeletonPose Evaluate(float time)
    {
        float t = Math.Clamp(time, 0f, Math.Max(Clip.Duration, 0f));
        int n = _skel.Bones.Count;
        var pose = new SkeletonPose { LocalRotation = new Quaternion[n], LocalPosition = new Vector3[n], World = new Matrix4x4[n], Skin = new Matrix4x4[n] };
        var done = new bool[n];
        var scl = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var b = _skel.Bones[i];
            var q = b.Rotation;
            var p = b.Position;
            if (_rot[i] != null)
            {
                var v = ClipSampling.Sample(_rot[i], t, true);
                var nq = new Quaternion(v[0], v[1], v[2], v[3]);
                if (nq.LengthSquared() > 1e-12f) q = Quaternion.Normalize(nq);
            }
            if (_pos[i] != null)
            {
                var v = ClipSampling.Sample(_pos[i], t, false);
                p = new Vector3(v[0], v[1], v[2]);
            }
            pose.LocalRotation[i] = q;
            pose.LocalPosition[i] = p;
            if (_scl[i] != null) { var v = ClipSampling.Sample(_scl[i], t, false); scl[i] = new Vector3(v[0], v[1], v[2]); } else scl[i] = b.Scale;
        }
        // os pais podem vir depois dos filhos no vetor: resolve por recursao com memoria
        void Resolve(int i)
        {
            if (done[i]) return;
            var b = _skel.Bones[i];
            var local = Matrix4x4.CreateScale(scl[i]) * Matrix4x4.CreateFromQuaternion(pose.LocalRotation[i]) * Matrix4x4.CreateTranslation(pose.LocalPosition[i]);
            int pi = b.ParentIndex;
            if (pi >= 0 && pi < n && pi != i) { Resolve(pi); local *= pose.World[pi]; }
            pose.World[i] = local;
            pose.Skin[i] = b.BindPoseInv * local;
            done[i] = true;
        }
        for (int i = 0; i < n; i++) Resolve(i);
        var (mt, mr) = ClipSampling.MoverAt(_mover, t);
        pose.MoverTranslation = new Vector3(mt[0], mt[1], mt[2]);
        pose.MoverRotation = new Quaternion(mr[0], mr[1], mr[2], mr[3]);
        return pose;
    }
}
