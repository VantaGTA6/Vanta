using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6;

/// <summary>
/// Viewer side of the native ped: the assembled drawable (<see cref="PedAssembler"/>) built by the normal material path
/// (<see cref="Gta6DrawableDecoder.BuildPiece"/>) and then skinned to the union skeleton, so an animator can pose it.
/// The vertex conversion PNCTX -&gt; PWWIINCTX (8 float weights, 8 byte joints) is the one the local ped preview proved.
/// </summary>
public static class NativePedPreview
{
    public sealed record Stats(int Meshes, int Skinned, int Static, int DroppedInfluences, List<string> Warnings);

    public static (PiecePack Pack, Stats Stats) Build(PedAssemblyResult assembled, Func<ulong, Texture>? textureResolver,
        IReadOnlyDictionary<ulong, RPF9.Rpf9FileEntry>? texturesByHash)
    {
        var d = assembled.Drawable;
        if (d.Geometries.Count == 0) throw new InvalidDataException("The assembled ped has no geometry.");
        var piece = Gta6DrawableDecoder.BuildPiece(d, textureResolver, texturesByHash)
            ?? throw new InvalidDataException("The material builder returned no piece.");
        var warnings = new List<string>();
        int skinned = 0, stat = 0, dropped = 0, meshes = 0;
        var skeleton = piece.Skeleton;
        var boneIndex = new Dictionary<uint, int>();
        if (d.Skeleton is { } ds)
            for (int i = 0; i < ds.Bones.Count; i++) boneIndex.TryAdd(PedAssembler.BoneKey(ds.Bones[i]), i);
        var byName = d.Geometries.GroupBy(g => g.Name).ToDictionary(g => g.Key, g => g.First());
        foreach (var lod in piece.Lods ?? Array.Empty<PieceLod>())
            foreach (var model in lod.Models ?? Array.Empty<Model>())
                foreach (var mesh in model.Meshes ?? Array.Empty<Mesh>())
                {
                    meshes++;
                    if (skeleton is null || !byName.TryGetValue(mesh.Name ?? "", out var g) || g.Joints0 is null || g.BonePalette is null)
                    {
                        stat++;
                        continue;
                    }
                    var why = Skin(mesh, g, boneIndex, skeleton, ref dropped);
                    if (why is null) skinned++;
                    else { stat++; warnings.Add($"{g.Name}: shown in bind pose ({why})"); }
                }
        piece.UpdateAllModels();
        piece.UpdateBounds();
        var pack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
        piece.SetFilePack(pack);
        return (pack, new Stats(meshes, skinned, stat, dropped, warnings));
    }

    /// <summary>Make <paramref name="mesh"/> skinned; null on success, else why it stays static.</summary>
    static string? Skin(Mesh mesh, Gta6DecodedGeometry g, Dictionary<uint, int> boneIndex, Skeleton skeleton, ref int dropped)
    {
        int n = g.Positions.Length, stride = mesh.VertexStride;
        var src = mesh.VertexData;
        if (mesh.VertexLayout.SemanticsString != "PNCTX" || stride != 56 || mesh.VertexCount != n || src is null || src.Length != n * stride)
            return $"vertex layout {mesh.VertexLayout.SemanticsString}/{stride} is not the supported PNCTX/56";
        if (g.Joints0!.Length != n * 4 || g.Weights0?.Length != n * 4) return "incomplete vertex influences";
        bool two = g.Joints1?.Length == n * 4 && g.Weights1?.Length == n * 4;
        // mesh palette: the distinct skeleton bones this geometry uses, in palette order
        var map = g.BonePalette!.Select(h => boneIndex.TryGetValue(h, out var b) ? b : -1).ToArray();
        if (map.All(i => i < 0)) return "no palette bone is in the skeleton";
        var used = new List<int>();
        var local = new Dictionary<int, byte>();
        byte Local(int bone)
        {
            if (!local.TryGetValue(bone, out var l)) { l = (byte)used.Count; local[bone] = l; used.Add(bone); }
            return l;
        }
        var layout = new VertexLayout("PWWIINCTX", "444553524");
        using var ms = new MemoryStream(n * layout.Stride);
        using var w = new BinaryWriter(ms);
        Span<int> bones = stackalloc int[8];
        Span<int> weights = stackalloc int[8];
        for (int v = 0; v < n; v++)
        {
            for (int k = 0; k < 8; k++)
            {
                bool second = k >= 4;
                if (second && !two) { bones[k] = -1; weights[k] = 0; continue; }
                int j = second ? g.Joints1![v * 4 + k - 4] : g.Joints0[v * 4 + k];
                int wt = second ? g.Weights1![v * 4 + k - 4] : g.Weights0![v * 4 + k];
                int b = j < map.Length ? map[j] : -1;
                if (wt > 0 && b < 0) { dropped++; bones[k] = -1; weights[k] = 0; }
                else { bones[k] = b; weights[k] = b < 0 ? 0 : wt; }
            }
            int sum = 0, top = -1;
            for (int k = 0; k < 8; k++) { sum += weights[k]; if (weights[k] > 0 && (top < 0 || weights[k] > weights[top])) top = k; }
            if (top < 0) { bones[0] = used.Count > 0 ? used[0] : map.First(i => i >= 0); weights[0] = 255; top = 0; sum = 255; }
            // dropped weight goes to the largest remaining influence (as SixNG's writer does)
            weights[top] += 255 - sum;
            w.Write(src, v * stride, 16);
            for (int k = 0; k < 8; k++) w.Write(weights[k] / 255f);
            for (int k = 0; k < 8; k++) w.Write(weights[k] > 0 ? Local(bones[k]) : (byte)0);
            w.Write(src, v * stride + 16, stride - 16);
        }
        if (used.Count > 255) return "more than 255 bones in one mesh";
        mesh.VertexLayout = layout;
        mesh.VertexStride = layout.Stride;
        mesh.VertexData = ms.ToArray();
        mesh.IsSkin = true;
        mesh.BoneIndex = -1;
        mesh.RigMode = MeshRigMode.MeshRig;
        mesh.Rig = new SkeletonRig(skeleton, true, used.ToArray());
        mesh.UpdateVertexLayoutDependencies();
        mesh.UpdateBounds();
        return null;
    }
}
