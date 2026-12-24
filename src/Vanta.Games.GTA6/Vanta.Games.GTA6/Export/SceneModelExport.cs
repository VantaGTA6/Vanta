using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.Export;

/// <summary>
/// The models of a Blender scene: one .glb per model in one folder, all with the same texture folder,
/// so that a picture used by many models is written once.
/// </summary>
public static class SceneModelExport
{
    /// <summary>Folder of the pictures, next to the .glb files; the Blender add-on looks there too.</summary>
    public const string TextureFolder = "textures";

    private const int Workers = 4;

    /// <summary>
    /// Writes the models that <paramref name="load"/> can read. Returns model id => file name; the models that are missing
    /// from it could not be read, or were not reached when <paramref name="cancellation"/> stopped the export. They are written
    /// in the order of <paramref name="models"/>. Pictures are at most <paramref name="textureSize"/> pixels on their long side.
    /// </summary>
    public static Dictionary<string, string> Write(IReadOnlyList<(string ModelId, string Name)> models, string folder,
        Func<string, string, Gta6DecodedDrawable> load, Func<ulong, Texture> texture, int textureSize,
        IProgress<(int Done, int Total, long Bytes)> progress = null, CancellationToken cancellation = default)
    {
        var files = FileNames(models);
        Directory.CreateDirectory(folder);
        string pictures = Path.Combine(folder, TextureFolder);
        Directory.CreateDirectory(pictures);
        var written = new ConcurrentDictionary<ulong, Lazy<string>>();
        long bytes = 0;
        string Picture(ulong hash) => written.GetOrAdd(hash, h => new(() =>
        {
            string file = WritePicture(pictures, h, texture, textureSize);
            if (file != null) Interlocked.Add(ref bytes, new FileInfo(Path.Combine(folder, file)).Length);
            return file;
        })).Value;

        var done = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        // One at a time from the list: whole ranges per worker would not keep the order.
        Parallel.ForEach(Partitioner.Create(files, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Workers }, (item, loop) =>
        {
            if (cancellation.IsCancellationRequested)
            {
                loop.Stop();
                return;
            }
            try
            {
                var drawable = load(item.ModelId, item.Name);
                if (drawable is { Geometries.Count: > 0 })
                {
                    Gta6GltfConverter.ExportGlb(drawable, Path.Combine(folder, item.File), new Gta6GltfConverter.GlbExportOptions
                    {
                        Skin = false,
                        TextureFolder = TextureFolder,
                        TextureFile = Picture,
                    });
                    Interlocked.Add(ref bytes, new FileInfo(Path.Combine(folder, item.File)).Length);
                    done[item.ModelId] = item.File;
                }
            }
            // One model that cannot be read stays a cube in Blender; the disk being full or closed ends the export.
            catch (Exception ex) when (ex is not (IOException or UnauthorizedAccessException)) { }
            progress?.Report((Interlocked.Increment(ref count), files.Count, Interlocked.Read(ref bytes)));
        });
        return new Dictionary<string, string>(done, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>One file per model id, called after the model; models that share a name get a number.</summary>
    internal static List<(string ModelId, string Name, string File)> FileNames(IReadOnlyList<(string ModelId, string Name)> models)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<(string, string, string)>();
        foreach (var (id, name) in models)
        {
            if (!ids.Add(id))
                continue;
            string stem = Gta6BlenderExport.SafeName(string.IsNullOrWhiteSpace(name) ? id : name).Trim(' ', '.');
            if (stem.Length > 100) stem = stem[..100];
            if (stem.Length == 0) stem = "modelo";
            string unique = stem;
            for (int n = 2; !names.Add(unique); n++)
                unique = $"{stem}_{n}";
            result.Add((id, name, unique + ".glb"));
        }
        return result;
    }

    private static string WritePicture(string folder, ulong hash, Func<ulong, Texture> texture, int textureSize)
    {
        string name = $"{hash:x16}.png", path = Path.Combine(folder, name);
        if (texture(hash) is not { } tex)
            return null;
        int mip = MipFor(tex.Width, tex.Height, tex.MipLevels, textureSize);
        // From an earlier export to the same place: the name is the hash of the picture, so only its size can differ.
        if (SizeOf(path) == (TexturePng.MipWidth(tex, mip), TexturePng.MipHeight(tex, mip)))
            return $"{TextureFolder}/{name}";
        byte[] png;
        try { png = TexturePng.FromTexture(tex, mip); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return null; }
        // A cancelled export leaves no half picture for the next one to trust.
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, png);
        File.Move(temporary, path, overwrite: true);
        return $"{TextureFolder}/{name}";
    }

    private static (int, int) SizeOf(string path)
    {
        if (!File.Exists(path))
            return default;
        using var file = File.OpenRead(path);
        var header = new byte[24];
        return file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length ? TexturePng.PngSize(header) : default;
    }

    internal static int MipFor(int width, int height, int mips, int textureSize)
    {
        int mip = 0;
        while (mip + 1 < mips && Math.Max(width, height) >> mip > textureSize)
            mip++;
        return mip;
    }
}
