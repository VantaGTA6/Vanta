using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>Um dicionario de clipes dentro de um archive: nome e offset do recurso (o mesmo "anim.rpf@&lt;offset hex&gt;" do SixNG).</summary>
public sealed record ClipDictionaryEntry(string Name, long Offset)
{
    public string Id(string archiveStem = "anim") => $"{archiveStem}.rpf@{Offset:x}";
}

/// <summary>
/// Le os bytes de um recurso crClipDictionary de um RPF9 (cadeia de streams zlib alinhados a 16 bytes a partir do offset do
/// recurso; sistema e graficos colados, como <c>dictionary_bytes</c> do SixNG) e lista os dicionarios de um archive pelo TOC.
/// shortcut: so streams zlib; uma pagina grafica pequena guardada sem compressao depois do ultimo stream nao e lida
/// (o SixNG tambem so le os streams do indice). Subir para a leitura de paginas do TOC se aparecer um dicionario assim.
/// </summary>
public static class ClipDictionaryLoader
{
    const int MaxChunks = 4096;
    const int Window = 512 * 1024;
    const long MaxTotal = 1L << 30;

    static bool IsZlibHeader(int b0, int b1) => b0 == 0x78 && (b1 == 0x01 || b1 == 0x5E || b1 == 0x9C || b1 == 0xDA);

    static uint Adler32(byte[] d)
    {
        uint a = 1, b = 0;
        int i = 0;
        while (i < d.Length)
        {
            int n = Math.Min(5552, d.Length - i);
            for (int k = 0; k < n; k++) { a += d[i + k]; b += a; }
            a %= 65521; b %= 65521;
            i += n;
        }
        return (b << 16) | a;
    }

    /// <summary>Fim real de um stream zlib dentro de <paramref name="buf"/>: o adler32 dos dados fica nos ultimos 4 bytes do stream.</summary>
    static int ConsumedLength(byte[] buf, int maxLen, int readAhead, byte[] decompressed)
    {
        uint adler = Adler32(decompressed);
        byte[] want = { (byte)(adler >> 24), (byte)(adler >> 16), (byte)(adler >> 8), (byte)adler };
        int fallback = -1;
        for (int end = Math.Min(readAhead, maxLen); end >= 6; end--)
        {
            if (buf[end - 4] == want[0] && buf[end - 3] == want[1] && buf[end - 2] == want[2] && buf[end - 1] == want[3])
            {
                int next = (end + 15) & ~15;
                if (next + 1 < maxLen && IsZlibHeader(buf[next], buf[next + 1])) return end;
                if (fallback < 0) fallback = end;
            }
        }
        return fallback > 0 ? fallback : 0; // sem o adler32 nos bytes lidos: stream truncado, o chamador amplia a janela
    }

    /// <summary>
    /// Concatena os streams zlib consecutivos a partir de <paramref name="offset"/>. Com <paramref name="firstOnly"/> le so o
    /// primeiro; com <paramref name="stopWhen"/>, para assim que os bytes lidos satisfazem o predicado. <paramref name="maxBytes"/> &gt; 0 limita a leitura
    /// ao tamanho guardado da entrada do TOC.
    /// </summary>
    public static byte[] ReadResourceBytes(string archivePath, long offset, bool firstOnly = false, long maxBytes = 0, Func<byte[], bool> stopWhen = null)
    {
        using var fs = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var all = new MemoryStream();
        long cur = offset, end = maxBytes > 0 ? Math.Min(fs.Length, offset + maxBytes) : fs.Length;
        for (int ch = 0; ch < MaxChunks && cur + 2 < end; ch++)
        {
            fs.Position = cur;
            int b0 = fs.ReadByte(), b1 = fs.ReadByte();
            if (!IsZlibHeader(b0, b1)) break;
            // um stream pode passar de 5 MB comprimido (paginas de sistema grandes): amplia a janela ate o adler32 aparecer
            byte[] dec = null;
            int used = 0;
            for (long win = Window; ; win *= 4)
            {
                int want = (int)Math.Min(win, fs.Length - cur);
                var raw = new byte[want];
                fs.Position = cur;
                int got = 0;
                while (got < want) { int r = fs.Read(raw, got, want - got); if (r <= 0) break; got += r; }
                int readAhead;
                try
                {
                    using var ms = new MemoryStream(raw, 0, got, writable: false);
                    using var zs = new ZLibStream(ms, CompressionMode.Decompress);
                    using var o = new MemoryStream();
                    zs.CopyTo(o);
                    dec = o.ToArray();
                    readAhead = (int)ms.Position;
                }
                catch (InvalidDataException) { dec = null; readAhead = -1; }
                if (dec != null && dec.Length > 0)
                {
                    used = ConsumedLength(raw, got, readAhead, dec);
                    if (used > 0) break;
                }
                if (got < want || want >= fs.Length - cur || win >= (1L << 30)) { dec = null; break; }
            }
            if (dec == null || dec.Length == 0) break;
            all.Write(dec, 0, dec.Length);
            if (firstOnly || all.Length > MaxTotal || (stopWhen != null && stopWhen(all.ToArray()))) break;
            cur += (used + 15L) & ~15L;
        }
        return all.ToArray();
    }

    public static ClipDictionary Load(string archivePath, long offset, long maxBytes = 0)
    {
        var b = ReadResourceBytes(archivePath, offset, false, maxBytes);
        if (b.Length == 0) throw new InvalidDataException($"no zlib stream at 0x{offset:x}");
        return ClipDictionary.Parse(b);
    }

    /// <summary>Nome do dicionario no offset (le streams ate o cabecalho do dicionario fechar), ou null se o recurso nao e um dicionario de clipes.</summary>
    public static string PeekName(string archivePath, long offset, long maxBytes = 0)
    {
        // a pagina de sistema pode se estender por varios streams (o ponteiro do mapa de clipes cai alem do primeiro): le ate o cabecalho fechar
        var b = ReadResourceBytes(archivePath, offset, false, maxBytes, ClipDictionaryParser.IsClipDictionary);
        return b.Length == 0 ? null : ClipDictionaryParser.DictionaryName(b);
    }

    /// <summary>
    /// Dicionarios entre as entradas de recurso do TOC (offset do recurso = offset da entrada + 0x10, como nos ids do SixNG).
    /// <paramref name="take"/> &gt; 0 limita quantas entradas olhar (a partir de <paramref name="skip"/>).
    /// </summary>
    public static List<ClipDictionaryEntry> List(string archivePath, TocArchive toc, int skip = 0, int take = 0)
    {
        // o offset de uma entrada e relativo a Base da sua tabela (archives aninhados)
        var entries = toc.Tables.SelectMany(t => t.Entries.Select(e => (Table: t, Entry: e)))
            .Where(x => x.Entry.ResourceType.HasValue && !x.Entry.IsProtected).Skip(skip);
        if (take > 0) entries = entries.Take(take);
        var found = new ConcurrentBag<ClipDictionaryEntry>();
        Parallel.ForEach(entries, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, x =>
        {
            long off = (long)(x.Table.Base + x.Entry.Offset) + 0x10;
            try
            {
                var n = PeekName(archivePath, off, (long)x.Entry.StoredSize);
                if (n != null) found.Add(new ClipDictionaryEntry(n, off));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { }
        });
        return found.OrderBy(x => x.Name, StringComparer.Ordinal).ThenBy(x => x.Offset).ToList();
    }
}
