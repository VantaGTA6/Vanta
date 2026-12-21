#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Timecycle;

/// <summary>
/// Weather and timecycle (the XML files of common.rpf), read on demand by <see cref="Load"/>, never at registration.
/// The files come from the archive index of common.rpf, or, without one, from an imported table of contents
/// (toc_common.json) when a dumps folder is set. Without the game or either source, <see cref="Data"/> stays null.
/// </summary>
public sealed class TimecycleIntegration : IGta6Integration
{
    public string Name => "Timecycle";

    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");

    /// <summary>Result of the last <see cref="Load"/> (null when there was no data).</summary>
    public static DecodedTimecycle? Data { get; private set; }

    public void Register(Rpf9FileManager manager) => Data = null;

    /// <summary>Reads and decodes the weather XML (a few seconds). Null without the game or a source for common.rpf.</summary>
    public DecodedTimecycle? Load()
    {
        var entries = ReadCommonXml(GameDir, DumpsDir);
        return entries == null ? null : Data = TimecycleDecoder.Decode(entries);
    }

    /// <summary>
    /// The XML files of common.rpf in <paramref name="gameDir"/>: from the archive index, else from the imported
    /// table of contents; null when neither is there. Also used by Water.
    /// </summary>
    public static List<(string Id, byte[] Data)>? ReadCommonXml(string? gameDir, string? dumpsDir)
    {
        if (string.IsNullOrEmpty(gameDir)) return null;
        var path = Path.Combine(gameDir, "common.rpf");
        if (!File.Exists(path)) return null;
        var ix = ArchiveIndexes.Get("common.rpf", path, dumpsDir);
        if (ix != null) return ReadXmlEntries(path, ix);
        if (string.IsNullOrEmpty(dumpsDir)) return null;
        var toc = new JsonTocProvider(dumpsDir).Get("common.rpf");
        return toc != null ? ReadXmlEntries(path, toc) : null;
    }

    public static DecodedTimecycle ReadCommon(string archivePath, ArchiveIndex index) => TimecycleDecoder.Decode(ReadXmlEntries(archivePath, index));

    public static DecodedTimecycle ReadCommon(string archivePath, TocArchive toc) => TimecycleDecoder.Decode(ReadXmlEntries(archivePath, toc));

    /// <summary>
    /// The XML files among the entries of an archive index that are not resources (id "common.rpf@&lt;offset hex&gt;",
    /// bytes). A file starts at its entry offset; its streams (64 KiB chunks for large files) are joined. Small files
    /// stored back to back may share one entry (the readers split the documents again). A text file stored right after a
    /// binary one can also be grouped into the binary entry: there every stream that does not continue a 64 KiB chunk
    /// is tried as the start of a file.
    /// </summary>
    public static List<(string Id, byte[] Data)> ReadXmlEntries(string archivePath, ArchiveIndex index)
    {
        var stem = Path.GetFileNameWithoutExtension(archivePath);
        var todo = index.Entries.Where(e => e.Kind is not (EntryKind.Resource or EntryKind.RageObj) && e.Streams.Count > 0)
            .SelectMany(e => e.Kind is EntryKind.Xml or EntryKind.Text ? new[] { e } : Files(e)).ToList();
        var found = new System.Collections.Concurrent.ConcurrentBag<(string, byte[])>();
        System.Threading.Tasks.Parallel.ForEach(todo, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, e =>
        {
            try
            {
                var b = ArchiveIndexes.Read(archivePath, e);
                if (b.Length > 0 && TimecycleDecoder.LooksLikeXml(b)) found.Add(($"{stem}.rpf@{e.Off:x}", b));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { }
        });
        return found.OrderBy(x => x.Item1, StringComparer.Ordinal).ToList();
    }

    /// <summary>An entry cut where a stream does not continue a 64 KiB chunk (each part may be a file of its own).</summary>
    static IEnumerable<IndexEntry> Files(IndexEntry e)
    {
        IndexEntry cur = null!;
        for (int i = 0; i < e.Streams.Count; i++)
        {
            var s = e.Streams[i];
            if (i == 0 || e.Streams[i - 1][2] != 0x10000)
            {
                if (cur != null) yield return cur;
                cur = new IndexEntry { Off = s[0], Kind = e.Kind, Sub = e.Sub, Ext = e.Ext };
            }
            cur.Streams.Add(s);
            cur.CSize += s[1];
            cur.USize += s[2];
        }
        if (cur != null) yield return cur;
    }

    /// <summary>
    /// The same from an imported table of contents: entries that are neither resources nor protected, read as the chain
    /// of zlib streams at the entry offset (no +0x10 for plain files).
    /// </summary>
    public static List<(string Id, byte[] Data)> ReadXmlEntries(string archivePath, TocArchive toc)
    {
        var stem = Path.GetFileNameWithoutExtension(archivePath);
        var found = new System.Collections.Concurrent.ConcurrentBag<(string, byte[])>();
        var todo = toc.Tables.SelectMany(t => t.Entries.Where(e => e.ResourceType == null && !e.IsProtected).Select(e => (Off: (long)(t.Base + e.Offset), Stored: (long)e.StoredSize))).ToList();
        System.Threading.Tasks.Parallel.ForEach(todo, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, e =>
        {
            try
            {
                var b = ClipDictionaryLoader.ReadResourceBytes(archivePath, e.Off, false, e.Stored);
                if (b.Length > 0 && TimecycleDecoder.LooksLikeXml(b)) found.Add(($"{stem}.rpf@{e.Off:x}", b));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { }
        });
        return found.OrderBy(x => x.Item1, StringComparer.Ordinal).ToList();
    }
}
