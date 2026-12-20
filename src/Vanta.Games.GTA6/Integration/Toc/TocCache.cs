using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Toc;

/// <summary>
/// Binary copy of a parsed toc_&lt;archive&gt;.json, so start-up does not parse hundreds of megabytes
/// of JSON every time. The cache lives in the user's local application data (never in the game or
/// dump folder) and is keyed by the JSON's full path, size and modification time; any change to the
/// dump, or a cache that cannot be read, falls back to the JSON and rewrites the cache.
/// It stores exactly the fields <see cref="JsonTocProvider.Load"/> reads; nothing is derived.
/// </summary>
public static class TocCache
{
    const uint Magic = 0x434F5456; // "VTOC"
    const int Version = 1;

    /// <summary>Folder of the cache files. Defaults to %LOCALAPPDATA%\Vanta\cache\toc; the
    /// VANTA_CACHE_DIR environment variable or this property can move it; null disables the cache.</summary>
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
        return Path.Combine(root, "toc");
    }

    /// <summary>Cache file for a JSON dump, or null when the cache is disabled.</summary>
    public static string PathFor(string jsonPath)
    {
        if (Directory == null) return null;
        var info = new FileInfo(jsonPath);
        string key = $"{Version}|{Path.GetFullPath(jsonPath).ToLowerInvariant()}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 8).ToLowerInvariant();
        return Path.Combine(Directory, Path.GetFileNameWithoutExtension(jsonPath) + "_" + hash + ".bin");
    }

    /// <summary>Loads the TOC from the cache when it matches the JSON, otherwise parses the JSON and saves it.</summary>
    public static TocArchive Load(string jsonPath, Func<string, TocArchive> parse)
    {
        string cachePath = null;
        try { cachePath = PathFor(jsonPath); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        if (cachePath != null && File.Exists(cachePath))
        {
            try
            {
                using var stream = File.OpenRead(cachePath);
                var cached = Read(stream);
                if (cached != null) { Hits++; return cached; }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EndOfStreamException or InvalidDataException) { }
        }
        var toc = parse(jsonPath);
        Misses++;
        if (cachePath != null && toc != null)
            TrySave(cachePath, toc);
        return toc;
    }

    public static int Hits, Misses;

    static void TrySave(string cachePath, TocArchive toc)
    {
        string temp = cachePath + "." + Environment.ProcessId + ".tmp";
        try
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
            using (var stream = File.Create(temp))
                Write(stream, toc);
            File.Move(temp, cachePath, overwrite: true);
            // Older caches of the same dump are stale now.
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

    public static void Write(Stream stream, TocArchive toc)
    {
        using var w = new BinaryWriter(new BufferedStream(stream, 1 << 16), Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(Version);
        w.Write(toc.Archive != null);
        if (toc.Archive != null) w.Write(toc.Archive);
        w.Write(toc.Tables.Count);
        foreach (var t in toc.Tables)
        {
            w.Write(t.Base);
            w.Write(t.Rows);
            w.Write(t.DeclaredFiles);
            w.Write(t.DeclaredProtected);
            w.Write(t.DeclaredResources);
            w.Write(t.Entries.Count);
            foreach (var e in t.Entries)
            {
                byte present = (byte)((e.KeyId.HasValue ? 1 : 0) | (e.ResourceType.HasValue ? 2 : 0) | (e.Id.HasValue ? 4 : 0));
                w.Write(e.Row);
                w.Write(e.Offset);
                w.Write(e.StoredSize);
                w.Write(e.UnpackedSize);
                w.Write(e.Flags);
                w.Write(present);
                if (e.KeyId.HasValue) w.Write(e.KeyId.Value);
                if (e.ResourceType.HasValue) w.Write(e.ResourceType.Value);
                if (e.Id.HasValue) w.Write(e.Id.Value);
            }
        }
        w.Write(Magic);
        w.Flush();
    }

    /// <summary>Reads a cache written by <see cref="Write"/>; null when it is from another version.</summary>
    public static TocArchive Read(Stream stream)
    {
        using var r = new BinaryReader(new BufferedStream(stream, 1 << 16), Encoding.UTF8, leaveOpen: true);
        if (r.ReadUInt32() != Magic || r.ReadInt32() != Version) return null;
        string archive = r.ReadBoolean() ? r.ReadString() : null;
        int tableCount = r.ReadInt32();
        if (tableCount < 0) throw new InvalidDataException("bad table count");
        var tables = new List<TocTable>(tableCount);
        for (int i = 0; i < tableCount; i++)
        {
            ulong tbase = r.ReadUInt64();
            int rows = r.ReadInt32(), files = r.ReadInt32(), prot = r.ReadInt32(), res = r.ReadInt32();
            int count = r.ReadInt32();
            if (count < 0) throw new InvalidDataException("bad entry count");
            var entries = new List<TocEntry>(count);
            for (int j = 0; j < count; j++)
            {
                int row = r.ReadInt32();
                ulong offset = r.ReadUInt64(), stored = r.ReadUInt64(), unpacked = r.ReadUInt64();
                uint flags = r.ReadUInt32();
                byte present = r.ReadByte();
                entries.Add(new TocEntry
                {
                    Row = row, Offset = offset, StoredSize = stored, UnpackedSize = unpacked, Flags = flags,
                    KeyId = (present & 1) != 0 ? r.ReadUInt32() : null,
                    ResourceType = (present & 2) != 0 ? r.ReadUInt32() : null,
                    Id = (present & 4) != 0 ? r.ReadUInt64() : null,
                });
            }
            tables.Add(new TocTable { Base = tbase, Rows = rows, DeclaredFiles = files, DeclaredProtected = prot, DeclaredResources = res, Entries = entries });
        }
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("truncated cache");
        JsonTocProvider.LinkNested(tables);
        return new TocArchive { Archive = archive, Tables = tables };
    }
}
