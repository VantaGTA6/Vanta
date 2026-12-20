#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Script;

/// <summary>
/// Native names from catalogs the user already has on disk (Vanta code, not ported): a JSON catalog with
/// <c>natives</c> or <c>signatures</c> entries of <c>{hash, name, rva[, sig]}</c> (the layout of the Vanta Natives
/// catalog), or the tab-separated table <see cref="AddNatives"/> reads. Vanta ships no catalog: the paths the user
/// picks are listed, one a line, in <see cref="SourcesFile"/>.
/// </summary>
public sealed partial class Gta6ScriptNatives
{
    /// <summary>Paths of the user's natives catalogs, one a line; <c>#</c> starts a comment.</summary>
    public static string SourcesFile => Path.Combine(ScriptTables.Folder, "gta6-script-natives-sources.txt");

    /// <summary>Reads a JSON catalog. Entries without an address are skipped (a <c>callcpp</c> names its function by
    /// address); a later entry with a signature fills in one read before without it. Returns the entries added.</summary>
    public int AddCatalogJson(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        int added = 0;
        foreach (var listName in new[] { "natives", "signatures" })
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty(listName, out var list) || list.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var e in list.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object || !TryHex(Str(e, "rva"), out ulong rva) || rva > uint.MaxValue)
                    continue;
                TryHex(Str(e, "hash"), out ulong hash);
                string? name = Str(e, "name");
                string sig = Str(e, "sig") ?? Str(e, "signature") ?? "";
                var (ret, parameters) = SplitSignature(sig);
                if (natives.TryGetValue((uint)rva, out var old))
                {
                    if (old.Parameters.Length == 0 && parameters.Length > 0 || old.Name == null && name != null)
                        natives[(uint)rva] = new Gta6ScriptNative((uint)rva, hash != 0 ? hash : old.Hash, old.Name ?? name,
                            ret.Length > 0 ? ret : old.ReturnType, parameters.Length > 0 ? parameters : old.Parameters);
                    continue;
                }
                natives[(uint)rva] = new Gta6ScriptNative((uint)rva, hash, string.IsNullOrWhiteSpace(name) ? null : name, ret, parameters);
                added++;
            }
        }
        return added;
    }

    /// <summary>Adds a catalog file: JSON by its first character, else the tab-separated table. Returns the entries added.</summary>
    public int AddCatalogFile(string path)
    {
        string text = File.ReadAllText(path);
        if (text.TrimStart().StartsWith('{'))
            return AddCatalogJson(text);
        int before = natives.Count;
        AddNatives(text.Split('\n').Select(l => l.TrimEnd('\r')));
        return natives.Count - before;
    }

    void AddCatalogSources()
    {
        foreach (var line in ScriptTables.ReadLines(SourcesFile))
        {
            string path = line.Trim();
            if (path.Length == 0 || path.StartsWith('#') || !File.Exists(path))
                continue;
            try
            {
                AddCatalogFile(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
            }
        }
    }

    /// <summary>Remembers a catalog path in <see cref="SourcesFile"/> and reloads the shared tables. Returns how many
    /// natives the catalog names.</summary>
    public static int AddSource(string path)
    {
        var probe = new Gta6ScriptNatives();
        int count = probe.AddCatalogFile(path);
        Directory.CreateDirectory(ScriptTables.Folder);
        var lines = ScriptTables.ReadLines(SourcesFile).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (!lines.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            lines.Add(path);
            File.WriteAllLines(SourcesFile, lines);
        }
        Reload();
        return count;
    }

    /// <summary>Splits <c>(int p0, BOOL p1) -&gt; void</c> or <c>void (int p0)</c> into a return type and a parameter list.</summary>
    internal static (string Return, string Parameters) SplitSignature(string sig)
    {
        sig = sig.Trim();
        if (sig.Length == 0)
            return ("", "");
        int open = sig.IndexOf('('), close = sig.LastIndexOf(')');
        if (open < 0 || close < open)
            return ("", "");
        string parameters = sig.Substring(open + 1, close - open - 1).Trim();
        string after = sig[(close + 1)..].Trim();
        string ret = after.StartsWith("->", StringComparison.Ordinal) ? after[2..].Trim() : sig[..open].Trim();
        return (ret, parameters);
    }

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null,
        } : null;

    static bool TryHex(string? s, out ulong value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(s))
            return false;
        s = s.Trim();
        return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? ulong.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)
            : ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
