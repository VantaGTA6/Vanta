using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>
/// Makes a preview piece built from a native drawable follow its skeleton. A mesh whose vertices all sit on one bone
/// with full weight (a rigid part: blend indices of one bone, or a joint-less geometry bound by its model's one-bone
/// mask) keeps its vertex layout and is drawn with that bone's skin matrix, through a palette of one bone. A mesh weighted to several
/// bones is rewritten to a weighted declaration, eight float weights + eight byte indices into a per-mesh palette:
/// PWWIINCTX (stride 96) or PWWIINCCCTTTX (stride 120), whichever skinned technique the default shader picks for the
/// mesh (the "Ex" one when it has more than five textures and no Vanta preview-shader marker). Sources are PNCTX and
/// the layered PNCCCTTTX; colours and UV sets are copied element by element (missing ones white / zero, extra ones
/// dropped), so a layered preview material falls back to the default one while the mesh is animated. Every other mesh
/// is explicitly unbound (static). Joint -> bone mapping is the GLB exporter's
/// (<see cref="Gta6GltfConverter.JointMap"/>). Nothing is guessed: a mesh whose vertices do not match the decoded
/// geometry stays static.
/// </summary>
public static class NativeSkinPreview
{
    public sealed record Result(int SkinnedMeshes, int StaticMeshes, IReadOnlyList<string> Notes)
    {
        /// <summary>Meshes drawn on a single bone (counted in <see cref="SkinnedMeshes"/> too).</summary>
        public int RigidMeshes { get; init; }
    }

    /// <summary>Source layouts that can be weighted: semantics -> (stride, colour sets, UV sets). P float4, N float3, C u32, T float2, X float4.</summary>
    static readonly Dictionary<string, (int Stride, int Colours, int Uvs)> Sources = new()
    {
        ["PNCTX"] = (56, 1, 1),
        ["PNCCCTTTX"] = (80, 3, 3),
    };
    const float MaxBuilderOffset = 0.0065f;
    static readonly VertexLayout Weighted = new("PWWIINCTX", "444553524");
    static readonly VertexLayout WeightedEx = new("PWWIINCCCTTTX", "4445535552224");

    /// <summary>True when <paramref name="semantics"/> is a layout this class can weight.</summary>
    public static bool SupportsLayout(string semantics) => semantics != null && Sources.ContainsKey(semantics);

    /// <summary>Whether the default shader draws the skinned mesh with its "Ex" technique (DefaultShader.GetTechnique).</summary>
    static bool UsesExTechnique(Mesh mesh)
    {
        uint? marker = mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1"));
        bool custom = marker == Vanta.Core.Shaders.VantaTwoLayerShader.Marker || marker == Vanta.Core.Shaders.VantaFourLayerShader.Marker
            || marker == Vanta.Core.Shaders.VantaStandardDirtShader.Marker;
        return (mesh.Textures?.Length ?? 0) > 5 && !custom;
    }

    /// <summary>
    /// Tell the shaders that all eight influences of a PWWII mesh count (MeshSkinMode 2). Their default adds up only the
    /// first four, and a vertex with more loses the rest of its weight: it is pulled towards the model's origin, even at rest.
    /// </summary>
    public static void UseEightInfluences(Mesh mesh)
    {
        if (mesh.Shader is null) mesh.SetDefaultShader();
        mesh.ShaderInputs ??= mesh.Shader!.CreateShaderInputs();
        mesh.ShaderInputs.SetUInt32(MeshSkinMode, 2u);
    }

    /// <summary>Name hash of the shader variable, as the core shaders spell it.</summary>
    public const uint MeshSkinMode = 3563889113u;

    public static Result Apply(Gta6DecodedDrawable drawable, Piece piece)
    {
        ArgumentNullException.ThrowIfNull(drawable);
        var bones = piece?.Skeleton?.Bones ?? throw new ArgumentException("The preview piece has no skeleton.");
        int nJoints = bones.Length;
        var byName = new Dictionary<uint, int>();
        for (int i = 0; i < nJoints; i++) byName.TryAdd(NameHash.Joaat((bones[i].Name ?? "").ToLowerInvariant()), i);
        var notes = new List<string>();
        int skinned = 0, still = 0, rigid = 0;
        foreach (var mesh in piece.AllModels.SelectMany(m => m.Meshes ?? Array.Empty<Mesh>()))
        {
            if (mesh == null) continue;
            var g = mesh.Index >= 0 && mesh.Index < drawable.Geometries.Count ? drawable.Geometries[mesh.Index] : null;
            string why = TrySkin(mesh, g, piece.Skeleton, nJoints, byName, notes, out bool onOneBone);
            if (why == null) { skinned++; if (onOneBone) rigid++; continue; }
            mesh.IsSkin = false;
            mesh.BoneIndex = -1;
            mesh.RigMode = MeshRigMode.MeshRig;
            mesh.Rig = null;
            still++;
            if (why.Length > 0 && notes.Count < 32) notes.Add($"{mesh.Name}: {why}");
        }
        piece.UpdateAllModels();
        piece.UpdateBounds();
        return new Result(skinned, still, notes) { RigidMeshes = rigid };
    }

    /// <summary>null when the mesh was rewritten as skinned; otherwise why it stays static ("" = it has no weights).</summary>
    static string TrySkin(Mesh mesh, Gta6DecodedGeometry g, Skeleton skeleton, int nJoints, Dictionary<uint, int> byName, List<string> warnings, out bool onOneBone)
    {
        onOneBone = false;
        if (g == null || g.Name != mesh.Name) return "no matching decoded geometry";
        int vc = g.Positions.Length;
        if (g.Joints0 == null || g.Joints0.Length != vc * 4) return "";
        if (mesh.IsSkin) return "already skinned";
        var src = mesh.VertexData;
        string semantics = mesh.VertexLayout.SemanticsString;
        if (!Sources.TryGetValue(semantics, out var layout) || mesh.VertexStride != layout.Stride || src == null || src.Length != vc * layout.Stride)
            return $"vertex layout {semantics}/{mesh.VertexStride} cannot be weighted";
        int stride = layout.Stride;
        for (int v = 0; v < vc; v++)
        {
            // the mesh builder pushes decal vertices 6 mm along their normal; allow that, nothing more
            var d = new System.Numerics.Vector3(BitConverter.ToSingle(src, v * stride), BitConverter.ToSingle(src, v * stride + 4),
                BitConverter.ToSingle(src, v * stride + 8)) - g.Positions[v];
            if (d.LengthSquared() > MaxBuilderOffset * MaxBuilderOffset)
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
                    if (palette.Count >= 255) return "more than 255 bones in one mesh"; // the shader reads index 255 as cloth
                    slot[b] = (byte)palette.Count;
                    palette.Add(b);
                }
            }
        }
        if (palette.Count == 1 && unweighted == 0)
        {
            // Rigid part: every vertex on one bone with full weight. The vertices are in model space, so the mesh takes the
            // bone's skin matrix (its plain matrix would add the bone's position twice). The palette of one also keeps
            // bones past the shader's 256 within reach.
            mesh.IsSkin = false;
            mesh.BoneIndex = 0;
            mesh.RigMode = MeshRigMode.MeshRig;
            mesh.Rig = new SkeletonRig(skeleton, true, new[] { palette[0] });
            onOneBone = true;
            return null;
        }
        bool ex = UsesExTechnique(mesh);
        var weighted = ex ? WeightedEx : Weighted;
        int outColours = ex ? 3 : 1, outUvs = ex ? 3 : 1;
        int nOff = 16, cOff = 28, tOff = 28 + 4 * layout.Colours, xOff = tOff + 8 * layout.Uvs;
        using var ms = new MemoryStream(vc * weighted.Stride);
        using var w8 = new BinaryWriter(ms);
        for (int v = 0; v < vc; v++)
        {
            int o = v * stride;
            w8.Write(src, o, 16);
            for (int k = 0; k < 8; k++) w8.Write(weights[v * 8 + k]);
            for (int k = 0; k < 8; k++) w8.Write(weights[v * 8 + k] > 0 ? slot[bones[v * 8 + k]] : (byte)0);
            w8.Write(src, o + nOff, 12);
            for (int c = 0; c < outColours; c++)
                if (c < layout.Colours) w8.Write(src, o + cOff + 4 * c, 4); else w8.Write(0xFFFFFFFFu);
            for (int t = 0; t < outUvs; t++)
                if (t < layout.Uvs) w8.Write(src, o + tOff + 8 * t, 8); else w8.Write(0UL);
            w8.Write(src, o + xOff, 16);
        }
        var data = ms.ToArray();
        if (data.Length != vc * weighted.Stride) return "weighted vertex size mismatch";
        mesh.VertexLayout = weighted;
        mesh.VertexStride = weighted.Stride;
        mesh.VertexData = data;
        mesh.IsSkin = true;
        mesh.BoneIndex = -1;
        mesh.RigMode = MeshRigMode.MeshRig;
        mesh.Rig = new SkeletonRig(skeleton, true, palette.ToArray());
        if (two) UseEightInfluences(mesh);
        mesh.UpdateVertexLayoutDependencies();
        mesh.UpdateBounds();
        if (unweighted > 0 && warnings.Count < 32) warnings.Add($"{mesh.Name}: {unweighted} vertices without a known bone follow bone 0");
        return null;
    }
}
