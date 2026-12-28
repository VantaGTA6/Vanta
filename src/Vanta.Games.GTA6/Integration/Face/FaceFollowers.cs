using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>How the inside of a face stands: the jaw as a rigid move and the turn of each eye, all in the rest pose.</summary>
public readonly record struct FacePose(Matrix4x4 Jaw, Quaternion LeftEye, Quaternion RightEye)
{
    public static readonly FacePose Rest = new(Matrix4x4.Identity, Quaternion.Identity, Quaternion.Identity);

    /// <summary>
    /// How far an eye turns with its control at 1. The files state no angle: estimated from how far the eyelids go along
    /// (up to 5 mm sideways and 6 mm down on an eyeball of 12 mm).
    /// </summary>
    const float EyeTurn = 30f * MathF.PI / 180f;

    /// <summary>The turn of an eye for its control: x to the person's left (+X), y up; the face looks along -Y.</summary>
    public static Quaternion Gaze(float x, float y) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, x * EyeTurn) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -y * EyeTurn);

    /// <summary>The move of a jaw hinged at <paramref name="hinge"/> that takes the chin from one place to the other.</summary>
    public static Matrix4x4 JawFrom(Vector3 hinge, Vector3 chin, Vector3 moved)
    {
        Vector3 a = chin - hinge, b = moved - hinge;
        var axis = Vector3.Cross(a, b);
        float sine = axis.Length();
        var turn = sine < 1e-9f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(axis / sine, MathF.Atan2(sine, Vector3.Dot(a, b)));
        var m = Matrix4x4.CreateFromQuaternion(turn);
        m.Translation = moved - Vector3.Transform(chin, m);
        return m;
    }
}

/// <summary>
/// The meshes that go with a face but have no shapes of their own: lower teeth and tongue go with the jaw, the eyeballs turn,
/// and the strands of beard, brows and lashes stay on the skin they grow from.
/// </summary>
sealed class FaceFollowers
{
    /// <summary>A strand further than this (metres) from the moving skin is not part of the face.</summary>
    const float SkinReach = 0.006f;

    sealed record Part(MeshVertices Mesh, int[] Vertex, float[] Jaw, float[] Left, float[] Right, int[] Skin);

    readonly List<Part> _parts = new();
    readonly Vector3 _left, _right;

    /// <summary>Where the jaw is hinged, or null when the skeleton has no such bone.</summary>
    public Vector3? Hinge { get; }

    public FaceFollowers(IEnumerable<Mesh> meshes, Mesh head, Vector3[] skin, FaceVertices vertices)
    {
        Skeleton skeleton = head.Rig?.Skeleton;
        if (skeleton?.Bones == null) return;
        int jaw = Find(skeleton, "FB_Jaw"), left = Find(skeleton, "FB_L_Eyeball"), right = Find(skeleton, "FB_R_Eyeball");
        Vector3 At(int bone) => bone >= 0 && Matrix4x4.Invert(skeleton.Bones[bone].BindTransformInv, out var m) ? m.Translation : Vector3.Zero;
        if (jaw >= 0) Hinge = At(jaw);
        _left = At(left);
        _right = At(right);
        var under = skeleton.Bones.Select(b =>
        {
            for (; b != null; b = b.Parent)
                if (b.Index == jaw) return 1; else if (b.Index == left) return 2; else if (b.Index == right) return 3;
            return 0;
        }).ToArray();
        var cells = Cells(skin, vertices);
        foreach (var mesh in meshes)
        {
            if (mesh == null || mesh == head || IsHeadHair(mesh) || mesh.Rig?.BoneIndexes == null || MeshVertices.Of(mesh) is not { } v) continue;
            var part = IsHair(mesh) ? Strands(v, cells, skin) : Bones(v, mesh.Rig.BoneIndexes, under);
            if (part != null) _parts.Add(part);
        }
    }

    static bool IsHair(Mesh mesh) => mesh.Name?.Contains("/hair", StringComparison.Ordinal) == true;

    /// <summary>Hair of the head: the scalp hardly moves, and it is by far the largest part of a character.</summary>
    internal static bool IsHeadHair(Mesh mesh) => IsHair(mesh) && mesh.Name.StartsWith("hair_", StringComparison.Ordinal);

    static int Find(Skeleton s, string name) => Array.FindIndex(s.Bones, b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase));

    static Part Bones(MeshVertices v, int[] rig, int[] under)
    {
        if (!rig.Any(b => b >= 0 && b < under.Length && under[b] != 0)) return null;
        var found = new List<(int V, float Jaw, float Left, float Right)>();
        for (int i = 0; i < v.Count; i++)
        {
            Span<float> w = stackalloc float[4];
            w.Clear();
            for (int k = 0; k < 8; k++)
            {
                var (bone, weight) = v.Influence(i, k);
                if (weight > 0f && bone < rig.Length && rig[bone] >= 0 && rig[bone] < under.Length) w[under[rig[bone]]] += weight;
            }
            if (w[1] + w[2] + w[3] > 0f) found.Add((i, w[1], w[2], w[3]));
        }
        return found.Count == 0 ? null : new Part(v, found.Select(f => f.V).ToArray(), found.Select(f => f.Jaw).ToArray(),
            found.Select(f => f.Left).ToArray(), found.Select(f => f.Right).ToArray(), null);
    }

    static (int, int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / SkinReach), (int)MathF.Floor(p.Y / SkinReach), (int)MathF.Floor(p.Z / SkinReach));

    static Dictionary<(int, int, int), List<int>> Cells(Vector3[] skin, FaceVertices vertices)
    {
        var cells = new Dictionary<(int, int, int), List<int>>();
        for (int i = 0; i < skin.Length; i++)
        {
            if (vertices.Point[i] < 0) continue;
            if (!cells.TryGetValue(Cell(skin[i]), out var list)) cells[Cell(skin[i])] = list = new();
            list.Add(i);
        }
        return cells;
    }

    /// <summary>Each strand takes the move of the skin nearest to its root (its first vertices: texture coordinate 0 along the strand).</summary>
    static Part Strands(MeshVertices v, Dictionary<(int, int, int), List<int>> cells, Vector3[] skin)
    {
        var vertex = new List<int>();
        var on = new List<int>();
        int root = -1;
        for (int i = 0; i < v.Count; i++)
        {
            var uv = v.Uv(i);
            if (uv == Vector2.Zero)
            {
                var p = v.Position(i);
                var (x, y, z) = Cell(p);
                float best = SkinReach * SkinReach;
                root = -1;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++)
                    if (cells.TryGetValue((x + a, y + b, z + c), out var list))
                        foreach (int s in list)
                            if (Vector3.DistanceSquared(skin[s], p) is var d && d < best) { best = d; root = s; }
            }
            if (root >= 0) { vertex.Add(i); on.Add(root); }
        }
        return vertex.Count == 0 ? null : new Part(v, vertex.ToArray(), null, null, null, on.ToArray());
    }

    /// <param name="pose">Jaw and eyes.</param>
    /// <param name="skinOffset">Move of a vertex of the head.</param>
    public void Apply(FacePose pose, Func<int, Vector3> skinOffset)
    {
        foreach (var p in _parts)
        {
            for (int i = 0; i < p.Vertex.Length; i++)
            {
                int v = p.Vertex[i];
                Vector3 rest = p.Mesh.Position(v), to = rest;
                if (p.Skin != null) { p.Mesh.SetPosition(v, rest + skinOffset(p.Skin[i])); continue; }
                var normal = p.Mesh.Normal(v);
                var turned = normal;
                if (p.Jaw[i] > 0f)
                {
                    to += p.Jaw[i] * (Vector3.Transform(rest, pose.Jaw) - rest);
                    turned += p.Jaw[i] * (Vector3.TransformNormal(normal, pose.Jaw) - normal);
                }
                Turn(p.Left[i], _left, pose.LeftEye);
                Turn(p.Right[i], _right, pose.RightEye);
                p.Mesh.SetPosition(v, to);
                p.Mesh.SetNormal(v, turned.LengthSquared() > 1e-8f ? Vector3.Normalize(turned) : normal);

                void Turn(float weight, Vector3 centre, Quaternion turn)
                {
                    if (weight <= 0f) return;
                    to += weight * (centre + Vector3.Transform(rest - centre, turn) - rest);
                    turned += weight * (Vector3.Transform(normal, turn) - normal);
                }
            }
            p.Mesh.Changed();
        }
    }
}
