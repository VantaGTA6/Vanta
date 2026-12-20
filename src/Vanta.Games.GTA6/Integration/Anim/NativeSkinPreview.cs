using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>
/// Makes a preview piece built from a native drawable follow its skeleton: meshes whose geometry carries skin weights
/// are rewritten to the weighted vertex declaration already proven by the local ped preview (PWWIINCTX, stride 96,
/// eight float weights + eight byte indices into a per-mesh palette); every other mesh is explicitly unbound (static).
/// Joint -> bone mapping is the GLB exporter's (<see cref="Gta6GltfConverter.JointMap"/>). Nothing is guessed:
/// a mesh whose vertices do not match the decoded geometry, or whose layout is not the plain PNCTX one, stays static.
/// </summary>
public static class NativeSkinPreview
{
    public sealed record Result(int SkinnedMeshes, int StaticMeshes, IReadOnlyList<string> Notes);

    const int PlainStride = 56;
    static readonly VertexLayout Weighted = new("PWWIINCTX", "444553524");

    public static Result Apply(Gta6DecodedDrawable drawable, Piece piece)
    {
        ArgumentNullException.ThrowIfNull(drawable);
        var bones = piece?.Skeleton?.Bones ?? throw new ArgumentException("The preview piece has no skeleton.");
        int nJoints = bones.Length;
        var byName = new Dictionary<uint, int>();
        for (int i = 0; i < nJoints; i++) byName.TryAdd(NameHash.Joaat((bones[i].Name ?? "").ToLowerInvariant()), i);
        var notes = new List<string>();
        int skinned = 0, still = 0;
        foreach (var mesh in piece.AllModels.SelectMany(m => m.Meshes ?? Array.Empty<Mesh>()))
        {
            if (mesh == null) continue;
            var g = mesh.Index >= 0 && mesh.Index < drawable.Geometries.Count ? drawable.Geometries[mesh.Index] : null;
            string why = TrySkin(mesh, g, piece.Skeleton, nJoints, byName, notes);
            if (why == null) { skinned++; continue; }
            mesh.IsSkin = false;
            mesh.BoneIndex = -1;
            mesh.RigMode = MeshRigMode.MeshRig;
            mesh.Rig = null;
            still++;
            if (why.Length > 0 && notes.Count < 32) notes.Add($"{mesh.Name}: {why}");
        }
        piece.UpdateAllModels();
        piece.UpdateBounds();
        return new Result(skinned, still, notes);
    }

    /// <summary>null when the mesh was rewritten as skinned; otherwise why it stays static ("" = it has no weights).</summary>
    static string TrySkin(Mesh mesh, Gta6DecodedGeometry g, Skeleton skeleton, int nJoints, Dictionary<uint, int> byName, List<string> warnings)
    {
        if (g == null || g.Name != mesh.Name) return "no matching decoded geometry";
        int vc = g.Positions.Length;
        if (g.Joints0 == null || g.Joints0.Length != vc * 4) return "";
        if (mesh.IsSkin) return "already skinned";
        var src = mesh.VertexData;
        if (mesh.VertexLayout.SemanticsString != "PNCTX" || mesh.VertexStride != PlainStride || src == null || src.Length != vc * PlainStride)
            return $"vertex layout {mesh.VertexLayout.SemanticsString}/{mesh.VertexStride} is not the proven plain layout";
        for (int v = 0; v < vc; v++)
        {
            var p = g.Positions[v];
            if (MathF.Abs(BitConverter.ToSingle(src, v * PlainStride) - p.X) > 1e-5f ||
                MathF.Abs(BitConverter.ToSingle(src, v * PlainStride + 4) - p.Y) > 1e-5f ||
                MathF.Abs(BitConverter.ToSingle(src, v * PlainStride + 8) - p.Z) > 1e-5f)
                return "vertex order differs from the decoded geometry";
        }
        var map = Gta6GltfConverter.JointMap(g, nJoints, byName, warnings);
        bool two = g.Joints1 != null && g.Weights1 != null && g.Joints1.Length == vc * 4 && g.Weights1.Length == vc * 4;
        bool hasW0 = g.Weights0 != null && g.Weights0.Length == vc * 4;
        var palette = new List<int>();
        var slot = new Dictionary<int, byte>();
        var bones = new int[vc * 8];
        var weights = new float[vc * 8];
        int unweighted = 0;
        for (int v = 0; v < vc; v++)
        {
            float sum = 0;
            for (int k = 0; k < 8; k++)
            {
                if (k >= 4 && !two) break;
                int j = k < 4 ? g.Joints0[v * 4 + k] : g.Joints1[v * 4 + k - 4];
                float w = k < 4 ? (hasW0 ? g.Weights0[v * 4 + k] / 255f : (k == 0 ? 1f : 0f)) : g.Weights1[v * 4 + k - 4] / 255f;
                if (map != null) j = j < map.Length ? map[j] : -1;
                if (j < 0 || j >= nJoints || w <= 0) continue;
                bones[v * 8 + k] = j;
                weights[v * 8 + k] = w;
                sum += w;
            }
            if (sum <= 0) { unweighted++; bones[v * 8] = 0; weights[v * 8] = 1; sum = 1; }
            for (int k = 0; k < 8; k++)
            {
                weights[v * 8 + k] /= sum;
                if (weights[v * 8 + k] <= 0) continue;
                int b = bones[v * 8 + k];
                if (!slot.ContainsKey(b))
                {
                    if (palette.Count >= 256) return "more than 256 bones in one mesh";
                    slot[b] = (byte)palette.Count;
                    palette.Add(b);
                }
            }
        }
        using var ms = new MemoryStream(vc * Weighted.Stride);
        using var w8 = new BinaryWriter(ms);
        for (int v = 0; v < vc; v++)
        {
            w8.Write(src, v * PlainStride, 16);
            for (int k = 0; k < 8; k++) w8.Write(weights[v * 8 + k]);
            for (int k = 0; k < 8; k++) w8.Write(weights[v * 8 + k] > 0 ? slot[bones[v * 8 + k]] : (byte)0);
            w8.Write(src, v * PlainStride + 16, PlainStride - 16);
        }
        var data = ms.ToArray();
        if (data.Length != vc * Weighted.Stride) return "weighted vertex size mismatch";
        mesh.VertexLayout = Weighted;
        mesh.VertexStride = Weighted.Stride;
        mesh.VertexData = data;
        mesh.IsSkin = true;
        mesh.BoneIndex = -1;
        mesh.RigMode = MeshRigMode.MeshRig;
        mesh.Rig = new SkeletonRig(skeleton, true, palette.ToArray());
        mesh.UpdateVertexLayoutDependencies();
        mesh.UpdateBounds();
        if (unweighted > 0 && warnings.Count < 32) warnings.Add($"{mesh.Name}: {unweighted} vertices without a known bone follow bone 0");
        return null;
    }
}
