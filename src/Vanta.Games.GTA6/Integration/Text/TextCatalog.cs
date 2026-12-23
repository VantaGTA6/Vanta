#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Toc;

namespace Vanta.Games.GTA6.Integration.Text;

/// <summary>A text table of an archive: id ("data.rpf@11f4010"), resource offset and strings by label hash.</summary>
public sealed record TextTableData(string Id, long Offset, SortedDictionary<uint, string> Strings);

/// <summary>
/// Lists and reads the text tables of an archive (data.rpf). Text tables are meta resources ("PRD0" sub type 0x7a)
/// whose block table has the string-reference, hash-map and string-blob blocks (<see cref="TextTable.IsTextTable"/>).
/// From the archive index every 0x7a resource is checked once (its system page only); the entry streams are then
/// read directly. With an imported table of contents instead, the candidates are its type 111 resources and the
/// bytes are read as the chain of zlib streams at the resource offset (entry offset + 0x10).
/// </summary>
public sealed class TextCatalog
{
    /// <summary>Resource type of the text tables in an imported table of contents.</summary>
    public const uint ResourceType = 111;
    /// <summary>"PRD0" sub type of meta resources (text tables are among them).</summary>
    public const string MetaSubType = "7a";
    const long MaxSize = 64L << 20;

    readonly string _archivePath;
    readonly string _stem;
    readonly List<(long Offset, long Stored, IndexEntry? Entry)> _candidates;

    /// <summary>Text tables from an imported table of contents (type 111 resources that are not protected).</summary>
    public TextCatalog(string archivePath, TocArchive toc)
    {
        _archivePath = archivePath;
        _stem = Path.GetFileNameWithoutExtension(archivePath);
        _candidates = toc.Tables
            .SelectMany(t => t.Entries.Where(e => e.ResourceType == ResourceType && !e.IsProtected && e.UnpackedSize <= (ulong)MaxSize)
                .Select(e => ((long)(t.Base + e.Offset) + 0x10, (long)e.StoredSize, (IndexEntry?)null)))
            .OrderBy(x => x.Item1)
            .ToList();
    }

    /// <summary>Text tables from the archive index: the 0x7a resources whose system page is a text table.</summary>
    public TextCatalog(string archivePath, ArchiveIndex index)
    {
        _archivePath = archivePath;
        _stem = Path.GetFileNameWithoutExtension(archivePath);
        var meta = index.Entries.Where(e => e.Kind == EntryKind.Resource && e.Sub == MetaSubType && e.USize <= MaxSize && e.Streams.Count > 0)
            .OrderBy(e => e.Off).ToList();
        var keep = new bool[meta.Count];
        Parallel.For<FileStream>(0, meta.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) },
            () => new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16, FileOptions.RandomAccess),
            (int i, ParallelLoopState state, FileStream f) =>
            {
                try
                {
                    var sys = ResourceNames.ReadSys(f, meta[i], out _);
                    keep[i] = sys != null && TextTable.HasTextBlocks(sys);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException) { }
                return f;
            },
            f => f.Dispose());
        _candidates = meta.Where((e, i) => keep[i]).Select(e => (e.Off, ArchiveIndexes.Span(e), (IndexEntry?)e)).ToList();
    }

    /// <summary>Number of tables found.</summary>
    public int CandidateCount => _candidates.Count;

    public IReadOnlyList<long> Offsets => _candidates.Select(c => c.Offset).ToList();

    public string Id(long offset) => $"{_stem}.rpf@{offset:x}";

    byte[] Bytes((long Offset, long Stored, IndexEntry? Entry) c) =>
        c.Entry != null ? ArchiveIndexes.Read(_archivePath, c.Entry) : ClipDictionaryLoader.ReadResourceBytes(_archivePath, c.Offset, false, c.Stored);

    /// <summary>Reads one table by resource offset; null when the resource there is not a text table.</summary>
    public TextTableData? Read(long offset)
    {
        var c = _candidates.FirstOrDefault(x => x.Offset == offset);
        var b = c.Offset == offset ? Bytes(c) : ClipDictionaryLoader.ReadResourceBytes(_archivePath, offset);
        if (b.Length == 0 || !TextTable.IsTextTable(b)) return null;
        return new TextTableData(Id(offset), offset, TextTable.Parse(b));
    }

    /// <summary>Reads every table (in parallel), by offset. <paramref name="errors"/> counts the ones that failed to decode.</summary>
    public List<TextTableData> ReadAll(out int errors, IReadOnlyCollection<long>? only = null)
    {
        var found = new ConcurrentBag<TextTableData>();
        int err = 0;
        var todo = only == null ? _candidates : _candidates.Where(c => only.Contains(c.Offset)).ToList();
        Parallel.ForEach(todo, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, c =>
        {
            try
            {
                var b = Bytes(c);
                if (b.Length == 0 || !TextTable.IsTextTable(b)) return;
                found.Add(new TextTableData(Id(c.Offset), c.Offset, TextTable.Parse(b)));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { System.Threading.Interlocked.Increment(ref err); }
        });
        errors = err;
        return found.OrderBy(t => t.Offset).ToList();
    }

    /// <summary>Hash of a label (joaat of the lower-case label).</summary>
    public static uint LabelHash(string label) => NameHash.Joaat(label);

    /// <summary>Looks a label (name or 0x hash) up in tables already read; (table id, string) of each table that has it.</summary>
    public static IEnumerable<(string TableId, string Text)> Lookup(IEnumerable<TextTableData> tables, string label)
    {
        uint h = label.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToUInt32(label[2..], 16) : LabelHash(label);
        foreach (var t in tables)
            if (t.Strings.TryGetValue(h, out var s)) yield return (t.Id, s);
    }
}
