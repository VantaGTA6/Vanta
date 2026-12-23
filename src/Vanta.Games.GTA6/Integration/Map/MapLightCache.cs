using System;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>
/// Binary copy of the lights read from SixNG's world.jsonl (gigabytes of JSON), so the World Editor does
/// not parse it at every start. Like the TOC cache it lives in the user's local application data (never in
/// the game or dump folder), is keyed by the JSON's full path, size and modification time, and stores only
/// the fields <see cref="MapLightGrid.Parse"/> reads. A cache that cannot be read is ignored and rewritten.
/// </summary>
public static class MapLightCache
{
    const uint Magic = 0x5448474C; // "LGHT"
    const int Version = 1;

    /// <summary>%LOCALAPPDATA%\Vanta\cache\lights (or VANTA_CACHE_DIR\lights); null disables the cache.</summary>
    public static string Directory { get; set; } = DefaultDirectory();

    static string DefaultDirectory()
    {
        string root = Environment.GetEnvironmentVariable("VANTA_CACHE_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return null;
            root = Path.Combine(local, "Vanta", "cache");
        }
        return Path.Combine(root, "lights");
    }

    public static string PathFor(string jsonPath)
    {
        if (Directory == null) return null;
        var info = new FileInfo(jsonPath);
        string key = $"{Version}|{Path.GetFullPath(jsonPath).ToLowerInvariant()}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 8).ToLowerInvariant();
        return Path.Combine(Directory, Path.GetFileNameWithoutExtension(jsonPath) + "_" + hash + ".bin");
    }

    public static MapLightGrid TryRead(string cachePath)
    {
        if (!File.Exists(cachePath)) return null;
        try
        {
            using var stream = File.OpenRead(cachePath);
            return Read(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EndOfStreamException or InvalidDataException)
        {
            return null;
        }
    }

    public static void TrySave(string cachePath, MapLightGrid grid)
    {
        string temp = cachePath + "." + Environment.ProcessId + ".tmp";
        try
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
            using (var stream = File.Create(temp))
                Write(stream, grid);
            File.Move(temp, cachePath, overwrite: true);
            string stem = Path.GetFileName(cachePath);
            stem = stem.Substring(0, stem.LastIndexOf('_') + 1);
            foreach (var old in System.IO.Directory.EnumerateFiles(Path.GetDirectoryName(cachePath), stem + "*.bin"))
                if (!string.Equals(old, cachePath, StringComparison.OrdinalIgnoreCase))
                    try { File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    public static void Write(Stream stream, MapLightGrid grid)
    {
        using var w = new BinaryWriter(new BufferedStream(stream, 1 << 16), Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(Version);
        w.Write(grid.Count);
        w.Write(grid.Skipped);
        int written = 0;
        foreach (var l in grid.All())
        {
            W(w, l.Position); W(w, l.Direction); W(w, l.Tangent); W(w, l.Extents); W(w, l.Colour);
            w.Write(l.Type);
            w.Write(l.Intensity); w.Write(l.Range); w.Write(l.FalloffExponent); w.Write(l.ConeInnerDeg); w.Write(l.ConeOuterDeg);
            w.Write(l.TimeFlags);
            w.Write(l.NightOnly);
            written++;
        }
        if (written != grid.Count) throw new InvalidDataException("light count changed while writing");
        w.Write(Magic);
        w.Flush();
    }

    public static MapLightGrid Read(Stream stream)
    {
        using var r = new BinaryReader(new BufferedStream(stream, 1 << 16), Encoding.UTF8, leaveOpen: true);
        if (r.ReadUInt32() != Magic || r.ReadInt32() != Version) return null;
        int count = r.ReadInt32();
        int skipped = r.ReadInt32();
        if (count < 0 || count > 50_000_000) throw new InvalidDataException("bad light count");
        var grid = new MapLightGrid();
        for (int i = 0; i < count; i++)
        {
            var l = new MapLight
            {
                Position = V(r), Direction = V(r), Tangent = V(r), Extents = V(r), Colour = V(r),
                Type = r.ReadInt32(),
                Intensity = r.ReadSingle(), Range = r.ReadSingle(), FalloffExponent = r.ReadSingle(),
                ConeInnerDeg = r.ReadSingle(), ConeOuterDeg = r.ReadSingle(),
                TimeFlags = r.ReadUInt32(),
                NightOnly = r.ReadBoolean(),
            };
            grid.Add(l);
        }
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("truncated light cache");
        grid.SetSkipped(skipped);
        return grid;
    }

    static void W(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
    static Vector3 V(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
