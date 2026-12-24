using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Vanta.Games.GTA6;

/// <summary>
/// Bidirectional binary glTF 2.0 (.glb) exporter and importer for GTA VI (RAGE 9) drawables.
/// Export: Z-up -> Y-up, POSITION, NORMAL, TANGENT, TEXCOORD_0, _COLOR0, skin (JOINTS/WEIGHTS + joints), materials with PNG textures. Import: geometry only.
/// </summary>
public static class Gta6GltfConverter
{
    private const uint GlbMagic = 0x46546C67u; // "glTF"
    private const uint GlbVersion = 2u;
    private const uint ChunkJson = 0x4E4F534Au; // "JSON"
    private const uint ChunkBin = 0x004E4942u;  // "BIN\0"

    private static Vector3 ToGltfVec(Vector3 v, bool yUp) => yUp ? new Vector3(v.X, v.Z, -v.Y) : v;
    private static Vector3 FromGltfVec(Vector3 v, bool yUp) => yUp ? new Vector3(v.X, -v.Z, v.Y) : v;

    public sealed class GlbExportStats
    {
        public int Meshes { get; init; }
        public int Vertices { get; init; }
        public int Triangles { get; init; }
        public int Bytes { get; init; }
        public int Joints { get; init; }
        public int SkinnedMeshes { get; init; }
        public int Images { get; init; }
        /// <summary>Animation channels written (0 without <see cref="GlbExportOptions.Animation"/>).</summary>
        public int AnimationChannels { get; init; }
        public List<string> Warnings { get; init; } = new();
    }

    /// <summary>
    /// A sampled skeletal animation: for each key time the model-space transform of every skeleton bone
    /// (RAGE Z-up, System.Numerics row vectors, same bone order as the drawable's skeleton).
    /// </summary>
    public sealed class GlbAnimation
    {
        public string Name { get; init; } = "clip";
        public float[] Times { get; init; } = Array.Empty<float>();
        public Matrix4x4[][] World { get; init; } = Array.Empty<Matrix4x4[]>();
        public Dictionary<string, object> Extras { get; init; }
    }

    /// <summary>Options of <see cref="ExportGlb(Gta6DecodedDrawable, string, GlbExportOptions)"/>.</summary>
    public sealed class GlbExportOptions
    {
        /// <summary>Convert RAGE Z-up to glTF Y-up: (x, y, z) -> (x, z, -y).</summary>
        public bool YUp { get; init; } = true;
        /// <summary>Export every LOD (default: LOD 0 only).</summary>
        public bool AllLods { get; init; }
        /// <summary>Write the drawable's own skeleton as a glTF skin (joints + inverse bind matrices).</summary>
        public bool Skin { get; init; } = true;
        /// <summary>
        /// Texture hash (64-bit) -> PNG bytes, or null when the texture is not available.
        /// Null provider = no images (materials still carry the hashes in extras).
        /// </summary>
        public Func<ulong, byte[]> TexturePng { get; init; }
        /// <summary>Folder (relative to the .glb) the PNGs are written to. Default "&lt;glb name&gt;_tex".</summary>
        public string TextureFolder { get; init; }
        /// <summary>
        /// Texture hash -> path (relative to the .glb) of a picture that is already written, for models that share a texture
        /// folder. Null result = <see cref="TexturePng"/> or the texture embedded in the drawable.
        /// </summary>
        public Func<ulong, string> TextureFile { get; init; }
        /// <summary>Extra key/values for the scene's extras (source archive, offset ...).</summary>
        public Dictionary<string, object> SceneExtras { get; init; }
        /// <summary>Texture entries by hash, for the format-based role heuristic when the effect is not in the dump.</summary>
        public IReadOnlyDictionary<ulong, Vanta.Games.GTA6.RPF9.Rpf9FileEntry> TexturesByHash { get; init; }
        /// <summary>
        /// Optional clip on the drawable's skeleton. Joints are then written as TRS nodes (glTF forbids animating a
        /// node with a matrix), the skeleton is kept even when no mesh is skinned, and one LINEAR glTF animation is
        /// added with a channel per joint property that moves or differs from the rest pose.
        /// </summary>
        public GlbAnimation Animation { get; init; }
        /// <summary>
        /// Optional vehicle part colours: for a geometry, a 256 x 1 look (sRGB RGBA) indexed by the part id in vertex
        /// colour alpha; written as COLOR_0 (linear). Null result = the geometry's usual colours.
        /// </summary>
        public Func<Gta6DecodedGeometry, Gta6EmbeddedTexture> PartColours { get; init; }
        /// <summary>
        /// Optional base colour per shader index: a texture hash (store or embedded) drawn blended as the material's base
        /// colour (vehicle stickers); 0 = the material as it is.
        /// </summary>
        public Func<int, ulong> ShaderBaseColour { get; init; }
        /// <summary>
        /// Optional finished picture per geometry (<see cref="SurfaceColours"/>: garment and weapon colours), written as the
        /// base colour in place of the shader's shade map; geometries of one shader with different pictures get a material each.
        /// </summary>
        public Func<Gta6DecodedGeometry, Vanta.Core.Engine.Texture> GeometryPicture { get; init; }
        /// <summary>Optional extras per material (shader index), merged into the material's extras.</summary>
        public Func<int, Dictionary<string, object>> MaterialExtras { get; init; }
        /// <summary>Optional extra nodes of the scene: (name, model-space position in RAGE Z-up, extras), e.g. lamps.</summary>
        public IReadOnlyList<(string Name, Vector3 Position, Dictionary<string, object> Extras)> ExtraNodes { get; init; }
    }

    public static GlbExportStats ExportGlb(Gta6DecodedDrawable drawable, string outPath, bool yUp = true, bool allLods = false)
        => ExportGlb(drawable, outPath, new GlbExportOptions { YUp = yUp, AllLods = allLods, Skin = false });

    /// <summary>
    /// Write a drawable as binary glTF for Blender: meshes (POSITION, NORMAL, TANGENT, TEXCOORD_0,
    /// raw vertex colour as _COLOR0), the drawable's own skeleton as a skin (JOINTS_0/WEIGHTS_0 and
    /// JOINTS_1/WEIGHTS_1), and one material per shader with base colour / normal textures as
    /// external PNGs and every texture slot with its role in the material's extras.
    /// Layout is the same for the drawable and ped exports so both files import the same way.
    /// </summary>
    public static GlbExportStats ExportGlb(Gta6DecodedDrawable drawable, string outPath, GlbExportOptions opt)
    {
        if (drawable == null || drawable.Geometries.Count == 0)
            throw new ArgumentException("Drawable has no geometries to export.", nameof(drawable));
        opt ??= new GlbExportOptions();
        bool yUp = opt.YUp;
        var warnings = new List<string>();

        var bin = new MemoryStream();
        var bufferViews = new List<Dictionary<string, object>>();
        var accessors = new List<Dictionary<string, object>>();
        var meshes = new List<Dictionary<string, object>>();
        var nodes = new List<Dictionary<string, object>>();

        int AppendView(byte[] bytes, int? target = null)
        {
            while ((bin.Length & 3) != 0) bin.WriteByte(0);
            int off = (int)bin.Length;
            bin.Write(bytes, 0, bytes.Length);
            var bv = new Dictionary<string, object>
            {
                ["buffer"] = 0,
                ["byteOffset"] = off,
                ["byteLength"] = bytes.Length,
            };
            if (target.HasValue) bv["target"] = target.Value;
            bufferViews.Add(bv);
            return bufferViews.Count - 1;
        }

        int AddAccessor(int bv, int compType, int count, string type, float[] min = null, float[] max = null, bool normalized = false)
        {
            var acc = new Dictionary<string, object>
            {
                ["bufferView"] = bv,
                ["componentType"] = compType,
                ["count"] = count,
                ["type"] = type,
            };
            if (min != null) acc["min"] = min;
            if (max != null) acc["max"] = max;
            if (normalized) acc["normalized"] = true;
            accessors.Add(acc);
            return accessors.Count - 1;
        }

        var selectedGeoms = opt.AllLods
            ? drawable.Geometries
            : drawable.Geometries.Where(g => g.LodIndex == 0).ToList();
        if (selectedGeoms.Count == 0) selectedGeoms = drawable.Geometries;

        // ---- Skeleton -> joint nodes 0..n-1 and the skin
        var skel = opt.Skin ? drawable.Skeleton : null;
        int nJoints = skel?.Bones.Count ?? 0;
        var anim = opt.Animation is { Times.Length: > 0 } a0 && a0.World.Length == a0.Times.Length
            && a0.World.All(w => w != null && w.Length == nJoints) ? a0 : null;
        if (opt.Animation != null && anim == null && nJoints > 0)
            warnings.Add("animation skipped: its keys do not match the skeleton");
        if (nJoints > 0 && anim == null && !selectedGeoms.Any(g => g.Joints0 != null))
            nJoints = 0; // nothing is skinned: keep the file a plain mesh
        var restT = new Vector3[nJoints];
        var restR = new Quaternion[nJoints];
        var restS = new Vector3[nJoints];
        var jointRoots = new List<int>();
        int skinIndex = -1, ibmAccessor = -1;
        Dictionary<uint, int> boneByNameHash = null;
        if (nJoints > 0)
        {
            var binds = new Matrix4x4[nJoints];
            for (int i = 0; i < nJoints; i++)
            {
                // Stored inverse bind (model -> bone, row vectors). bone -> model = its inverse.
                var inv = skel.Bones[i].BindPoseInv;
                inv.M14 = 0; inv.M24 = 0; inv.M34 = 0; inv.M44 = 1;
                if (!Matrix4x4.Invert(inv, out var bind))
                {
                    bind = Matrix4x4.Identity;
                    warnings.Add($"bone {i} ({skel.Bones[i].Name}): singular inverse bind");
                }
                binds[i] = yUp ? ToYUp(bind) : bind;
            }
            for (int i = 0; i < nJoints; i++)
            {
                var b = skel.Bones[i];
                int p = b.ParentIndex;
                Matrix4x4 local = binds[i];
                if (p >= 0 && p < nJoints && p != i && Matrix4x4.Invert(binds[p], out var parentInv))
                    local = binds[i] * parentInv; // row vectors: bone -> parent
                else
                    jointRoots.Add(i);
                var nd = new Dictionary<string, object> { ["name"] = b.Name };
                if (anim != null)
                {
                    DecomposeTrs(local, out restS[i], out restR[i], out restT[i]);
                    nd["translation"] = new[] { restT[i].X, restT[i].Y, restT[i].Z };
                    nd["rotation"] = new[] { restR[i].X, restR[i].Y, restR[i].Z, restR[i].W };
                    nd["scale"] = new[] { restS[i].X, restS[i].Y, restS[i].Z };
                }
                else nd["matrix"] = MatrixToArray(local);
                var children = new List<int>();
                for (int c = 0; c < nJoints; c++)
                    if (c != i && skel.Bones[c].ParentIndex == i) children.Add(c);
                if (children.Count > 0) nd["children"] = children;
                nodes.Add(nd);
            }
            var ibm = new byte[nJoints * 64];
            for (int i = 0; i < nJoints; i++)
            {
                Matrix4x4.Invert(binds[i], out var inv);
                var a = MatrixToArray(inv);
                for (int k = 0; k < 16; k++)
                    BinaryPrimitives.WriteSingleLittleEndian(ibm.AsSpan(i * 64 + k * 4, 4), a[k]);
            }
            ibmAccessor = AddAccessor(AppendView(ibm), 5126, nJoints, "MAT4");
            skinIndex = 0;
            boneByNameHash = new Dictionary<uint, int>();
            for (int i = 0; i < nJoints; i++)
                boneByNameHash.TryAdd(Vanta.Games.GTA6.Integration.Names.NameHash.Joaat(skel.Bones[i].Name), i);
        }

        // ---- Materials (one per shader index used)
        var images = new List<Dictionary<string, object>>();
        var textures = new List<Dictionary<string, object>>();
        var imageByHash = new Dictionary<ulong, int>();
        string glbDir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        string texFolder = opt.TextureFolder ?? (Path.GetFileNameWithoutExtension(outPath) + "_tex");

        var textureByImage = new Dictionary<int, int>();
        int TextureFor(ulong hash)
        {
            int img = EnsureImage(hash);
            if (img < 0) return -1;
            if (!textureByImage.TryGetValue(img, out int tex))
            {
                textures.Add(new Dictionary<string, object> { ["source"] = img, ["sampler"] = 0 });
                tex = textureByImage[img] = textures.Count - 1;
            }
            return tex;
        }

        int EnsureImage(ulong hash)
        {
            if (hash == 0) return -1;
            if (!imageByHash.TryGetValue(hash, out int img))
            {
                if (opt.TextureFile?.Invoke(hash) is { } shared)
                {
                    images.Add(new Dictionary<string, object> { ["uri"] = shared, ["name"] = $"{hash:x16}" });
                    return imageByHash[hash] = images.Count - 1;
                }
                byte[] png = null;
                try { png = opt.TexturePng?.Invoke(hash); }
                catch (Exception ex) { warnings.Add($"texture 0x{hash:X16}: {ex.Message}"); }
                // textures embedded in the drawable (tint palettes) are not in the store index
                if (png == null && drawable.EmbeddedTextures != null && drawable.EmbeddedTextures.TryGetValue(hash, out var emb))
                    png = Vanta.Games.GTA6.Export.Gta6Png.Encode(emb.Rgba, emb.Width, emb.Height);
                if (png == null) { imageByHash[hash] = -1; return -1; }
                string rel = $"{texFolder}/{hash:x16}.png";
                string full = Path.Combine(glbDir, texFolder, $"{hash:x16}.png");
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                try { File.WriteAllBytes(full, png); }
                // Another model of the same export is writing the same embedded texture.
                catch (IOException) when (opt.TextureFile != null && File.Exists(full)) { }
                images.Add(new Dictionary<string, object> { ["uri"] = rel, ["name"] = $"{hash:x16}" });
                img = images.Count - 1;
                imageByHash[hash] = img;
            }
            return img;
        }

        var shaderIds = selectedGeoms.Select(g => g.ShaderIndex).Distinct().OrderBy(x => x).ToList();
        var matMap = new Dictionary<int, int>();
        var paletteByShader = new Dictionary<int, Gta6EmbeddedTexture>();
        var materials = new List<Dictionary<string, object>>();
        bool usesEmissiveStrength = false;
        foreach (int si in shaderIds)
        {
            matMap[si] = materials.Count;
            var mat = BuildMaterial(drawable, si, TextureFor, h => EnsureImage(h), opt.TexturesByHash);
            materials.Add(mat);
            if (opt.ShaderBaseColour?.Invoke(si) is ulong bch && bch != 0 && TextureFor(bch) is int bct and >= 0
                && mat["pbrMetallicRoughness"] is Dictionary<string, object> bpbr)
            {
                bpbr["baseColorTexture"] = new Dictionary<string, object> { ["index"] = bct };
                bpbr["metallicFactor"] = 0.0f; bpbr["roughnessFactor"] = 0.45f;
                mat["alphaMode"] = "BLEND";
                mat.Remove("alphaCutoff");
            }
            if (opt.MaterialExtras?.Invoke(si) is { } mex)
            {
                // "name", "alphaMode" and "normalTexture" (a texture hash) set the material; the rest go to its extras
                if (mex.TryGetValue("name", out var mn) && mn is string mns) mat["name"] = mns;
                if (mex.TryGetValue("alphaMode", out var am) && am is string ams)
                {
                    if (ams == "OPAQUE") mat.Remove("alphaMode"); else mat["alphaMode"] = ams;
                    mat.Remove("alphaCutoff");
                }
                if (mex.TryGetValue("normalTexture", out var nt) && nt is ulong nth && nth != 0 && TextureFor(nth) is int ntx and >= 0)
                    mat["normalTexture"] = new Dictionary<string, object> { ["index"] = ntx };
                if (mex.TryGetValue("emissiveFactor", out var ef) && ef is float[] { Length: 3 } efa)
                {
                    mat["emissiveFactor"] = efa;
                    if (mex.TryGetValue("emissiveStrength", out var es) && es is float esf && esf > 1)
                    {
                        mat["extensions"] = new Dictionary<string, object> { ["KHR_materials_emissive_strength"] = new Dictionary<string, object> { ["emissiveStrength"] = esf } };
                        usesEmissiveStrength = true;
                    }
                }
                foreach (var kv in mex)
                    if (kv.Key is not ("name" or "alphaMode" or "normalTexture" or "emissiveFactor" or "emissiveStrength"))
                        ((Dictionary<string, object>)mat["extras"])[kv.Key] = kv.Value;
            }
            // tint palette of this shader, when it is embedded in the drawable (per-vertex COLOR_0 below)
            var slotsOfMat = (List<Dictionary<string, object>>)((Dictionary<string, object>)mat["extras"])["slots"];
            foreach (var sl in slotsOfMat)
                if ((string)sl["role"] == "TintPalette"
                    && ulong.TryParse((string)sl["hash"], System.Globalization.NumberStyles.HexNumber, null, out var ph)
                    && drawable.EmbeddedTextures != null && drawable.EmbeddedTextures.TryGetValue(ph, out var pal))
                {
                    paletteByShader[si] = pal;
                    ((Dictionary<string, object>)mat["extras"])["tint"] = "COLOR_0 = tint palette entry (vertex colour blue, row 0), linear; multiply into base colour";
                    break;
                }
        }

        // ---- Pictures of single geometries: a copy of the shader's material with its own base colour
        var pictureImage = new Dictionary<Vanta.Core.Engine.Texture, int>();
        var pictureMaterial = new Dictionary<(int Shader, int Texture), int>();
        int PictureMaterial(Gta6DecodedGeometry g)
        {
            if (opt.GeometryPicture?.Invoke(g) is not { } picture) return -1;
            if (!pictureImage.TryGetValue(picture, out int tex))
            {
                tex = -1;
                try
                {
                    byte[] rgba = Vanta.Core.Utilities.DDSIO.GetPixels(picture, 0);
                    for (int i = 0; i + 3 < rgba.Length; i += 4) (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
                    byte[] png = Vanta.Games.GTA6.Export.Gta6Png.Encode(rgba, picture.Width, picture.Height);
                    string file = "colour_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png), 0, 8).ToLowerInvariant();
                    Directory.CreateDirectory(Path.Combine(glbDir, texFolder));
                    File.WriteAllBytes(Path.Combine(glbDir, texFolder, file + ".png"), png);
                    images.Add(new Dictionary<string, object> { ["uri"] = $"{texFolder}/{file}.png", ["name"] = file });
                    textures.Add(new Dictionary<string, object> { ["source"] = images.Count - 1, ["sampler"] = 0 });
                    tex = textures.Count - 1;
                }
                catch (Exception ex) { warnings.Add($"{g.Name}: colour picture not written ({ex.Message})"); }
                pictureImage[picture] = tex;
            }
            if (tex < 0) return -1;
            if (pictureMaterial.TryGetValue((g.ShaderIndex, tex), out int m)) return m;
            var mat = new Dictionary<string, object>(materials[matMap[g.ShaderIndex]]);
            mat["name"] = $"{mat.GetValueOrDefault("name")}_c{pictureMaterial.Count}";
            mat["pbrMetallicRoughness"] = new Dictionary<string, object>((Dictionary<string, object>)mat["pbrMetallicRoughness"])
            {
                ["baseColorTexture"] = new Dictionary<string, object> { ["index"] = tex },
            };
            if (SeeThrough.IsClearLens(g.Name) && mat.GetValueOrDefault("alphaMode") is "BLEND")
                ((Dictionary<string, object>)mat["pbrMetallicRoughness"])["baseColorFactor"] = new[] { 1f, 1f, 1f, SeeThrough.ClearLensOpacity };
            mat["extras"] = new Dictionary<string, object>((Dictionary<string, object>)mat["extras"])
            {
                ["base_colour"] = "the item's colours over its shade map, as in the Vanta preview",
            };
            materials.Add(mat);
            return pictureMaterial[(g.ShaderIndex, tex)] = materials.Count - 1;
        }

        // ---- Meshes
        int totalVerts = 0, totalTris = 0, skinnedMeshes = 0;
        var meshNodes = new List<int>();
        foreach (var g in selectedGeoms)
        {
            int vc = g.Positions.Length;
            if (vc == 0 || g.Indices.Length < 3) continue;
            int ownMaterial = PictureMaterial(g);

            byte[] posBuf = new byte[vc * 12];
            Vector3 mn = new(float.PositiveInfinity), mx = new(float.NegativeInfinity);
            for (int i = 0; i < vc; i++)
            {
                var p = ToGltfVec(g.Positions[i], yUp);
                mn = Vector3.Min(mn, p);
                mx = Vector3.Max(mx, p);
                WriteVec3(posBuf, i * 12, p);
            }
            var attrs = new Dictionary<string, object>
            {
                ["POSITION"] = AddAccessor(AppendView(posBuf, 34962), 5126, vc, "VEC3", new[] { mn.X, mn.Y, mn.Z }, new[] { mx.X, mx.Y, mx.Z }),
            };

            if (g.Normals != null && g.Normals.Length == vc)
            {
                byte[] nBuf = new byte[vc * 12];
                for (int i = 0; i < vc; i++)
                {
                    var n = ToGltfVec(g.Normals[i], yUp);
                    float len = n.Length();
                    WriteVec3(nBuf, i * 12, len > 1e-6f ? n / len : Vector3.UnitY);
                }
                attrs["NORMAL"] = AddAccessor(AppendView(nBuf, 34962), 5126, vc, "VEC3");

                if (g.Tangents != null && g.Tangents.Length == vc)
                {
                    byte[] tBuf = new byte[vc * 16];
                    for (int i = 0; i < vc; i++)
                    {
                        var t = g.Tangents[i];
                        var tv = ToGltfVec(new Vector3(t.X, t.Y, t.Z), yUp);
                        float len = tv.Length();
                        WriteVec3(tBuf, i * 16, len > 1e-6f ? tv / len : Vector3.UnitX);
                        BinaryPrimitives.WriteSingleLittleEndian(tBuf.AsSpan(i * 16 + 12, 4), t.W >= 0 ? 1.0f : -1.0f);
                    }
                    attrs["TANGENT"] = AddAccessor(AppendView(tBuf, 34962), 5126, vc, "VEC4");
                }
            }

            if (g.Uv0 != null && g.Uv0.Length == vc)
            {
                byte[] uvBuf = new byte[vc * 8];
                for (int i = 0; i < vc; i++)
                {
                    BinaryPrimitives.WriteSingleLittleEndian(uvBuf.AsSpan(i * 8, 4), g.Uv0[i].X);
                    BinaryPrimitives.WriteSingleLittleEndian(uvBuf.AsSpan(i * 8 + 4, 4), g.Uv0[i].Y);
                }
                attrs["TEXCOORD_0"] = AddAccessor(AppendView(uvBuf, 34962), 5126, vc, "VEC2");
            }

            // Raw vertex colour stream: meaning not verified, so not COLOR_0 (which Blender multiplies
            // into the base colour).
            if (g.Colors0 != null && g.Colors0.Length == vc)
            {
                byte[] cBuf = new byte[vc * 4];
                for (int i = 0; i < vc; i++)
                    BinaryPrimitives.WriteUInt32LittleEndian(cBuf.AsSpan(i * 4, 4), g.Colors0[i]);
                attrs["_COLOR0"] = AddAccessor(AppendView(cBuf, 34962), 5121, vc, "VEC4", normalized: true);

                // Vehicle part colours: look entry = vertex colour alpha (the part id), sRGB -> linear.
                if (opt.PartColours?.Invoke(g) is { Width: 256, Height: 1 } look && look.Rgba?.Length >= 1024)
                {
                    byte[] tBuf = new byte[vc * 4];
                    for (int i = 0; i < vc; i++)
                    {
                        int e = (int)(g.Colors0[i] >> 24);
                        tBuf[i * 4] = SrgbToLinear8(look.Rgba[e * 4]);
                        tBuf[i * 4 + 1] = SrgbToLinear8(look.Rgba[e * 4 + 1]);
                        tBuf[i * 4 + 2] = SrgbToLinear8(look.Rgba[e * 4 + 2]);
                        tBuf[i * 4 + 3] = 255;
                    }
                    attrs["COLOR_0"] = AddAccessor(AppendView(tBuf, 34962), 5121, vc, "VEC4", normalized: true);
                    if (matMap.TryGetValue(g.ShaderIndex, out int pmi))
                        ((Dictionary<string, object>)materials[pmi]["extras"])["part_colours"] =
                            "COLOR_0 = the vehicle's colour of each part id (vertex colour alpha, kept in _COLOR0), linear; multiply into base colour";
                }
                // Tint: palette entry = vertex colour blue, row 0 (the default tint),
                // sRGB -> linear, alpha 255; an index past the palette is white.
                else if (ownMaterial < 0 && paletteByShader.TryGetValue(g.ShaderIndex, out var pal))
                {
                    byte[] tBuf = new byte[vc * 4];
                    for (int i = 0; i < vc; i++)
                    {
                        int e = (int)((g.Colors0[i] >> 16) & 0xFF);
                        if (e < pal.Width)
                        {
                            tBuf[i * 4] = SrgbToLinear8(pal.Rgba[e * 4]);
                            tBuf[i * 4 + 1] = SrgbToLinear8(pal.Rgba[e * 4 + 1]);
                            tBuf[i * 4 + 2] = SrgbToLinear8(pal.Rgba[e * 4 + 2]);
                        }
                        else
                        {
                            tBuf[i * 4] = tBuf[i * 4 + 1] = tBuf[i * 4 + 2] = 255;
                        }
                        tBuf[i * 4 + 3] = 255;
                    }
                    attrs["COLOR_0"] = AddAccessor(AppendView(tBuf, 34962), 5121, vc, "VEC4", normalized: true);
                }
            }

            bool skinned = false;
            if (nJoints > 0 && g.Joints0 != null && g.Joints0.Length == vc * 4)
            {
                var map = JointMap(g, nJoints, boneByNameHash, warnings);
                WriteSkin(g, vc, nJoints, map, attrs, AppendView, AddAccessor);
                skinned = true;
                skinnedMeshes++;
            }

            byte[] idxBuf = new byte[g.Indices.Length * 2];
            for (int i = 0; i < g.Indices.Length; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(idxBuf.AsSpan(i * 2, 2), g.Indices[i]);
            int idxAcc = AddAccessor(AppendView(idxBuf, 34963), 5123, g.Indices.Length, "SCALAR");

            var prim = new Dictionary<string, object>
            {
                ["attributes"] = attrs,
                ["indices"] = idxAcc,
                ["mode"] = 4,
                ["material"] = ownMaterial >= 0 ? ownMaterial : matMap[g.ShaderIndex],
            };
            string meshName = string.IsNullOrEmpty(g.Name) ? $"g{g.GeomIndex:D2}_sh{g.ShaderIndex:D2}" : g.Name;
            meshes.Add(new Dictionary<string, object> { ["name"] = meshName, ["primitives"] = new[] { prim } });
            var nd = new Dictionary<string, object>
            {
                ["name"] = meshName,
                ["mesh"] = meshes.Count - 1,
                ["extras"] = new Dictionary<string, object>
                {
                    ["lodIndex"] = g.LodIndex,
                    ["shaderIndex"] = g.ShaderIndex,
                    ["renderBucket"] = g.RenderBucket,
                },
            };
            if (skinned) nd["skin"] = skinIndex;
            nodes.Add(nd);
            meshNodes.Add(nodes.Count - 1);

            totalVerts += vc;
            totalTris += g.Indices.Length / 3;
        }

        // ---- Root node: joint roots + meshes (one root named after the drawable)
        var rootChildren = new List<int>(jointRoots);
        rootChildren.AddRange(meshNodes);
        if (opt.ExtraNodes != null)
            foreach (var (name, pos, extras) in opt.ExtraNodes)
            {
                var t = ToGltfVec(pos, yUp);
                var en = new Dictionary<string, object> { ["name"] = name, ["translation"] = new[] { t.X, t.Y, t.Z } };
                if (extras != null) en["extras"] = extras;
                nodes.Add(en);
                rootChildren.Add(nodes.Count - 1);
            }
        nodes.Add(new Dictionary<string, object> { ["name"] = drawable.Name, ["children"] = rootChildren });
        int root = nodes.Count - 1;

        var sceneExtras = new Dictionary<string, object>
        {
            ["generator"] = "Vanta.Games.GTA6 blender export",
            ["layout"] = drawable.LayoutKind,
            ["lodDists"] = drawable.LodDists,
        };
        if (opt.SceneExtras != null)
            foreach (var kv in opt.SceneExtras) sceneExtras[kv.Key] = kv.Value;

        var doc = new Dictionary<string, object>
        {
            ["asset"] = new Dictionary<string, object> { ["version"] = "2.0", ["generator"] = "Vanta.Games.GTA6" },
            ["scene"] = 0,
            ["scenes"] = new[] { new Dictionary<string, object> { ["name"] = drawable.Name, ["nodes"] = new[] { root }, ["extras"] = sceneExtras } },
            ["nodes"] = nodes,
            ["meshes"] = meshes,
            ["materials"] = materials,
            ["accessors"] = accessors,
            ["bufferViews"] = bufferViews,
        };
        if (usesEmissiveStrength) doc["extensionsUsed"] = new[] { "KHR_materials_emissive_strength" };
        if (nJoints > 0)
        {
            var sk = new Dictionary<string, object>
            {
                ["name"] = skel.Name ?? "skeleton",
                ["joints"] = Enumerable.Range(0, nJoints).ToArray(),
                ["inverseBindMatrices"] = ibmAccessor,
            };
            if (jointRoots.Count == 1) sk["skeleton"] = jointRoots[0];
            doc["skins"] = new[] { sk };
        }
        int animChannels = 0;
        if (anim != null && nJoints > 0)
            animChannels = WriteAnimation(doc, anim, skel, nJoints, yUp, restT, restR, restS, AppendView, AddAccessor);
        while ((bin.Length & 3) != 0) bin.WriteByte(0);
        byte[] binBytes = bin.ToArray();
        doc["buffers"] = new[] { new Dictionary<string, object> { ["byteLength"] = binBytes.Length } };
        if (images.Count > 0)
        {
            doc["images"] = images;
            doc["textures"] = textures;
            doc["samplers"] = new[] { new Dictionary<string, object> { ["wrapS"] = 10497, ["wrapT"] = 10497 } };
        }

        byte[] jsonRaw = JsonSerializer.SerializeToUtf8Bytes(doc);
        int jsonPad = (4 - (jsonRaw.Length & 3)) & 3;
        byte[] jsonBytes = new byte[jsonRaw.Length + jsonPad];
        Buffer.BlockCopy(jsonRaw, 0, jsonBytes, 0, jsonRaw.Length);
        for (int i = 0; i < jsonPad; i++) jsonBytes[jsonRaw.Length + i] = 0x20;

        int totalBytes = 12 + 8 + jsonBytes.Length + 8 + binBytes.Length;
        Directory.CreateDirectory(glbDir);
        using (var fs = File.Create(outPath))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write(GlbMagic);
            bw.Write(GlbVersion);
            bw.Write((uint)totalBytes);
            bw.Write((uint)jsonBytes.Length);
            bw.Write(ChunkJson);
            bw.Write(jsonBytes);
            bw.Write((uint)binBytes.Length);
            bw.Write(ChunkBin);
            bw.Write(binBytes);
        }

        return new GlbExportStats
        {
            Meshes = meshes.Count,
            Vertices = totalVerts,
            Triangles = totalTris,
            Bytes = totalBytes,
            Joints = nJoints,
            SkinnedMeshes = skinnedMeshes,
            Images = images.Count,
            AnimationChannels = animChannels,
            Warnings = warnings,
        };
    }

    /// <summary>
    /// Vertex joint -> skeleton bone. With a bone palette whose hashes name the drawable's own bones
    /// (90 % or more) the vertex joint indexes the palette; otherwise it is the
    /// skeleton bone index itself. Unknown entries map to -1 (weight dropped).
    /// </summary>
    internal static int[] JointMap(Gta6DecodedGeometry g, int nJoints, Dictionary<uint, int> boneByNameHash, List<string> warnings)
    {
        var pal = g.BonePalette;
        if (pal != null && pal.Length > 1 && boneByNameHash != null)
        {
            int known = pal.Count(h => boneByNameHash.ContainsKey(h));
            if (known * 10 >= pal.Length * 9)
            {
                var map = new int[pal.Length];
                for (int i = 0; i < pal.Length; i++)
                    map[i] = boneByNameHash.TryGetValue(pal[i], out var b) ? b : -1;
                return map;
            }
            if (known > 0)
                warnings.Add($"{g.Name}: bone palette names {known}/{pal.Length} own bones; joints read as skeleton indices");
        }
        return null; // identity
    }

    static void WriteSkin(Gta6DecodedGeometry g, int vc, int nJoints, int[] map,
        Dictionary<string, object> attrs, Func<byte[], int?, int> appendView,
        Func<int, int, int, string, float[], float[], bool, int> addAccessor)
    {
        bool two = g.Joints1 != null && g.Weights1 != null && g.Joints1.Length == vc * 4 && g.Weights1.Length == vc * 4;
        int sets = two ? 2 : 1;
        var jj = new int[vc * 4 * sets];
        var ww = new byte[vc * 4 * sets];
        for (int i = 0; i < vc; i++)
        {
            int b = i * 4 * sets;
            for (int k = 0; k < 4; k++)
            {
                jj[b + k] = g.Joints0[i * 4 + k];
                ww[b + k] = g.Weights0 != null && g.Weights0.Length == vc * 4 ? g.Weights0[i * 4 + k] : (byte)(k == 0 ? 255 : 0);
                if (two)
                {
                    jj[b + 4 + k] = g.Joints1[i * 4 + k];
                    ww[b + 4 + k] = g.Weights1[i * 4 + k];
                }
            }
            for (int k = 0; k < 4 * sets; k++)
            {
                int j = jj[b + k];
                if (map != null) j = j < map.Length ? map[j] : -1;
                if (j < 0 || j >= nJoints) { jj[b + k] = 0; ww[b + k] = 0; }
                else jj[b + k] = j;
            }
            // keep weights summing to 255 when an index was dropped: the rest goes to the largest kept weight
            int sum = 0, top = 0;
            for (int k = 0; k < 4 * sets; k++)
            {
                sum += ww[b + k];
                if (ww[b + k] > ww[b + top]) top = k;
            }
            if (sum != 255)
                ww[b + top] = (byte)Math.Min(255, ww[b + top] + Math.Max(0, 255 - sum));
            for (int k = 0; k < 4 * sets; k++)
                if (ww[b + k] == 0) jj[b + k] = 0;
        }
        bool wide = jj.Any(j => j > 255);
        for (int s = 0; s < sets; s++)
        {
            byte[] jb = new byte[vc * 4 * (wide ? 2 : 1)];
            byte[] wb = new byte[vc * 4];
            for (int i = 0; i < vc; i++)
                for (int k = 0; k < 4; k++)
                {
                    int src = i * 4 * sets + s * 4 + k, dst = i * 4 + k;
                    if (wide) BinaryPrimitives.WriteUInt16LittleEndian(jb.AsSpan(dst * 2, 2), (ushort)jj[src]);
                    else jb[dst] = (byte)jj[src];
                    wb[dst] = ww[src];
                }
            attrs[$"JOINTS_{s}"] = addAccessor(appendView(jb, 34962), wide ? 5123 : 5121, vc, "VEC4", null, null, false);
            attrs[$"WEIGHTS_{s}"] = addAccessor(appendView(wb, 34962), 5121, vc, "VEC4", null, null, true);
        }
    }

    /// <summary>
    /// glTF material for one shader: base colour / normal as textures, every texture slot with its role,
    /// parameter name and hash in extras (the Blender add-on builds the node tree from them).
    /// Roles come from the effect bindings (feature 03) when the effect is known, else from the old heuristic.
    /// </summary>
    static Dictionary<string, object> BuildMaterial(Gta6DecodedDrawable d, int si, Func<ulong, int> textureFor,
        Action<ulong> ensureImage, IReadOnlyDictionary<ulong, Vanta.Games.GTA6.RPF9.Rpf9FileEntry> texturesByHash)
    {
        d.ShaderSamplers.TryGetValue(si, out var samplers);
        d.ShaderRecords.TryGetValue(si, out var rec);
        samplers ??= new Dictionary<int, ulong>();
        var fx = rec != null ? Vanta.Games.GTA6.Integration.Materials.MaterialsIntegration.Db?.Find(rec.EffectHash) : null;

        var slotList = new List<Dictionary<string, object>>();
        ulong albedo = 0, normal = 0, specular = 0;
        if (fx != null && rec != null)
        {
            var s = Vanta.Games.GTA6.Integration.Materials.MaterialRoles.Resolve(fx, rec.ParamHashes);
            ulong H(int i) => i >= 0 && samplers.TryGetValue(i, out var h) ? h : 0;
            albedo = H(s.Albedo); normal = H(s.Normal); specular = H(s.Specular);
            foreach (var kv in samplers.OrderBy(k => k.Key))
            {
                uint ph = kv.Key < rec.ParamHashes.Length ? rec.ParamHashes[kv.Key] : 0u;
                var tb = fx.Textures.FirstOrDefault(t => t.ParamHash == ph);
                var role = tb != null ? Vanta.Games.GTA6.Integration.Materials.MaterialRoles.Classify(tb) : Vanta.Games.GTA6.Integration.Materials.MaterialRole.Unknown;
                slotList.Add(SlotEntry(kv.Key, kv.Value, role.ToString(), tb?.ParamName ?? (ph != 0 ? $"0x{ph:x8}" : null)));
            }
        }
        else
        {
            // Effect unknown (no shader_effects dump): the old format-based heuristic
            uint effId = d.ShaderEffects.TryGetValue(si, out var e) ? e : 0u;
            var pbr = Gta6ShaderResolver.ClassifySlots(effId, samplers, texturesByHash);
            albedo = pbr.AlbedoHash; normal = pbr.NormalHash; specular = pbr.AttrsHash;
            foreach (var kv in samplers.OrderBy(k => k.Key))
            {
                string role = kv.Value == albedo ? "Albedo" : kv.Value == normal ? "Normal" : kv.Value == specular ? "Specular" : "Unknown";
                slotList.Add(SlotEntry(kv.Key, kv.Value, role, null));
            }
        }

        var pbrDict = new Dictionary<string, object> { ["metallicFactor"] = 0.0f, ["roughnessFactor"] = 0.8f };
        var mat = new Dictionary<string, object>
        {
            ["name"] = fx?.Name != null ? $"{fx.Name}_{si:D2}" : $"shader_{si:D2}",
            ["doubleSided"] = true,
            ["pbrMetallicRoughness"] = pbrDict,
        };
        // Alpha by effect family (classified by record flags; on the effects named, decal / alpha /
        // glass draw blended and cutout draws masked).
        string fxName = fx?.Name?.ToLowerInvariant() ?? "";
        if (fxName.Contains("decal") || fxName.Contains("alpha") || fxName.Contains("glass"))
            mat["alphaMode"] = "BLEND";
        else if (fxName.Contains("cutout"))
        {
            mat["alphaMode"] = "MASK";
            mat["alphaCutoff"] = 0.5f;
        }
        int ta = textureFor(albedo);
        if (ta >= 0) pbrDict["baseColorTexture"] = new Dictionary<string, object> { ["index"] = ta };
        else if (fxName.StartsWith("water"))
        {
            // Water has no colour picture; the glTF default would be opaque white.
            pbrDict["baseColorFactor"] = new[] { 0.03f, 0.16f, 0.2f, 0.7f };
            pbrDict["roughnessFactor"] = 0.05f;
            mat["alphaMode"] = "BLEND";
        }
        int tn = textureFor(normal);
        if (tn >= 0) mat["normalTexture"] = new Dictionary<string, object> { ["index"] = tn };

        // Every other slot gets its PNG written too (textureFor adds a glTF texture the material does not
        // reference; the add-on finds the image by the hash in extras).
        foreach (var sl in slotList)
        {
            ulong h = (ulong)sl["hash64"];
            if (h != albedo && h != normal) ensureImage(h);
            sl["hash"] = $"{h:x16}";
            sl.Remove("hash64");
        }

        byte bucket = d.Geometries.FirstOrDefault(g => g.ShaderIndex == si)?.RenderBucket ?? 1;
        mat["extras"] = new Dictionary<string, object>
        {
            ["shaderIndex"] = si,
            ["effect"] = fx?.Name,
            ["effectHash"] = rec != null ? $"{rec.EffectHash:x8}" : null,
            ["renderBucket"] = bucket,
            ["albedo"] = albedo != 0 ? $"{albedo:x16}" : null,
            ["normal"] = normal != 0 ? $"{normal:x16}" : null,
            ["specular"] = specular != 0 ? $"{specular:x16}" : null,
            ["slots"] = slotList,
        };
        return mat;
    }

    static Dictionary<string, object> SlotEntry(int slot, ulong hash, string role, string param) => new()
    {
        ["slot"] = slot,
        ["hash64"] = hash,
        ["role"] = role,
        ["param"] = param,
    };

    /// <summary>RAGE Z-up -> glTF Y-up for a row-vector transform: C^T * M * C, C = (x, y, z) -> (x, z, -y).</summary>
    static void DecomposeTrs(Matrix4x4 m, out Vector3 s, out Quaternion r, out Vector3 t)
    {
        if (!Matrix4x4.Decompose(m, out s, out r, out t))
        {
            t = m.Translation;
            s = Vector3.One;
            r = Quaternion.Identity;
        }
        r = Quaternion.Normalize(r);
    }

    /// <summary>
    /// glTF animation of the joints (nodes 0..n-1): local TRS per key, computed like the rest nodes
    /// (Y-up model transform, times the inverse of the parent's). A property is written only when it moves
    /// or differs from the rest node. Quaternions keep one hemisphere so LINEAR interpolation takes the short way.
    /// </summary>
    static int WriteAnimation(Dictionary<string, object> doc, GlbAnimation anim, Gta6DecodedSkeleton skel, int nJoints, bool yUp,
        Vector3[] restT, Quaternion[] restR, Vector3[] restS,
        Func<byte[], int?, int> appendView, Func<int, int, int, string, float[], float[], bool, int> addAccessor)
    {
        int keys = anim.Times.Length;
        var T = new Vector3[nJoints, keys];
        var R = new Quaternion[nJoints, keys];
        var S = new Vector3[nJoints, keys];
        var wy = new Matrix4x4[nJoints];
        for (int k = 0; k < keys; k++)
        {
            for (int i = 0; i < nJoints; i++) wy[i] = yUp ? ToYUp(anim.World[k][i]) : anim.World[k][i];
            for (int i = 0; i < nJoints; i++)
            {
                int p = skel.Bones[i].ParentIndex;
                var local = wy[i];
                if (p >= 0 && p < nJoints && p != i && Matrix4x4.Invert(wy[p], out var pinv)) local = wy[i] * pinv;
                DecomposeTrs(local, out S[i, k], out R[i, k], out T[i, k]);
                var prev = k > 0 ? R[i, k - 1] : restR[i];
                if (Quaternion.Dot(prev, R[i, k]) < 0) R[i, k] = -R[i, k];
            }
        }
        var times = new byte[keys * 4];
        for (int k = 0; k < keys; k++) BinaryPrimitives.WriteSingleLittleEndian(times.AsSpan(k * 4), anim.Times[k]);
        int input = addAccessor(appendView(times, null), 5126, keys, "SCALAR", new[] { anim.Times.Min() }, new[] { anim.Times.Max() }, false);
        var samplers = new List<Dictionary<string, object>>();
        var channels = new List<Dictionary<string, object>>();
        const float Eps = 1e-5f;
        void Channel(int node, string path, int comps, Func<int, int, float> value, Func<int, float> rest, Func<int, bool> differs = null)
        {
            bool moves = false;
            for (int k = 0; k < keys && !moves; k++)
                if (differs != null) moves = differs(k);
                else
                    for (int c = 0; c < comps && !moves; c++)
                        moves = MathF.Abs(value(k, c) - rest(c)) > Eps;
            if (!moves) return;
            var data = new byte[keys * comps * 4];
            for (int k = 0; k < keys; k++)
                for (int c = 0; c < comps; c++)
                    BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan((k * comps + c) * 4), value(k, c));
            int output = addAccessor(appendView(data, null), 5126, keys, comps == 4 ? "VEC4" : "VEC3", null, null, false);
            samplers.Add(new Dictionary<string, object> { ["input"] = input, ["output"] = output, ["interpolation"] = "LINEAR" });
            channels.Add(new Dictionary<string, object>
            {
                ["sampler"] = samplers.Count - 1,
                ["target"] = new Dictionary<string, object> { ["node"] = node, ["path"] = path },
            });
        }
        static float V3(Vector3 v, int c) => c == 0 ? v.X : c == 1 ? v.Y : v.Z;
        static float Q4(Quaternion q, int c) => c == 0 ? q.X : c == 1 ? q.Y : c == 2 ? q.Z : q.W;
        for (int i = 0; i < nJoints; i++)
        {
            int j = i;
            Channel(j, "translation", 3, (k, c) => V3(T[j, k], c), c => V3(restT[j], c));
            // a rotation equal to the rest up to sign is not a change
            Channel(j, "rotation", 4, (k, c) => Q4(R[j, k], c), c => Q4(restR[j], c),
                k => MathF.Abs(Quaternion.Dot(R[j, k], restR[j])) < 1f - Eps);
            Channel(j, "scale", 3, (k, c) => V3(S[j, k], c), c => V3(restS[j], c));
        }
        if (channels.Count == 0) return 0;
        var a = new Dictionary<string, object> { ["name"] = anim.Name, ["samplers"] = samplers, ["channels"] = channels };
        if (anim.Extras != null) a["extras"] = anim.Extras;
        doc["animations"] = new[] { a };
        return channels.Count;
    }

    static Matrix4x4 ToYUp(Matrix4x4 m)
    {
        var c = new Matrix4x4(
            1, 0, 0, 0,
            0, 0, -1, 0,
            0, 1, 0, 0,
            0, 0, 0, 1);
        return Matrix4x4.Transpose(c) * m * c;
    }

    /// <summary>
    /// glTF column-major array. A System.Numerics (row-vector) matrix stores the same 16 floats in the
    /// same order as the column-vector matrix glTF wants, so this is M11..M44 as stored.
    /// </summary>
    static float[] MatrixToArray(Matrix4x4 m) => new[]
    {
        m.M11, m.M12, m.M13, m.M14,
        m.M21, m.M22, m.M23, m.M24,
        m.M31, m.M32, m.M33, m.M34,
        m.M41, m.M42, m.M43, m.M44,
    };

    static byte SrgbToLinear8(byte v)
    {
        float c = v / 255f;
        float l = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        return (byte)(l * 255f + 0.5f);
    }

    static void WriteVec3(byte[] buf, int off, Vector3 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off, 4), v.X);
        BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off + 4, 4), v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off + 8, 4), v.Z);
    }

    public static Gta6DecodedDrawable ImportGlb(string glbPath, bool yUp = true)
    {
        byte[] data = File.ReadAllBytes(glbPath);
        if (data.Length < 28 || BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0, 4)) != GlbMagic)
            throw new InvalidDataException("Not a valid binary glTF (.glb) file.");

        int pos = 12;
        ReadOnlyMemory<byte> jsonChunk = default, binChunk = default;
        while (pos + 8 <= data.Length)
        {
            int clen = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos, 4));
            uint ctype = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 4, 4));
            pos += 8;
            if (pos + clen > data.Length) break;
            if (ctype == ChunkJson) jsonChunk = data.AsMemory(pos, clen);
            else if (ctype == ChunkBin) binChunk = data.AsMemory(pos, clen);
            pos += clen;
        }
        if (jsonChunk.IsEmpty || binChunk.IsEmpty)
            throw new InvalidDataException("GLB missing JSON or BIN chunk.");

        using var jdoc = JsonDocument.Parse(jsonChunk);
        var root = jdoc.RootElement;
        var bvs = root.GetProperty("bufferViews");
        var accs = root.GetProperty("accessors");

        ReadOnlySpan<byte> GetAccessorSlice(int accIdx, out int count, out int compType, out int stride)
        {
            var acc = accs[accIdx];
            count = acc.GetProperty("count").GetInt32();
            compType = acc.GetProperty("componentType").GetInt32();
            int bvIdx = acc.GetProperty("bufferView").GetInt32();
            var bv = bvs[bvIdx];
            int bvOff = bv.TryGetProperty("byteOffset", out var bo) ? bo.GetInt32() : 0;
            int accOff = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
            int bvLen = bv.GetProperty("byteLength").GetInt32();
            stride = bv.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : 0;
            return binChunk.Span.Slice(bvOff + accOff, bvLen - accOff);
        }

        // Map meshIndex -> node extras (lodIndex, shaderIndex)
        var nodeMeta = new Dictionary<int, (int Lod, int Shader, byte Bucket)>();
        if (root.TryGetProperty("nodes", out var nodesEl))
        {
            foreach (var nd in nodesEl.EnumerateArray())
            {
                if (!nd.TryGetProperty("mesh", out var mEl)) continue;
                int mi = mEl.GetInt32();
                int lod = 0, sh = 0; byte bkt = 1;
                if (nd.TryGetProperty("extras", out var ex))
                {
                    if (ex.TryGetProperty("lodIndex", out var le)) lod = le.GetInt32();
                    if (ex.TryGetProperty("shaderIndex", out var se)) sh = se.GetInt32();
                    if (ex.TryGetProperty("renderBucket", out var be)) bkt = (byte)be.GetInt32();
                }
                nodeMeta[mi] = (lod, sh, bkt);
            }
        }

        string drwName = Path.GetFileNameWithoutExtension(glbPath);
        var result = new Gta6DecodedDrawable { Name = drwName, LayoutKind = "glb_import" };

        var meshesEl = root.GetProperty("meshes");
        int gIdx = 0;
        for (int mi = 0; mi < meshesEl.GetArrayLength(); mi++)
        {
            var mEl = meshesEl[mi];
            string mName = mEl.TryGetProperty("name", out var ne) ? ne.GetString() : $"mesh_{mi:D2}";
            (int Lod, int Shader, byte Bucket) meta = nodeMeta.TryGetValue(mi, out var nm) ? nm : (0, 0, (byte)1);

            foreach (var prim in mEl.GetProperty("primitives").EnumerateArray())
            {
                var attrs = prim.GetProperty("attributes");
                if (!attrs.TryGetProperty("POSITION", out var posAccEl)) continue;

                var pSpan = GetAccessorSlice(posAccEl.GetInt32(), out int vc, out _, out int pStride);
                if (pStride == 0) pStride = 12;
                var positions = new Vector3[vc];
                for (int i = 0; i < vc; i++)
                {
                    float x = BinaryPrimitives.ReadSingleLittleEndian(pSpan.Slice(i * pStride, 4));
                    float y = BinaryPrimitives.ReadSingleLittleEndian(pSpan.Slice(i * pStride + 4, 4));
                    float z = BinaryPrimitives.ReadSingleLittleEndian(pSpan.Slice(i * pStride + 8, 4));
                    positions[i] = FromGltfVec(new Vector3(x, y, z), yUp);
                }

                Vector3[] normals = null;
                if (attrs.TryGetProperty("NORMAL", out var nAccEl))
                {
                    var nSpan = GetAccessorSlice(nAccEl.GetInt32(), out int nc, out _, out int nStride);
                    if (nStride == 0) nStride = 12;
                    if (nc == vc)
                    {
                        normals = new Vector3[vc];
                        for (int i = 0; i < vc; i++)
                        {
                            float x = BinaryPrimitives.ReadSingleLittleEndian(nSpan.Slice(i * nStride, 4));
                            float y = BinaryPrimitives.ReadSingleLittleEndian(nSpan.Slice(i * nStride + 4, 4));
                            float z = BinaryPrimitives.ReadSingleLittleEndian(nSpan.Slice(i * nStride + 8, 4));
                            var n = FromGltfVec(new Vector3(x, y, z), yUp);
                            float len = n.Length();
                            normals[i] = len > 1e-6f ? n / len : Vector3.UnitZ;
                        }
                    }
                }

                Vector4[] tangents = null;
                if (attrs.TryGetProperty("TANGENT", out var tAccEl))
                {
                    var tSpan = GetAccessorSlice(tAccEl.GetInt32(), out int tc, out _, out int tStride);
                    if (tStride == 0) tStride = 16;
                    if (tc == vc)
                    {
                        tangents = new Vector4[vc];
                        for (int i = 0; i < vc; i++)
                        {
                            float x = BinaryPrimitives.ReadSingleLittleEndian(tSpan.Slice(i * tStride, 4));
                            float y = BinaryPrimitives.ReadSingleLittleEndian(tSpan.Slice(i * tStride + 4, 4));
                            float z = BinaryPrimitives.ReadSingleLittleEndian(tSpan.Slice(i * tStride + 8, 4));
                            float w = BinaryPrimitives.ReadSingleLittleEndian(tSpan.Slice(i * tStride + 12, 4));
                            var tv = FromGltfVec(new Vector3(x, y, z), yUp);
                            float len = tv.Length();
                            tv = len > 1e-6f ? tv / len : Vector3.UnitX;
                            tangents[i] = new Vector4(tv, w >= 0 ? 1.0f : -1.0f);
                        }
                    }
                }

                Vector2[] uv0 = null;
                if (attrs.TryGetProperty("TEXCOORD_0", out var uvAccEl))
                {
                    var uSpan = GetAccessorSlice(uvAccEl.GetInt32(), out int uc, out _, out int uStride);
                    if (uStride == 0) uStride = 8;
                    if (uc == vc)
                    {
                        uv0 = new Vector2[vc];
                        for (int i = 0; i < vc; i++)
                        {
                            float u = BinaryPrimitives.ReadSingleLittleEndian(uSpan.Slice(i * uStride, 4));
                            float v = BinaryPrimitives.ReadSingleLittleEndian(uSpan.Slice(i * uStride + 4, 4));
                            uv0[i] = new Vector2(u, v);
                        }
                    }
                }

                uint[] colors0 = null;
                if (attrs.TryGetProperty("COLOR_0", out var cAccEl))
                {
                    var cSpan = GetAccessorSlice(cAccEl.GetInt32(), out int cc, out int cComp, out int cStride);
                    if (cc == vc && cComp == 5121)
                    {
                        if (cStride == 0) cStride = 4;
                        colors0 = new uint[vc];
                        for (int i = 0; i < vc; i++)
                            colors0[i] = BinaryPrimitives.ReadUInt32LittleEndian(cSpan.Slice(i * cStride, 4));
                    }
                }

                ushort[] indices;
                if (prim.TryGetProperty("indices", out var idxAccEl))
                {
                    var iSpan = GetAccessorSlice(idxAccEl.GetInt32(), out int ic, out int iComp, out _);
                    indices = new ushort[ic];
                    if (iComp == 5123)
                    {
                        for (int i = 0; i < ic; i++)
                            indices[i] = BinaryPrimitives.ReadUInt16LittleEndian(iSpan.Slice(i * 2, 2));
                    }
                    else if (iComp == 5125)
                    {
                        for (int i = 0; i < ic; i++)
                            indices[i] = (ushort)BinaryPrimitives.ReadUInt32LittleEndian(iSpan.Slice(i * 4, 4));
                    }
                    else if (iComp == 5121)
                    {
                        for (int i = 0; i < ic; i++) indices[i] = iSpan[i];
                    }
                }
                else
                {
                    indices = new ushort[vc];
                    for (int i = 0; i < vc; i++) indices[i] = (ushort)i;
                }

                int shIdx = prim.TryGetProperty("material", out var matEl) ? matEl.GetInt32() : meta.Shader;
                result.Geometries.Add(new Gta6DecodedGeometry
                {
                    Name = mName,
                    LodIndex = meta.Lod,
                    GeomIndex = gIdx++,
                    ShaderIndex = shIdx,
                    RenderBucket = meta.Bucket,
                    Positions = positions,
                    Normals = normals,
                    Tangents = tangents,
                    NormalsFromGame = normals != null,
                    Uv0 = uv0,
                    Colors0 = colors0,
                    Indices = indices,
                });
            }
        }

        return result;
    }
}
