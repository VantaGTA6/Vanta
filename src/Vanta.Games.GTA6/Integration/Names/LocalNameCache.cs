#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Text;
using Vanta.Games.GTA6;

namespace Vanta.Games.GTA6.Integration.Names;

// Method after Lineup (GPL-3.0, docs/names.md): learn names only from the user's own copy. Hashes the files reference are
// "wanted"; identifier strings found in the same files are "candidates"; a candidate whose joaat lands on a wanted hash
// names it; a hash two different words reach is dropped. No code is ported. See Integration\Names\NOTICE.md.

/// <summary>
/// Names learned from the user's own installed files by Vanta's decoders, kept in a local cache file (default
/// %LOCALAPPDATA%\Vanta\GTA6\names.local.json, or VANTA_GTA6_NAME_CACHE). Nothing is downloaded or shipped; third-party
/// name lists are never imported. <see cref="NamesIntegration"/> merges the cache with SixNG's names.json when present.
/// Evidence: "verified" (the file stores the name next to its own full hash, e.g. AWC name tags), "same-file" (word and
/// hash found in the same file) or "elsewhere" (found in different files: likely, not certain).
/// </summary>
public sealed class LocalNameCache : LearnedNameStore
{
    public const string EvidenceVerified = "verified", EvidenceSameFile = "same-file", EvidenceElsewhere = "elsewhere";
    const int MaxCandidates = 4_000_000;
    const int MinWord = 3, MaxWord = 96;

    sealed record Entry(string Name, string Source, string Evidence);

    readonly object _lock = new();
    readonly string _path;
    readonly Dictionary<uint, Entry> _names = new();
    readonly HashSet<uint> _ambiguous = new();
    // this session only
    readonly HashSet<uint> _wanted = new();
    readonly HashSet<uint> _wanted29 = new();
    readonly Dictionary<uint, string> _candLower = new();
    readonly Dictionary<uint, string> _candExact = new();
    readonly Dictionary<uint, string> _cand29 = new();
    bool _dirty;

    public LocalNameCache(string path) => _path = path;

    /// <summary>VANTA_GTA6_NAME_CACHE, else %LOCALAPPDATA%\Vanta\GTA6\names.local.json.</summary>
    public static string DefaultPath =>
        Environment.GetEnvironmentVariable("VANTA_GTA6_NAME_CACHE") is { Length: > 0 } p ? p
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "GTA6", "names.local.json");

    public override string FilePath => _path;

    public int Count { get { lock (_lock) return _names.Count; } }

    public override IReadOnlyList<LearnedName> Names
    {
        get
        {
            lock (_lock)
                return _names.OrderBy(kv => kv.Value.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(kv => new LearnedName(kv.Key, kv.Value.Name, kv.Value.Source, kv.Value.Evidence)).ToList();
        }
    }

    public override string Status
    {
        get
        {
            lock (_lock)
                return $"{_names.Count:N0} names; this session: {_wanted.Count + _wanted29.Count:N0} hashes seen, {_candLower.Count:N0} candidate words";
        }
    }

    /// <summary>Name for a joaat hash (lower-case or exact), or null.</summary>
    public string? Lookup(uint hash)
    {
        lock (_lock) return _names.TryGetValue(hash, out var e) ? e.Name : null;
    }

    public IEnumerable<(uint Hash, string Name, string Source)> Entries()
    {
        lock (_lock) return _names.Select(kv => (kv.Key, kv.Value.Name, kv.Value.Source)).ToList();
    }

    // ---- learning ----

    /// <summary>A name the file itself proves (stored next to its own hash). Overrides weaker evidence.</summary>
    public int AddVerified(string name, string source)
    {
        lock (_lock) return Set(NameHash.Joaat(name), name, source, EvidenceVerified) ? 1 : 0;
    }

    /// <summary>A 32-bit joaat hash the user's files reference.</summary>
    public int AddWanted(uint hash, string source, bool sameFile = false)
    {
        if (hash == 0) return 0;
        lock (_lock)
        {
            if (!_wanted.Add(hash) || _names.ContainsKey(hash) || _ambiguous.Contains(hash)) return 0;
            string? w = _candLower.TryGetValue(hash, out var a) ? a : _candExact.TryGetValue(hash, out var b) ? b : null;
            return w != null && Set(hash, w, source, sameFile ? EvidenceSameFile : EvidenceElsewhere) ? 1 : 0;
        }
    }

    /// <summary>A 29-bit id (low bits of a joaat), as AWC stream ids are.</summary>
    public int AddWanted29(uint id, string source, bool sameFile = false)
    {
        id &= 0x1FFF_FFFF;
        lock (_lock)
        {
            if (!_wanted29.Add(id)) return 0;
            if (!_cand29.TryGetValue(id, out var w)) return 0;
            uint h = NameHash.Joaat(w);
            return !_names.ContainsKey(h) && !_ambiguous.Contains(h) && Set(h, w, source, sameFile ? EvidenceSameFile : EvidenceElsewhere) ? 1 : 0;
        }
    }

    /// <summary>A word found in the user's files; it names any wanted hash its joaat (lower-case or as written) lands on.</summary>
    public int AddCandidate(string word, string source, bool sameFile = false)
    {
        if (word.Length < MinWord || word.Length > MaxWord) return 0;
        uint lo = NameHash.Joaat(word), ex = NameHash.JoaatExact(word);
        int found = 0;
        lock (_lock)
        {
            if (_candLower.Count >= MaxCandidates) return 0;
            AddCand(_candLower, lo, word);
            if (ex != lo) AddCand(_candExact, ex, word);
            AddCand(_cand29, lo & 0x1FFF_FFFF, word);
            string ev = sameFile ? EvidenceSameFile : EvidenceElsewhere;
            if (_wanted.Contains(lo) && Set(lo, word, source, ev)) found++;
            if (ex != lo && _wanted.Contains(ex) && Set(ex, word, source, ev)) found++;
            if (_wanted29.Contains(lo & 0x1FFF_FFFF) && !_wanted.Contains(lo) && Set(lo, word, source, ev)) found++;
        }
        return found;
    }

    static void AddCand(Dictionary<uint, string> d, uint h, string w)
    {
        if (!d.TryGetValue(h, out var old)) d[h] = w;
    }

    /// <summary>Records a name; a hash two different words reach is dropped (unless one of them is verified).</summary>
    bool Set(uint hash, string name, string source, string evidence)
    {
        if (hash == 0) return false;
        if (_names.TryGetValue(hash, out var e))
        {
            if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (Rank(evidence) <= Rank(e.Evidence)) return false;
                _names[hash] = e with { Evidence = evidence };
                _dirty = true;
                return false;
            }
            if (e.Evidence == EvidenceVerified) return false;
            if (evidence != EvidenceVerified)
            {
                _names.Remove(hash);
                _ambiguous.Add(hash);
                _dirty = true;
                return false;
            }
        }
        else if (_ambiguous.Contains(hash) && evidence != EvidenceVerified) return false;
        _ambiguous.Remove(hash);
        _names[hash] = new Entry(name, source, evidence);
        _dirty = true;
        return true;
    }

    static int Rank(string evidence) => evidence switch { EvidenceVerified => 2, EvidenceSameFile => 1, _ => 0 };

    /// <summary>Learns from one decoded AWC bank: its stream ids are wanted, its name tags are verified names.</summary>
    public int LearnAudio(AwcBank bank)
    {
        int n = 0;
        foreach (var s in bank.Streams)
        {
            if (s.Name != null) n += AddVerified(s.Name, "audio");
            n += AddWanted29(s.Id, "audio", sameFile: true);
        }
        return n;
    }

    /// <summary>Learns from one text table: its label hashes are wanted.</summary>
    public int LearnText(IEnumerable<uint> labelHashes)
    {
        int n = 0;
        foreach (var h in labelHashes) n += AddWanted(h, "text");
        return n;
    }

    /// <summary>
    /// Learns from any file's bytes with Vanta's decoders: an AWC bank (stream ids + name tags), a text table (label hashes),
    /// a PSO (type, field, enum and enum-value hashes), and identifier strings of the file as candidates.
    /// </summary>
    public int LearnBytes(byte[]? data, string source)
    {
        if (data == null || data.Length == 0) return 0;
        int n = 0;
        try
        {
            if (AwcBank.IsAwc(data)) n += LearnAudio(AwcBank.Parse(data));
            else if (TextTable.IsTextTable(data)) n += LearnText(TextTable.Parse(data).Keys);
            else if (Gta6PsoDecoder.IsPso(data) && Gta6PsoDecoder.ParsePso(data) is { } doc)
            {
                foreach (var st in doc.Structs.Values)
                {
                    n += AddWanted(st.NameHash, source, true);
                    foreach (var f in st.Fields) n += AddWanted(f.NameHash, source, true);
                }
                foreach (var en in doc.Enums.Values)
                {
                    n += AddWanted(en.EnumHash, source, true);
                    foreach (var v in en.Entries.Values) n += AddWanted(v, source, true);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException or EndOfStreamException)
        {
            // not decodable: still scan its strings
        }
        foreach (var w in Identifiers(data)) n += AddCandidate(w, source, sameFile: true);
        return n;
    }

    /// <summary>ASCII identifier runs ([A-Za-z0-9_./-], 3..96 chars, starting with a letter or underscore) in a byte buffer.</summary>
    public static IEnumerable<string> Identifiers(byte[] b, int max = 200_000)
    {
        int start = -1, count = 0;
        for (int i = 0; i <= b.Length; i++)
        {
            byte c = i < b.Length ? b[i] : (byte)0;
            bool ok = c is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z') or (>= (byte)'0' and <= (byte)'9') or (byte)'_' or (byte)'.' or (byte)'/' or (byte)'-';
            if (ok)
            {
                if (start < 0) start = i;
                continue;
            }
            if (start >= 0)
            {
                int len = i - start;
                byte f = b[start];
                if (len >= MinWord && len <= MaxWord && f is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z') or (byte)'_')
                {
                    yield return Encoding.ASCII.GetString(b, start, len);
                    if (++count >= max) yield break;
                }
                start = -1;
            }
        }
    }

    public override int Learn(GameArchiveFileInfo file, byte[] data)
    {
        int n = LearnBytes(data, SourceFor(file?.Name));
        if (n > 0) Save();
        return n;
    }

    static string SourceFor(string? name)
    {
        var ext = Path.GetExtension(name ?? "").TrimStart('.').ToLowerInvariant();
        return ext.Length is > 0 and <= 8 ? ext : "file";
    }

    // ---- persistence ----

    /// <summary>Loads the cache file; a missing or unreadable file leaves the cache empty.</summary>
    public static LocalNameCache Load(string? path = null)
    {
        var c = new LocalNameCache(path ?? DefaultPath);
        try
        {
            if (!File.Exists(c._path)) return c;
            using var doc = JsonDocument.Parse(File.ReadAllBytes(c._path));
            if (doc.RootElement.TryGetProperty("names", out var names))
                foreach (var p in names.EnumerateObject())
                {
                    if (!uint.TryParse(p.Name, System.Globalization.NumberStyles.HexNumber, null, out uint h)) continue;
                    string? n = p.Value.TryGetProperty("name", out var v) ? v.GetString() : null;
                    if (string.IsNullOrEmpty(n)) continue;
                    // a hand-edited entry must still hash to its key
                    if (NameHash.Joaat(n) != h && NameHash.JoaatExact(n) != h) continue;
                    c._names[h] = new Entry(n,
                        p.Value.TryGetProperty("source", out var s) ? s.GetString() ?? "" : "",
                        p.Value.TryGetProperty("evidence", out var e) ? e.GetString() ?? EvidenceElsewhere : EvidenceElsewhere);
                }
            if (doc.RootElement.TryGetProperty("ambiguous", out var amb))
                foreach (var a in amb.EnumerateArray())
                    if (uint.TryParse(a.GetString(), System.Globalization.NumberStyles.HexNumber, null, out uint h)) c._ambiguous.Add(h);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException)
        {
            c._names.Clear();
        }
        return c;
    }

    public override void Save()
    {
        lock (_lock)
        {
            if (!_dirty && File.Exists(_path)) return;
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                w.WriteNumber("version", 1);
                w.WriteString("note", "Names Vanta learned from this computer's own game files. Local only: do not commit or share.");
                w.WriteStartObject("names");
                foreach (var kv in _names.OrderBy(k => k.Key))
                {
                    w.WriteStartObject(kv.Key.ToString("x8"));
                    w.WriteString("name", kv.Value.Name);
                    w.WriteString("source", kv.Value.Source);
                    w.WriteString("evidence", kv.Value.Evidence);
                    w.WriteEndObject();
                }
                w.WriteEndObject();
                w.WriteStartArray("ambiguous");
                foreach (var h in _ambiguous.OrderBy(h => h)) w.WriteStringValue(h.ToString("x8"));
                w.WriteEndArray();
                w.WriteEndObject();
            }
            var tmp = _path + ".tmp";
            File.WriteAllBytes(tmp, ms.ToArray());
            File.Move(tmp, _path, overwrite: true);
            _dirty = false;
        }
    }
}
