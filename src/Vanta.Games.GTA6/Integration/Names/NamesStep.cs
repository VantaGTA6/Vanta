using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.Integration.Names;

/// <summary>
/// Builds the hash-name dictionary (<c>names.json</c>) from the user's own game files. Words are gathered per source,
/// then every word is filed under the joaat of its lower-case form and, when it has capitals, also under the joaat of
/// its exact spelling:
/// <list type="bullet">
/// <item>"common": identifiers in the text, XML and plain binary entries of common.rpf (the game's data and config).</item>
/// <item>"mounts": virtual file-system paths those entries mention (<c>platform:/x/y.rpf</c>, <c>$(mount)/x</c>),
/// the path without extension and the file name with it.</item>
/// <item>"shaders": NUL-delimited identifiers in the raw bytes of shaders.rpf (technique, pass and parameter names).</item>
/// </list>
/// Output: <c>{"version":1,"names":{hex8:[[name,source],..]},"exact":{hex8:[[name,source],..]}}</c>, keys sorted, the
/// lower-case spelling first, as <see cref="NameDictionary.Load"/> reads it.
/// </summary>
public sealed class NamesStep : IIndexStep
{
    public const string FileName = "names.json";

    public string Name => "name dictionary";
    public string Output => FileName;
    public IReadOnlyList<string> Archives { get; } = new[] { "common.rpf", "shaders.rpf" };

    /// <summary>Word counts of the last build per source, and how many common.rpf entries were read.</summary>
    public sealed record Result(int Hashes, int ExactHashes, int Common, int Mounts, int Shaders, int EntriesRead, int MountPaths);

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index("common.rpf") ?? throw new InvalidDataException("common.rpf is not indexed.");
        Build(ix, ctx.ArchivePath("common.rpf"), ctx.ArchivePath("shaders.rpf"), ctx.OutputPath(FileName),
            (d, t) => ctx.Report(Name, d, t), ctx.Cancel);
    }

    /// <summary>Builds from an archive index of common.rpf and the archive files; writes <paramref name="outPath"/>.</summary>
    public static Result Build(ArchiveIndex common, string commonPath, string shadersPath, string outPath,
        Action<long, long> progress = null, System.Threading.CancellationToken cancel = default)
    {
        var commonWords = new HashSet<string>(StringComparer.Ordinal);
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        int read = 0;
        var todo = common.Entries.Where(e => e.Kind is EntryKind.Xml or EntryKind.Text or EntryKind.Bin).ToList();
        using (var f = new FileStream(commonPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.RandomAccess))
        {
            for (int i = 0; i < todo.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                byte[] b;
                try { b = ReadEntry(f, todo[i]); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { continue; }
                Identifiers(b, commonWords);
                MountPaths(b, paths);
                read++;
                if (i % 64 == 0) progress?.Invoke(i, todo.Count + 1);
            }
        }
        var mounts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in paths) foreach (var n in PathNames(p)) mounts.Add(n);
        var shaders = new HashSet<string>(StringComparer.Ordinal);
        if (File.Exists(shadersPath)) FileCStrings(shadersPath, shaders, cancel);
        progress?.Invoke(todo.Count, todo.Count + 1);

        var names = new SortedDictionary<string, List<(string Name, string Source)>>(StringComparer.Ordinal);
        var exact = new SortedDictionary<string, List<(string Name, string Source)>>(StringComparer.Ordinal);
        foreach (var (src, set) in new[] { ("common", commonWords), ("mounts", mounts), ("shaders", shaders) })
        {
            // the lower-case spelling first: shader and parameter names are lower case, and it then stands for the hash
            var sorted = set.OrderBy(HasUpper).ThenBy(n => n, StringComparer.Ordinal);
            foreach (var n in sorted)
            {
                string key = NameHash.Joaat(n).ToString("x8");
                if (!names.TryGetValue(key, out var list)) names[key] = list = new List<(string, string)>();
                if (!list.Any(x => x.Source == src && string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)))
                    list.Add((n, src));
                if (HasUpper(n))
                {
                    string ek = NameHash.JoaatExact(n).ToString("x8");
                    if (!exact.TryGetValue(ek, out var el)) exact[ek] = el = new List<(string, string)>();
                    el.Add((n, src));
                }
            }
        }
        Write(outPath, names, exact);
        progress?.Invoke(todo.Count + 1, todo.Count + 1);
        return new Result(names.Count, exact.Count, commonWords.Count, mounts.Count, shaders.Count, read, paths.Count);
    }

    /// <summary>All streams of an entry, decompressed and joined.</summary>
    static byte[] ReadEntry(FileStream f, IndexEntry e)
    {
        if (e.Streams.Count == 1) return ResourceNames.ReadStream(f, e.Streams[0]);
        using var ms = new MemoryStream((int)Math.Min(e.USize, int.MaxValue));
        foreach (var st in e.Streams) ms.Write(ResourceNames.ReadStream(f, st));
        return ms.ToArray();
    }

    static void Write(string path, SortedDictionary<string, List<(string Name, string Source)>> names, SortedDictionary<string, List<(string Name, string Source)>> exact)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        using (var w = new Utf8JsonWriter(fs))
        {
            w.WriteStartObject();
            w.WriteNumber("version", 1);
            foreach (var (prop, map) in new[] { ("names", names), ("exact", exact) })
            {
                w.WriteStartObject(prop);
                foreach (var (key, list) in map)
                {
                    w.WriteStartArray(key);
                    foreach (var (n, s) in list)
                    {
                        w.WriteStartArray();
                        w.WriteStringValue(n);
                        w.WriteStringValue(s);
                        w.WriteEndArray();
                    }
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    static bool HasUpper(string s)
    {
        foreach (char c in s) if (c >= 'A' && c <= 'Z') return true;
        return false;
    }

    static bool IsAlpha(byte c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    static bool IsAlnum(byte c) => IsAlpha(c) || (c >= '0' && c <= '9');
    static bool IsWordChar(byte c) => IsAlnum(c) || c == '_';
    static bool IsLowerCase(byte c) => c >= 'a' && c <= 'z';

    /// <summary>An identifier: 3 to 96 letters, digits or '_', not starting with a digit.</summary>
    static bool IsIdent(ReadOnlySpan<byte> s)
    {
        if (s.Length < 3 || s.Length > 96 || !(IsAlpha(s[0]) || s[0] == '_')) return false;
        foreach (byte c in s) if (!IsWordChar(c)) return false;
        return true;
    }

    /// <summary>Identifiers of a text buffer (runs of letters, digits and '_', with at least one letter).</summary>
    public static void Identifiers(ReadOnlySpan<byte> b, HashSet<string> into)
    {
        int i = 0;
        while (i < b.Length)
        {
            if (!IsWordChar(b[i])) { i++; continue; }
            int s = i;
            bool letter = false;
            while (i < b.Length && IsWordChar(b[i])) letter |= IsAlpha(b[i++]);
            var w = b.Slice(s, i - s);
            if (letter && IsIdent(w)) into.Add(Encoding.ASCII.GetString(w));
        }
    }

    static bool IsPathChar(byte c) => IsAlnum(c) || c is (byte)'_' or (byte)'.' or (byte)'/' or (byte)'-' or (byte)'%' or (byte)'@';

    /// <summary>
    /// Virtual file-system paths of a buffer: <c>&lt;mount&gt;:/&lt;path&gt;</c> (mount of 2 to 24 word characters starting
    /// with a letter, not followed by a second '/') and <c>$(&lt;mount&gt;)/&lt;path&gt;</c>. Trailing '.' and '/' are
    /// dropped; at least one path character must follow the mount.
    /// </summary>
    public static void MountPaths(ReadOnlySpan<byte> b, SortedSet<string> into)
    {
        for (int i = 0; i + 1 < b.Length; i++)
        {
            if (b[i] == ':' && b[i + 1] == '/')
            {
                int s = i;
                while (s > 0 && IsWordChar(b[s - 1])) s--;
                int len = i - s;
                bool doubleSlash = i + 2 < b.Length && b[i + 2] == '/';
                if (len >= 2 && len <= 24 && IsAlpha(b[s]) && !doubleSlash) AddPath(b, s, i + 2, into);
            }
            else if (b[i] == '$' && b[i + 1] == '(')
            {
                int e = i + 2;
                while (e < b.Length && IsWordChar(b[e])) e++;
                int len = e - i - 2;
                if (len >= 2 && len <= 24 && e + 1 < b.Length && b[e] == ')' && b[e + 1] == '/') AddPath(b, i, e + 2, into);
            }
        }
    }

    static void AddPath(ReadOnlySpan<byte> b, int start, int body, SortedSet<string> into)
    {
        int end = body;
        while (end < b.Length && IsPathChar(b[end])) end++;
        while (end > body && (b[end - 1] == '.' || b[end - 1] == '/')) end--;
        if (end > body) into.Add(Encoding.ASCII.GetString(b.Slice(start, end - start)));
    }

    /// <summary>The names a mount path adds: the path as written and, when its file name has an extension, the path
    /// without it and the file name with it.</summary>
    public static IEnumerable<string> PathNames(string p)
    {
        yield return p;
        int slash = p.LastIndexOf('/');
        string file = slash < 0 ? p : p[(slash + 1)..];
        int dot = file.LastIndexOf('.');
        if (dot > 0)
        {
            yield return p[..(p.Length - file.Length + dot)];
            yield return file;
        }
    }

    /// <summary>A NUL-delimited word of a binary file counts when it is an identifier of 4+ characters with 3+ lower-case letters.</summary>
    static bool IsCString(ReadOnlySpan<byte> w)
    {
        if (w.Length < 4 || !IsIdent(w)) return false;
        int lower = 0;
        foreach (byte c in w) if (IsLowerCase(c)) lower++;
        return lower >= 3;
    }

    /// <summary>Identifiers between two NULs anywhere in a file, read in 4 MiB pieces.</summary>
    public static void FileCStrings(string path, HashSet<string> into, System.Threading.CancellationToken cancel = default)
    {
        const int Piece = 4 << 20, Keep = 97;
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
        var buf = new byte[Piece + Keep];
        int carry = 0;
        bool first = true;
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            int n = f.Read(buf, carry, Piece);
            int len = carry + n;
            var b = buf.AsSpan(0, len);
            // a word needs a NUL on both sides; the carried tail of the last piece supplies the NUL in front
            int lastNul = -1;
            for (int i = 0; i < len; i++)
            {
                if (b[i] != 0) continue;
                if (lastNul >= 0 && (first || i >= carry))
                {
                    var w = b.Slice(lastNul + 1, i - lastNul - 1);
                    if (IsCString(w)) into.Add(Encoding.ASCII.GetString(w));
                }
                lastNul = i;
            }
            if (n == 0) break;
            first = false;
            int keep = Math.Min(len, Keep);
            buf.AsSpan(len - keep, keep).CopyTo(buf);
            carry = keep;
        }
    }
}
