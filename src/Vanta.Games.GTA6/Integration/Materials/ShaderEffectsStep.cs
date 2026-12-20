using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// shaders.rpf holds the parameter and variable hashes but not their names: names come from the built-in list
/// (<see cref="KnownNames"/>); a hash it does not know is written without a name, and
/// <see cref="EffectBindingsDb.Load"/> then resolves it through the name dictionary when one is loaded.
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
        bytes = null;
        ctx.Report(Name + ": writing", 2, 3);
        var json = Write(sh, KnownNames());
        var output = ctx.OutputPath(FileName);
        var tmp = output + ".tmp";
        File.WriteAllBytes(tmp, json);
        File.Move(tmp, output, true);
        ctx.Report(Name, 3, 3);
    }

    /// <summary>
    /// Built-in texture and variable names (joaat of the lower-case name). The shader archive stores only the hashes
    /// of material parameters, not their names.
    /// </summary>
    public static Dictionary<uint, string> KnownNames() =>
        Ped.DerivedExactNames.Lower.GroupBy(NameHash.Joaat).ToDictionary(g => g.Key, g => g.First());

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
                        if (Lookup(r.Alias) is { } pn) w.WriteString("paramName", pn);
                        w.WriteString("var", r.Name.ToString("x8"));
                        if (Lookup(r.Name) is { } vn) w.WriteString("varName", vn);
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
