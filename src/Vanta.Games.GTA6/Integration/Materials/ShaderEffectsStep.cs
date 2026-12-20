using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Index step that writes <c>shader_effects.json</c> (read by <see cref="EffectBindingsDb"/>) from the shader
/// databases in shaders.rpf: per effect its material textures by slot with parameter and variable hashes, and the
/// counts of samplers, material constant buffers and their members and programs per stage.
/// <para>
/// Parameter and variable names are resolved against the NUL-delimited identifiers of shaders.rpf itself
/// (technique, sampler, texture and variable names); a hash with no such name keeps a null name, which
/// <see cref="EffectBindingsDb.Load"/> can still resolve through the name dictionary.
/// </para>
/// </summary>
public sealed class ShaderEffectsStep : IIndexStep
{
    public const string FileName = "shader_effects.json";
    const string Archive = "shaders.rpf";

    public string Name => "shader effect table";
    public string Output => FileName;
    public IReadOnlyList<string> Archives { get; } = new[] { Archive };

    public void Build(IndexContext ctx)
    {
        ctx.Report(Name + ": reading " + Archive, 0, 3);
        var bytes = File.ReadAllBytes(ctx.ArchivePath(Archive));
        ctx.Cancel.ThrowIfCancellationRequested();
        ctx.Report(Name + ": shader databases", 1, 3);
        var sh = ShaderDatabases.Read(bytes, ctx.Cancel);
        ctx.Report(Name + ": names", 2, 3);
        var names = Identifiers(bytes);
        bytes = null;
        var json = Write(sh, names);
        var output = ctx.OutputPath(FileName);
        var tmp = output + ".tmp";
        File.WriteAllBytes(tmp, json);
        File.Move(tmp, output, true);
        ctx.Report(Name, 3, 3);
    }

    /// <summary>
    /// Identifiers that stand between two NUL bytes (4 to 96 letters, digits or '_', starting with a letter or '_',
    /// at least 3 lower-case letters), by joaat of the lower-case name. When several spellings share a hash the
    /// all-lower-case one wins, then the ordinal first.
    /// </summary>
    public static Dictionary<uint, string> Identifiers(byte[] b)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        int last = -1;
        for (int i = 0; i < b.Length; i++)
        {
            if (b[i] != 0) continue;
            if (last >= 0)
            {
                int len = i - last - 1;
                if (len >= 4 && len <= 96 && IsWord(b, last + 1, len)) found.Add(Encoding.ASCII.GetString(b, last + 1, len));
            }
            last = i;
        }
        var map = new Dictionary<uint, string>();
        foreach (var n in found.OrderBy(n => n.Any(char.IsAsciiLetterUpper)).ThenBy(n => n, StringComparer.Ordinal))
            map.TryAdd(NameHash.Joaat(n), n);
        return map;
    }

    static bool IsWord(byte[] b, int at, int len)
    {
        byte c0 = b[at];
        if (!(char.IsAsciiLetter((char)c0) || c0 == '_')) return false;
        int lower = 0;
        for (int i = at; i < at + len; i++)
        {
            char c = (char)b[i];
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_')) return false;
            if (char.IsAsciiLetterLower(c)) lower++;
        }
        return lower >= 3;
    }

    /// <summary>The JSON document, effects in file order.</summary>
    public static byte[] Write(ShaderDatabases sh, IReadOnlyDictionary<uint, string> names)
    {
        string Lookup(uint h) => names != null && names.TryGetValue(h, out var n) ? n : null;
        var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("source", "shaders.rpf");
            w.WriteStartArray("effects");
            var parameters = new HashSet<uint>();
            foreach (var e in sh.Effects)
            {
                var t = e.Table;
                w.WriteStartObject();
                w.WriteString("effect", e.Name);
                w.WriteNumber("database", e.Database);
                w.WriteStartArray("textures");
                if (t != null)
                {
                    // stable order by slot
                    foreach (var r in t.Resources.Where(r => r.IsMaterialTexture).OrderBy(r => r.TextureSlot))
                    {
                        parameters.Add(r.Alias);
                        w.WriteStartObject();
                        w.WriteNumber("slot", r.TextureSlot);
                        w.WriteString("param", r.Alias.ToString("x8"));
                        w.WriteString("paramName", Lookup(r.Alias));
                        w.WriteString("var", r.Name.ToString("x8"));
                        w.WriteString("varName", Lookup(r.Name));
                        w.WriteBoolean("array", r.IsArray);
                        w.WriteNumber("dim", r.Dim);
                        w.WriteEndObject();
                    }
                }
                w.WriteEndArray();
                int samplers = 0, buffers = 0, members = 0;
                if (t != null)
                {
                    for (int i = 0; i < t.Resources.Length; i++)
                    {
                        if (t.SamplerName(i) != null) samplers++;
                        var r = t.Resources[i];
                        if (r.IsConstantBuffer && (r.Flags & 0x80) != 0)
                        {
                            buffers++;
                            members += t.MemberCount(i);
                        }
                    }
                }
                w.WriteNumber("samplers", samplers);
                w.WriteNumber("constantBuffers", buffers);
                w.WriteNumber("constantMembers", members);
                w.WriteStartObject("programs");
                for (int k = 0; k < 6; k++)
                    if (e.Programs[k].Length > 0) w.WriteNumber(ShaderDatabases.StageNames[k], e.Programs[k].Length);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartObject("materialTextureParameters");
            w.WriteNumber("total", parameters.Count);
            w.WriteNumber("unnamed", parameters.Count(h => Lookup(h) == null));
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}
