using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Uma textura declarada por um effect: posicao na lista de texturas do material e nomes.</summary>
public sealed record TextureBinding(int Slot, uint ParamHash, string ParamName, uint VarHash, string VarName, bool IsArray, int Dimension)
{
    /// <summary>Nome do parametro (o que o material guarda); cai para a variavel do shader, depois para o dicionario de nomes.</summary>
    public string Name => ParamName ?? VarName;
}

/// <summary>Um effect (shader de material) de shaders.rpf: texturas por slot e contagens de recursos.</summary>
public sealed class EffectBindings
{
    public string Name { get; init; }
    public int Database { get; init; }
    public IReadOnlyList<TextureBinding> Textures { get; init; }
    public int Samplers { get; init; }
    public int ConstantBuffers { get; init; }
    public int ConstantMembers { get; init; }
    public IReadOnlyDictionary<string, int> Programs { get; init; }

    public TextureBinding BySlot(int slot)
    {
        foreach (var t in Textures) if (t.Slot == slot) return t;
        return null;
    }
}

/// <summary>
/// Bindings reais de shaders.rpf, lidos de <c>shader_effects.json</c> (escrito por <see cref="ShaderEffectsStep"/>).
/// Indexa por nome e por joaat do nome em minusculas (o hash que o drawable guarda). Nomes ausentes no arquivo
/// sao resolvidos pelo dicionario de nomes, quando houver.
/// </summary>
public sealed class EffectBindingsDb
{
    readonly Dictionary<string, EffectBindings> _byName = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<uint, EffectBindings> _byHash = new();

    public IReadOnlyCollection<EffectBindings> Effects => _byName.Values;
    public int EffectCount => _byName.Count;
    /// <summary>Parametros de textura de material distintos (total, sem nome no arquivo).</summary>
    public int MaterialParamTotal { get; private set; }
    public int MaterialParamUnnamed { get; private set; }

    public static EffectBindingsDb Load(string path, NameDictionary names = null)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        var db = new EffectBindingsDb();
        if (root.TryGetProperty("materialTextureParameters", out var m))
        {
            db.MaterialParamTotal = m.GetProperty("total").GetInt32();
            db.MaterialParamUnnamed = m.GetProperty("unnamed").GetInt32();
        }
        foreach (var e in root.GetProperty("effects").EnumerateArray())
        {
            var tex = new List<TextureBinding>();
            foreach (var t in e.GetProperty("textures").EnumerateArray())
            {
                uint p = Hex(t.GetProperty("param").GetString()), v = Hex(t.GetProperty("var").GetString());
                string pn = Str(t, "paramName") ?? names?.Lookup(p, NameContext.Param);
                string vn = Str(t, "varName") ?? names?.Lookup(v, NameContext.Param);
                tex.Add(new TextureBinding(t.GetProperty("slot").GetInt32(), p, pn, v, vn,
                    t.GetProperty("array").GetBoolean(), t.GetProperty("dim").GetInt32()));
            }
            var progs = new Dictionary<string, int>();
            foreach (var pr in e.GetProperty("programs").EnumerateObject()) progs[pr.Name] = pr.Value.GetInt32();
            var fx = new EffectBindings
            {
                Name = e.GetProperty("effect").GetString(),
                Database = e.GetProperty("database").GetInt32(),
                Textures = tex,
                Samplers = e.GetProperty("samplers").GetInt32(),
                ConstantBuffers = e.GetProperty("constantBuffers").GetInt32(),
                ConstantMembers = e.GetProperty("constantMembers").GetInt32(),
                Programs = progs,
            };
            db._byName[fx.Name] = fx;
            db._byHash[NameHash.Joaat(fx.Name)] = fx;
        }
        return db;
    }

    static string Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static uint Hex(string s) => uint.Parse(s, System.Globalization.NumberStyles.HexNumber);

    public EffectBindings Find(string effectName) =>
        effectName != null && _byName.TryGetValue(effectName, out var e) ? e : null;

    /// <summary>Procura pelo hash do shader do drawable (joaat do nome do effect em minusculas).</summary>
    public EffectBindings Find(uint effectHash) => _byHash.TryGetValue(effectHash, out var e) ? e : null;
}
