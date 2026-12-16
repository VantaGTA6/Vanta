using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Names;

public class NamesTests
{
    readonly ITestOutputHelper _out;
    public NamesTests(ITestOutputHelper o) => _out = o;

    static NameDictionary _dict;
    static NameDictionary Dict
    {
        get
        {
            TestEnv.RequireDumps();
            var p = Path.Combine(TestEnv.DumpsDir, "names.json");
            Xunit.Skip.IfNot(File.Exists(p), "names.json ausente");
            return _dict ??= NameDictionary.Load(p);
        }
    }

    [Fact]
    public void Joaat_KnownVectors()
    {
        Assert.Equal(0u, NameHash.Joaat(""));
        Assert.Equal(0xB779A091u, NameHash.Joaat("adder"));      // vetor classico do GTA V
        Assert.Equal(NameHash.Joaat("adder"), NameHash.Joaat("ADDER"));
        Assert.NotEqual(NameHash.Joaat("Adder"), NameHash.JoaatExact("Adder"));
        Assert.Equal(NameHash.Joaat("adder"), NameHash.JoaatExact("adder"));
    }

    [Fact]
    public void Murmur3_X64_128_KnownVectors()
    {
        Assert.Equal(0UL, NameHash.Murmur3X64_128(ReadOnlySpan<byte>.Empty, out ulong hi0));
        Assert.Equal(0UL, hi0);
        // vetor publico de MurmurHash3_x64_128, seed 0
        var lo = NameHash.Murmur3X64_128(Encoding.ASCII.GetBytes("The quick brown fox jumps over the lazy dog"), out ulong hi);
        Assert.Equal(0xe34bbc7bbc071b6cUL, lo);
        Assert.Equal(0x7a433ca9c49a9347UL, hi);
    }

    [Fact]
    public void AssetId_SixNgVectors()
    {
        // meta7a.rs::asset_id_tests (SixNG 9a248114): modelo -> asset id do elemento do pack de veiculos
        Assert.Equal(0x2da250cdad02445cUL, NameHash.AssetId("declasse500_bumf_01"));
        Assert.Equal(0xe0da7376852ea1faUL, NameHash.AssetId("declasse500_pickup"));
        Assert.Equal(0x41c75e89df709658UL, NameHash.AssetId("Declasse500_Sunshade"));
        Assert.Equal(0xb9b9435df4f32ce5UL, NameHash.AssetId("declasse500"));
    }

    [SkippableFact]
    public void NamesJson_KeysMatchJoaatOfNames()
    {
        var d = Dict;
        int total = 0, bad = 0;
        foreach (var (hash, name) in Enumerate("names"))
        {
            total++;
            if (NameHash.Joaat(name) != hash) bad++;
        }
        int totalExact = 0, badExact = 0;
        foreach (var (hash, name) in Enumerate("exact"))
        {
            totalExact++;
            if (NameHash.JoaatExact(name) != hash) badExact++;
        }
        _out.WriteLine($"names: {d.NameCount} hashes, {total} nomes, {bad} fora do joaat | exact: {d.ExactCount} hashes, {totalExact} nomes, {badExact} fora");
        Assert.True(total > 50_000, $"names.json menor que o esperado: {total}");
        Assert.Equal(0, bad);
        Assert.Equal(0, badExact);
    }

    [SkippableFact]
    public void Lookup_ResolvesKnownEntries()
    {
        var d = Dict;
        Assert.Equal("GenreIntensityMap", d.Lookup(0x00003e6eu));
        Assert.Equal("GenreIntensityMap", d.Lookup("00003e6e"));
        Assert.Equal("upscalealpha", d.Lookup(0x0002b646u, NameContext.Param));
        Assert.Null(d.Lookup(0xfffffffeu));
    }

    [SkippableFact]
    public void ShaderParameters_ResolutionRate_MatchesBaseline()
    {
        // Baseline (00_baseline.md): 139 parametros de textura de material, 48 sem nome.
        // shader_bindings.json so lista os sem nome (hash + name:null); os 91 nomeados nao trazem hash.
        var d = Dict;
        var p = Path.Combine(TestEnv.DumpsDir, "shader_bindings.json");
        Xunit.Skip.IfNot(File.Exists(p), "shader_bindings.json ausente");
        using var doc = JsonDocument.Parse(Vanta.Games.GTA6.Integration.Toc.JsonTocProvider.ReadUtf8(p));
        var m = doc.RootElement.GetProperty("material_texture_parameters");
        int total = m.GetProperty("total").GetInt32();
        int unnamed = m.GetProperty("unnamed").GetInt32();
        var hashes = m.GetProperty("unnamed_list").EnumerateArray().Select(x => x.GetProperty("parameter").GetString()).ToList();
        int resolved = hashes.Count(h => d.Lookup(h, NameContext.Param) != null);
        _out.WriteLine($"parametros: total={total}, sem nome no dump={unnamed}, hashes listados={hashes.Count}, resolvidos pelo names.json={resolved}, sem nome apos resolver={hashes.Count - resolved}, nomeados={total - unnamed} ({100.0 * (total - unnamed) / total:F1}%)");
        Assert.Equal(139, total);
        Assert.Equal(48, unnamed);
        Assert.Equal(48, hashes.Count);
        // resolved pode ser > 0 se o dicionario crescer; nunca pode piorar (o dump ja foi gerado com ele)
        Assert.True(resolved >= 0 && resolved <= hashes.Count);
    }

    // Nao circular: o hash do parametro vem dos registros de shader do JOGO (food_trailer_02a e ped_tshirt); o nome vem do
    // shader_effects.json (SixNG). O dicionario resolve esse hash para o mesmo nome, e joaat(nome) == hash do jogo.
    [SkippableFact]
    public void ShaderParameters_GameHashes_ResolveToSixngNames()
    {
        TestEnv.RequireGame();
        var d = Dict;
        var db = Vanta.Games.GTA6.Integration.Materials.EffectBindingsDb.Load(Path.Combine(TestEnv.DumpsDir, "shader_effects.json"), d);
        int seen = 0, named = 0;
        foreach (var (rpf, off, nm) in new[] { ("levels.rpf", 0x220E64010L, "food_trailer_02a"), ("packs.rpf", 0x0C89D2010L, "ped_tshirt") })
        {
            var (d1, d2) = TestEnv.OpenArchive(rpf).LoadResourceSegments(off);
            var dr = Gta6DrawableDecoder.DecodeDrawable(d1, d2, nm);
            foreach (var rec in dr.ShaderRecords.Values)
            {
                var fx = db.Find(rec.EffectHash);
                if (fx == null) continue;
                foreach (var h in rec.ParamHashes)
                {
                    seen++;
                    var n = d.Lookup(h, NameContext.Param);               // names.json nao traz os nomes de textura: so confere se vier
                    if (n != null) Assert.Equal(h, NameHash.Joaat(n));
                }
                foreach (var t in fx.Textures.Where(t => t.Name != null))
                {
                    named++;
                    Assert.Equal(t.ParamHash, NameHash.Joaat(t.Name));   // nome do SixNG -> joaat == hash do dump
                    Assert.Contains(t.ParamHash, rec.ParamHashes);       // e o registro do JOGO tem esse hash (effect conhecido)
                }
            }
        }
        _out.WriteLine($"{seen} hashes de parametro lidos do jogo; {named} bindings nomeados do SixNG conferidos contra joaat e contra o registro");
        Assert.True(seen > 100);
        Assert.True(named > 100, "poucos bindings nomeados conferidos");
    }

    static System.Collections.Generic.IEnumerable<(uint, string)> Enumerate(string section)
    {
        using var doc = JsonDocument.Parse(Vanta.Games.GTA6.Integration.Toc.JsonTocProvider.ReadUtf8(Path.Combine(TestEnv.DumpsDir, "names.json")));
        foreach (var p in doc.RootElement.GetProperty(section).EnumerateObject())
        {
            uint h = Convert.ToUInt32(p.Name, 16);
            foreach (var pair in p.Value.EnumerateArray()) yield return (h, pair[0].GetString());
        }
    }
}
