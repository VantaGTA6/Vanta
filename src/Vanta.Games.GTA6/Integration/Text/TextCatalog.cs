#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Toc;

namespace Vanta.Games.GTA6.Integration.Text;

/// <summary>Uma tabela de texto encontrada num archive: id do SixNG ("data.rpf@11f4010"), offset do recurso e strings por hash de rotulo.</summary>
public sealed record TextTableData(string Id, long Offset, SortedDictionary<uint, string> Strings);

/// <summary>
/// Lista e le as tabelas de texto de um archive (data.rpf). As tabelas sao recursos do TOC de tipo 111 (0x6f); o offset do recurso e o da entrada + 0x10
/// (mesmo id do SixNG). A leitura dos bytes reaproveita <see cref="ClipDictionaryLoader.ReadResourceBytes"/> (cadeia de streams zlib).
/// shortcut: so entradas nao protegidas (cifradas) sao lidas; no data.rpf todas as tabelas de texto sao claras. Subir se aparecer uma cifrada.
/// </summary>
public sealed class TextCatalog
{
    /// <summary>Tipo de recurso do TOC das tabelas de texto (observado: 14.482 entradas de data.rpf, todas decodificam).</summary>
    public const uint ResourceType = 111;
    const long MaxSize = 64L << 20;

    readonly string _archivePath;
    readonly string _stem;
    readonly List<(long Offset, long Stored)> _candidates;

    public TextCatalog(string archivePath, TocArchive toc)
    {
        _archivePath = archivePath;
        _stem = Path.GetFileNameWithoutExtension(archivePath);
        _candidates = toc.Tables
            .SelectMany(t => t.Entries.Where(e => e.ResourceType == ResourceType && !e.IsProtected && e.UnpackedSize <= (ulong)MaxSize)
                .Select(e => ((long)(t.Base + e.Offset) + 0x10, (long)e.StoredSize)))
            .OrderBy(x => x.Item1)
            .ToList();
    }

    /// <summary>Quantidade de candidatos (entradas de tipo 111 legiveis).</summary>
    public int CandidateCount => _candidates.Count;

    public IReadOnlyList<long> Offsets => _candidates.Select(c => c.Offset).ToList();

    public string Id(long offset) => $"{_stem}.rpf@{offset:x}";

    /// <summary>Le uma tabela pelo offset do recurso; null se o recurso nao for tabela de texto.</summary>
    public TextTableData? Read(long offset)
    {
        long stored = 0;
        foreach (var c in _candidates) if (c.Offset == offset) { stored = c.Stored; break; }
        var b = ClipDictionaryLoader.ReadResourceBytes(_archivePath, offset, false, stored);
        if (b.Length == 0 || !TextTable.IsTextTable(b)) return null;
        return new TextTableData(Id(offset), offset, TextTable.Parse(b));
    }

    /// <summary>Le todas as tabelas (em paralelo), em ordem de offset. <paramref name="errors"/> conta as que falharam na decodificacao.</summary>
    public List<TextTableData> ReadAll(out int errors, IReadOnlyCollection<long>? only = null)
    {
        var found = new ConcurrentBag<TextTableData>();
        int err = 0;
        var todo = only == null ? _candidates : _candidates.Where(c => only.Contains(c.Offset)).ToList();
        Parallel.ForEach(todo, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, c =>
        {
            try
            {
                var b = ClipDictionaryLoader.ReadResourceBytes(_archivePath, c.Offset, false, c.Stored);
                if (b.Length == 0 || !TextTable.IsTextTable(b)) return;
                found.Add(new TextTableData(Id(c.Offset), c.Offset, TextTable.Parse(b)));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { System.Threading.Interlocked.Increment(ref err); }
        });
        errors = err;
        return found.OrderBy(t => t.Offset).ToList();
    }

    /// <summary>Hash de um rotulo (joaat em minusculas).</summary>
    public static uint LabelHash(string label) => NameHash.Joaat(label);

    /// <summary>Busca um rotulo (nome ou hash) em tabelas ja lidas; devolve (id da tabela, string) de cada uma que o tem.</summary>
    public static IEnumerable<(string TableId, string Text)> Lookup(IEnumerable<TextTableData> tables, string label)
    {
        uint h = label.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToUInt32(label[2..], 16) : LabelHash(label);
        foreach (var t in tables)
            if (t.Strings.TryGetValue(h, out var s)) yield return (t.Id, s);
    }
}
