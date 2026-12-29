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
    public sealed record Stats(int Meshes, int Skinned, int Static, int DroppedInfluences, List<string> Warnings)
    {
        /// <summary>Strands drawn in the preview (ribbons) and strands of the groom pieces.</summary>
        public int HairStrandsShown { get; init; }
        public int HairStrands { get; init; }
    }

    /// <summary>Most hair ribbon segments drawn (the rest of the strands are skipped evenly), to keep the preview light.</summary>
    public const int MaxHairSegments = 300_000;

    public static (PiecePack Pack, Stats Stats) Build(PedAssemblyResult assembled, Func<ulong, Texture>? textureResolver,
        IReadOnlyDictionary<ulong, RPF9.Rpf9FileEntry>? texturesByHash, IReadOnlyList<HairPiece>? hair = null, SurfaceColours? colours = null)
    {
        var d = assembled.Drawable;
        if (d.Geometries.Count == 0) throw new InvalidDataException("The assembled ped has no geometry.");
        var pictures = colours?.Ped(d, assembled.ShaderParts);
        var piece = Gta6DrawableDecoder.BuildPiece(d, textureResolver, texturesByHash, geometryAlbedo: g => pictures?.GetValueOrDefault(g.Name)!)
            ?? throw new InvalidDataException("The material builder returned no piece.");
        SeeThrough.DrawAfterSky(piece);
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
                        Unbound(mesh);
                        continue;
                    }
                    var why = Skin(mesh, g, boneIndex, skeleton, ref dropped);
                    if (why is null) skinned++;
                    else { stat++; Unbound(mesh); warnings.Add($"{g.Name}: shown in bind pose ({why})"); }
                }
        int shown = 0, total = 0;
        if (hair is { Count: > 0 } && skeleton is not null && d.Skeleton is not null && piece.Lods is { Length: > 0 } lods)
        {
            var hairMeshes = HairMeshes(hair, d, d.Skeleton, skeleton, boneIndex, warnings, out shown, out total);
            if (hairMeshes.Count > 0)
            {
                var hm = new Model(hairMeshes.ToArray()) { Name = "hair" };
                lods[0].Models = (lods[0].Models ?? Array.Empty<Model>()).Append(hm).ToArray();
            }
        }
        piece.UpdateAllModels();
        piece.UpdateBounds();
        var pack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
        piece.SetFilePack(pack);
        return (pack, new Stats(meshes, skinned, stat, dropped, warnings) { HairStrandsShown = shown, HairStrands = total });
    }

    /// <summary>A mesh left in bind pose: an explicit no-rig binding, so a clip player accepts the piece.</summary>
    static void Unbound(Mesh mesh)
    {
        if (mesh.IsSkin) return;
        mesh.BoneIndex = -1;
        mesh.RigMode = MeshRigMode.MeshRig;
        mesh.Rig = null;
    }

    /// <summary>
    /// Strand hair as thin ribbons for the preview: one quad per strand segment (both windings), coloured by the piece's
    /// point colours (display square root) and bound rigidly to the nearest of the groom's bones; fur moves with the skin it grows from.
    /// A preview stand-in for the game's strand renderer, not its look.
    /// </summary>
    static List<Mesh> HairMeshes(IReadOnlyList<HairPiece> pieces, Gta6DecodedDrawable d, Gta6DecodedSkeleton ds, Skeleton skeleton,
        Dictionary<uint, int> boneIndex, List<string> warnings, out int shown, out int total)
    {
        var list = new List<Mesh>();
        shown = 0; total = 0;
        var bindPos = ds.Bones.Select(b => Matrix4x4.Invert(b.BindPoseInv, out var m) ? m.Translation : Vector3.Zero).ToArray();
        var byKey = new Dictionary<uint, int>();
        for (int i = 0; i < ds.Bones.Count; i++) byKey.TryAdd(PedAssembler.BoneKey(ds.Bones[i]), i);
        int head = ds.Bones.FindIndex(b => b.Name.Equals("SKEL_Head", StringComparison.OrdinalIgnoreCase));
        if (head < 0) head = ds.Bones.FindIndex(b => b.Name.Contains("Head", StringComparison.OrdinalIgnoreCase));
        if (head < 0) head = 0;
        long segments = pieces.Sum(p => (long)p.Strands * Math.Max(p.K - 1, 0));
        int stride = (int)Math.Max(1, (segments + MaxHairSegments - 1) / MaxHairSegments);
        var layout = new VertexLayout("PWWIINCTX", "444553524");
        foreach (var p in pieces)
        {
            int k = p.K, n = p.Strands;
            total += n;
            if (k < 2 || n == 0) continue;
            var bones = (p.BoneHashes ?? Array.Empty<uint>()).Select(h => byKey.TryGetValue(h, out var b) ? b : -1).Where(b => b >= 0).Distinct().ToList();
            if (bones.Count == 0) bones.Add(head);
            var centre = bindPos[head];
            var keep = Enumerable.Range(0, n).Where(s => s % stride == 0).ToList();
            // a ushort index buffer: split the piece into meshes of at most 65535 vertices
            int perMesh = Math.Max(1, 65535 / (2 * k));
            for (int start = 0; start < keep.Count; start += perMesh)
            {
                var chunk = keep.Skip(start).Take(perMesh).ToList();
                var used = new List<int>();
                var local = new Dictionary<int, byte>();
                using var ms = new MemoryStream(chunk.Count * k * 2 * layout.Stride);
                using var w = new BinaryWriter(ms);
                var idx = new List<ushort>(chunk.Count * (k - 1) * 12);
                var weights = new float[8];
                var joints = new byte[8];
                int v0 = 0;
                foreach (int s in chunk)
                {
                    var root = p.Points[s * k];
                    int bone = bones.Count == 1 ? bones[0] : bones.OrderBy(b => Vector3.DistanceSquared(bindPos[b], root)).First();
                    byte Local(int b)
                    {
                        if (!local.TryGetValue(b, out var l)) { l = (byte)used.Count; local[b] = l; used.Add(b); }
                        return l;
                    }
                    Array.Clear(weights);
                    Array.Clear(joints);
                    if (p.Skin is not { } skin || !SkinOf(d.Geometries[skin[s].Geometry], skin[s].Vertex, boneIndex, weights, joints, Local)) { weights[0] = 1f; joints[0] = Local(bone); }
                    for (int j = 0; j < k; j++)
                    {
                        var pt = p.Points[s * k + j];
                        var tan = p.Points[s * k + Math.Min(j + 1, k - 1)] - p.Points[s * k + Math.Max(j - 1, 0)];
                        if (tan.LengthSquared() < 1e-12f) tan = Vector3.UnitZ;
                        tan = Vector3.Normalize(tan);
                        var outward = p.Normals is { } facing ? facing[s] : pt - centre;
                        if (outward.LengthSquared() < 1e-12f) outward = Vector3.UnitY;
                        var side = Vector3.Cross(tan, outward);
                        if (side.LengthSquared() < 1e-12f) side = Vector3.Cross(tan, Vector3.UnitX);
                        side = Vector3.Normalize(side);
                        var nrm = Vector3.Normalize(Vector3.Cross(side, tan));
                        if (Vector3.Dot(nrm, outward) < 0) nrm = -nrm;
                        if (p.Normals is not null) nrm = outward; // lit as the skin under it: a lone ribbon would be lit from its own side
                        float t = j / (float)(k - 1);
                        float width = p.Width is { } wd && wd.Count == n * k ? wd[s * k + j] : 0.0001f;
                        float half = (p.Broad > 0f ? MathF.Max(width, p.Broad) : HalfWidth(p.Slot, width)) * (1f - 0.6f * t);
                        var c = p.PointColours is { } pc && pc.Length == n * k ? pc[s * k + j] : p.Colour;
                        uint col = Pack(c);
                        for (int e = 0; e < 2; e++)
                        {
                            var pos = new Vector4(pt + side * (e == 0 ? -half : half), 1f);
                            w.Write(pos.X); w.Write(pos.Y); w.Write(pos.Z); w.Write(pos.W);
                            foreach (float x in weights) w.Write(x);
                            w.Write(joints);
                            w.Write(nrm.X); w.Write(nrm.Y); w.Write(nrm.Z);
                            w.Write(col);
                            w.Write((float)e); w.Write(t);
                            w.Write(tan.X); w.Write(tan.Y); w.Write(tan.Z); w.Write(1f);
                        }
                    }
                    for (int j = 0; j + 1 < k; j++)
                    {
                        ushort a = (ushort)(v0 + 2 * j), b = (ushort)(a + 1), c2 = (ushort)(a + 2), d2 = (ushort)(a + 3);
                        idx.AddRange(new[] { a, c2, b, b, c2, d2, a, b, c2, b, d2, c2 });
                    }
                    v0 += 2 * k;
                    shown++;
                }
                var mesh = new Mesh
                {
                    Name = $"{p.Name}/hair{start / perMesh:00}", Topology = MeshTopology.TriangleList, VertexLayout = layout,
                    VertexStride = layout.Stride, VertexCount = v0, VertexData = ms.ToArray(), Indices = idx.ToArray(),
                    IsSkin = true, BoneIndex = -1, RigMode = MeshRigMode.MeshRig, Rig = new SkeletonRig(skeleton, true, used.ToArray()),
                };
                mesh.SetDefaultShader();
                mesh.UpdateVertexLayoutDependencies();
                mesh.UpdateBounds();
                list.Add(mesh);
            }
        }
        if (stride > 1) warnings.Add($"hair preview: every {stride}th strand drawn ({shown} of {total}); the export has them all");
        return list;
    }

    /// <summary>The bones that carry a vertex of the skin; false when none is in the skeleton.</summary>
    static bool SkinOf(Gta6DecodedGeometry g, int vertex, Dictionary<uint, int> boneIndex, float[] weights, byte[] joints, Func<int, byte> local)
    {
        if (g.Joints0 is null || g.Weights0 is null || g.BonePalette is null) return false;
        float sum = 0f;
        for (int q = 0; q < 8; q++)
        {
            var (j, w) = q < 4 ? (g.Joints0, g.Weights0) : (g.Joints1, g.Weights1);
            int at = vertex * 4 + q % 4;
            if (j is null || w is null || at >= j.Length || at >= w.Length || w[at] == 0) continue;
            if (j[at] >= g.BonePalette.Length || !boneIndex.TryGetValue(g.BonePalette[j[at]], out int bone)) continue;
            joints[q] = local(bone);
            sum += weights[q] = w[at];
        }
        if (sum <= 0f) return false;
        for (int q = 0; q < 8; q++) weights[q] /= sum;
        return true;
    }

    /// <summary>
    /// Half the drawn width (m) of a strand. Head hair is drawn wide, so the ribbons kept cover the scalp; body hair, beard,
    /// brows and lashes lie on bare skin and stay near their own width. Fur has a width of its own (<see cref="HairPiece.Broad"/>).
    /// </summary>
    public static float HalfWidth(string? slot, float width) =>
        slot == "hair" ? MathF.Max(width * 4f, 0.0006f) : MathF.Max(width * 0.75f, 0.00015f);

    /// <summary>Linear RGBA to the packed vertex colour (R in the low byte), shown with the display square root.</summary>
    static uint Pack(Vector4 linear)
    {
        static uint B(float x) => (uint)Math.Clamp(MathF.Sqrt(Math.Clamp(x, 0f, 1f)) * 255f + 0.5f, 0f, 255f);
        return B(linear.X) | B(linear.Y) << 8 | B(linear.Z) << 16 | 0xFF000000u;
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
            // dropped weight goes to the largest remaining influence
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
        if (two) Integration.Anim.NativeSkinPreview.UseEightInfluences(mesh);
        mesh.UpdateVertexLayoutDependencies();
        mesh.UpdateBounds();
        return null;
    }
}
