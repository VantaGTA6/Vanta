#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Vanta.Games.GTA6.Integration.Timecycle;

// Port de SixNG (GPL-3.0), commit 9a248114: crates/sixng-core/src/timecycle.rs (key_tokens, fit, name_files, decode, select). Ver Integration\World\NOTICE.md.

/// <summary>Um documento reconhecido: origem, tipo, nome de arquivo atribuido, ajuste (fit) e numero de registros.</summary>
public sealed record TimecycleFile(string Source, string Kind, string? File, double? Fit, int? Count, string? CycleName);

public sealed record DecodedModifier(Modifier Modifier, string? File, string Source);
public sealed record DecodedCycle(Cycle Cycle, string? File, string Source);

/// <summary>Tudo que sai de um archive.</summary>
public sealed class DecodedTimecycle
{
    public List<TimecycleFile> Files { get; } = new();
    /// <summary>Arquivos de modificador listados que nao estao no archive.</summary>
    public List<string> Missing { get; } = new();
    public List<DecodedModifier> Modifiers { get; } = new();
    public List<DecodedCycle> Cycles { get; } = new();
    public JsonObject? Time { get; set; }
    public JsonNode? Weather { get; set; }
    public JsonNode? Clouds { get; set; }
}

public static class TimecycleDecoder
{
    static string BaseName(string p) { int i = p.LastIndexOfAny(new[] { '/', '\\' }); return i < 0 ? p : p[(i + 1)..]; }

    static (string? Code, List<string> Words) KeyTokens(string file)
    {
        var b = BaseName(file);
        var stem = b.EndsWith(".xml", StringComparison.Ordinal) ? b[..^4] : b.EndsWith(".XML", StringComparison.Ordinal) ? b[..^4] : b;
        var lower = stem.ToLowerInvariant();
        if (lower.StartsWith("tc_mods_area_", StringComparison.Ordinal)) return (lower["tc_mods_area_".Length..], new());
        var rest = lower.StartsWith("tc_mods_", StringComparison.Ordinal) ? lower["tc_mods_".Length..] : lower.StartsWith("timecycle_mods", StringComparison.Ordinal) ? "" : lower;
        return (null, rest.Split('_').Where(t => t.Length >= 4).ToList());
    }

    /// <summary>
    /// Quao bem os nomes de um arquivo de modificadores combinam com um nome listado (-0.5..1): a fracao dos modificadores cujo nome comeca com o codigo da area
    /// (`TC_mods_area_DN.xml` ~ `dn28_off_1_f4a`) ou contem uma palavra dele (`TC_mods_Arcade_Games.xml` ~ `ARCADE_A_1`); um arquivo de area sem nenhum nome com o codigo vale -0.5.
    /// </summary>
    public static double Fit(string file, IReadOnlyList<string> names)
    {
        if (names.Count == 0) return 0.0;
        var (code, words) = KeyTokens(file);
        int hits = 0;
        foreach (var n in names)
        {
            var l = n.ToLowerInvariant();
            if (code != null)
            {
                if (l.StartsWith(code, StringComparison.Ordinal) && l.Length > code.Length && (char.IsAsciiDigit(l[code.Length]) || l[code.Length] == '_')) hits++;
            }
            else if (words.Any(w => l.Contains(w, StringComparison.Ordinal))) hits++;
        }
        if (hits == 0 && code != null) return -0.5; // arquivos de area dao nome de area aos modificadores: nenhum acerto e evidencia contra
        return (double)hits / names.Count;
    }

    /// <summary>
    /// Da nome aos arquivos de modificador sem nome. O archive empacota em ordem de nome (sem diferenciar caixa), entao os arquivos em ordem de offset sao uma
    /// subsequencia da lista ordenada; o alinhamento que mantem a ordem e melhor casa os nomes (<see cref="Fit"/>) da o nome de cada um. Devolve por arquivo (nome listado, fit).
    /// </summary>
    public static (string Name, double Fit)?[] NameFiles(IReadOnlyList<string> listed, IReadOnlyList<List<string>> files)
    {
        var l = listed.OrderBy(s => s.ToLowerInvariant(), StringComparer.Ordinal).ToList();
        for (int k = l.Count - 1; k > 0; k--) if (l[k] == l[k - 1]) l.RemoveAt(k);
        int n = files.Count, m = l.Count;
        var res = new (string, double)?[n];
        if (n == 0 || n > m) return res;
        var score = new double[n][];
        for (int i = 0; i < n; i++) { score[i] = new double[m]; for (int j = 0; j < m; j++) score[i][j] = Fit(l[j], files[i]); }
        var best = new double[n + 1][];
        for (int i = 0; i <= n; i++) { best[i] = new double[m + 1]; Array.Fill(best[i], double.NegativeInfinity); }
        Array.Fill(best[n], 0.0);
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
                best[i][j] = Math.Max(score[i][j] + best[i + 1][j + 1], best[i][j + 1]);
        int a = 0, b = 0;
        while (a < n && b < m)
        {
            double take = score[a][b] + best[a + 1][b + 1];
            if (take >= best[a][b + 1] && double.IsFinite(best[a + 1][b + 1]))
            {
                res[a] = (l[b], score[a][b]);
                a++;
            }
            b++;
        }
        return res;
    }

    static (long Off, int N) OffsetOf(string id)
    {
        var parts = id.Split('#', 2);
        var a = parts[0];
        long off = long.TryParse(a[(a.LastIndexOf('@') + 1)..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var o) ? o : 0;
        int n = parts.Length > 1 && int.TryParse(parts[1], out var k) ? k : 0;
        return (off, n);
    }

    /// <summary>Texto que a classificacao do SixNG chama de XML: (BOM opcional) `&lt;?xml` ou `&lt;` seguido de letra.</summary>
    public static bool LooksLikeXml(byte[] b)
    {
        int s = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0;
        if (b.Length - s >= 5 && b[s] == '<' && b[s + 1] == '?' && b[s + 2] == 'x' && b[s + 3] == 'm' && b[s + 4] == 'l') return true;
        return b.Length - s > 1 && b[s] == '<' && (b[s + 1] is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z');
    }

    /// <summary>Decodifica os documentos de clima das entradas (id "common.rpf@&lt;offset hex&gt;", bytes). Entradas que nao sao XML sao ignoradas.</summary>
    public static DecodedTimecycle Decode(IEnumerable<(string Id, byte[] Data)> entries)
    {
        var docs = new List<(string Id, XmlNode Root, DocKind Kind)>();
        foreach (var (id, data) in entries)
        {
            if (!LooksLikeXml(data)) continue;
            var roots = XmlReaderLite.ParseAll(Encoding.UTF8.GetString(data)) ?? new();
            for (int n = 0; n < roots.Count; n++)
            {
                var k = TimecycleParser.Kind(roots[n]);
                if (k != null) docs.Add((n == 0 ? id : $"{id}#{n}", roots[n], k.Value));
            }
        }
        docs = docs.OrderBy(d => OffsetOf(d.Id)).ToList();
        var d = new DecodedTimecycle();
        // a lista tambem nomeia arquivos de keyframes (UNDERWATER_DEEP.xml): tira os ciclos
        var cycleNames = docs.Where(x => x.Kind == DocKind.Cycle).Select(x => x.Root.Child("cycle")?.Attr("name")).OfType<string>().Select(n => n.ToLowerInvariant() + ".xml").ToHashSet();
        var allListed = docs.Where(x => x.Kind == DocKind.FileList).SelectMany(x => TimecycleParser.ModifierFileList(x.Root)).ToList();
        var listed = allListed.Where(l => !cycleNames.Contains(BaseName(l).ToLowerInvariant())).ToList();
        var mods = docs.Select((x, i) => (x, i)).Where(t => t.x.Kind == DocKind.Modifiers).Select(t => (t.i, Mods: TimecycleParser.Modifiers(t.x.Root))).ToList();
        var names = mods.Select(t => t.Mods.Select(x => x.Name).ToList()).ToList();
        var modFiles = NameFiles(listed, names);
        var used = new HashSet<string>();
        for (int q = 0; q < mods.Count; q++)
        {
            var (i, ms) = mods[q];
            var nf = modFiles[q];
            string? file = nf == null ? null : BaseName(nf.Value.Name);
            if (file != null) used.Add(file.ToLowerInvariant());
            d.Files.Add(new TimecycleFile(docs[i].Id, "modifiers", file, nf == null ? null : Math.Round(nf.Value.Fit * 100.0, MidpointRounding.AwayFromZero) / 100.0, ms.Count, null));
            foreach (var m in ms) d.Modifiers.Add(new DecodedModifier(m, file, docs[i].Id));
        }
        var seen = new HashSet<string>();
        foreach (var l in listed)
        {
            var b = BaseName(l);
            var low = b.ToLowerInvariant();
            if (!used.Contains(low) && seen.Add(low)) d.Missing.Add(b);
        }
        var cycleFiles = allListed.Select(BaseName).ToList();
        foreach (var (id, root, k) in docs)
        {
            switch (k)
            {
                case DocKind.Weather:
                    if (root.Child("WeatherTimeCycleFileNames") is { } wl) cycleFiles.AddRange(wl.Children.Select(c => BaseName(c.Text)));
                    d.Files.Add(new TimecycleFile(id, "weather", null, null, null, null));
                    d.Weather = XmlReaderLite.ToJson(root);
                    break;
                case DocKind.CustomClouds:
                    var v = XmlReaderLite.ToJson(root);
                    int cnt = (v as JsonObject)?["CustomCloudGroupList"] is JsonArray ga ? ga.Count : 0;
                    d.Files.Add(new TimecycleFile(id, "custom_clouds", null, null, cnt, null));
                    d.Clouds = v;
                    break;
                case DocKind.TimeSamples:
                    d.Files.Add(new TimecycleFile(id, "time_samples", null, null, null, null));
                    d.Time = TimecycleParser.TimeSamples(root);
                    break;
                case DocKind.FileList:
                    d.Files.Add(new TimecycleFile(id, "file_list", root.Child("id") is { } idn ? BaseName(idn.Text) : null, null, TimecycleParser.ModifierFileList(root).Count, null));
                    break;
            }
        }
        foreach (var (id, root, k) in docs)
        {
            if (k != DocKind.Cycle) continue;
            var c = TimecycleParser.Cycle(root);
            if (c == null) continue;
            var lc = c.Name.ToLowerInvariant();
            var file = cycleFiles.FirstOrDefault(f => { var fl = f.ToLowerInvariant(); return fl == $"w_{lc}.xml" || fl == $"{lc}.xml"; });
            d.Files.Add(new TimecycleFile(id, "cycle", file, null, null, c.Name));
            d.Cycles.Add(new DecodedCycle(c, file, id));
        }
        // sort_by_key estavel por offset (List.Sort nao e estavel)
        var sorted = d.Files.OrderBy(f => OffsetOf(f.Source)).ToList();
        d.Files.Clear();
        d.Files.AddRange(sorted);
        return d;
    }

    /// <summary>Os modificadores que uma cena precisa: os de nome ou arquivo que casa com <paramref name="re"/>, mais todos os submodificadores que puxam.</summary>
    public static List<DecodedModifier> Select(IReadOnlyList<DecodedModifier> mods, Regex re)
    {
        var byName = new Dictionary<string, DecodedModifier>();
        foreach (var m in mods) byName[m.Modifier.Name] = m; // o ultimo vence, como HashMap::collect
        var want = mods.Where(m => re.IsMatch(m.Modifier.Name) || re.IsMatch(m.File ?? "")).Select(m => m.Modifier.Name).ToList();
        var seen = want.ToHashSet();
        for (int i = 0; i < want.Count; i++)
        {
            if (!byName.TryGetValue(want[i], out var m)) continue;
            foreach (var s in m.Modifier.Submodifiers)
                if (byName.ContainsKey(s) && seen.Add(s)) want.Add(s);
        }
        return want.Where(byName.ContainsKey).Select(n => byName[n]).ToList();
    }
}
