using System;
using System.Collections.Generic;
using System.Diagnostics;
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
/// Ped: the whole character (body, head, outfit, hair) is assembled by SixNG (`outfit --hair`), which this
/// runs; the native ped assembly is not ported yet.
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

    // ---------------------------------------------------------------- ped (SixNG)

    static readonly Regex PedModelRx = new(@"(?:^|_)((?:player|cs|sc|ig|a|s|u|mp|csb|hc)_[a-z]+\d{3}_\d{2})(?:_|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The ped model a file name belongs to (`..._player_story000_00_...` -> player_story000_00), or null.</summary>
    public static string PedModelFromName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var m = PedModelRx.Match(Path.GetFileNameWithoutExtension(name));
        return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
    }

    /// <summary>Where sixng.exe is: SIXNG_EXE, else &lt;SIXNG_DIR&gt;\target\release\sixng.exe.</summary>
    public static string FindSixng()
    {
        if (Environment.GetEnvironmentVariable("SIXNG_EXE") is { Length: > 0 } exe && File.Exists(exe))
            return exe;
        if (Environment.GetEnvironmentVariable("SIXNG_DIR") is { Length: > 0 } dir)
        {
            var p = Path.Combine(dir, "target", "release", "sixng.exe");
            if (File.Exists(p)) return p;
        }
        // repository layout: <repo>\export\sixng_dumps and <repo>\tools\SixNG
        if (GTA6Game.DumpsFolder is { Length: > 0 } dumps)
        {
            var p = Path.GetFullPath(Path.Combine(dumps, "..", "..", "tools", "SixNG", "target", "release", "sixng.exe"));
            if (File.Exists(p)) return p;
        }
        return null;
    }

    /// <summary>
    /// The SixNG folder (holds `work\index`): the exe's repository root, i.e. the first parent of the exe
    /// that has a `work` folder. SixNG resolves its default work dir against the current directory.
    /// </summary>
    static string SixngRoot(string exe)
    {
        for (var d = new DirectoryInfo(Path.GetDirectoryName(exe)); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "work")))
                return d.FullName;
        return Path.GetDirectoryName(exe);
    }

    /// <summary>
    /// Assemble a whole character with SixNG: &lt;outDir&gt;/&lt;model&gt;/&lt;model&gt;.glb (rigged body, head, outfit,
    /// textures) and &lt;model&gt;.hair.glb (strand hair; the add-on turns it into hair curves).
    /// <paramref name="look"/> null = the model's own default parts (as export\lucia_sixng was made);
    /// N = outfit N of the game's outfit list (`sixng ped-look`).
    /// </summary>
    public static Result ExportPed(string model, int? look, string outDir, string gameDir, string sixngExe = null, int timeoutMs = 15 * 60 * 1000)
    {
        sixngExe ??= FindSixng();
        if (sixngExe == null)
            throw new FileNotFoundException("sixng.exe not found: set SIXNG_EXE (or SIXNG_DIR) to the SixNG build.");
        if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir))
            throw new DirectoryNotFoundException($"Game folder not found: '{gameDir}'.");

        string dir = Path.Combine(outDir, SafeName(model));
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, SafeName(model) + ".glb");
        var psi = new ProcessStartInfo(sixngExe)
        {
            WorkingDirectory = SixngRoot(sixngExe),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        var args = new List<string> { "--quiet", "--game", gameDir, "outfit", model, "--hair", "-o", glb };
        if (look.HasValue)
            args.InsertRange(5, new[] { "--look", look.Value.ToString() });
        foreach (var a in args)
            psi.ArgumentList.Add(a);

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start sixng.exe.");
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutMs))
        {
            try { p.Kill(true); } catch { }
            throw new TimeoutException($"sixng outfit {model} did not finish in {timeoutMs / 1000} s.");
        }
        string err = stderr.Result.Trim(), outp = stdout.Result.Trim();
        if (p.ExitCode != 0 || !File.Exists(glb))
            throw new InvalidOperationException($"sixng outfit {model} failed (exit {p.ExitCode}): {(err.Length > 0 ? err : outp)}");

        var r = new Result();
        r.Files.Add(glb);
        string hair = Path.ChangeExtension(glb, null) + ".hair.glb";
        if (File.Exists(hair)) r.Files.Add(hair);
        else r.Warnings.Add("no hair file written (character without strand hair?)");
        File.WriteAllText(Path.Combine(dir, "sixng_outfit.log"), $"{psi.FileName} {string.Join(' ', psi.ArgumentList)}\n{outp}\n{err}\n");
        return r;
    }

    public static string SafeName(string name)
    {
        var s = new string((name ?? "gta6").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return s.Length == 0 ? "gta6" : s;
    }
}
