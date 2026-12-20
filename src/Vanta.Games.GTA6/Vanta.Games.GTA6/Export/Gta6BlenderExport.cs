using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Export;

/// <summary>
/// "Export to Blender" for GTA VI.
/// Object: native (decoder -> Gta6GltfConverter): one .glb with the drawable's own skeleton as armature,
/// PNG textures in &lt;name&gt;_tex and material roles in the material extras.
/// Ped: the whole character (body, head, outfit, helper bones, strand hair) is assembled in-process by
/// <see cref="NativePedLoader"/> (ported from SixNG outfit/pedskel/export/hairlink/gltf; no external tool).
/// The Blender add-on in tools/vanta_gta6_blender imports both.
/// </summary>
public static class Gta6BlenderExport
{
    public sealed class Result
    {
        public List<string> Files { get; } = new();
        public List<string> Warnings { get; } = new();
        public Gta6GltfConverter.GlbExportStats Stats { get; set; }
        public string Report()
        {
            var sb = new StringBuilder();
            foreach (var f in Files) sb.AppendLine(f);
            if (Stats != null)
                sb.AppendLine($"{Stats.Meshes} meshes, {Stats.Vertices} vertices, {Stats.Triangles} triangles, {Stats.Joints} joints ({Stats.SkinnedMeshes} skinned meshes), {Stats.Images} textures");
            foreach (var w in Warnings) sb.AppendLine("warning: " + w);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Decode the drawable at <paramref name="offset"/> of <paramref name="archive"/> and write
    /// &lt;outDir&gt;/&lt;name&gt;/&lt;name&gt;.glb (+ &lt;name&gt;_tex/*.png).
    /// </summary>
    public static Result ExportDrawable(Rpf9File archive, long offset, string name, string outDir,
        Func<ulong, byte[]> texturePng, IReadOnlyDictionary<ulong, Rpf9FileEntry> texturesByHash, bool allLods = false)
    {
        var (d1, d2) = archive.LoadResourceSegments(offset);
        if (d1.Length == 0 && d2.Length == 0)
            throw new InvalidDataException($"{name}: empty resource at 0x{offset:X}.");
        var drawable = Gta6DrawableDecoder.DecodeDrawable(d1, d2, name);
        if (drawable == null || drawable.Geometries.Count == 0)
            throw new InvalidDataException($"{name}: no geometry decoded (not a drawable/fragment?).");
        return ExportDecoded(drawable, outDir, texturePng, texturesByHash, allLods, new Dictionary<string, object>
        {
            ["archive"] = archive.Name,
            ["offset"] = $"0x{offset:X}",
        });
    }

    public static Result ExportDecoded(Gta6DecodedDrawable drawable, string outDir, Func<ulong, byte[]> texturePng,
        IReadOnlyDictionary<ulong, Rpf9FileEntry> texturesByHash, bool allLods = false, Dictionary<string, object> extras = null)
    {
        string safe = SafeName(drawable.Name);
        string dir = Path.Combine(outDir, safe);
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, safe + ".glb");
        var stats = Gta6GltfConverter.ExportGlb(drawable, glb, new Gta6GltfConverter.GlbExportOptions
        {
            AllLods = allLods,
            Skin = true,
            TexturePng = texturePng,
            TexturesByHash = texturesByHash,
            SceneExtras = extras,
        });
        var r = new Result { Stats = stats };
        r.Files.Add(glb);
        r.Warnings.AddRange(stats.Warnings);
        if (drawable.Skeleton == null && drawable.Geometries.Any(g => g.Joints0 != null))
            r.Warnings.Add("the meshes are skinned to a skeleton that is not in this file (ped part?): exported without armature; use the ped export");
        return r;
    }

    // ---------------------------------------------------------------- ped

    static readonly Regex PedModelRx = new(@"(?:^|_)((?:player|cs|sc|ig|a|s|u|mp|csb|hc)_[a-z]+\d{3}_\d{2})(?:_|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The ped model a file name belongs to (`..._player_story000_00_...` -> player_story000_00), or null.</summary>
    public static string PedModelFromName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var m = PedModelRx.Match(Path.GetFileNameWithoutExtension(name));
        return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
    }

    /// <summary>
    /// Assemble a whole character in-process (<see cref="NativePedLoader"/>: master skeleton + outfit parts + helper bones)
    /// and write &lt;outDir&gt;/&lt;model&gt;/&lt;model&gt;.glb (rigged, textured) and &lt;model&gt;.hair.glb (strand hair, when its
    /// grooms are linked). <paramref name="outfit"/> = index into the game's outfit list of the model.
    /// </summary>
    public static Result ExportPed(NativePedLoader loader, string model, int outfit, string outDir, int lod = 0)
    {
        var look = loader.LoadLook(model);
        if (look.Outfits.Count == 0) throw new InvalidDataException($"{model}: no outfit.");
        var o = look.Outfits[Math.Clamp(outfit, 0, look.Outfits.Count - 1)];
        var components = loader.Components(o, lod, strict: false);
        var assembled = loader.Assemble(look.Model, look.Fit, components, lod);
        var report = loader.Export(assembled, look, o, components, outDir);
        var r = new Result();
        foreach (var line in report.Split('\n').Select(l => l.Trim()))
        {
            if (line.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) && File.Exists(line)) r.Files.Add(line);
            else if (line.StartsWith("warning: ", StringComparison.Ordinal)) r.Warnings.Add(line[9..]);
        }
        return r;
    }

    public static string SafeName(string name)
    {
        var s = new string((name ?? "gta6").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return s.Length == 0 ? "gta6" : s;
    }
}
