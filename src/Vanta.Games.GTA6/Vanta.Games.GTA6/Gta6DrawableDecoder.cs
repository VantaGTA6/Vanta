using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;

namespace Vanta.Games.GTA6;

public sealed class Gta6DecodedGeometry
{
    public string Name { get; init; } = "";
    public int LodIndex { get; set; }
    // Preserve original model grouping and the byte at rmcModel +0x34.
    // Other decoder layouts leave this unknown; do not infer pass roles.
    public int NativeModelIndex { get; set; } = -1;
    public byte? NativeModelMask { get; set; }
    public int NativeModelGeometryCount { get; set; }
    public int GeomIndex { get; init; }
    public int ShaderIndex { get; init; }
    public byte RenderBucket { get; init; } = 1;
    public uint MinorAxis { get; init; }
    public Vector3[] Positions { get; init; } = Array.Empty<Vector3>();
    public Vector3[] Normals { get; init; } = Array.Empty<Vector3>();
    public Vector4[] Tangents { get; init; }
    public bool NormalsFromGame { get; init; }
    public Vector2[] Uv0 { get; init; }
    public uint[] Colors0 { get; init; }
    public uint[] Colors1 { get; init; }
    /// <summary>Hide regions per vertex (stream 13, RGBA8; byte 0 = cross-layer region, byte 1 = own/self region), peds only.</summary>
    public uint[] Regions { get; init; }
    public Vector2[] Uv1 { get; init; }
    /// <summary>Third and fourth UV sets (streams 14 and 15), when the model has them (vehicle sticker layouts use them).</summary>
    public Vector2[] Uv2 { get; init; }
    public Vector2[] Uv3 { get; init; }
    public ushort[] Indices { get; init; } = Array.Empty<ushort>();
    public bool HasSkinning { get; init; }
    public uint[] BonePalette { get; set; }
    public ushort[] Joints0 { get; set; }   // 4 per vertex
    public byte[] Weights0 { get; set; }    // 4 per vertex
    public ushort[] Joints1 { get; init; }   // influences 5-8, 4 per vertex (peds)
    public byte[] Weights1 { get; init; }
    /// <summary>
    /// Bones the geometry's model record uses, as a bit mask over the drawable's own skeleton (bit i = bone i), or null.
    /// Read only when the model's bone count (+0x14) equals the skeleton's: then +0x28 is this mask and blend indices
    /// are skeleton bone indices (props, vehicles); otherwise +0x28 is a bone-id palette.
    /// </summary>
    public uint[] ModelBoneMask { get; set; }
    /// <summary>The bone a joint-less geometry was bound to from its model's one-bone mask (-1 = not bound that way).</summary>
    public int RigidMaskBone { get; set; } = -1;
    internal Integration.Physics.CurtainBinding[] CurtainBindings { get; init; }
}

public sealed class Gta6DecodedDrawable
{
    public string Name { get; init; } = "";
    public string LayoutKind { get; init; } = "";
    public List<Gta6DecodedGeometry> Geometries { get; } = new List<Gta6DecodedGeometry>();
    public Dictionary<int, Dictionary<int, ulong>> ShaderSamplers { get; } = new Dictionary<int, Dictionary<int, ulong>>();
    public Dictionary<int, uint> ShaderEffects { get; } = new Dictionary<int, uint>();
    /// <summary>Registro real de shader (hash do effect + hashes de parametro) por indice de shader; ShaderEffects guarda so o cabecalho da tabela de parametros.</summary>
    public Dictionary<int, Vanta.Games.GTA6.Integration.Materials.ShaderRecord> ShaderRecords { get; } = new();
    public Dictionary<int, TwoLayerBlendParameters> TwoLayerParameters { get; } = new();
    public Dictionary<int, StandardDirtParameters> StandardDirtConstants { get; } = new();
    public HashSet<int> StandardPrimaryPbrControls { get; } = new();
    public Dictionary<int, FourLayerUvParameters> FourLayerUv { get; } = new();
    public Dictionary<int, FourLayerHeightBlend> FourLayerHeight { get; } = new();
    public Dictionary<int, FourLayerTintParameters> FourLayerTint { get; } = new();
    public float[] LodDists { get; init; } = new[] { 9998f, 9998f, 9998f, 9998f };
    public Gta6DecodedSkeleton Skeleton { get; set; }
    /// <summary>
    /// Textures embedded in the resource, by the 64-bit hash shader slots use. Only one-row RGBA8 textures
    /// (the per-model tint palettes) are decoded; see <see cref="Gta6DrawableDecoder.ReadEmbeddedTextures"/>.
    /// </summary>
    public Dictionary<ulong, Gta6EmbeddedTexture> EmbeddedTextures { get; set; } = new();
}

/// <summary>An embedded texture decoded to straight RGBA8 (mip 0).</summary>
public sealed record Gta6EmbeddedTexture(ulong Hash, int Width, int Height, byte[] Rgba);

public static class Gta6DrawableDecoder
{
    private const ulong VirtBase = 0x50000000UL;
    private const ulong PhysBase = 0x60000000UL;
    private static readonly ConditionalWeakTable<Gta6EmbeddedTexture, Texture> IndexedTintTextures = new();
    private static readonly ConditionalWeakTable<Gta6EmbeddedTexture, Texture> GroundDecalTintTextures = new();
    private static readonly ConditionalWeakTable<Gta6EmbeddedTexture, Texture> CompactDecalTintTextures = new();
    // A/B only: two authored DXGI29 controls verified by StaticPropPbrVariantAuditTests.
    // Does not alter the indexed palette bytes or the normal preview/default path.
    private static readonly ConditionalWeakTable<Texture, Texture> DiagnosticSrgbPalettes = new();
    private static readonly bool DiagnosticPaletteSrgb =
        Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_PALETTE_SRGB") == "1"
        && Array.Exists(Environment.GetCommandLineArgs(), a => a == "--material-diagnostics");

    internal const string GroundDecalTintModelId = "levels.rpf@f01484010";
    private const int GroundDecalTintRows = 4;

    internal static float GroundDecalTintCoordinate(uint row) =>
        (Math.Min(row, GroundDecalTintRows - 1u) + .5f) / GroundDecalTintRows;
    private static readonly Texture BatchSlodWhite = Texture.Create("Untextured batch albedo", 1, 1,
        TextureFormat.A8R8G8B8, [255, 255, 255, 255], genmips: false, TextureSamplerPreset.PointClamp);

    private const int TintRowSize = 16;

    /// <summary>The three colours every stand-in row starts with; pure blue and green follow them.</summary>
    private static bool IsPlaceholderRow(byte[] rgba, int first)
    {
        ReadOnlySpan<int> start = [0x663f57, 0x7e7700, 0x6d5549, 0x0000ff, 0x00ff00];
        if (rgba.Length < (first + start.Length) * 4) return false;
        for (int i = 0; i < start.Length; i++)
        {
            int at = (first + i) * 4;
            if ((rgba[at] << 16 | rgba[at + 1] << 8 | rgba[at + 2]) != start[i]) return false;
        }
        return true;
    }

    /// <summary>
    /// A room made to be repainted keeps marker colours (pure blue, green, magenta...) in its own palette, which the
    /// game replaces. With four different ones or more, they are read as white: the material keeps its own colour.
    /// </summary>
    internal static Gta6EmbeddedTexture WithoutMarkerColours(Gta6EmbeddedTexture palette)
    {
        if (palette is not { Height: 1, Width: > 0 and <= 256 } || palette.Rgba?.Length != palette.Width * 4) return palette;
        static bool IsMarker(byte r, byte g, byte b) =>
            (r is 0 or >= 254) && (g is 0 or >= 254) && (b is 0 or >= 254) && (r | g | b) != 0 && (r & g & b) == 0;
        var pure = new HashSet<int>();
        for (int i = 0; i < palette.Rgba.Length; i += 4)
            if (IsMarker(palette.Rgba[i], palette.Rgba[i + 1], palette.Rgba[i + 2]))
                pure.Add((palette.Rgba[i] >> 7) | (palette.Rgba[i + 1] >> 7 << 1) | (palette.Rgba[i + 2] >> 7 << 2));
        if (pure.Count < 4) return palette;
        var rgba = (byte[])palette.Rgba.Clone();
        if (IsPlaceholderRow(rgba, 0))
        {
            // The shop picks one of the rows of 16 while the game runs; the first is a stand-in nobody sees. Show the first real one.
            if (palette.Width >= 2 * TintRowSize && !IsPlaceholderRow(rgba, TintRowSize))
            {
                Array.Copy(rgba, TintRowSize * 4, rgba, 0, TintRowSize * 4);
                return palette with { Rgba = rgba };
            }
            Array.Fill(rgba, (byte)255, 0, 3 * 4);
        }
        for (int i = 0; i < rgba.Length; i += 4)
            if (IsMarker(rgba[i], rgba[i + 1], rgba[i + 2]) || (rgba[i], rgba[i + 1], rgba[i + 2]) is (255, 128, 0))
                rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
        return palette with { Rgba = rgba };
    }

    private static Texture GetIndexedTintTexture(Gta6EmbeddedTexture palette) =>
        IndexedTintTextures.GetValue(palette, static src => CreateIndexedTintTexture(src, 1));

    private static Texture CreateIndexedTintTexture(Gta6EmbeddedTexture src, ushort rows)
    {
        // The shader samples a point-clamped row with the vertex index normalized by 255.
        var bgra = new byte[256 * rows * 4];
        for (int i = 0; i < Math.Min(src.Rgba.Length, bgra.Length); i += 4)
        {
            bgra[i] = src.Rgba[i + 2];
            bgra[i + 1] = src.Rgba[i + 1];
            bgra[i + 2] = src.Rgba[i];
            bgra[i + 3] = src.Rgba[i + 3];
        }
        return Texture.Create($"tintpalettetex_{src.Hash:X16}", 256, rows, TextureFormat.A8R8G8B8,
            bgra, genmips: false, TextureSamplerPreset.PointClamp);
    }

    private static bool IsVerifiedPropTint(string name, string effect, ulong paletteHash) =>
        (name, effect, paletteHash) switch
        {
            ("prop_am_roadcone_01a", "prop_batch_dirt" or "prop_batch_retroreflection_dirt", 0xE5E07D1D154DC1ADUL) => true,
            ("prop_am_roadcone_02a", "prop_batch_dirt" or "prop_batch_retroreflection_dirt", 0xE212772FF45998E2UL) => true,
            ("prop_am_roadcone_02b", "prop_batch_dirt", 0xE129EC9E16E17D5BUL) => true,
            ("prop_am_roadcone_02c", "prop_batch_dirt" or "prop_batch_retroreflection_dirt", 0xD40BCDD679540015UL) => true,
            ("prop_am_roadcone_light_01a", "prop_batch_dirt" or "prop_batch_retroreflection" or "prop_batch_standard_alpha", 0x9529390E8C1073E8UL) => true,
            ("prop_am_punching_bag_01a" or "prop_am_punching_bag_yardsale_01a", "standard", 0xA10CFF910231B7F1UL) => true,
            ("prop_am_soda_ecola_bottle_01c", "standard_doublesided" or "standard_decal" or "standard", 0xCB1D8F3A56C4DAA8UL) => true,
            _ => false
        };

    private static int TryVPtr(ReadOnlySpan<byte> d1, ulong q)
    {
        if (q >= VirtBase && q < VirtBase + (ulong)d1.Length)
            return (int)(q - VirtBase);
        return -1;
    }

    private static int TryPPtr(ReadOnlySpan<byte> d2, ulong q)
    {
        if (q >= PhysBase && q < PhysBase + (ulong)d2.Length)
            return (int)(q - PhysBase);
        return -1;
    }

    private static Vector3 MapMinorAxis(float p0, float p1, float p2, uint minorAxis) => minorAxis switch
    {
        0u => new Vector3(p2, p1, p0),
        1u => new Vector3(p1, p2, p0),
        _ => new Vector3(p0, p1, p2),
    };

    private static Vector3 DecodeOctXY(float ox, float oy)
    {
        float nz = 1.0f - MathF.Abs(ox) - MathF.Abs(oy);
        float t = MathF.Max(-nz, 0.0f);
        float nx = ox + (ox >= 0.0f ? -t : t);
        float ny = oy + (oy >= 0.0f ? -t : t);
        var v = new Vector3(nx, ny, nz);
        float len = v.Length();
        return len > 1e-6f ? v / len : Vector3.UnitZ;
    }

    private static Vector4 DecodeDuffTangent(Vector3 n, uint u32)
    {
        float s = n.Z >= 0.0f ? 1.0f : -1.0f;
        float a = -1.0f / (s + n.Z);
        float b = n.X * n.Y * a;
        var b1 = new Vector3(1.0f + s * n.X * n.X * a, s * b, -s * n.X);
        var b2 = new Vector3(b, s + n.Y * n.Y * a, -n.Y);
        float ang = ((u32 >> 20) & 0x3FFu) * (MathF.PI * 2.0f / 1023.0f);
        Vector3 tv = b1 * MathF.Cos(ang) - b2 * MathF.Sin(ang);
        float len = tv.Length();
        if (len > 1e-6f) tv /= len;
        float w = ((u32 >> 30) & 1u) != 0 ? 1.0f : -1.0f;
        return new Vector4(tv, w);
    }

    private static (Vector3[] Normals, Vector4[] Tangents, bool HasInvalidNormals) DecodeSlot2Tbn(ReadOnlySpan<byte> d2, int baseOff, int vc, int bpe)
    {
        var normals = new Vector3[vc];
        var tangents = new Vector4[vc];
        bool hasExplicitT = bpe == 8 && baseOff + vc * 8 <= d2.Length;
        int tBase = baseOff + vc * 4;
        bool hasInvalid = false;

        for (int i = 0; i < vc; i++)
        {
            uint ua = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(baseOff + i * 4, 4));
            Vector3 n;
            if ((ua >> 31) != 0)
            {
                n = DecodeOctXY((ua & 0x3FFu) / 511.5f - 1.0f, ((ua >> 10) & 0x3FFu) / 511.5f - 1.0f);
            }
            else
            {
                // Bit 31 clear = no usable normal stored;
                // leave zero so winding checks ignore it, then rebuild from oriented faces.
                n = Vector3.Zero;
                hasInvalid = true;
            }
            normals[i] = n;

            if (hasExplicitT)
            {
                uint ub = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(tBase + i * 4, 4));
                var tv = new Vector3(
                    (ub & 0x3FFu) / 511.5f - 1.0f,
                    ((ub >> 10) & 0x3FFu) / 511.5f - 1.0f,
                    ((ub >> 20) & 0x3FFu) / 511.5f - 1.0f);
                if (n.LengthSquared() > 1e-6f)
                    tv -= Vector3.Dot(tv, n) * n;
                float len = tv.Length();
                tv = len > 1e-6f ? tv / len : Vector3.UnitX;
                float w = ((ub >> 30) & 3u) == 0 ? 1.0f : -1.0f;
                tangents[i] = new Vector4(tv, w);
            }
            else
            {
                tangents[i] = n.LengthSquared() > 1e-6f ? DecodeDuffTangent(n, ua) : new Vector4(Vector3.UnitX, 1.0f);
            }
        }
        return (normals, tangents, hasInvalid);
    }

    private static void RebuildInvalidNormals(Vector3[] positions, ushort[] indices, Vector3[] normals)
    {
        var acc = new Dictionary<(long, long, long), Vector3>();
        static (long, long, long) PosKey(Vector3 p) =>
            ((long)MathF.Round(p.X * 1e4f), (long)MathF.Round(p.Y * 1e4f), (long)MathF.Round(p.Z * 1e4f));

        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = indices[t], b = indices[t + 1], c = indices[t + 2];
            if (normals[a] != Vector3.Zero && normals[b] != Vector3.Zero && normals[c] != Vector3.Zero)
                continue;
            Vector3 fn = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            if (normals[a] == Vector3.Zero)
            {
                var k = PosKey(positions[a]);
                acc[k] = acc.TryGetValue(k, out var cur) ? cur + fn : fn;
            }
            if (normals[b] == Vector3.Zero)
            {
                var k = PosKey(positions[b]);
                acc[k] = acc.TryGetValue(k, out var cur) ? cur + fn : fn;
            }
            if (normals[c] == Vector3.Zero)
            {
                var k = PosKey(positions[c]);
                acc[k] = acc.TryGetValue(k, out var cur) ? cur + fn : fn;
            }
        }

        for (int i = 0; i < normals.Length; i++)
        {
            if (normals[i] == Vector3.Zero)
            {
                if (acc.TryGetValue(PosKey(positions[i]), out var g) && g.LengthSquared() > 1e-12f)
                    normals[i] = Vector3.Normalize(g);
                else
                    normals[i] = Vector3.UnitZ;
            }
        }
    }

    private static Vector3[] ComputeSmoothNormals(Vector3[] positions, ushort[] indices)
    {
        var normals = new Vector3[positions.Length];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            int a = indices[i], b = indices[i + 1], c = indices[i + 2];
            Vector3 fn = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            normals[a] += fn;
            normals[b] += fn;
            normals[c] += fn;
        }
        for (int i = 0; i < normals.Length; i++)
        {
            float len = normals[i].Length();
            normals[i] = len > 1e-6f ? normals[i] / len : Vector3.UnitZ;
        }
        return normals;
    }

    public static ushort[] DecodeMeshletIndices(ReadOnlySpan<byte> d2, int mo, int vertCount, bool strictHeader = false)
    {
        if (mo < 0 || mo + 28 > d2.Length)
            return null;
        uint w0 = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(mo, 4));
        if (strictHeader && (w0 & 0xFFFF0000u) != 0x80000000u)
            return null;
        int mc = (int)(w0 & 0xFFFFu);
        int tpRaw = BinaryPrimitives.ReadInt32LittleEndian(d2.Slice(mo + 4, 4));
        int trRaw = BinaryPrimitives.ReadInt32LittleEndian(d2.Slice(mo + 8, 4));
        if (mc < 1 || mc > 65535 || tpRaw < 1 || tpRaw > 2_000_000 || trRaw < 1 || trRaw > 2_000_000)
            return null;

        int entriesOff = mo + 12;
        int primsOff = entriesOff + mc * 16;
        if (primsOff >= d2.Length)
            return null;
        int tp = Math.Min(tpRaw, (d2.Length - primsOff) / 4);
        int remapOff = primsOff + tp * 4;
        if (tp < 1 || remapOff >= d2.Length)
            return null;
        int tr = Math.Min(trRaw, (d2.Length - remapOff) / 2);
        if (tr < 3)
            return null;

        if (strictHeader)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(entriesOff + 4, 4)) != 0)
                return null;
            if ((BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(primsOff, 4)) >> 21) != 0)
                return null;
        }

        var vStarts = new int[mc];
        var pStarts = new int[mc];
        int prevV = 0, prevP = 0, vCarry = 0, pCarry = 0;
        for (int mi = 0; mi < mc; mi++)
        {
            uint u0 = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(entriesOff + mi * 16 + 4, 4));
            int vLow = (int)(u0 & 0xFFFFu);
            int pLow = (int)(u0 >> 16);
            if (vLow < prevV) vCarry += 0x10000;
            if (pLow < prevP) pCarry += 0x10000;
            prevV = vLow;
            prevP = pLow;
            vStarts[mi] = vCarry + vLow;
            pStarts[mi] = pCarry + pLow;
        }

        var outIdx = new List<ushort>(tp * 3);
        if (mc <= 2048)
        {
            // Standard path (11-bit meshlet index in bits 21..31)
            for (int pi = 0; pi < tp; pi++)
            {
                uint pw = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(primsOff + pi * 4, 4));
                int ml = (int)(pw >> 21);
                if (ml < 0 || ml >= mc)
                    continue;
                int vOff = vStarts[ml];
                int ra = vOff + (int)(pw & 0x7Fu);
                int rb = vOff + (int)((pw >> 7) & 0x7Fu);
                int rc = vOff + (int)((pw >> 14) & 0x7Fu);
                if (ra >= tr || rb >= tr || rc >= tr)
                    continue;
                ushort ia = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(remapOff + ra * 2, 2));
                ushort ib = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(remapOff + rb * 2, 2));
                ushort ic = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(remapOff + rc * 2, 2));
                if (ia >= vertCount || ib >= vertCount || ic >= vertCount)
                    continue;
                outIdx.Add(ia);
                outIdx.Add(ib);
                outIdx.Add(ic);
            }
        }
        else
        {
            // Large meshes (> 2048 meshlets): pw >> 21 wraps at 11 bits, so drive by unwrapped descriptor prim ranges
            for (int mi = 0; mi < mc; mi++)
            {
                int vOff = vStarts[mi];
                int pOff = pStarts[mi];
                int npOff = (mi + 1 < mc) ? pStarts[mi + 1] : tp;
                if (pOff < 0 || npOff < pOff || pOff >= tp)
                    continue;
                if (npOff > tp) npOff = tp;
                for (int pi = pOff; pi < npOff; pi++)
                {
                    uint pw = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(primsOff + pi * 4, 4));
                    int ra = vOff + (int)(pw & 0x7Fu);
                    int rb = vOff + (int)((pw >> 7) & 0x7Fu);
                    int rc = vOff + (int)((pw >> 14) & 0x7Fu);
                    if (ra >= tr || rb >= tr || rc >= tr)
                        continue;
                    ushort ia = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(remapOff + ra * 2, 2));
                    ushort ib = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(remapOff + rb * 2, 2));
                    ushort ic = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(remapOff + rc * 2, 2));
                    if (ia >= vertCount || ib >= vertCount || ic >= vertCount)
                        continue;
                    outIdx.Add(ia);
                    outIdx.Add(ib);
                    outIdx.Add(ic);
                }
            }
        }

        return outIdx.Count >= 3 ? outIdx.ToArray() : null;
    }

    public static Gta6DecodedGeometry DecodeQuantizedGeometry(
        ReadOnlySpan<byte> d2,
        int qb,
        int mo,
        string name,
        int geomIndex = 0,
        int shaderIndex = 0,
        byte renderBucket = 1,
        bool strictMeshletHeader = false)
    {
        if (qb < 0 || qb + 0x70 > d2.Length)
            return null;

        uint w0 = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(qb, 4));
        bool isFloatPos = w0 == 0x00003063u; // slot 0 at offset 0x60, format 0x63 = 3 x f32 (water planes, cables, unquantized slabs)

        float ox = 0f, oy = 0f, oz = 0f, sx = 1f, sy = 1f, sz = 1f;
        uint minorAxis = 2u;
        if (!isFloatPos)
        {
            if (qb + 0x90 > d2.Length)
                return null;
            ox = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x60, 4));
            oy = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x64, 4));
            oz = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x68, 4));
            minorAxis = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(qb + 0x6C, 4));
            sx = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x70, 4));
            sy = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x74, 4));
            sz = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x78, 4));
            float v4 = BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(qb + 0x7C, 4));
            if (minorAxis > 2u || MathF.Abs(v4 - 4.0f) > 0.01f)
                return null;
        }

        int posOff = isFloatPos ? 0x60 : 0x80;
        int posStride = isFloatPos ? 12 : 8;
        var nz = new List<(int Slot, int Offset, int Format)>(23);
        for (int wi = 0; wi < 23; wi++)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(qb + wi * 4, 4));
            if (w != 0)
                nz.Add((wi, (int)((w >> 8) * 2), (int)(w & 0xFFu)));
        }
        nz.Sort((a, b) => a.Offset.CompareTo(b.Offset));
        if (nz.Count < 2 || nz[0].Slot != 0 || nz[0].Offset != posOff)
            return null;

        int nextOff = int.MaxValue;
        for (int k = 1; k < nz.Count; k++)
        {
            if (nz[k].Offset > posOff && nz[k].Offset < nextOff)
                nextOff = nz[k].Offset;
        }
        if (nextOff == int.MaxValue)
            return null;

        int vc = (nextOff - posOff) / posStride;
        if (vc < 3 || vc > 65536 || qb + nextOff > d2.Length)
            return null;

        ushort[] indices = DecodeMeshletIndices(d2, mo, vc, strictMeshletHeader);
        if (indices == null || indices.Length < 3)
            return null;

        var positions = new Vector3[vc];
        if (isFloatPos)
        {
            for (int i = 0; i < vc; i++)
            {
                int vo = qb + 0x60 + i * 12;
                positions[i] = new Vector3(
                    BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(vo, 4)),
                    BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(vo + 4, 4)),
                    BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(vo + 8, 4)));
            }
        }
        else
        {
            for (int i = 0; i < vc; i++)
            {
                int vo = qb + 0x80 + i * 8;
                uint u0 = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(vo, 4));
                uint u1 = BinaryPrimitives.ReadUInt32LittleEndian(d2.Slice(vo + 4, 4));
                uint ix = (((u0 >> 16) & 0xFFFFu) << 8) | (u0 & 0xFFu);
                uint iy = ((u1 & 0xFFFFu) << 8) | ((u0 >> 8) & 0xFFu);
                uint iz = (u1 >> 16) & 0xFFFFu;
                positions[i] = MapMinorAxis(ox + ix * sx, oy + iy * sy, oz + iz * sz, minorAxis);
            }
        }

        // Map slot -> (offset, fmt, bpe)
        var slots = new Dictionary<int, (int Offset, int Format, int Bpe)>(nz.Count);
        for (int k = 0; k < nz.Count; k++)
        {
            var cur = nz[k];
            int bpe = (k + 1 < nz.Count)
                ? (nz[k + 1].Offset - cur.Offset) / vc
                : (cur.Format == 0x63 ? 12 : cur.Format == 0x42 ? 8 : 4);
            slots[cur.Slot] = (cur.Offset, cur.Format, bpe);
        }

        // Normals & Tangents: slot[2] 4B/8B packed TBN, or 12B float3 on float-position meshes (water planes)
        Vector3[] normals = null;
        Vector4[] tangents = null;
        bool normalsFromGame = false;
        if (isFloatPos && slots.TryGetValue(2, out var s2f) && s2f.Format == 0x63 && qb + s2f.Offset + vc * 12 <= d2.Length)
        {
            normals = new Vector3[vc];
            int nBase = qb + s2f.Offset;
            for (int i = 0; i < vc; i++)
            {
                var n = new Vector3(
                    BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(nBase + i * 12, 4)),
                    BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(nBase + i * 12 + 4, 4)),
                    BinaryPrimitives.ReadSingleLittleEndian(d2.Slice(nBase + i * 12 + 8, 4)));
                float l = n.Length();
                normals[i] = l > 1e-6f ? n / l : Vector3.UnitZ;
            }
            normalsFromGame = true;
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                Vector3 vn = normals[a] + normals[b] + normals[c];
                if (vn.LengthSquared() < 1e-6f) continue;
                Vector3 fn = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                if (Vector3.Dot(fn, vn) < 0f)
                    (indices[t + 1], indices[t + 2]) = (indices[t + 2], indices[t + 1]);
            }
        }
        else if (slots.TryGetValue(2, out var s2) && (s2.Bpe == 4 || s2.Bpe == 8) && qb + s2.Offset + vc * s2.Bpe <= d2.Length)
        {
            bool hasInvalidNormals;
            (normals, tangents, hasInvalidNormals) = DecodeSlot2Tbn(d2, qb + s2.Offset, vc, s2.Bpe);
            normalsFromGame = true;
            // Meshlet triangle winding is not guaranteed consistent with stored normals
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                Vector3 vn = normals[a] + normals[b] + normals[c];
                if (vn.LengthSquared() < 1e-6f)
                    continue;
                Vector3 fn = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                if (Vector3.Dot(fn, vn) < 0f)
                    (indices[t + 1], indices[t + 2]) = (indices[t + 2], indices[t + 1]);
            }
            if (hasInvalidNormals)
                RebuildInvalidNormals(positions, indices, normals);
        }
        normals ??= ComputeSmoothNormals(positions, indices);

        // The first UV stream may be absent in older models. Keep the slot 4 fallback.
        var uv0 = ReadUvStream(d2, qb, vc, slots, 3);
        var uvSlot4 = ReadUvStream(d2, qb, vc, slots, 4);
        var uv1 = uv0 != null ? uvSlot4 : null;
        uv0 ??= uvSlot4;
        var colors0 = ReadColorStream(d2, qb, vc, slots, 1);
        var colors1 = ReadColorStream(d2, qb, vc, slots, 12);
        var regions = ReadColorStream(d2, qb, vc, slots, 13);

        // Skinning: joints (slot 8), weights (slot 6), influences 5-8 (slots 9/7).
        // Formats of stream 8: 0x25 = 4 x u8,
        // 0x8C = 4 x u32 with the joint in the low 12 bits (peds), 0x4A = 4 x u16,
        // 0x00 = sized per vertex (1 = u8 rigid, 2 = u16 rigid, 4 = 4 x u8, 8 = 4 x u16).
        var (joints0, weights0, joints1, weights1) = DecodeSkin(d2, qb, vc, slots);

        return new Gta6DecodedGeometry
        {
            Name = name,
            GeomIndex = geomIndex,
            ShaderIndex = shaderIndex,
            RenderBucket = renderBucket,
            MinorAxis = minorAxis,
            Positions = positions,
            Normals = normals,
            Tangents = tangents,
            NormalsFromGame = normalsFromGame,
            Uv0 = uv0,
            Colors0 = colors0,
            Colors1 = colors1,
            Regions = regions,
            Uv1 = uv1,
            Uv2 = uv1 != null ? ReadUvStream(d2, qb, vc, slots, 14) : null,
            Uv3 = uv1 != null ? ReadUvStream(d2, qb, vc, slots, 15) : null,
            Indices = indices,
            HasSkinning = weights0 != null && joints0 != null,
            Weights0 = weights0,
            Joints0 = joints0,
            Joints1 = joints1,
            Weights1 = weights1,
            CurtainBindings = slots.TryGetValue(8, out var curtain) && curtain.Format == 0x8c &&
                curtain.Bpe == 16 && SkinFits(d2, qb + curtain.Offset, vc * 16)
                ? ReadCurtainBindings(d2.Slice(qb + curtain.Offset, vc * 16), vc)
                : null,
        };
    }

    private static Integration.Physics.CurtainBinding[] ReadCurtainBindings(ReadOnlySpan<byte> data, int count)
    {
        static bool ReadVertex(ReadOnlySpan<byte> vertex, out Integration.Physics.CurtainBinding binding) =>
            Integration.Physics.CurtainBinding.TryRead(BinaryPrimitives.ReadUInt32LittleEndian(vertex),
                BinaryPrimitives.ReadUInt32LittleEndian(vertex.Slice(4)),
                BinaryPrimitives.ReadUInt32LittleEndian(vertex.Slice(8)),
                BinaryPrimitives.ReadUInt32LittleEndian(vertex.Slice(12)), out binding);

        if (!ReadVertex(data, out var first))
            return null;
        var bindings = new Integration.Physics.CurtainBinding[count];
        bindings[0] = first;
        for (int i = 1; i < count; i++)
            if (!ReadVertex(data.Slice(i * 16, 16), out bindings[i]))
                return null;
        return bindings;
    }

    internal static (int Vertices, float MaximumDisplacement) DeformCurtain(Gta6DecodedDrawable drawable, Vector3[][] deltas)
    {
        var (vertices, maximum, _) = DeformCurtain(drawable, deltas, ReadOnlySpan<Integration.Physics.CurtainCollider>.Empty);
        return (vertices, maximum);
    }

    internal static (int Vertices, float MaximumDisplacement, int SurfaceCorrections) DeformCurtain(
        Gta6DecodedDrawable drawable, Vector3[][] deltas, ReadOnlySpan<Integration.Physics.CurtainCollider> colliders)
    {
        int vertices = 0;
        float maximum = 0f;
        int surfaceCorrections = 0;
        foreach (var mesh in drawable.Geometries)
        {
            if (mesh.CurtainBindings is not { } bindings || bindings.Length != mesh.Positions.Length)
                throw new System.IO.InvalidDataException("The curtain is missing its authored vertex bindings.");

            var moved = new Vector3[bindings.Length];
            bool changed = false;
            for (int i = 0; i < bindings.Length; i++)
            {
                var binding = bindings[i];
                var displacement = binding.Displacement(deltas[binding.Panel]);
                var rest = mesh.Positions[i];
                var position = rest + displacement;
                if (displacement != Vector3.Zero && !colliders.IsEmpty)
                {
                    var projected = Integration.Physics.CurtainContact.ProjectSurfaceVertex(rest, position, colliders);
                    if (Vector3.DistanceSquared(position, projected) > 1e-10f)
                        surfaceCorrections++;
                    position = projected;
                }
                maximum = MathF.Max(maximum, Vector3.Distance(position, rest));
                changed |= position != rest;
                moved[i] = position;
            }
            vertices += bindings.Length;
            if (!changed)
                continue;

            var restNormals = ComputeSmoothNormals(mesh.Positions, mesh.Indices);
            var movedNormals = ComputeSmoothNormals(moved, mesh.Indices);
            for (int i = 0; i < moved.Length; i++)
            {
                var n = mesh.Normals[i] + movedNormals[i] - restNormals[i];
                if (n.LengthSquared() > 1e-8f)
                    mesh.Normals[i] = Vector3.Normalize(n);
                if (mesh.Tangents is { } tangents)
                {
                    var tangent = new Vector3(tangents[i].X, tangents[i].Y, tangents[i].Z);
                    tangent -= mesh.Normals[i] * Vector3.Dot(tangent, mesh.Normals[i]);
                    if (tangent.LengthSquared() > 1e-8f)
                        tangents[i] = new Vector4(Vector3.Normalize(tangent), tangents[i].W);
                }
            }
            moved.CopyTo(mesh.Positions, 0);
        }
        return (vertices, maximum, surfaceCorrections);
    }

    private static Vector2[] ReadUvStream(ReadOnlySpan<byte> data, int baseOffset, int vertexCount,
        Dictionary<int, (int Offset, int Format, int Bpe)> slots, int slot)
    {
        if (!slots.TryGetValue(slot, out var stream))
            return null;

        bool isFloat = stream.Format == 0x42 || (stream.Format == 0 && stream.Bpe == 8);
        bool isShort = stream.Format == 0x28 || (stream.Format == 0 && stream.Bpe == 4);
        int stride = isFloat ? 8 : isShort ? 4 : 0;
        long start = (long)baseOffset + stream.Offset;
        if (stride == 0 || start < 0 || start + (long)vertexCount * stride > data.Length)
            return null;

        var uvs = new Vector2[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            var vertex = data.Slice((int)start + i * stride, stride);
            uvs[i] = isFloat
                ? new Vector2(BinaryPrimitives.ReadSingleLittleEndian(vertex), BinaryPrimitives.ReadSingleLittleEndian(vertex[4..]))
                : new Vector2(BinaryPrimitives.ReadInt16LittleEndian(vertex) / 8192f,
                    BinaryPrimitives.ReadInt16LittleEndian(vertex[2..]) / 8192f);
        }
        return uvs;
    }

    private static uint[] ReadColorStream(ReadOnlySpan<byte> data, int baseOffset, int vertexCount,
        Dictionary<int, (int Offset, int Format, int Bpe)> slots, int slot)
    {
        if (!slots.TryGetValue(slot, out var stream) || stream.Bpe != 4 ||
            ((slot == 12 || slot == 13) && stream.Format != 0x26))
            return null;

        long start = (long)baseOffset + stream.Offset;
        if (start < 0 || start + (long)vertexCount * 4 > data.Length)
            return null;

        var colors = new uint[vertexCount];
        for (int i = 0; i < vertexCount; i++)
            colors[i] = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice((int)start + i * 4, 4));
        return colors;
    }

    private static (ushort[] J0, byte[] W0, ushort[] J1, byte[] W1) DecodeSkin(
        ReadOnlySpan<byte> d2, int qb, int vc, Dictionary<int, (int Offset, int Format, int Bpe)> slots)
    {
        if (!slots.TryGetValue(8, out var s8))
            return (null, null, null, null);
        int o8 = qb + s8.Offset;
        int fmt = s8.Format, jw = s8.Bpe;

        ushort[] j0 = null;
        if (fmt == 0x25 && SkinFits(d2, o8, 4 * vc)) j0 = SkinQuadU8(d2, o8, vc);
        else if (fmt == 0x8C && SkinFits(d2, o8, 16 * vc)) j0 = SkinQuadU32(d2, o8, vc);
        else if (fmt == 0x4A && SkinFits(d2, o8, 8 * vc)) j0 = SkinQuadU16(d2, o8, vc);
        else if (fmt == 0x00)
        {
            if (jw >= 2 && jw < 4 && SkinFits(d2, o8, 2 * vc))
            {
                j0 = new ushort[vc * 4];
                for (int i = 0; i < vc; i++) j0[i * 4] = BinaryPrimitives.ReadUInt16LittleEndian(d2.Slice(o8 + i * 2, 2));
            }
            else if (jw >= 8 && jw < 16 && SkinFits(d2, o8, 8 * vc)) j0 = SkinQuadU16(d2, o8, vc);
            else if (jw >= 4 && jw < 8 && SkinFits(d2, o8, 4 * vc)) j0 = SkinQuadU8(d2, o8, vc);
            else if (jw < 2 && SkinFits(d2, o8, vc))
            {
                j0 = new ushort[vc * 4];
                for (int i = 0; i < vc; i++) j0[i * 4] = d2[o8 + i];
            }
        }
        if (j0 == null)
            return (null, null, null, null);

        bool blend = fmt is 0x25 or 0x8C or 0x4A || (jw >= 4 && jw < 16);
        byte[] w0 = (blend ? SkinQuadBytes(d2, qb, vc, slots, 6, 0x26) : null) ?? SkinRigidWeights(vc);

        ushort[] j1 = null;
        if (blend && fmt == 0x25 && SkinQuadBytes(d2, qb, vc, slots, 9, 0x25) is { } q9)
        {
            j1 = new ushort[vc * 4];
            for (int i = 0; i < vc * 4; i++) j1[i] = q9[i];
        }
        else if (blend && fmt == 0x8C && slots.TryGetValue(9, out var s9) && s9.Format == 0x8C && SkinFits(d2, qb + s9.Offset, 16 * vc))
            j1 = SkinQuadU32(d2, qb + s9.Offset, vc);
        byte[] w1 = SkinQuadBytes(d2, qb, vc, slots, 7, 0x26);
        if (j1 == null || w1 == null || Array.TrueForAll(w1, b => b == 0))
            (j1, w1) = (null, null);
        return (j0, w0, j1, w1);
    }

    private static bool SkinFits(ReadOnlySpan<byte> d, int off, int bytes) => off >= 0 && off + bytes <= d.Length;

    /// <summary>4 x u32 per vertex (peds, format 0x8C): joint in the low 12 bits.</summary>
    private static ushort[] SkinQuadU32(ReadOnlySpan<byte> d, int off, int vc)
    {
        var r = new ushort[vc * 4];
        for (int i = 0; i < vc; i++)
            for (int k = 0; k < 4; k++)
                r[i * 4 + k] = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(d.Slice(off + i * 16 + k * 4, 2)) & 0x0FFF);
        return r;
    }

    private static ushort[] SkinQuadU16(ReadOnlySpan<byte> d, int off, int vc)
    {
        var r = new ushort[vc * 4];
        for (int i = 0; i < vc * 4; i++) r[i] = BinaryPrimitives.ReadUInt16LittleEndian(d.Slice(off + i * 2, 2));
        return r;
    }

    private static ushort[] SkinQuadU8(ReadOnlySpan<byte> d, int off, int vc)
    {
        var r = new ushort[vc * 4];
        for (int i = 0; i < vc * 4; i++) r[i] = d[off + i];
        return r;
    }

    private static byte[] SkinRigidWeights(int vc)
    {
        var w = new byte[vc * 4];
        for (int i = 0; i < vc; i++) w[i * 4] = 255;
        return w;
    }

    private static byte[] SkinQuadBytes(ReadOnlySpan<byte> d, int qb, int vc, Dictionary<int, (int Offset, int Format, int Bpe)> slots, int slot, int format)
    {
        if (slots.TryGetValue(slot, out var s) && s.Format == format && SkinFits(d, qb + s.Offset, 4 * vc))
            return d.Slice(qb + s.Offset, 4 * vc).ToArray();
        return null;
    }

    private static Dictionary<int, ulong> ExtractShaderSamplers(ReadOnlySpan<byte> d1, int sp, int count = 16)
    {
        var map = new Dictionary<int, ulong>();
        if (sp < 0 || sp + 0x18 > d1.Length)
            return map;
        int p10 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(sp + 0x10, 8)));
        if (p10 < 0)
            return map;
        for (int k = 0; k < count && p10 + (k + 1) * 8 <= d1.Length; k++)
        {
            int pq = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p10 + k * 8, 8)));
            if (pq >= 0 && pq + 0x50 <= d1.Length)
            {
                int tp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(pq + 0x30, 8)));
                if (tp >= 0 && tp + 0x18 <= d1.Length)
                {
                    ulong h64 = BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(tp + 0x08, 8));
                    if (h64 != 0)
                        map[k] = h64;
                }
            }
        }
        return map;
    }

    /// <summary>
    /// Bone palette of a model record: joaat hashes of bone names that the vertex
    /// joint indices point into (+0x0C u16 count,
    /// +0x20 pointer; only an ascending list is a palette, vehicle models reuse the fields).
    /// </summary>
    private static uint[] ExtractBonePalette(ReadOnlySpan<byte> d1, int m0)
    {
        return ReadAscendingPalette(d1, m0, 0x14, 0x28) ?? ReadAscendingPalette(d1, m0, 0x0C, 0x20);
    }

    /// <summary>
    /// Bone mask of a model record whose bone count (+0x14 u16) is the drawable skeleton's: ceil(n / 32) u32 words at the
    /// +0x28 pointer, bit i = skeleton bone i. Null otherwise or when a bit lies past
    /// the skeleton.
    /// </summary>
    internal static uint[] ReadModelBoneMask(ReadOnlySpan<byte> d1, int m0, int skeletonBones)
    {
        if (skeletonBones <= 0 || m0 < 0 || m0 + 0x30 > d1.Length)
            return null;
        if (BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(m0 + 0x14, 2)) != skeletonBones)
            return null;
        int p = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(m0 + 0x28, 8)));
        int words = (skeletonBones + 31) / 32;
        if (p < 0 || p + words * 4 > d1.Length)
            return null;
        var mask = new uint[words];
        for (int i = 0; i < words; i++)
            mask[i] = BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(p + i * 4, 4));
        int tail = skeletonBones % 32;
        if (tail != 0 && (mask[^1] >> tail) != 0)
            return null;
        return mask;
    }

    private static uint[] ReadAscendingPalette(ReadOnlySpan<byte> d1, int m0, int cntOff, int ptrOff)
    {
        if (m0 < 0 || m0 + ptrOff + 8 > d1.Length)
            return null;
        int palCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(m0 + cntOff, 2));
        int palPtr = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(m0 + ptrOff, 8)));
        if (palPtr < 0 || palCnt <= 0 || palCnt > 1024 || palPtr + palCnt * 4 > d1.Length)
            return null;
        var hashes = new uint[palCnt];
        for (int i = 0; i < palCnt; i++)
        {
            hashes[i] = BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(palPtr + i * 4, 4));
            if (i > 0 && hashes[i] <= hashes[i - 1])
                return null;
        }
        return hashes;
    }

    private static uint ExtractShaderEffectId(ReadOnlySpan<byte> d1, int sp)
    {
        if (sp < 0 || sp + 0x28 > d1.Length)
            return 0u;
        int p20 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(sp + 0x20, 8)));
        if (p20 < 0 || p20 + 4 > d1.Length)
            return 0u;
        return BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(p20, 4));
    }

    private static Gta6DecodedDrawable TryDecodeLodDrawableAt(
        ReadOnlySpan<byte> d1,
        ReadOnlySpan<byte> d2,
        int drwOff,
        string name,
        string layoutKind,
        Gta6DecodedSkeleton skeleton)
    {
        if (drwOff < 0 || drwOff + 0x70 > d1.Length)
            return null;

        // Validate that at least one LOD slot (+0x50 + 8 * lod) resolves to a valid rmcLod entry
        bool hasAnyLod = false;
        for (int lod = 0; lod < 4; lod++)
        {
            int entry = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(drwOff + 0x50 + lod * 8, 8)));
            if (entry >= 0 && entry + 16 <= d1.Length)
            {
                hasAnyLod = true;
                break;
            }
        }
        if (!hasAnyLod)
            return null;

        var lodDists = new float[4] { 9998f, 9998f, 9998f, 9998f };
        if (drwOff + 0x80 <= d1.Length)
        {
            for (int l = 0; l < 4; l++)
            {
                float d = BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(drwOff + 0x70 + l * 4, 4));
                lodDists[l] = (float.IsFinite(d) && d >= 1f && d < 50000f) ? d : 9998f;
            }
        }

        var result = new Gta6DecodedDrawable
        {
            Name = name,
            LayoutKind = layoutKind,
            LodDists = lodDists,
            Skeleton = skeleton,
        };

        var buckets = ReadShaderGroup(d1, drwOff, name, result);

        int lg0 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(drwOff + 0x50, 8)));
        var seenSlots = new HashSet<int>();
        for (int lod = 0; lod < 4; lod++)
        {
            int slotOff = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(drwOff + 0x50 + lod * 8, 8)));
            if (slotOff < 0 && lod > 0 && lg0 >= 0)
            {
                // Some drawables (e.g. food_trailer_02a) pack rmcLod entries contiguously at lg0 + lod * 16
                // without populating drwOff + 0x58..0x68; validate mCnt == mCap.
                int cand = lg0 + lod * 16;
                if (cand + 12 <= d1.Length)
                {
                    int cArr = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(cand, 8)));
                    int cCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(cand + 8, 2));
                    int cCap = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(cand + 10, 2));
                    if (cArr >= 0 && cCnt > 0 && cCnt <= 64 && cCnt == cCap)
                        slotOff = cand;
                }
            }
            if (slotOff < 0 || slotOff + 12 > d1.Length || !seenSlots.Add(slotOff)) continue;
            int mArr = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(slotOff, 8)));
            int mCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(slotOff + 8, 2));
            if (mArr < 0 || mCnt <= 0 || mCnt > 64) continue;

            for (int mi = 0; mi < mCnt && mArr + (mi + 1) * 8 <= d1.Length; mi++)
            {
                int mp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(mArr + mi * 8, 8)));
                if (mp < 0 || mp + 0x28 > d1.Length) continue;
                int ga = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(mp + 8, 8)));
                int gCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(mp + 16, 2));
                int shMapOff = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(mp + 0x20, 8)));
                if (ga < 0 || gCnt <= 0 || gCnt > 256) continue;
                uint[] boneMask = ReadModelBoneMask(d1, mp, skeleton?.Bones.Count ?? 0);
                uint[] pal = ExtractBonePalette(d1, mp);

                for (int gi = 0; gi < gCnt && ga + (gi + 1) * 8 <= d1.Length; gi++)
                {
                    int gp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(ga + gi * 8, 8)));
                    if (gp < 0 || gp + 0x48 > d1.Length) continue;
                    int vb = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(gp + 8, 8)));
                    int p40 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(gp + 0x40, 8)));
                    int mh = (p40 >= 0 && p40 + 8 <= d1.Length) ? TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p40, 8))) : -1;
                    if (vb < 0 || mh < 0 || vb + 0x20 > d1.Length || mh + 0x20 > d1.Length) continue;
                    int qb = TryPPtr(d2, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(vb + 0x18, 8)));
                    int mo = TryPPtr(d2, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(mh + 0x18, 8)));
                    if (qb < 0 || mo < 0) continue;
                    int shIdx = (shMapOff >= 0 && shMapOff + (gi + 1) * 2 <= d1.Length)
                        ? BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(shMapOff + gi * 2, 2))
                        : 0;
                    byte bucket = buckets.TryGetValue(shIdx, out var b) ? b : (byte)1;
                    string suffix = lod > 0 ? $"_l{lod}" : "";
                    var g = DecodeQuantizedGeometry(d2, qb, mo, $"{name}{suffix}_g{gi:D2}_sh{shIdx:D2}", gi, shIdx, bucket);
                    if (g != null)
                    {
                        g.LodIndex = lod;
                        g.NativeModelIndex = mi;
                        g.NativeModelGeometryCount = gCnt;
                        g.NativeModelMask = mp + 0x35 <= d1.Length ? d1[mp + 0x34] : null;
                        g.BonePalette = pal;
                        g.ModelBoneMask = boneMask;
                        BindRigidToMaskBone(g);
                        result.Geometries.Add(g);
                    }
                }
            }
        }

        return result.Geometries.Count > 0 ? result : null;
    }

    /// <summary>The single bone a model's bone mask names, or -1 (none, several, or no mask).</summary>
    public static int SingleMaskBone(uint[] mask)
    {
        if (mask == null) return -1;
        int bone = -1;
        for (int w = 0; w < mask.Length; w++)
        {
            uint m = mask[w];
            if (m == 0) continue;
            if (bone >= 0 || (m & (m - 1)) != 0) return -1;
            bone = w * 32 + System.Numerics.BitOperations.TrailingZeroCount(m);
        }
        return bone;
    }

    /// <summary>
    /// Drawable -> bone link of a geometry without blend indices: when its model's bone mask names exactly one bone, every
    /// vertex is bound to that bone with full weight (a rigid part), so players and the GLB writer move it with the bone.
    /// <see cref="Gta6DecodedGeometry.HasSkinning"/> stays as decoded (material choices do not change).
    /// </summary>
    internal static void BindRigidToMaskBone(Gta6DecodedGeometry g)
    {
        if (g.Joints0 != null || g.ModelBoneMask == null) return;
        int bone = SingleMaskBone(g.ModelBoneMask);
        int vc = g.Positions.Length;
        if (bone < 0 || bone > ushort.MaxValue || vc == 0) return;
        var j = new ushort[vc * 4];
        var w = new byte[vc * 4];
        for (int v = 0; v < vc; v++) { j[v * 4] = (ushort)bone; w[v * 4] = 255; }
        g.Joints0 = j;
        g.Weights0 = w;
        g.RigidMaskBone = bone;
    }

    /// <summary>
    /// Embedded texture structs of a resource (find / hash / RGBA):
    /// +0x0E u16 = 8, +0x18 graphics pointer (0x6xxxxxxx), +0x30 pointer to a record whose +8 is the store hash,
    /// +0x38/+0x3A width/height, +0x3F DXGI format, +0x42 mips. Decoded here: one-row R8G8B8A8 (28/29),
    /// stored linear (not tiled) - the tint palettes.
    /// </summary>
    public static Dictionary<ulong, Gta6EmbeddedTexture> ReadEmbeddedTextures(ReadOnlySpan<byte> d1, ReadOnlySpan<byte> d2)
    {
        var map = new Dictionary<ulong, Gta6EmbeddedTexture>();
        for (int p = 0; p + 0x48 <= d1.Length;)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(p + 0x0E, 2)) != 8)
            {
                p += 8;
                continue;
            }
            ulong data = BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p + 0x18, 8));
            int w = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(p + 0x38, 2));
            int h = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(p + 0x3A, 2));
            int depth = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(p + 0x3C, 2));
            int fmt = d1[p + 0x3F];
            int mips = d1[p + 0x42];
            if (data >> 28 != 6 || w == 0 || h == 0 || w > 16384 || h > 16384 || depth == 0 || depth > 256 || mips == 0 || mips > 15 || fmt == 0 || fmt > 132)
            {
                p += 8;
                continue;
            }
            int rec = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p + 0x30, 8)));
            ulong hash = rec >= 0 && rec + 16 <= d1.Length ? BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(rec + 8, 8)) : 0;
            int off = (int)(data & 0x0FFFFFFFUL);
            if (mips > 1)
            {
                int tail = 0;
                for (int m = 1; m < mips; m++)
                    tail += Math.Max(1, w >> m) * Math.Max(1, h >> m) * 4;
                off += (tail + 4095) & ~4095;
            }
            if (hash != 0 && h == 1 && (fmt == 28 || fmt == 29) && off >= 0 && off + w * 4 <= d2.Length)
                map[hash] = new Gta6EmbeddedTexture(hash, w, h, d2.Slice(off, w * 4).ToArray());
            p += 0x70;
        }
        return map;
    }

    private static bool IsNameChar(byte b)
    {
        return (b >= (byte)'a' && b <= (byte)'z')
            || (b >= (byte)'A' && b <= (byte)'Z')
            || (b >= (byte)'0' && b <= (byte)'9')
            || b == (byte)'_' || b == (byte)'-';
    }

    private static bool HasValidLodTable(ReadOnlySpan<byte> d1, int root)
    {
        if (root < 0 || root + 0x70 > d1.Length)
            return false;
        for (int lod = 0; lod < 4; lod++)
        {
            int entry = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(root + 0x50 + lod * 8, 8)));
            if (entry < 0 || entry + 16 > d1.Length) continue;
            int mArr = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(entry, 8)));
            int mCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(entry + 8, 2));
            if (mArr >= 0 && mCnt >= 1 && mCnt < 64 && mArr + mCnt * 8 <= d1.Length)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Finds all named drawable roots inside a drawable dictionary (.#dd) resource.
    /// Maps member name (without ".#dr") -> virtual offset in d1.
    /// </summary>
    public static Dictionary<string, int> FindDictionaryMembers(ReadOnlySpan<byte> d1)
    {
        var members = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (d1.Length < 0xB0)
            return members;

        var names = new List<(int Start, string Name)>();
        var refMap = new Dictionary<int, List<int>>();
        for (int at = 2; at + 5 <= d1.Length; at++)
        {
            if (d1[at] != (byte)'.' || d1[at + 1] != (byte)'#' || d1[at + 2] != (byte)'d' || d1[at + 3] != (byte)'r' || d1[at + 4] != 0)
                continue;
            int start = at;
            while (start > 0 && IsNameChar(d1[start - 1]))
                start--;
            if (at - start >= 2)
            {
                string n = Encoding.ASCII.GetString(d1.Slice(start, at - start));
                names.Add((start, n));
                if (!refMap.ContainsKey(start))
                    refMap[start] = new List<int>(2);
            }
        }
        if (names.Count == 0)
            return members;

        for (int loc = 0xA8; loc + 8 <= d1.Length; loc += 8)
        {
            int target = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(loc, 8)));
            if (target >= 0 && refMap.TryGetValue(target, out var locs))
                locs.Add(loc);
        }

        foreach (var (start, n) in names)
        {
            if (members.ContainsKey(n))
                continue;
            foreach (int loc in refMap[start])
            {
                int root = loc - 0xA8;
                if (HasValidLodTable(d1, root))
                {
                    members[n] = root;
                    break;
                }
            }
        }
        return members;
    }

    public static Gta6DecodedDrawable DecodeDrawable(ReadOnlySpan<byte> d1, ReadOnlySpan<byte> d2, string name = "gta6_drawable")
        => DecodeDrawable(d1, d2, name, null, null);

    public static Gta6DecodedDrawable DecodeDrawable(
        ReadOnlySpan<byte> d1,
        ReadOnlySpan<byte> d2,
        string name,
        string memberName,
        IReadOnlyDictionary<string, int> cachedMembers = null)
    {
        if (!string.IsNullOrEmpty(memberName))
        {
            string cleanMember = memberName.EndsWith(".#dr", StringComparison.OrdinalIgnoreCase)
                ? memberName.Substring(0, memberName.Length - 4)
                : memberName;
            var members = cachedMembers ?? FindDictionaryMembers(d1);
            if (!members.TryGetValue(cleanMember, out int root))
                return null;
            var dictDrw = TryDecodeLodDrawableAt(d1, d2, root, string.IsNullOrEmpty(name) ? cleanMember : name, "dict", null);
            if (dictDrw != null)
                dictDrw.EmbeddedTextures = ReadEmbeddedTextures(d1, d2);
            return dictDrw;
        }

        var r = DecodeDrawableCore(d1, d2, name);
        if (r != null)
            r.EmbeddedTextures = ReadEmbeddedTextures(d1, d2);
        return r;
    }

    /// <summary>Read the shader group of a drawable (+0x10) into <paramref name="result"/>; returns the render bucket of each shader.</summary>
    private static Dictionary<int, byte> ReadShaderGroup(ReadOnlySpan<byte> d1, int drwOff, string name, Gta6DecodedDrawable result)
    {
        int sg = drwOff < 0 || drwOff + 0x18 > d1.Length ? -1 : TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(drwOff + 0x10, 8)));
        int shArr = (sg >= 0 && sg + 0x1A <= d1.Length) ? TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(sg + 0x10, 8))) : -1;
        int shCnt = (sg >= 0 && sg + 0x1A <= d1.Length) ? BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(sg + 0x18, 2)) : 0;
        if (shArr >= 0 && shCnt == 0)
        {
            // Fallback for shader groups whose u16 count is 0: scan consecutive "atem" shader pointers
            while (shCnt < 256 && shArr + (shCnt + 1) * 8 <= d1.Length)
            {
                int sp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(shArr + shCnt * 8, 8)));
                if (sp < 0 || sp + 8 > d1.Length || BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(sp + 4, 4)) != 0x6D657461u)
                    break;
                shCnt++;
            }
        }
        var buckets = new Dictionary<int, byte>();
        if (shArr >= 0)
        {
            for (int si = 0; si < Math.Min(shCnt, 256) && shArr + (si + 1) * 8 <= d1.Length; si++)
            {
                int sp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(shArr + si * 8, 8)));
                if (sp >= 0)
                {
                    var rec = ShaderRecordReader.Read(d1, sp);
                    // The validated material record can declare more than the legacy 16 sampler slots.
                    int count = Math.Max(16, rec?.ParamHashes.Length ?? 0);
                    result.ShaderSamplers[si] = ExtractShaderSamplers(d1, sp, count);
                    result.ShaderEffects[si] = ExtractShaderEffectId(d1, sp);
                    if (rec != null)
                    {
                        result.ShaderRecords[si] = rec;
                        if (StandardPrimaryPbrPreview.IsControl(name,rec,result.ShaderSamplers[si],d1)) result.StandardPrimaryPbrControls.Add(si);
                        if (StandardDirtParameters.Read(d1, rec) is { } dirtParams) result.StandardDirtConstants[si] = dirtParams;
                        if (TwoLayerBlendParameters.Read(d1, rec) is { } blend) result.TwoLayerParameters[si] = blend;
                        if (FourLayerUvParameters.Read(d1, rec) is { } uv) result.FourLayerUv[si] = uv;
                        if (FourLayerHeightBlend.Read(d1, rec) is { } height) result.FourLayerHeight[si] = height;
                        if (FourLayerTintParameters.Read(d1, rec) is { } tint) result.FourLayerTint[si] = tint;
                    }
                    // +0x38..+0x40 shader flags; byte 4 (+0x3C) is the render-bucket bitmask
                    if (sp + 0x3D <= d1.Length)
                        buckets[si] = d1[sp + 0x3C];
                }
            }
        }
        return buckets;
    }

    /// <summary>True when a model record (geometry array +0x08, count +0x10) with readable geometry starts at <paramref name="m"/>.</summary>
    private static bool IsModelRecord(ReadOnlySpan<byte> d1, int m)
    {
        if (m < 0 || m + 0x18 > d1.Length) return false;
        int ga = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(m + 8, 8)));
        int count = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(m + 16, 2));
        if (ga < 0 || count < 1 || count > 256 || ga + count * 8 > d1.Length) return false;
        int gp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(ga, 8)));
        return gp >= 0 && gp + 0x48 <= d1.Length
            && TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(gp + 8, 8))) >= 0
            && TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(gp + 0x40, 8))) >= 0;
    }

    static Gta6DecodedDrawable DecodeDrawableCore(ReadOnlySpan<byte> d1, ReadOnlySpan<byte> d2, string name)
    {
        var skeleton = Gta6SkeletonDecoder.DecodeSkeleton(d1, name);

        // 1) World Drawable layout (LodGroup @ d1+0x50, ShaderGroup @ d1+0x10)
        var world = TryDecodeLodDrawableAt(d1, d2, 0, name, "world", skeleton);
        if (world != null)
            return world;

        // 2) Fragment (#ft) layout (Drawable @ d1+0x18 -> LodGroup @ drw+0x50)
        if (d1.Length >= 0x20)
        {
            int fragDrw = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(0x18, 8)));
            if (fragDrw >= 0)
            {
                var frag = TryDecodeLodDrawableAt(d1, d2, fragDrw, name, "fragment", skeleton);
                if (frag != null)
                    return frag;
            }
        }

        // 3) Ped Component layout (PedDrawable @ d1+0x30)
        if (d1.Length >= 0x38)
        {
            int p30 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(0x30, 8)));
            if (p30 >= 0 && p30 + 0x18 <= d1.Length)
            {
                int shP = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p30 + 8, 8)));
                int m0 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p30 + 16, 8)));
                // The list is: common record (shader group at +0x10), the shader when it is stored inline, then the models,
                // highest detail first. Without an inline shader the first model takes its place.
                bool grouped = IsModelRecord(d1, shP);
                if (grouped) m0 = shP;
                if (m0 >= 0 && m0 + 0x18 <= d1.Length)
                {
                    var result = new Gta6DecodedDrawable { Name = name, LayoutKind = "ped", Skeleton = skeleton };
                    uint[] pal = ExtractBonePalette(d1, m0);
                    int shMap = -1;
                    if (grouped)
                    {
                        ReadShaderGroup(d1, TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p30, 8))), name, result);
                        if (m0 + 0x28 <= d1.Length) shMap = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(m0 + 0x20, 8)));
                    }
                    else if (shP >= 0)
                    {
                        result.ShaderSamplers[0] = ExtractShaderSamplers(d1, shP);
                        result.ShaderEffects[0] = ExtractShaderEffectId(d1, shP);
                        if (Vanta.Games.GTA6.Integration.Materials.ShaderRecordReader.Read(d1, shP) is { } rec) result.ShaderRecords[0] = rec;
                    }

                    int ga = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(m0 + 8, 8)));
                    int gCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(m0 + 16, 2));
                    if (ga >= 0 && gCnt > 0 && gCnt <= 256)
                    {
                        for (int gi = 0; gi < gCnt && ga + (gi + 1) * 8 <= d1.Length; gi++)
                        {
                            int gp = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(ga + gi * 8, 8)));
                            if (gp < 0 || gp + 0x48 > d1.Length) continue;
                            int vb = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(gp + 8, 8)));
                            int p40 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(gp + 0x40, 8)));
                            int mh = (p40 >= 0 && p40 + 8 <= d1.Length) ? TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p40, 8))) : -1;
                            if (vb < 0 || mh < 0 || vb + 0x20 > d1.Length || mh + 0x20 > d1.Length) continue;
                            int qb = TryPPtr(d2, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(vb + 0x18, 8)));
                            int mo = TryPPtr(d2, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(mh + 0x18, 8)));
                            if (qb < 0 || mo < 0) continue;
                            int shIdx = shMap >= 0 && shMap + (gi + 1) * 2 <= d1.Length ? BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(shMap + gi * 2, 2)) : 0;
                            var g = DecodeQuantizedGeometry(d2, qb, mo, $"{name}_g{gi}", gi, shIdx, 1);
                            if (g != null)
                            {
                                g.BonePalette = pal;
                                result.Geometries.Add(g);
                            }
                        }
                        if (result.Geometries.Count > 0)
                            return result;
                    }
                }
            }
        }

        // 4) Dictionary of a single drawable (roots @ d1+0x30, count @ d1+0x38): its own LOD table and shader group
        if (d1.Length >= 0x40 && BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(0x38, 2)) == 1)
        {
            int roots = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(0x30, 8)));
            int root = roots >= 0 && roots + 8 <= d1.Length ? TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(roots, 8))) : -1;
            if (HasValidLodTable(d1, root) && TryDecodeLodDrawableAt(d1, d2, root, name, "dict", skeleton) is { } single)
                return single;
        }

        // 5) Fallback: scan physical buffer directly
        return DecodePhysicalScan(d2.Length > 0 ? d2 : d1, name);
    }

    public static Gta6DecodedDrawable DecodePhysicalScan(ReadOnlySpan<byte> physData, string name = "gta6_phys")
    {
        var result = new Gta6DecodedDrawable { Name = name, LayoutKind = "phys_scan" };
        if (physData.Length < 0x100)
            return result;

        var qbs = new List<(int Offset, int VertCount)>();
        for (int o = 0; o <= physData.Length - 0x90; o += 16)
        {
            uint fl = BinaryPrimitives.ReadUInt32LittleEndian(physData.Slice(o + 0x6C, 4));
            float v4 = BinaryPrimitives.ReadSingleLittleEndian(physData.Slice(o + 0x7C, 4));
            if (fl > 2u || MathF.Abs(v4 - 4.0f) > 0.01f)
                continue;

            int min0 = int.MaxValue, min1 = int.MaxValue;
            for (int i = 0; i < 0x5C; i += 4)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(physData.Slice(o + i, 4));
                if (w != 0)
                {
                    int off = (int)((w >> 8) * 2);
                    if (off < min0) { min1 = min0; min0 = off; }
                    else if (off > min0 && off < min1) { min1 = off; }
                }
            }
            if (min0 != 0x80 || min1 == int.MaxValue || o + min1 > physData.Length)
                continue;
            int vc = (min1 - 0x80) / 8;
            if (vc >= 3 && vc <= 65535)
                qbs.Add((o, vc));
        }

        var mos = new List<int>();
        for (int mo = 0; mo <= physData.Length - 28; mo += 8)
        {
            uint w0 = BinaryPrimitives.ReadUInt32LittleEndian(physData.Slice(mo, 4));
            if ((w0 & 0xFFFF0000u) != 0x80000000u) continue;
            int mc = (int)(w0 & 0xFFFFu);
            int tp = BinaryPrimitives.ReadInt32LittleEndian(physData.Slice(mo + 4, 4));
            int tr = BinaryPrimitives.ReadInt32LittleEndian(physData.Slice(mo + 8, 4));
            if (mc < 1 || mc > 10000 || tp < 1 || tp > 500000 || tr < 1 || tr > 500000) continue;
            if (mo + 12 + mc * 16 + tp * 4 + tr * 2 > physData.Length) continue;
            if (BinaryPrimitives.ReadUInt32LittleEndian(physData.Slice(mo + 16, 4)) != 0) continue;
            mos.Add(mo);
        }

        var usedMos = new HashSet<int>();
        for (int qi = 0; qi < qbs.Count; qi++)
        {
            var (qb, vc) = qbs[qi];
            int nextQb = qi + 1 < qbs.Count ? qbs[qi + 1].Offset : physData.Length;
            Gta6DecodedGeometry matched = null;
            int matchedMo = -1;

            // Prefer meshlets inside [qb+0x80, nextQb), then anywhere in physData
            for (int pass = 0; pass < 2 && matched == null; pass++)
            {
                for (int mi = 0; mi < mos.Count; mi++)
                {
                    int mo = mos[mi];
                    if (usedMos.Contains(mo)) continue;
                    bool inRange = mo >= qb + 0x80 && mo < nextQb;
                    if ((pass == 0 && !inRange) || (pass == 1 && inRange)) continue;
                    var cand = DecodeQuantizedGeometry(physData, qb, mo, $"{name}_sub{result.Geometries.Count:D2}", result.Geometries.Count, strictMeshletHeader: true);
                    if (cand == null) continue;
                    int maxIdx = 0;
                    for (int k = 0; k < cand.Indices.Length; k++)
                        if (cand.Indices[k] > maxIdx) maxIdx = cand.Indices[k];
                    if (maxIdx >= vc - 16)
                    {
                        matched = cand;
                        matchedMo = mo;
                        break;
                    }
                }
            }
            if (matched != null)
            {
                usedMos.Add(matchedMo);
                result.Geometries.Add(matched);
            }
        }
        return result;
    }

    /// <summary>
    /// Computes orthonormal per-vertex tangents aligned with UV0 (+dP/du, handedness w so cross(N,T)*w = +dP/dv).
    /// Matches Vanta DefaultVSD/DefaultPSD (PNCTX, DirectX normal maps) on all meshes including 2-UV walls/asphalt.
    /// </summary>
    private static Vector4[] ComputeUv0Tangents(Vector3[] positions, Vector3[] normals, Vector2[] uv0, ushort[] indices)
    {
        int vc = positions.Length;
        var result = new Vector4[vc];
        var tAcc = new Vector3[vc];
        var bAcc = new Vector3[vc];

        if (uv0 != null && uv0.Length >= vc && indices != null)
        {
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int i0 = indices[t], i1 = indices[t + 1], i2 = indices[t + 2];
                if ((uint)i0 >= (uint)vc || (uint)i1 >= (uint)vc || (uint)i2 >= (uint)vc)
                    continue;
                Vector3 e1 = positions[i1] - positions[i0];
                Vector3 e2 = positions[i2] - positions[i0];
                float du1 = uv0[i1].X - uv0[i0].X;
                float dv1 = uv0[i1].Y - uv0[i0].Y;
                float du2 = uv0[i2].X - uv0[i0].X;
                float dv2 = uv0[i2].Y - uv0[i0].Y;
                float det = du1 * dv2 - du2 * dv1;
                if (MathF.Abs(det) < 1e-10f || !float.IsFinite(det))
                    continue;
                float inv = 1f / det;
                Vector3 tan = (e1 * dv2 - e2 * dv1) * inv;
                Vector3 bitan = (e2 * du1 - e1 * du2) * inv;
                if (!float.IsFinite(tan.X) || !float.IsFinite(tan.Y) || !float.IsFinite(tan.Z))
                    continue;
                tAcc[i0] += tan; tAcc[i1] += tan; tAcc[i2] += tan;
                bAcc[i0] += bitan; bAcc[i1] += bitan; bAcc[i2] += bitan;
            }
        }

        for (int v = 0; v < vc; v++)
        {
            Vector3 n = normals[v];
            if (n.LengthSquared() < 1e-8f) n = Vector3.UnitZ;
            Vector3 t = tAcc[v] - n * Vector3.Dot(n, tAcc[v]);
            float lenSq = t.LengthSquared();
            if (lenSq > 1e-8f)
            {
                t *= 1f / MathF.Sqrt(lenSq);
                float w = Vector3.Dot(Vector3.Cross(n, t), bAcc[v]) < 0f ? -1f : 1f;
                result[v] = new Vector4(t, w);
            }
            else
            {
                Vector3 fallback = MathF.Abs(n.X) < 0.9f
                    ? Vector3.Cross(n, Vector3.UnitX)
                    : Vector3.Cross(n, Vector3.UnitY);
                float fl = fallback.Length();
                fallback = fl > 1e-6f ? fallback / fl : Vector3.UnitX;
                result[v] = new Vector4(fallback, 1f);
            }
        }
        return result;
    }

    public static Piece BuildPiece(
        Gta6DecodedDrawable drawable,
        Func<ulong, Texture> textureResolver = null,
        IReadOnlyDictionary<ulong, RPF9.Rpf9FileEntry> texturesByHash = null,
        Gta6EmbeddedTexture vehiclePreviewPalette = null,
        bool? previewTwoLayer = null, bool? previewGroundUv = null, bool? previewFourLayer = null, bool? previewGroundNormals = null, bool? previewGroundHeight = null, bool? previewGroundDecalTint = null, bool? previewPropTint = null, bool? previewGroundTint = null, bool? previewBowlingWear = null, bool? previewAlbedoSrgb = null, bool? previewStandardDirt = null, bool? previewAuthoredBump = null, bool? previewDirtRgNormals = null, bool? previewDirtProperties = null, bool? previewBatchDirt = null, bool? previewDirtSecondaryTint = null, bool? previewDirtUv = null, bool? previewDirtVertexMask = null, bool? previewAlphaCutout = null, bool? previewCutoutPassSplit = null, bool? previewDirtColorSpace = null, bool? previewCutoutSingleSampleDepth = null, bool? previewCutoutSingleSampleClip = null, bool? previewStandardPrimaryPbr = null,
        Func<Gta6DecodedGeometry, Gta6EmbeddedTexture> vehiclePartLook = null,
        Func<Gta6DecodedGeometry, Texture> geometryAlbedo = null)
    {
        bool allowTwoLayer = previewTwoLayer ?? (Environment.GetEnvironmentVariable("VANTA_ENABLE_TWO_LAYER") == "1"
            && Environment.GetEnvironmentVariable("VANTA_DISABLE_TWO_LAYER") != "1");
        bool allowGroundUv = previewGroundUv ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_UV") == "1";
        bool allowFourLayer = previewFourLayer ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_FOUR_LAYER") == "1";
        string groundNormalOption = Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_NORMALS");
        bool allowGroundNormals = previewGroundNormals ?? groundNormalOption == "1";
        bool allowVerifiedDecalNormal = previewGroundNormals ?? groundNormalOption != "0";
        bool allowGroundHeight = previewGroundHeight ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_HEIGHT") == "1";
        bool allowGroundDecalTint = previewGroundDecalTint ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_DECAL_TINT") == "1";
        bool allowGroundDecalSrgb = allowGroundDecalTint
            && Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_DECAL_SRGB") == "1";
        bool allowPropTint = previewPropTint ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_PROP_TINT") == "1";
        bool previewJasonGlass = Environment.GetEnvironmentVariable("VANTA_PREVIEW_JASON_GLASS") == "1";
        bool previewJasonFloorNormal = Environment.GetEnvironmentVariable("VANTA_PREVIEW_JASON_FLOOR_NORMAL") == "1";
        bool allowGroundTint = previewGroundTint ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_TINT") == "1";
        bool allowBowlingWear = previewBowlingWear ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_BOWLING_WEAR") == "1";
        if (drawable == null || drawable.Geometries.Count == 0)
            return null;

        bool allowStandardPrimaryPbr = previewStandardPrimaryPbr ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_STANDARD_PRIMARY_PBR") == "1";
        bool allowStandardDirt = previewStandardDirt ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_STANDARD_DIRT") == "1";
        bool allowAuthoredBump = previewAuthoredBump ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_AUTHORED_BUMP") == "1";
        bool allowDirtRgNormals = previewDirtRgNormals ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_DIRT_RG_NORMALS") == "1";
        bool allowDirtProperties = previewDirtProperties ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_DIRT_PROPERTIES") == "1";
        bool allowBatchDirt = previewBatchDirt ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_BATCH_DIRT") == "1";
        bool allowDirtSecondaryTint = previewDirtSecondaryTint ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_DIRT_SECONDARY_TINT") == "1";
        bool allowDirtUv = previewDirtUv ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_DIRT_UV") == "1";
        bool allowDirtVertexMask = previewDirtVertexMask ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_DIRT_VERTEX_MASK") == "1";
        bool allowAlphaCutout = previewAlphaCutout ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_ALPHA_CUTOUT") == "1";
        bool allowCutoutPassSplit = allowAlphaCutout &&
            (previewCutoutPassSplit ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_CUTOUT_PASS_SPLIT") == "1");
        bool allowDirtColorSpace = previewDirtColorSpace ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_DIRT_COLORSPACE") == "1";
        bool allowCutoutSingleSampleClip = allowCutoutPassSplit &&
            (previewCutoutSingleSampleClip ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_CUTOUT_MSAA1_CLIP") == "1");
        bool allowCutoutSingleSampleDepth = allowCutoutPassSplit && !allowCutoutSingleSampleClip &&
            (previewCutoutSingleSampleDepth ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_CUTOUT_MSAA1_DEPTH") == "1");
        // Real Rpf9FileManager resolves a fresh Texture on every call. Keep the
        // identity check for authored batch albedo meaningful within this build,
        // without a global cache or changing the non-preview loading path.
        if (allowStandardDirt && (allowBatchDirt || allowDirtColorSpace) && textureResolver != null)
        {
            var resolve = textureResolver;
            var resolved = new Dictionary<ulong, Texture>();
            textureResolver = hash =>
            {
                if (!resolved.TryGetValue(hash, out var texture))
                    resolved[hash] = texture = resolve(hash);
                return texture;
            };
        }
        Texture bowlingWear = null;
        bool allowAlbedoSrgb = previewAlbedoSrgb ?? Environment.GetEnvironmentVariable("VANTA_PREVIEW_ALBEDO_SRGB") == "1";
        var srgbAlbedos = allowAlbedoSrgb || allowDirtColorSpace ? new Dictionary<ulong, Texture>() : null;
        var baseLayout = new VertexLayout("PNCTX");
        var layeredLayout = new VertexLayout("PNCCCTTTX");
        var byLod = new SortedDictionary<int, List<Mesh>>();

        for (int i = 0; i < drawable.Geometries.Count; i++)
        {
            var g = drawable.Geometries[i];
            int vc = g.Positions.Length;
            if (vc == 0 || g.Indices.Length < 3)
                continue;

            drawable.ShaderRecords.TryGetValue(g.ShaderIndex, out var shaderRec);
            uint effectHash = shaderRec?.EffectHash ?? 0u;
            // prop_batch_slod has no diffuse sampler. Its distant meshes carry palette indices.
            bool isBatchSlod = effectHash == 0x6585E65Du;
            bool isRegionTintSlod = effectHash == 0xF3D0A43Au;
            bool isStandardDirt = effectHash == MaterialRoles.StandardDirtEffect;
            bool isBatchDirtPreview = allowBatchDirt && effectHash == MaterialRoles.PropBatchDirtEffect;
            // Skip non-visible helper shaders (windshield_wipermask, vehicle_water_stencil)
            if (effectHash == 0xBD71BDBFu || effectHash == 0xFC34F08Bu)
                continue;

            var shaderFx = shaderRec != null
                ? Vanta.Games.GTA6.Integration.Materials.MaterialsIntegration.Db?.Find(effectHash)
                : null;
            string fxLower = shaderFx?.Name?.ToLowerInvariant() ?? "";
            // Skip baked lightmap overlays (no albedo) and octahedral imposter shaders (need custom billboard VS)
            if (fxLower.Contains("lightmap") || fxLower.Contains("imposter"))
                continue;

            // Named foliage and architecture use their effect's coverage even when the bucket has other bits set.
            bool is2LyrOrTerrain = fxLower.Contains("4lyr") || fxLower.Contains("2lyr") || fxLower.Contains("terrain");
            bool isOpaqueMultilayer = is2LyrOrTerrain && !fxLower.Contains("decal") && !fxLower.Contains("cutout") && !fxLower.Contains("alpha");
            bool isOpaqueArch = fxLower.Contains("standard_window") || fxLower.Contains("standard_interior") || fxLower.Contains("2lyr_interior");
            bool isFoliage = fxLower.StartsWith("trees", StringComparison.Ordinal)
                || fxLower.StartsWith("grass_batch", StringComparison.Ordinal) || fxLower == "standard_foliage";
            bool isDecal = !isOpaqueMultilayer && !isOpaqueArch
                && (fxLower.Contains("decal") || fxLower == "distance_map" || (!isFoliage && (g.RenderBucket & 0x04) != 0));
            if (isDecal && (fxLower.Contains("normal_only")
                || fxLower.Contains("amb_only")
                || fxLower.Contains("decal_glue")
                || fxLower.Contains("shadow_only")
                || fxLower.Contains("decal_heightmap")))
                continue;
            bool isCutout = !isOpaqueArch && !isDecal
                && (isFoliage || (!isOpaqueMultilayer && ((g.RenderBucket & 0x08) != 0 || fxLower.Contains("cutout"))));
            bool isGlass = fxLower.Contains("glass") && !fxLower.Contains("looking_glass_tube");
            // The ghost is drawn solid: blended, the plain body under its clothes shows through.
            bool isGhost = effectHash == 0xB8916043u; // ped_standard_emissive_layer_alpha
            bool isAlpha = !isGhost && !isOpaqueMultilayer && !isOpaqueArch && !isDecal && !isCutout && ((g.RenderBucket & 0x02) != 0 || isGlass || fxLower.Contains("water") || fxLower.Contains("alpha"));

            // Resolve textures before building vertex data so missing-albedo decals can be skipped cleanly
            Texture albedo = null, normal = null;
            Texture standardProperties = null;
            Texture srgbCandidate = null;
            EtpfTextureInfo srgbInfo = null;
            ulong srgbHash = 0;
            EtpfTextureInfo groundDecalAlbedoInfo = null;
            Texture vehicleTintTexture = null;
            Gta6EmbeddedTexture vehiclePalette = null;
            var vehiclePreviewMaterial = Gta6VehicleMaterialPreview.Material.None;
            string albedoFmtKind = null;
            Gta6EmbeddedTexture tintPalette = null;
            if (drawable.ShaderSamplers.TryGetValue(g.ShaderIndex, out var samplers) && samplers.Count > 0)
            {
                // Find embedded tint palette (param hash 0x2C8D7182 = tintpalettetex), skipping wheel/tyre placeholder palettes
                bool isWheelPlaceholder = effectHash == 0xC5CDBDD2u || effectHash == 0x99AD6FC9u || effectHash == 0xB994D670u;
                if (!isWheelPlaceholder && shaderRec?.ParamHashes != null && drawable.EmbeddedTextures != null && drawable.EmbeddedTextures.Count > 0)
                {
                    for (int pi = 0; pi < shaderRec.ParamHashes.Length; pi++)
                    {
                        if (shaderRec.ParamHashes[pi] == 0x2C8D7182u &&
                            samplers.TryGetValue(pi, out ulong palHash) &&
                            drawable.EmbeddedTextures.TryGetValue(palHash, out var pal) &&
                            pal.Height == 1 && pal.Width > 0 && pal.Rgba != null && pal.Rgba.Length >= pal.Width * 4)
                        {
                            tintPalette = WithoutMarkerColours(pal);
                            break;
                        }
                    }
                }

                if (textureResolver != null)
                {
                    uint effId = drawable.ShaderEffects.TryGetValue(g.ShaderIndex, out var eid) ? eid : 0u;
                    var byEffect = Gta6ShaderResolver.ClassifyByEffect(shaderRec, samplers);
                    var pbr = byEffect ?? Gta6ShaderResolver.ClassifySlots(effId, samplers, texturesByHash);

                    ulong albedoHash = pbr.AlbedoHash;
                    ulong normalHash = pbr.NormalHash;
                    // This panel declares a linear luminance texture as its primary diffuse.
                    bool verifiedPanelLuminance = drawable.Name == "prop_am_ld_ui_1mx1m"
                        && effectHash == 0xF119F925u && albedoHash == 0x34DFA9CBBB6ED58AUL;

                    EtpfTextureInfo authoredAlphaCutout = null;
                    // Guard against binding a BC5 normal map or BC4 single-channel mask into Albedo
                    if (albedoHash != 0 && texturesByHash != null && texturesByHash.TryGetValue(albedoHash, out var aEntry) && aEntry.TextureInfo != null)
                    {
                        var aFmt = Gta6TextureDecoder.LookupFormat(aEntry.TextureInfo.FormatCode, 0, aEntry.TextureInfo.Width, aEntry.TextureInfo.Height);
                        albedoFmtKind = aFmt.Kind;
                        if (aFmt.Kind == "BC5")
                        {
                            if (normalHash == 0) normalHash = albedoHash;
                            albedoHash = 0;
                            albedoFmtKind = null;
                        }
                        else if (allowAlphaCutout && aFmt.Kind == "A8" &&
                            AlphaCutoutPreview.IsEligible(drawable.Name, effectHash, isCutout, shaderRec, samplers, albedoHash, aEntry.TextureInfo))
                        {
                            authoredAlphaCutout = aEntry.TextureInfo;
                        }
                        else if (!(verifiedPanelLuminance && aEntry.TextureInfo.DxgiFormat == 61u)
                            && aFmt.Kind is ("BC4" or "A8" or "R8" or "RG8" or "R16" or "R16F" or "R32F" or "RG16F"))
                        {
                            albedoHash = 0;
                            albedoFmtKind = null;
                        }
                    }

                    // Guard against binding a non-normal texture (mask, sRGB, BC7/BC3 diffuse, tiny default) into NormalMap
                    if (normalHash != 0 && texturesByHash != null && texturesByHash.TryGetValue(normalHash, out var nEntry) && nEntry.TextureInfo != null)
                    {
                        var nti = nEntry.TextureInfo;
                        var nFmt = Gta6TextureDecoder.LookupFormat(nti.FormatCode, 0, nti.Width, nti.Height);
                        uint nDxgi = nti.DxgiFormat;
                        bool isSrgb = nDxgi is 29u or 72u or 75u or 78u or 91u or 99u;
                        // Allow verified linear BC7 normals for the exact materials that use them.
                        bool verifiedDecalNormal = fxLower == "terrain_decal_ground"
                            && normalHash == 0x65409E60A9245489UL && nDxgi == 98u && nFmt.Kind == "BC7"
                            && (allowGroundNormals || (allowVerifiedDecalNormal
                                && drawable.Name == "s11_w05_012_hd" && g.ShaderIndex == 66));
                        // The interior floor's declared bump map uses the same linear BC7 storage.
                        bool previewFloorNormal = previewJasonFloorNormal
                            && drawable.Name == "ky35_hse1b_house_shell" && g.ShaderIndex == 6
                            && fxLower == "standard_2lyr" && normalHash == 0x7EBECA6CD5DF2763UL
                            && nDxgi == 98u && nFmt.Kind == "BC7";
                        bool verifiedBottleNormal = drawable.Name == "prop_am_soda_ecola_bottle_01c"
                            && g.ShaderIndex == 0 && fxLower == "standard_doublesided"
                            && normalHash == 0x20EAC7121280F80CUL && nDxgi == 98u && nFmt.Kind == "BC7";
                        bool validNormal = nti.Width >= 16 && nti.Height >= 16
                            && !isSrgb && nDxgi != 84u
                            && (nFmt.Kind == "BC5" || nFmt.Kind == "BC1" || nFmt.Kind == "RG8" || verifiedDecalNormal || previewFloorNormal || verifiedBottleNormal)
                            && (normalHash != albedoHash || nFmt.Kind == "BC5");
                        if (!validNormal)
                            normalHash = 0;
                    }
                    else if (normalHash != 0 && normalHash == albedoHash)
                    {
                        normalHash = 0;
                    }

                    albedo = albedoHash != 0 ? textureResolver(albedoHash) : null;
                    if (authoredAlphaCutout != null)
                        albedo = AlphaCutoutPreview.ValidateExpanded(albedo, authoredAlphaCutout);
                    if (allowGroundDecalSrgb && drawable.Name == "s11_w05_012_hd" && fxLower == "terrain_decal_ground"
                        && g.GeomIndex == 74 && g.ShaderIndex == 66 && albedoHash == 0x298027C7DCA2A817UL
                        && texturesByHash != null && texturesByHash.TryGetValue(albedoHash, out var decalEntry))
                        groundDecalAlbedoInfo = decalEntry.TextureInfo;
                    // Isolated colour-space A/B test: only an explicitly declared primary diffuse
                    // on an opaque, unskinned, untinted standard material is eligible.
                    if (allowAlbedoSrgb && albedo != null && fxLower == "standard"
                        && !isDecal && !isAlpha && !isCutout && !g.HasSkinning
                        && byEffect != null && shaderRec?.ParamHashes != null
                        && Array.IndexOf(shaderRec.ParamHashes, 0xC8E8C282u) is int primarySlot && primarySlot >= 0
                        && samplers.TryGetValue(primarySlot, out var primaryHash) && primaryHash == albedoHash
                        && texturesByHash != null && texturesByHash.TryGetValue(albedoHash, out var srgbEntry))
                    {
                        srgbCandidate = albedo;
                        srgbInfo = srgbEntry.TextureInfo;
                        srgbHash = albedoHash;
                    }
                    if (verifiedPanelLuminance)
                    {
                        albedo = albedo is { Format: TextureFormat.L8, Width: 512, Height: 512, Depth: 1, IsCube: false,
                            Data.Length: >= 512 * 512 }
                            ? Texture.CreateRGBFromA8(albedo)
                            : null;
                    }
                    normal = normalHash != 0 ? textureResolver(normalHash) : null;
                    if (allowStandardPrimaryPbr && fxLower == "standard" && !isDecal && !isAlpha && !isCutout
                        && !g.HasSkinning && g.Uv0?.Length == vc && byEffect != null
                        && drawable.StandardPrimaryPbrControls.Contains(g.ShaderIndex)
                        && albedo != null && normal != null && texturesByHash != null)
                        standardProperties = StandardPrimaryPbrPreview.Resolve(shaderRec,samplers,albedoHash,normalHash,textureResolver,texturesByHash);

                    vehiclePalette = vehiclePreviewPalette ?? tintPalette;
                    // Vehicle part colours: a 256-entry look indexed by the part id in vertex colour alpha.
                    if (g.Colors0 != null && vehiclePartLook?.Invoke(g) is { Width: 256, Height: 1 } partLook)
                    {
                        vehiclePalette = partLook;
                        vehiclePreviewMaterial = Gta6VehicleMaterialPreview.Material.Parts;
                        albedo = Gta6VehicleMaterialPreview.GetAlbedo(vehiclePreviewMaterial, albedo);
                        vehicleTintTexture = GetIndexedTintTexture(partLook);
                    }
                    else if (g.Colors0 != null)
                    {
                        vehiclePreviewMaterial = Gta6VehicleMaterialPreview.Classify(effectHash, albedoHash, vehiclePalette);
                        if (vehiclePreviewMaterial != Gta6VehicleMaterialPreview.Material.None)
                        {
                            albedo = Gta6VehicleMaterialPreview.GetAlbedo(vehiclePreviewMaterial, albedo);
                            vehicleTintTexture = GetIndexedTintTexture(vehiclePalette);
                        }
                    }

                    if (albedo != null && albedoHash == Gta6WindowPreview.CurtainAtlasHash && fxLower == "standard_2lyr_interior")
                    {
                        int slot = Array.IndexOf(shaderRec.ParamHashes, Gta6WindowPreview.InteriorDiffuseParameter);
                        if (slot >= 0 && samplers.TryGetValue(slot, out var interiorHash) && interiorHash != 0)
                            albedo = Gta6WindowPreview.Apply(albedo, textureResolver(interiorHash));
                    }

                    if (isOpaqueArch && (albedo == null || albedo.IsCube || albedo.Depth > 1))
                    {
                        albedo = null;
                        foreach (var binding in shaderFx.Textures)
                        {
                            if (binding.Dimension == 2 || binding.IsArray || MaterialRoles.Classify(binding) != MaterialRole.Albedo)
                                continue;
                            int index = Array.IndexOf(shaderRec.ParamHashes, binding.ParamHash);
                            if (index < 0 || !samplers.TryGetValue(index, out var hash) || hash == 0 ||
                                hash == albedoHash || hash == normalHash)
                                continue;
                            var alternate = textureResolver(hash);
                            if (alternate is { IsCube: false, Depth: 1 } &&
                                alternate.Format is not (TextureFormat.BC4 or TextureFormat.BC5))
                            {
                                albedo = alternate;
                                break;
                            }
                        }
                    }

                    // Fallback sampler scan when effect is unknown, or when a non-decal/non-water shader (e.g. signs*) has only unnamed params
                    bool allowFallback = !isBatchSlod && !isRegionTintSlod && !isStandardDirt && !isOpaqueArch && (byEffect == null
                        || (byEffect.Value.AlbedoHash == 0 && byEffect.Value.NormalHash == 0 && !isDecal && !fxLower.Contains("water")));
                    if (allowFallback && albedo == null && normal == null)
                    {
                        foreach (var kv in samplers)
                        {
                            string candKind = null;
                            if (texturesByHash != null && texturesByHash.TryGetValue(kv.Value, out var fe) && fe.TextureInfo != null)
                            {
                                var f = Gta6TextureDecoder.LookupFormat(fe.TextureInfo.FormatCode, 0, fe.TextureInfo.Width, fe.TextureInfo.Height);
                                candKind = f.Kind;
                                if (f.Kind != "BC1" && f.Kind != "BC3" && f.Kind != "BC7")
                                    continue;
                            }
                            albedo = textureResolver(kv.Value);
                            if (albedo != null)
                            {
                                albedoFmtKind = candKind;
                                break;
                            }
                        }
                    }
                }
            }

            // A geometry's own picture (vehicle stickers, plates) replaces the material's colours and tints.
            if (geometryAlbedo?.Invoke(g) is { } ownAlbedo)
            {
                albedo = ownAlbedo; albedoFmtKind = null;
                vehicleTintTexture = null; tintPalette = null; vehiclePreviewMaterial = Gta6VehicleMaterialPreview.Material.None;
            }

            // Skip untextured water-system meshes, decals, cutouts, and non-glass alpha sheets:
            // without a base colour texture they render as flat opaque white/grey triangles (e.g. drawbridge water sheets,
            // billboard/imposter cards, and ground decals). Keep untextured glass which uses dark semi-transparent fallback.
            if (textureResolver != null && albedo == null &&
                (isDecal || isCutout || (isAlpha && !isGlass) || fxLower.Contains("water")))
                continue;

            // Preserve vertex alpha (COLOR0.a) on decals & alpha meshes when vertices carry an alpha fade ramp
            bool useVertexAlpha = false;
            if ((isDecal || isAlpha) && g.Colors0 != null && vehiclePreviewMaterial != Gta6VehicleMaterialPreview.Material.Decal)
            {
                byte minA = 255, maxA = 0;
                for (int v = 0; v < vc; v++)
                {
                    byte a = (byte)(g.Colors0[v] >> 24);
                    if (a < minA) minA = a;
                    if (a > maxA) maxA = a;
                }
                useVertexAlpha = minA < 255 && maxA > 0;
            }

            // Keep the conservative opaque-ground suppression, but BC1 can encode binary alpha.
            if (isDecal && is2LyrOrTerrain && albedoFmtKind == "BC1" && !useVertexAlpha
                && !DecalCoveragePreview.HasMixedBc1Coverage(albedo))
                continue;

            float decalNormalBias = isDecal ? 0.006f : 0f;
            byte[] palRgba = tintPalette?.Rgba;
            int palWidth = tintPalette?.Width ?? 0;
            bool untexturedGlass = isGlass && albedo == null;
            // The intact Key Lento house uses a byte in COLOR0.b to index this palette's first 256 texels.
            // DefaultShader mode 1 expects that index and samples TintMap, rather than accepting pre-baked RGB.
            bool useHouseTint = string.Equals(drawable.Name, "ky_35_playerhousec_01_a", StringComparison.OrdinalIgnoreCase)
                && tintPalette is { Hash: 0xCB5485427CF9D51DUL, Width: >= 256 }
                && g.Colors0 != null && albedo != null && !isAlpha && !isDecal && !isCutout
                && effectHash is 0x77D8AB27u or 0xB217B263u; // standard_2lyr / standard_2lyr_pxm
            bool useBatchSlodTint = isBatchSlod && g.Colors0 != null &&
                tintPalette is { Height: 1, Width: > 0 and <= 256 } && palRgba?.Length == palWidth * 4;
            // standard_dirt declares a compact indexed tint palette. Its diffuse may be
            // unavailable in the local texture stores; use a neutral base only for this
            // opaque, unskinned, validated palette preview (not full dirt shading).
            bool useStandardDirtTint = isStandardDirt
                && textureResolver != null && !g.HasSkinning && !isAlpha && !isDecal && !isCutout
                && tintPalette is { Height: 1, Width: > 0 and <= 256 }
                && palRgba?.Length == palWidth * 4 && g.Colors0?.Length == vc
                && Array.TrueForAll(g.Colors0, c =>
                {
                    int index = (int)((c >> 16) & 255u);
                    if (index >= palWidth) return false;
                    int offset = index * 4;
                    return (palRgba[offset] | palRgba[offset + 1] | palRgba[offset + 2]) != 0;
                });
            if (useStandardDirtTint && albedo == null)
                albedo = BatchSlodWhite;
            // The batch shader shares the original mesh shader with standard_dirt.
            // Require the existing palette opt-in and validate every index before
            // combining the indexed palette with the experimental dual-UV pass.
            bool validBatchDirtTint = isBatchDirtPreview && allowPropTint
                && !g.HasSkinning && !isAlpha && !isDecal && !isCutout
                && tintPalette is { Height: 1, Width: > 0 and <= 256 }
                && palRgba?.Length == palWidth * 4 && g.Colors0?.Length == vc
                && Array.TrueForAll(g.Colors0, c =>
                {
                    int index = (int)((c >> 16) & 255u);
                    if (index >= palWidth) return false;
                    int offset = index * 4;
                    return (palRgba[offset] | palRgba[offset + 1] | palRgba[offset + 2]) != 0;
                });
            // The default VS reads COLOR0.b as an index into TintMap.
            // Preview compact palettes only for the prop effect families with that known contract.
            bool usePropTint = tintPalette is { Height: 1, Width: > 0 }
                && g.Colors0?.Length == vc && albedo != null
                && Array.TrueForAll(g.Colors0, c => ((c >> 16) & 255u) < (uint)palWidth)
                && (useStandardDirtTint || IsVerifiedPropTint(drawable.Name, fxLower, tintPalette.Hash)
                    || (allowPropTint && palWidth <= 256 && !isCutout && !isDecal
                        && fxLower is "prop_batch_dirt" or "prop_batch_retroreflection_dirt"
                            or "prop_batch_retroreflection" or "prop_batch_standard_alpha"
                        && Array.TrueForAll(g.Colors0, c =>
                        {
                            int offset = (int)((c >> 16) & 255u) * 4;
                            return (palRgba[offset] | palRgba[offset + 1] | palRgba[offset + 2]) != 0;
                        })));
            // Keep the authored multi-row palette scoped to the verified asset and material.
            bool useGroundDecalTint = allowGroundDecalTint && isDecal && useVertexAlpha
                && drawable.Name == "s11_w05_012_hd" && fxLower == "terrain_decal_ground"
                && tintPalette is { Hash:0x972A68A3CC40764FUL, Height:1, Width:1024 }
                && g.Colors0?.Length == vc && albedo != null
                && palRgba?.Length == palWidth*4
                && Array.TrueForAll(g.Colors0,c=>((c>>16)&255u)>=250u);
            // The default VS/PS expects an actual TintMap to apply RGB to a textured decal.
            // A pre-baked RGB vertex by itself is ignored in ColourTintMode=1. Limit this
            // path to an explicitly declared, decoded one-row palette with existing byte indices.
            // Preserve the established sentinel/missing-index behavior and decal fade separately.
            bool useCompactDecalTint = isDecal && !useGroundDecalTint && !usePropTint && !g.HasSkinning
                && vehiclePreviewMaterial == Gta6VehicleMaterialPreview.Material.None && vehicleTintTexture == null
                && tintPalette is { Height: 1, Width: > 0 and <= 256 }
                && palRgba?.Length == palWidth * 4 && g.Colors0?.Length == vc && albedo != null;
            Texture indexedTintTexture = useGroundDecalTint
                ? GroundDecalTintTextures.GetValue(tintPalette, static src => CreateIndexedTintTexture(src, GroundDecalTintRows))
                : useHouseTint || useBatchSlodTint || usePropTint ? GetIndexedTintTexture(tintPalette)
                : useCompactDecalTint ? CompactDecalTintTextures.GetValue(tintPalette, static src => DecalPalettePreview.Create(src)) : null;
            if (DiagnosticPaletteSrgb && indexedTintTexture is { Format: TextureFormat.A8R8G8B8 }
                && (drawable.Name, fxLower, tintPalette.Hash) is
                    ("prop_am_container_flatrack_lowered", "standard_dirt", 0x3F733C7970193340UL)
                    or ("prop_am_construction_chute_01b", "prop_batch_dirt", 0x59AB5DF391A270FCUL))
            {
                indexedTintTexture = DiagnosticSrgbPalettes.GetValue(indexedTintTexture, static src =>
                    Texture.Create(src.Name, src.Width, src.Height, TextureFormat.A8R8G8B8SRGB,
                        src.Data, genmips: false, TextureSamplerPreset.PointClamp));
            }
            if (useGroundDecalTint && groundDecalAlbedoInfo is { DxgiFormat: 72u })
                albedo = AlbedoColorSpacePreview.RestoreSrgb(albedo, groundDecalAlbedoInfo);
            if (srgbCandidate != null && ReferenceEquals(albedo, srgbCandidate)
                && indexedTintTexture == null && vehicleTintTexture == null
                && vehiclePreviewMaterial == Gta6VehicleMaterialPreview.Material.None)
            {
                if (!srgbAlbedos.TryGetValue(srgbHash, out var corrected))
                {
                    corrected = AlbedoColorSpacePreview.RestoreSrgb(albedo, srgbInfo);
                    srgbAlbedos[srgbHash] = corrected;
                }
                albedo = corrected;
            }
            if (useBatchSlodTint)
                albedo = BatchSlodWhite;
            Texture layer2 = null, blendMask = null;
            TwoLayerBlendParameters blend = default;
            bool layered = false;
            if (allowTwoLayer && string.Equals(drawable.Name, "ky_35_playerhousec_01_a", StringComparison.OrdinalIgnoreCase)
                && fxLower == "standard_2lyr" && !isAlpha && !isDecal && !isCutout
                && !g.HasSkinning && g.Uv0?.Length == vc && g.Uv1?.Length == vc && g.Colors1?.Length == vc
                && textureResolver != null && albedo != null
                && drawable.TwoLayerParameters.TryGetValue(g.ShaderIndex, out blend)
                && drawable.ShaderSamplers.TryGetValue(g.ShaderIndex, out var layerSamplers)
                && LayeredMaterialBindings.Resolve(shaderFx, shaderRec.ParamHashes, layerSamplers) is { } bindings
                && bindings.Layers[0].Albedo != 0 && bindings.Layers[1].Albedo != 0 && bindings.BlendMask != 0
                && Vanta.Core.Shaders.VantaTwoLayerShader.Bytecode != null)
            {
                layer2 = textureResolver(bindings.Layers[1].Albedo);
                blendMask = textureResolver(bindings.BlendMask);
                layered = layer2 is { IsCube: false, Depth: 1 } && blendMask is { IsCube: false, Depth: 1 };
            }
            FourLayerUvParameters fourUv = default;
            Texture[] fourTextures = null;
            bool four = false;
            // A decoded, enabled DPM switch identifies authored height blending outside the initial QA tiles.
            bool hasActiveHeight = drawable.FourLayerHeight.TryGetValue(g.ShaderIndex, out var height)
                && height.Enabled != Vector4.Zero;
            if (allowFourLayer && !layered && !isDecal && !isCutout && !isAlpha && !g.HasSkinning
                && (hasActiveHeight || drawable.Name is "s11_w05_012_hd" or "s11_w05_013_hd" or "s02_w01_016_hd")
                && g.Uv0?.Length == vc && g.Uv1?.Length == vc && g.Colors1?.Length == vc
                && drawable.FourLayerUv.TryGetValue(g.ShaderIndex, out fourUv) && fourUv.SupportsAllLayers()
                && textureResolver != null && shaderRec?.ParamHashes != null
                && drawable.ShaderSamplers.TryGetValue(g.ShaderIndex, out var fourSamplers)
                && LayeredMaterialBindings.Resolve(shaderFx, shaderRec.ParamHashes, fourSamplers) is { Layers.Count: 4 } fourBindings
                && Vanta.Core.Shaders.VantaFourLayerShader.Bytecode != null)
            {
                var layers = fourBindings.Layers;
                if (layers[0].Albedo != 0 && layers[1].Albedo != 0 && layers[2].Albedo != 0 &&
                    layers[3].Albedo != 0 && fourBindings.Lookup != 0)
                {
                    var a0 = textureResolver(layers[0].Albedo);
                    var a1 = textureResolver(layers[1].Albedo);
                    var a2 = textureResolver(layers[2].Albedo);
                    var a3 = textureResolver(layers[3].Albedo);
                    var lookup = textureResolver(fourBindings.Lookup);
                    bool Valid(Texture t) => t is { IsCube: false, Depth: 1, Width: > 0, Height: > 0 };
                    four = Valid(a0) && Valid(a1) && Valid(a2) && Valid(a3) && Valid(lookup);
                    if (four)
                    {
                        fourTextures = [a0, normal, null, lookup, null, a1, a2, a3];
                        if (allowGroundNormals && fourUv.First.X > 0 && fourUv.First.Y > 0)
                        {
                            var normals = new Texture[4];
                            for (int k=0;k<4;k++)
                            {
                                if (!fourUv.UsesFirst(k) || layers[k].Normal == 0) continue;
                                var nt=textureResolver(layers[k].Normal);
                                if (Valid(nt) && nt.Format is TextureFormat.BC1 or TextureFormat.BC5 or TextureFormat.BC7)
                                    normals[k]=nt;
                            }
                            fourTextures=[.. fourTextures, .. normals];
                        }
                        if (allowGroundHeight && hasActiveHeight
                            && height.TryCreateGpuResources(fourBindings, textureResolver, drawable.Name + "_sh" + g.ShaderIndex) is { } heightMaps)
                        {
                            if (fourTextures.Length == 8) Array.Resize(ref fourTextures,12);
                            fourTextures=[.. fourTextures, .. heightMaps];
                        }
                        if (allowGroundTint && g.Colors0?.Length == vc
                            && drawable.FourLayerTint.TryGetValue(g.ShaderIndex, out var tint)
                            && tint.TryCreateGpuResources(fourBindings, textureResolver, drawable.Name + "_sh" + g.ShaderIndex) is { } tintResources)
                        {
                            Array.Resize(ref fourTextures, 19);
                            for (int k = 0; k < 4; k++) fourTextures[12 + k] ??= tintResources[k];
                            fourTextures[17] = tintResources[4];
                            fourTextures[18] = tintResources[5];
                        }
                    }
                }
            }
            // Two independent diffuse inputs; keep UV0 and its tangent frame intact.
            // Only the verified standard_dirt binding family is eligible.
            Texture dirtSecondary = null;
            Texture dirtProperties = null;
            Texture dirtSecondaryControl = null;
            bool dirtRgNormal = false;
            if (allowStandardDirt && (isStandardDirt || isBatchDirtPreview) && !layered && !four
                && !isAlpha && !isCutout && !isDecal && !g.HasSkinning
                && g.Uv0?.Length == vc && g.Uv1?.Length == vc
                && textureResolver != null && StandardDirtBindings.IsColor2D(albedo)
                && (tintPalette == null || indexedTintTexture != null)
                && vehiclePreviewMaterial == Gta6VehicleMaterialPreview.Material.None
                && drawable.ShaderSamplers.TryGetValue(g.ShaderIndex, out var dirtSamplers)
                && StandardDirtBindings.Resolve(shaderRec,dirtSamplers) is { Secondary: not 0 } dirtBindings
                && dirtBindings.Secondary != dirtBindings.Primary
                // Batch preview requires the authored primary. A declared palette
                // must be resolved, validated, and bound through the indexed VS path.
                && (!isBatchDirtPreview || (dirtBindings.Primary != 0
                    && ReferenceEquals(albedo, textureResolver(dirtBindings.Primary))
                    && (dirtBindings.Palette == 0 ? tintPalette == null
                        : validBatchDirtTint && indexedTintTexture != null
                            && tintPalette.Hash == dirtBindings.Palette)))
                && Vanta.Core.Shaders.VantaStandardDirtShader.Bytecode != null)
            {
                var secondary = textureResolver(dirtBindings.Secondary);
                if (StandardDirtBindings.IsColor2D(secondary))
                {
                    dirtSecondary = secondary;
                    // Separate experiment: restore authored sRGB resource views only for
                    // the two explicit diffuse bindings of an active static dirt preview.
                    // A missing primary (including the bowling fallback) must not enter.
                    if (allowDirtColorSpace && drawable.Name.StartsWith("prop_am_", StringComparison.Ordinal)
                        && dirtBindings.Primary != 0 && !ReferenceEquals(albedo, BatchSlodWhite)
                        && ReferenceEquals(albedo, textureResolver(dirtBindings.Primary))
                        && texturesByHash != null && texturesByHash.ContainsKey(dirtBindings.Primary))
                    {
                        Texture Restore(ulong hash, Texture source)
                        {
                            if (!texturesByHash.TryGetValue(hash, out var entry)) return source;
                            if (!srgbAlbedos.TryGetValue(hash, out var restored))
                                srgbAlbedos[hash] = restored = AlbedoColorSpacePreview.RestoreSrgb(source, entry.TextureInfo);
                            return restored;
                        }
                        albedo = Restore(dirtBindings.Primary, albedo);
                        dirtSecondary = Restore(dirtBindings.Secondary, secondary);
                    }
                    if (isStandardDirt && allowDirtSecondaryTint && indexedTintTexture != null
                        && drawable.StandardDirtConstants.TryGetValue(g.ShaderIndex,out var controlParams)
                        && controlParams.PreviewSecondaryTintMask
                        && dirtBindings.SecondarySpecular != 0 && dirtBindings.SecondarySpecular != dirtBindings.Primary
                        && dirtBindings.SecondarySpecular != dirtBindings.Secondary && dirtBindings.SecondarySpecular != dirtBindings.Normal
                        && dirtBindings.SecondarySpecular != dirtBindings.Specular && dirtBindings.SecondarySpecular != dirtBindings.Palette
                        && texturesByHash != null && texturesByHash.TryGetValue(dirtBindings.SecondarySpecular,out var controlEntry)
                        && controlEntry.TextureInfo is { DxgiFormat: 98u, Slices: 1 } controlInfo)
                    {
                        var candidate = textureResolver(dirtBindings.SecondarySpecular);
                        if (candidate?.Format == TextureFormat.BC7 && StandardDirtBindings.IsColor2D(candidate)
                            && candidate.Width == controlInfo.Width && candidate.Height == controlInfo.Height)
                            dirtSecondaryControl = candidate;
                    }
                    // Keep raw linear properties out of the generic ParamsMap slot.
                    if (isStandardDirt && allowDirtProperties && dirtBindings.Specular != 0
                        && dirtBindings.Specular != dirtBindings.Primary && dirtBindings.Specular != dirtBindings.Secondary
                        && dirtBindings.Specular != dirtBindings.Normal && dirtBindings.Specular != dirtBindings.SecondarySpecular
                        && texturesByHash != null && texturesByHash.TryGetValue(dirtBindings.Specular, out var propsEntry)
                        && propsEntry.TextureInfo is { Slices: 1 } propsInfo)
                    {
                        var candidate = textureResolver(dirtBindings.Specular);
                        if (candidate != null && candidate.Width == propsInfo.Width && candidate.Height == propsInfo.Height
                            && StandardDirtPropertyPreview.IsCandidate(candidate,propsInfo.DxgiFormat))
                            dirtProperties = candidate;
                    }
                    // Keep recovery scoped to this opt-in family and the declared bumptex.
                    // Require original linear metadata and a conservative decoded-mip check.
                    if (allowDirtRgNormals && dirtBindings.Normal != 0
                        && dirtBindings.Normal != dirtBindings.Primary && dirtBindings.Normal != dirtBindings.Secondary
                        && dirtBindings.Normal != dirtBindings.Specular && dirtBindings.Normal != dirtBindings.SecondarySpecular
                        && texturesByHash != null && texturesByHash.TryGetValue(dirtBindings.Normal, out var dirtNormalEntry)
                        && dirtNormalEntry.TextureInfo is { DxgiFormat: 71u or 98u, Slices: 1 } dirtNormalInfo)
                    {
                        var candidate = textureResolver(dirtBindings.Normal);
                        if (candidate != null && candidate.Width == dirtNormalInfo.Width && candidate.Height == dirtNormalInfo.Height
                            && StandardDirtNormalPreview.IsCandidate(candidate,dirtNormalInfo.DxgiFormat))
                        {
                            normal = candidate;
                            dirtRgNormal = true;
                        }
                    }
                }
            }
            bool dirt = dirtSecondary != null;
            if (dirt || layered || four || indexedTintTexture != null || vehicleTintTexture != null || albedo == null
                || vehiclePreviewMaterial != Gta6VehicleMaterialPreview.Material.None) standardProperties = null;
            // Affine pixel-shader UV transform can be pre-applied before interpolation.
            // Only the secondary stream of this opt-in mesh is changed.
            Vector4? dirtUv = null;
            if (dirt && allowDirtUv && drawable.StandardDirtConstants.TryGetValue(g.ShaderIndex,out var uvParams)
                && uvParams.PreviewSecondaryUv is Vector4 transform
                && Array.TrueForAll(g.Uv1, uv => float.IsFinite(uv.X) && float.IsFinite(uv.Y)
                    && MathF.Abs(uv.X) <= 65536 && MathF.Abs(uv.Y) <= 65536))
                dirtUv = transform;
            var layout = layered || four || dirt ? layeredLayout : baseLayout;
            int stride = layout.Stride;
            // Experimental single-layer preview: use the original material transform
            // for the texture currently bound as layer 0. Do not alter lookup UVs
            // or other geometry; a complete four-layer shader is still required.
            Vector2[] renderUv = g.Uv0;
            // Isolated fallback experiment: the true primary albedo is unavailable, so the
            // neutral multiplier can use UV1 without changing any existing primary image.
            if (!dirt && allowBowlingWear && useStandardDirtTint && ReferenceEquals(albedo, BatchSlodWhite)
                && normal == null && !layered && !four && indexedTintTexture != null
                && drawable.Name == "prop_am_bowling_ball_01a"
                && tintPalette.Hash == BowlingWearPreview.PaletteHash && g.Uv1?.Length == vc
                && shaderRec?.ParamHashes != null
                && drawable.ShaderSamplers.TryGetValue(g.ShaderIndex, out var wearSamplers)
                && Array.IndexOf(shaderRec.ParamHashes, MaterialRoles.StandardDirtSecondaryDiffuse) is int wearSlot && wearSlot >= 0
                && wearSamplers.TryGetValue(wearSlot,out ulong wearHash) && wearHash == BowlingWearPreview.SecondaryHash)
            {
                bowlingWear ??= BowlingWearPreview.TryCreate(textureResolver(wearHash));
                if (bowlingWear != null)
                {
                    albedo = bowlingWear;
                    renderUv = g.Uv1;
                }
            }
            if (allowGroundUv && !layered && !four && !isDecal && !isCutout && !isAlpha && !g.HasSkinning
                && albedo != null && (drawable.Name is "s11_w05_012_hd" or "s11_w05_013_hd" or "s02_w01_016_hd")
                && drawable.FourLayerUv.TryGetValue(g.ShaderIndex, out var groundUv)
                && shaderRec?.ParamHashes != null
                && drawable.ShaderSamplers.TryGetValue(g.ShaderIndex, out var groundSamplers)
                && Array.IndexOf(shaderRec.ParamHashes, 0xce7b968eu) is int groundSlot && groundSlot >= 0
                && groundSamplers.TryGetValue(groundSlot, out ulong layerZeroHash) && layerZeroHash != 0
                && Gta6ShaderResolver.ClassifyByEffect(shaderRec, groundSamplers)?.AlbedoHash == layerZeroHash)
            {
                renderUv = groundUv.TryLayerZero(g.Uv0, g.Uv1, vc) ?? g.Uv0;
            }
            Vector4[] tangents = ComputeUv0Tangents(g.Positions, g.Normals, renderUv, g.Indices);

            var vdata = new byte[vc * stride];
            for (int v = 0; v < vc; v++)
            {
                int off = v * stride;
                var n3 = g.Normals[v];
                var pos = decalNormalBias > 0f ? g.Positions[v] + n3 * decalNormalBias : g.Positions[v];
                var p4 = new Vector4(pos, 1.0f);

                // Raw RAGE COLOR0 holds packed AO / emissive / tint-index / dirt-mask (NOT diffuse RGB).
                // Only apply vertex colour when resolved through the model's embedded tint palette; else white (or dark glass fallback).
                uint col;
                if (untexturedGlass)
                {
                    // Dark tinted semi-transparent glass fallback (RGBA 0.08, 0.09, 0.10, ~0.35 effective).
                    // Without AlbedoMap, DefaultPSD sets r0 = VertexColor and multiplies r0.a * v2.w in DecalMode=1, so A=0x97 (~0.59) -> ~0.35.
                    col = 0x971A1714u;
                }
                else
                {
                    uint alphaBits = useVertexAlpha ? (g.Colors0[v] & 0xFF000000u) : 0xFF000000u;
                    col = 0x00FFFFFFu | alphaBits;
                    if (useHouseTint || useBatchSlodTint || usePropTint || useGroundDecalTint || useCompactDecalTint)
                    {
                        col = 0x0000FFFFu | (g.Colors0[v] & 0x00FF0000u) | alphaBits;
                    }
                    else if (vehicleTintTexture != null)
                    {
                        uint index = Gta6VehicleMaterialPreview.TintIndex(vehiclePreviewMaterial, g.Colors0[v], vehiclePalette);
                        col = 0x0000FFFFu | (index << 16) | alphaBits;
                    }
                    else if (isRegionTintSlod && g.Colors0 != null)
                    {
                        // prop_batch_slod_regiontint carries baked RGB rather than a tint palette.
                        col = (g.Colors0[v] & 0x00FFFFFFu) | alphaBits;
                    }
                    else if (palRgba != null && g.Colors0 != null)
                    {
                        int palIdx = (int)((g.Colors0[v] >> 16) & 0xFFu); // COLOR0.b = palette index (row 0)
                        if (palIdx < palWidth)
                        {
                            int po = palIdx * 4;
                            byte pr = palRgba[po], pg = palRgba[po + 1], pb = palRgba[po + 2];
                            // Skip exact (0,0,0) sentinel entries (present on p0 of 1024x1 palettes) so meshes don't turn pitch black
                            if ((pr | pg | pb) != 0)
                            {
                                col = (uint)pr
                                    | ((uint)pg << 8)
                                    | ((uint)pb << 16)
                                    | alphaBits;
                            }
                        }
                    }
                }

                var uv = renderUv != null ? renderUv[v] : Vector2.Zero;
                var t4 = tangents[v];
                BufferUtil.WriteVector4(vdata, off, ref p4);
                BufferUtil.WriteVector3(vdata, off + 16, ref n3);
                BufferUtil.WriteUint(vdata, off + 28, col);
                if (layered || four || dirt)
                {
                    BufferUtil.WriteUint(vdata, off + 32, g.Colors1?.Length == vc ? g.Colors1[v] : 0xFFFFFFFFu);
                    BufferUtil.WriteUint(vdata, off + 36, g.Colors0 != null ? g.Colors0[v] : 0xFFFFFFFFu);
                    var uv1 = g.Uv1[v];
                    if (dirtUv is Vector4 t) uv1 = StandardDirtParameters.TransformSecondaryUv(uv1,t);
                    var uv2 = Vector2.Zero;
                    BufferUtil.WriteVector2(vdata, off + 40, ref uv);
                    BufferUtil.WriteVector2(vdata, off + 48, ref uv1);
                    BufferUtil.WriteVector2(vdata, off + 56, ref uv2);
                    BufferUtil.WriteVector4(vdata, off + 64, ref t4);
                }
                else
                {
                    BufferUtil.WriteVector2(vdata, off + 32, ref uv);
                    BufferUtil.WriteVector4(vdata, off + 40, ref t4);
                }
            }

            var mesh = new Mesh
            {
                Name = g.Name,
                Index = i,
                Topology = MeshTopology.TriangleList,
                VertexLayout = layout,
                VertexStride = stride,
                VertexCount = vc,
                VertexData = vdata,
                Indices = g.Indices,
                // Vertex buffer is PNCTX (unskinned); setting IsSkin=true would select VSDeferredSkin (PWWIINCTX)
                IsSkin = false,
            };
            mesh.UpdateBounds();
            // Do not call mesh.EnsureBVH() eagerly here: Mesh.RayIntersect builds it lazily on demand,
            // avoiding hundreds of MB of RAM and seconds of CPU stalling on 4000+ streamed world models.
            mesh.SetDefaultShader();

            if (isDecal)
            {
                mesh.SetShaderBucket(Vanta.Core.Shaders.ShaderBucket.Decal1);
                mesh.DontCastShadows = true;
            }
            else if (isCutout)
            {
                mesh.ShaderBucket = Vanta.Core.Shaders.ShaderBucket.Alpha1;
                mesh.ShaderState = Vanta.Core.Shaders.ShaderState.Cutout;
            }
            else if (isAlpha)
            {
                bool useGlassPreview = previewJasonGlass && g.GeomIndex == 1 && g.ShaderIndex == 1
                    && fxLower == "standard_glass_breakable"
                    && (drawable.Name is "prop_am_door_jason_slidingrear_01a" or "prop_am_door_jason_slidingrear_01a_frame");
                mesh.ShaderBucket = useGlassPreview
                    ? Vanta.Core.Shaders.ShaderBucket.Translucency
                    : Vanta.Core.Shaders.ShaderBucket.Alpha1;
                mesh.ShaderState = new Vanta.Core.Shaders.ShaderState(
                    Vanta.Core.Shaders.ShaderState.Raster.SolidDS,
                    Vanta.Core.Shaders.ShaderState.Blend.Default,
                    Vanta.Core.Shaders.ShaderState.Depth.DisableWrite);
                mesh.DontCastShadows = true;
            }

            if ((standardProperties != null || layered || four || dirt || isOpaqueArch || isGhost || isDecal || isCutout || isAlpha || tintPalette != null || vehicleTintTexture != null)
                && mesh.Shader is Vanta.Core.Shaders.DefaultShader defShader)
            {
                var inputs = defShader.CreateShaderInputs();
                Buffer.BlockCopy(defShader.MeshVarsDefault.Data, 0, inputs.Data, 0, inputs.Data.Length);

                // Window/interior atlases pack layer masks in alpha. The engine's opaque
                // alpha mode (AlphaScale=0) keeps their RGB without discarding facade pixels.
                if (isOpaqueArch || isGhost)
                {
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 0f);
                }
                else if (isDecal)
                {
                    inputs.SetUInt32(JenkHash.GenHash("DecalMode"), 1u);
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 1.0f);
                    inputs.SetFloat4(JenkHash.GenHash("DecalMasks"), new Vector4(1f, normal != null ? 1f : 0f, 0f, 0f));
                }
                else if (isAlpha)
                {
                    inputs.SetUInt32(JenkHash.GenHash("DecalMode"), 1u);
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), (isGlass && albedo != null) ? 0.65f : 1.0f);
                    inputs.SetFloat4(JenkHash.GenHash("DecalMasks"), new Vector4(1f, normal != null ? 1f : 0f, 0f, 0f));
                    if (mesh.ShaderBucket == Vanta.Core.Shaders.ShaderBucket.Translucency) SeeThrough.Show(inputs);
                }
                else if (isCutout)
                {
                    inputs.SetUInt32(JenkHash.GenHash("DecalMode"), 1u);
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 1.0f);
                    inputs.SetFloat4(JenkHash.GenHash("DecalMasks"), Vector4.One);
                }

                if ((tintPalette != null || vehicleTintTexture != null) && !untexturedGlass)
                {
                    inputs.SetUInt32(JenkHash.GenHash("ColourTintMode"), 1u);
                }

                if (useGroundDecalTint && g.ShaderIndex == 66 && g.GeomIndex == 74
                    && Environment.GetEnvironmentVariable("VANTA_PREVIEW_GROUND_DECAL_LUMINANCE") == "1")
                    inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"), Vanta.Core.Shaders.DefaultShader.GroundDecalTintMarker);

                if (layered)
                {
                    inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"), Vanta.Core.Shaders.VantaTwoLayerShader.Marker);
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 0f);
                    int flags = (blend.InvertMask ? 1 : 0) | (blend.MaskUv1 ? 2 : 0) | (blend.LayerAlpha ? 4 : 0);
                    inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"), new Vector4(blend.Softness, blend.Intensity, blend.Offset, flags));
                    inputs.SetFloat4(JenkHash.GenHash("ParamsMasks"), blend.MaskWeights);
                }
                if (dirt)
                {
                    inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"), Vanta.Core.Shaders.VantaStandardDirtShader.Marker);
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 0f);
                    // Reuse the dirt-only c4.x constant. Only standard_dirt's
                    // original color-stream mask was traced; do not extend to batch.
                    bool vertexWearMask = allowDirtVertexMask && isStandardDirt && g.Colors0?.Length == vc;
                    inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"), new Vector4(vertexWearMask ? 1f : 0f,0,0,0));
                    // Apply the traced tangent-plane scale only to native RG or separately
                    // audited compressed RG candidates. Packed specular channels stay disabled.
                    if (allowAuthoredBump && (dirtRgNormal || normal?.Format is TextureFormat.BC5 or TextureFormat.R8G8U)
                        && drawable.StandardDirtConstants.TryGetValue(g.ShaderIndex, out var original)
                        && original.PreviewBumpScale is float bump)
                        inputs.SetFloat(JenkHash.GenHash("BumpScale"), bump);
                }
                if (four)
                {
                    inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"), Vanta.Core.Shaders.VantaFourLayerShader.Marker);
                    inputs.SetUInt32(JenkHash.GenHash("ColourTintMode"), 0u);
                    inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 0f);
                    inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"), fourUv.First);
                    inputs.SetFloat4(JenkHash.GenHash("DecalMasks"), fourUv.Second);
                    inputs.SetFloat4(JenkHash.GenHash("ParamsMasks"), fourUv.Selectors);
                }
                if (standardProperties != null)
                    inputs.SetUInt32(JenkHash.GenHash("ParamsMapConfig"), (uint)Vanta.Core.Shaders.DefaultShader.ParamsMapConfig.RMetalGRoughness);
                mesh.ShaderInputs = inputs;
            }

            // Omit unverified packed attrs (ParamsMap): Vanta interprets R=smoothness/G=metal,
            // turning GTA VI packed data maps into mirror-shiny / washed-out surfaces.
            if (four)
                mesh.Textures = fourTextures;
            else if (layered)
                mesh.Textures = [albedo, normal, null, blendMask, indexedTintTexture, layer2, null, null];
            else if (dirt)
                mesh.Textures = [albedo, normal, null, null, indexedTintTexture, dirtSecondary, dirtSecondaryControl, dirtProperties];
            else if (indexedTintTexture != null)
                mesh.Textures = [albedo, normal, null, null, indexedTintTexture];
            else if (vehicleTintTexture != null)
                mesh.Textures = [albedo, normal, null, null, vehicleTintTexture];
            else if (albedo != null || normal != null)
                mesh.SetDefaultTextures(albedo, normal, standardProperties);

            if (!byLod.TryGetValue(g.LodIndex, out var list))
                byLod[g.LodIndex] = list = new List<Mesh>();
            list.Add(mesh);
        }

        if (byLod.Count == 0)
            return null;

        var lods = new List<PieceLod>(byLod.Count);
        int lodIdx = 0;
        foreach (var kv in byLod)
        {
            lodIdx++;
            float dist = (drawable.LodDists != null && kv.Key < drawable.LodDists.Length && float.IsFinite(drawable.LodDists[kv.Key]) && drawable.LodDists[kv.Key] >= 1f && drawable.LodDists[kv.Key] < 50000f)
                ? drawable.LodDists[kv.Key]
                : 9998f;
            if (lodIdx == byLod.Count)
                dist = MathF.Max(dist, 9998f);
            var model = new Model
            {
                Name = kv.Key == 0 ? drawable.Name : $"{drawable.Name}_lod{kv.Key}",
                Meshes = kv.Value.ToArray(),
            };
            var passModels = allowCutoutPassSplit
                ? CutoutModelPassPreview.TrySplit(drawable, kv.Key, kv.Value, texturesByHash, model.Name, allowCutoutSingleSampleDepth || allowCutoutSingleSampleClip) : null;
            lods.Add(new PieceLod
            {
                Models = passModels ?? new[] { model },
                LodDist = dist,
            });
        }

        if (allowCutoutSingleSampleDepth || allowCutoutSingleSampleClip)
            CutoutModelPassPreview.MarkDetailedSingleGroupLods(drawable, lods);
        if (allowCutoutSingleSampleClip)
            foreach (var lod in lods)
            foreach (var model0 in lod.Models)
            foreach (var mesh in model0.Meshes)
            {
                if (!mesh.PreviewSingleSampleCutoutDepth) continue;
                mesh.PreviewSingleSampleCutoutDepth = false;
                mesh.PreviewSingleSampleCutoutClip = !mesh.IsSkin && mesh.Textures?.Length <= 5
                    && mesh.ShaderInputs?.GetUInt32(JenkHash.GenHash("DecalMode")) == 1u
                    && mesh.Textures?[0] != null;
            }

        var piece = new Piece
        {
            Name = drawable.Name,
            Lods = lods.ToArray(),
            Skeleton = drawable.Skeleton?.ToEngineSkeleton(),
        };
        piece.UpdateAllModels();
        piece.UpdateBounds();
        return piece;
    }

    // Legacy compatibility helpers (now backed by aligned MinorAxis + (w>>9)*4 decoder)
    public static int DecodeAllQuantizedMeshes(
        ReadOnlySpan<byte> physData,
        out List<(float X, float Y, float Z)> vertices,
        out List<(int A, int B, int C)> triangles)
    {
        vertices = new List<(float, float, float)>();
        triangles = new List<(int, int, int)>();
        var decoded = DecodePhysicalScan(physData);
        foreach (var g in decoded.Geometries)
        {
            int vBase = vertices.Count;
            foreach (var p in g.Positions)
                vertices.Add((p.X, p.Y, p.Z));
            for (int i = 0; i + 2 < g.Indices.Length; i += 3)
                triangles.Add((vBase + g.Indices[i], vBase + g.Indices[i + 1], vBase + g.Indices[i + 2]));
        }
        return decoded.Geometries.Count;
    }

    public static bool TryDecodeQuantizedMesh(
        ReadOnlySpan<byte> physData,
        out List<(float X, float Y, float Z)> vertices,
        out List<(int A, int B, int C)> triangles)
    {
        return DecodeAllQuantizedMeshes(physData, out vertices, out triangles) > 0;
    }

    public static string ToObj(
        string objectName,
        IReadOnlyList<(float X, float Y, float Z)> vertices,
        IReadOnlyList<(int A, int B, int C)> triangles)
    {
        var sb = new StringBuilder(vertices.Count * 36 + triangles.Count * 24 + 64);
        sb.Append("o ").AppendLine(string.IsNullOrWhiteSpace(objectName) ? "gta6_mesh" : objectName);
        for (int i = 0; i < vertices.Count; i++)
        {
            var v = vertices[i];
            sb.Append("v ")
              .Append(v.X.ToString("F6", CultureInfo.InvariantCulture)).Append(' ')
              .Append(v.Y.ToString("F6", CultureInfo.InvariantCulture)).Append(' ')
              .AppendLine(v.Z.ToString("F6", CultureInfo.InvariantCulture));
        }
        for (int i = 0; i < triangles.Count; i++)
        {
            var t = triangles[i];
            sb.Append("f ")
              .Append(t.A + 1).Append(' ')
              .Append(t.B + 1).Append(' ')
              .AppendLine((t.C + 1).ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
