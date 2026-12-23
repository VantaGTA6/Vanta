using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6;

/// <summary>A baked vegetation impostor: two side views of a tree side by side in one RGBA8 atlas.</summary>
public sealed class Gta6ImpostorAtlas
{
    /// <summary>Mip 0, RGBA8, <see cref="Width"/> x <see cref="Height"/> (view 0 on the left half, view 1 on the right).</summary>
    public byte[] Rgba = Array.Empty<byte>();
    public int Width, Height;
    /// <summary>Half width of each view around the model's pivot (metres) and its height range.</summary>
    public float HalfWidth, MinZ, MaxZ;
    /// <summary>Fraction of mip-0 texels at or above <see cref="Gta6ImpostorBaker.AlphaCutoff"/>.</summary>
    public float Coverage;
}

/// <summary>
/// Vegetation impostors for distant trees and bushes. GTA VI's own <c>*_imposter</c> batch models are
/// slice cards whose atlases the game fills at run time (in the archives they are 4x4 placeholders), so
/// Vanta bakes its own: the HD model's most detailed LOD is rasterised on the CPU from two orthogonal sides
/// (albedo and alpha only; lighting stays the renderer's) and drawn as two crossed, double-sided cutout
/// quads through the default shader. Positions come from the game's imposter batches, which sit exactly on
/// the HD instances.
/// </summary>
public static class Gta6ImpostorBaker
{
    public const float AlphaCutoff = 0.5f;
    const uint DiffuseSampler = 0xC8E8C282u;
    const int Supersample = 2;

    /// <summary>Texture lookup: RGBA8 pixels of a texture hash, or null.</summary>
    public delegate (byte[] Rgba, int Width, int Height)? TextureSource(ulong hash);

    /// <summary>Bakes the impostor of a decoded drawable; null when it has no drawable geometry.</summary>
    public static Gta6ImpostorAtlas Bake(Gta6DecodedDrawable drawable, TextureSource textures, int cellHeight = 128)
    {
        if (drawable == null || drawable.Geometries.Count == 0)
            return null;
        int lod = int.MaxValue;
        foreach (var g in drawable.Geometries)
            if (IsBakeable(g))
                lod = Math.Min(lod, g.LodIndex);
        if (lod == int.MaxValue)
            return null;

        var geoms = new List<Gta6DecodedGeometry>();
        float halfWidth = 0f, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var g in drawable.Geometries)
        {
            if (g.LodIndex != lod || !IsBakeable(g))
                continue;
            geoms.Add(g);
            foreach (var p in g.Positions)
            {
                if (!float.IsFinite(p.X + p.Y + p.Z))
                    continue;
                halfWidth = MathF.Max(halfWidth, MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Y)));
                minZ = MathF.Min(minZ, p.Z);
                maxZ = MathF.Max(maxZ, p.Z);
            }
        }
        if (geoms.Count == 0 || halfWidth <= 1e-3f || maxZ - minZ <= 1e-3f)
            return null;

        cellHeight = Math.Clamp(RoundPow2(cellHeight), 16, 512);
        int cellWidth = Math.Clamp(RoundPow2((int)MathF.Round(cellHeight * 2f * halfWidth / (maxZ - minZ))), 16, 512);
        int width = cellWidth * 2, height = cellHeight;

        // Raster both views at Supersample x resolution, then box-filter: coverage becomes alpha.
        int sw = width * Supersample, sh = height * Supersample, scw = cellWidth * Supersample;
        var colour = new Vector3[sw * sh];
        var depth = new float[sw * sh];
        Array.Fill(depth, float.MaxValue);
        var covered = new bool[sw * sh];
        var textureCache = new Dictionary<ulong, (byte[] Rgba, int Width, int Height)?>();

        foreach (var g in geoms)
        {
            ulong hash = AlbedoHash(drawable, g);
            if (hash != 0 && !textureCache.ContainsKey(hash))
                textureCache[hash] = textures?.Invoke(hash);
            var tex = hash != 0 ? textureCache[hash] : null;
            for (int view = 0; view < 2; view++)
            {
                int x0 = view * scw;
                for (int t = 0; t + 2 < g.Indices.Length; t += 3)
                {
                    int ia = g.Indices[t], ib = g.Indices[t + 1], ic = g.Indices[t + 2];
                    if (ia >= g.Positions.Length || ib >= g.Positions.Length || ic >= g.Positions.Length)
                        continue;
                    RasterTriangle(g, ia, ib, ic, view, tex, x0, scw, sh, sw, halfWidth, minZ, maxZ, colour, depth, covered);
                }
            }
        }

        var atlas = new Gta6ImpostorAtlas
        {
            Width = width, Height = height, HalfWidth = halfWidth, MinZ = minZ, MaxZ = maxZ,
            Rgba = Downsample(colour, covered, sw, sh, width, height),
        };
        Dilate(atlas.Rgba, width, height, 8);
        atlas.Coverage = Coverage(atlas.Rgba, AlphaCutoff);
        return atlas.Coverage > 0f ? atlas : null;
    }

    static bool IsBakeable(Gta6DecodedGeometry g) =>
        g.Positions.Length > 0 && g.Indices.Length >= 3 && !g.HasSkinning
        // Decal-bucket meshes (bark blends, moss) sit on the trunk; they add nothing at impostor scale.
        && (g.RenderBucket & 0x04) == 0;

    static ulong AlbedoHash(Gta6DecodedDrawable d, Gta6DecodedGeometry g)
    {
        if (!d.ShaderRecords.TryGetValue(g.ShaderIndex, out var rec) || rec?.ParamHashes == null
            || !d.ShaderSamplers.TryGetValue(g.ShaderIndex, out var samplers))
            return 0;
        int slot = Array.IndexOf(rec.ParamHashes, DiffuseSampler);
        return slot >= 0 && samplers.TryGetValue(slot, out var h) ? h : 0;
    }

    static void RasterTriangle(Gta6DecodedGeometry g, int ia, int ib, int ic, int view,
        (byte[] Rgba, int Width, int Height)? tex, int x0, int cellW, int h, int stride,
        float halfWidth, float minZ, float maxZ, Vector3[] colour, float[] depth, bool[] covered)
    {
        // View 0 looks along +Y (u = x), view 1 along -X (u = y): both read left-to-right in the atlas.
        Vector3 Project(Vector3 p) => view == 0
            ? new Vector3((p.X / halfWidth * 0.5f + 0.5f) * cellW, (1f - (p.Z - minZ) / (maxZ - minZ)) * h, p.Y)
            : new Vector3((p.Y / halfWidth * 0.5f + 0.5f) * cellW, (1f - (p.Z - minZ) / (maxZ - minZ)) * h, -p.X);
        var a = Project(g.Positions[ia]);
        var b = Project(g.Positions[ib]);
        var c = Project(g.Positions[ic]);
        float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (MathF.Abs(area) < 1e-8f)
            return;
        Vector2 ua = Uv(g, ia), ub = Uv(g, ib), uc = Uv(g, ic);
        int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))));
        int maxX = Math.Min(cellW - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))));
        int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y))));
        int maxY = Math.Min(h - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))));
        float inv = 1f / area;
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) * inv;
            float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) * inv;
            float w2 = 1f - w0 - w1;
            if (w0 < 0f || w1 < 0f || w2 < 0f)
                continue;
            float z = a.Z * w0 + b.Z * w1 + c.Z * w2;
            int i = y * stride + x0 + x;
            if (z >= depth[i])
                continue;
            Vector3 rgb = new(0.32f, 0.27f, 0.2f); // untextured: bark-like brown
            if (tex is { } t && t.Rgba != null && t.Width > 0 && t.Height > 0)
            {
                var uv = ua * w0 + ub * w1 + uc * w2;
                float u = uv.X - MathF.Floor(uv.X), v = uv.Y - MathF.Floor(uv.Y);
                int tx = Math.Clamp((int)(u * t.Width), 0, t.Width - 1);
                int ty = Math.Clamp((int)(v * t.Height), 0, t.Height - 1);
                int o = (ty * t.Width + tx) * 4;
                if (t.Rgba[o + 3] < 128)
                    continue; // leaf card cut-out
                rgb = new Vector3(t.Rgba[o], t.Rgba[o + 1], t.Rgba[o + 2]) / 255f;
            }
            depth[i] = z;
            colour[i] = rgb;
            covered[i] = true;
        }
    }

    static Vector2 Uv(Gta6DecodedGeometry g, int i) => g.Uv0 != null && i < g.Uv0.Length ? g.Uv0[i] : Vector2.Zero;

    static byte[] Downsample(Vector3[] colour, bool[] covered, int sw, int sh, int w, int h)
    {
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Vector3 sum = Vector3.Zero;
            int n = 0;
            for (int dy = 0; dy < Supersample; dy++)
            for (int dx = 0; dx < Supersample; dx++)
            {
                int i = (y * Supersample + dy) * sw + x * Supersample + dx;
                if (!covered[i]) continue;
                sum += colour[i];
                n++;
            }
            int o = (y * w + x) * 4;
            if (n == 0) continue;
            sum /= n;
            rgba[o] = ToByte(sum.X);
            rgba[o + 1] = ToByte(sum.Y);
            rgba[o + 2] = ToByte(sum.Z);
            rgba[o + 3] = ToByte(n / (float)(Supersample * Supersample));
        }
        return rgba;
    }

    static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);

    /// <summary>Spreads the colour of covered texels into empty neighbours (alpha stays 0), so filtering
    /// and mips do not pull black into the silhouette.</summary>
    internal static void Dilate(byte[] rgba, int w, int h, int passes)
    {
        var filled = new bool[w * h];
        for (int i = 0; i < w * h; i++)
            filled[i] = rgba[i * 4 + 3] > 0;
        var next = new List<(int Index, int R, int G, int B)>();
        for (int pass = 0; pass < passes; pass++)
        {
            next.Clear();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (filled[i]) continue;
                int r = 0, g = 0, b = 0, n = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if ((uint)nx >= (uint)w || (uint)ny >= (uint)h) continue;
                    int j = ny * w + nx;
                    if (!filled[j]) continue;
                    r += rgba[j * 4]; g += rgba[j * 4 + 1]; b += rgba[j * 4 + 2]; n++;
                }
                if (n > 0) next.Add((i, r / n, g / n, b / n));
            }
            if (next.Count == 0) break;
            foreach (var (i, r, g, b) in next)
            {
                rgba[i * 4] = (byte)r; rgba[i * 4 + 1] = (byte)g; rgba[i * 4 + 2] = (byte)b;
                filled[i] = true;
            }
        }
    }

    internal static float Coverage(byte[] rgba, float cutoff, float alphaScale = 1f)
    {
        int n = rgba.Length / 4, hit = 0;
        float limit = cutoff * 255f;
        for (int i = 0; i < n; i++)
            if (rgba[i * 4 + 3] * alphaScale >= limit) hit++;
        return n == 0 ? 0f : hit / (float)n;
    }

    /// <summary>Mip chain (mip 0 first, down to 4 texels on the short side) whose alpha is rescaled per level
    /// so the fraction of texels that pass the cutout test matches mip 0: without it, alpha-tested trees
    /// thin out and vanish in the distance.</summary>
    internal static List<byte[]> BuildMips(byte[] mip0, int w, int h, float targetCoverage)
    {
        var mips = new List<byte[]> { mip0 };
        var src = mip0;
        while (w >= 8 && h >= 8)
        {
            int nw = w / 2, nh = h / 2;
            var dst = new byte[nw * nh * 4];
            var alpha = new float[nw * nh];
            for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
            {
                float r = 0, g = 0, b = 0, a = 0, wsum = 0;
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int o = ((y * 2 + dy) * w + x * 2 + dx) * 4;
                    float aw = src[o + 3] / 255f;
                    a += aw;
                    float cw = aw + 1e-3f; // colour weighted by alpha; dilated colour keeps empty texels sane
                    r += src[o] * cw; g += src[o + 1] * cw; b += src[o + 2] * cw; wsum += cw;
                }
                int d = (y * nw + x) * 4;
                dst[d] = (byte)(r / wsum); dst[d + 1] = (byte)(g / wsum); dst[d + 2] = (byte)(b / wsum);
                alpha[y * nw + x] = a / 4f;
            }
            float scale = CoverageScale(alpha, targetCoverage);
            for (int i = 0; i < alpha.Length; i++)
                dst[i * 4 + 3] = ToByte(MathF.Min(1f, alpha[i] * scale));
            mips.Add(dst);
            src = dst; w = nw; h = nh;
        }
        return mips;
    }

    static float CoverageScale(float[] alpha, float target)
    {
        if (alpha.Length == 0 || target <= 0f) return 1f;
        float lo = 0.25f, hi = 8f;
        for (int it = 0; it < 20; it++)
        {
            float mid = (lo + hi) * 0.5f;
            int hit = 0;
            foreach (var a in alpha)
                if (a * mid >= AlphaCutoff) hit++;
            if (hit / (float)alpha.Length < target) lo = mid; else hi = mid;
        }
        return (lo + hi) * 0.5f;
    }

    /// <summary>The engine texture of an atlas, with its coverage-preserving mip chain.</summary>
    public static Texture CreateTexture(Gta6ImpostorAtlas atlas, string name)
    {
        var mips = BuildMips(atlas.Rgba, atlas.Width, atlas.Height, atlas.Coverage);
        int total = 0;
        foreach (var m in mips) total += m.Length;
        var data = new byte[total];
        int offset = 0;
        foreach (var m in mips) { Buffer.BlockCopy(m, 0, data, offset, m.Length); offset += m.Length; }
        var tex = Texture.Create(name, (ushort)atlas.Width, (ushort)atlas.Height, TextureFormat.A8B8G8R8, mips[0], genmips: false,
            TextureSamplerPreset.AnisotropicWrap);
        tex.Data = data;
        tex.MipLevels = (byte)mips.Count;
        tex.Sampler = TextureSampler.GetPreset(TextureSamplerPreset.AnisotropicClamp, true);
        return tex;
    }

    /// <summary>Two crossed, double-sided quads (XZ and YZ planes through the pivot) using the atlas.</summary>
    public static Piece BuildPiece(Gta6ImpostorAtlas atlas, string name, Texture texture = null)
    {
        texture ??= CreateTexture(atlas, name + "_impostor");
        var layout = new VertexLayout("PNCTX");
        int stride = layout.Stride;
        float hw = atlas.HalfWidth, z0 = atlas.MinZ, z1 = atlas.MaxZ;
        var verts = new List<(Vector3 P, Vector3 N, Vector2 Uv, Vector4 T)>();
        var indices = new List<ushort>();
        for (int view = 0; view < 2; view++)
        {
            // View 0 was baked looking along +Y: the quad lies in the XZ plane. View 1: YZ plane.
            Vector3 axis = view == 0 ? Vector3.UnitX : Vector3.UnitY;
            Vector3 face = view == 0 ? -Vector3.UnitY : Vector3.UnitX;
            float u0 = view * 0.5f, u1 = u0 + 0.5f;
            for (int side = 0; side < 2; side++)
            {
                Vector3 n = Vector3.Normalize((side == 0 ? face : -face) * 0.35f + Vector3.UnitZ);
                int b = verts.Count;
                var t = new Vector4(axis, 1f);
                verts.Add((-axis * hw + new Vector3(0, 0, z0), n, new Vector2(u0, 1f), t));
                verts.Add((axis * hw + new Vector3(0, 0, z0), n, new Vector2(u1, 1f), t));
                verts.Add((axis * hw + new Vector3(0, 0, z1), n, new Vector2(u1, 0f), t));
                verts.Add((-axis * hw + new Vector3(0, 0, z1), n, new Vector2(u0, 0f), t));
                if (side == 0)
                    indices.AddRange(new ushort[] { (ushort)b, (ushort)(b + 1), (ushort)(b + 2), (ushort)b, (ushort)(b + 2), (ushort)(b + 3) });
                else
                    indices.AddRange(new ushort[] { (ushort)b, (ushort)(b + 2), (ushort)(b + 1), (ushort)b, (ushort)(b + 3), (ushort)(b + 2) });
            }
        }
        var vdata = new byte[verts.Count * stride];
        for (int v = 0; v < verts.Count; v++)
        {
            int off = v * stride;
            var p4 = new Vector4(verts[v].P, 1f);
            var n3 = verts[v].N;
            var uv = verts[v].Uv;
            var t4 = verts[v].T;
            BufferUtil.WriteVector4(vdata, off, ref p4);
            BufferUtil.WriteVector3(vdata, off + 16, ref n3);
            BufferUtil.WriteUint(vdata, off + 28, 0xFFFFFFFFu);
            BufferUtil.WriteVector2(vdata, off + 32, ref uv);
            BufferUtil.WriteVector4(vdata, off + 40, ref t4);
        }
        var mesh = new Mesh
        {
            Name = name + "_impostor",
            Topology = MeshTopology.TriangleList,
            VertexLayout = layout,
            VertexStride = stride,
            VertexCount = verts.Count,
            VertexData = vdata,
            Indices = indices.ToArray(),
            IsSkin = false,
        };
        mesh.UpdateBounds();
        mesh.SetDefaultShader();
        mesh.ShaderBucket = ShaderBucket.Alpha1;
        mesh.ShaderState = ShaderState.Cutout;
        mesh.DontCastShadows = true;
        if (mesh.Shader is DefaultShader defShader)
        {
            var inputs = defShader.CreateShaderInputs();
            Buffer.BlockCopy(defShader.MeshVarsDefault.Data, 0, inputs.Data, 0, inputs.Data.Length);
            inputs.SetUInt32(JenkHash.GenHash("DecalMode"), 1u);
            inputs.SetFloat(JenkHash.GenHash("AlphaScale"), 1.0f);
            inputs.SetFloat4(JenkHash.GenHash("DecalMasks"), Vector4.One);
            mesh.ShaderInputs = inputs;
        }
        mesh.SetDefaultTextures(texture, null, null);
        var piece = new Piece
        {
            Name = name + "_impostor",
            Lods = new[] { new PieceLod { Models = new[] { new Model { Name = name + "_impostor", Meshes = new[] { mesh } } }, LodDist = 1e9f } },
        };
        piece.UpdateAllModels();
        piece.UpdateBounds();
        return piece;
    }

    static int RoundPow2(int v)
    {
        int p = 1;
        while (p < v && p < 4096) p <<= 1;
        // Nearest power of two, not the next one.
        return p > 1 && (p - v) > (v - p / 2) ? p / 2 : p;
    }
}
