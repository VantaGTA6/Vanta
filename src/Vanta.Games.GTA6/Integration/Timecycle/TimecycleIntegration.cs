#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Timecycle;

/// <summary>
/// Clima e timecycle (XML do common.rpf). Le as entradas nao protegidas do TOC e as passa para <see cref="TimecycleDecoder.Decode"/>.
/// Sem jogo ou sem toc_common.json, <see cref="Data"/> fica null.
/// </summary>
public sealed class TimecycleIntegration : IGta6Integration
{
    public string Name => "Timecycle";

    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");

    /// <summary>Resultado da ultima leitura (null se nao houve dados). Carregado sob demanda por <see cref="Load"/>, nao no Register.</summary>
    public static DecodedTimecycle? Data { get; private set; }

    string? _archive;
    TocArchive? _toc;

    public void Register(Rpf9FileManager manager)
    {
        Data = null;
        _archive = null;
        _toc = null;
        if (string.IsNullOrEmpty(DumpsDir) || string.IsNullOrEmpty(GameDir)) return;
        var path = Path.Combine(GameDir, "common.rpf");
        if (!File.Exists(path)) return;
        _toc = new JsonTocProvider(DumpsDir).Get("common.rpf");
        if (_toc != null) _archive = path;
    }

    /// <summary>Le e decodifica os XML de clima (alguns segundos). Devolve null se o Register nao achou jogo/TOC.</summary>
    public DecodedTimecycle? Load()
    {
        if (_archive == null || _toc == null) return null;
        return Data = ReadCommon(_archive, _toc);
    }

    /// <summary>
    /// Entradas do TOC que nao sao recurso nem protegidas, lidas como cadeia de streams zlib no offset da entrada (sem +0x10: ids "common.rpf@31f000" do SixNG).
    /// So as que parecem XML entram no resultado. shortcut: entradas protegidas (cifradas) ficam de fora; nenhum XML de clima esta entre elas (ver 08_world.md).
    /// </summary>
    public static DecodedTimecycle ReadCommon(string archivePath, TocArchive toc) => TimecycleDecoder.Decode(ReadXmlEntries(archivePath, toc));

    /// <summary>As entradas XML legiveis do archive (id "common.rpf@&lt;offset hex&gt;", bytes). Usada tambem por Water (GridAtlasInfo e ajustes).</summary>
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
