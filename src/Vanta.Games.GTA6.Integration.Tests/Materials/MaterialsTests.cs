using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class MaterialsTests
{
    readonly ITestOutputHelper _out;
    public MaterialsTests(ITestOutputHelper o) => _out = o;

    static EffectBindingsDb _db;
    static EffectBindingsDb Db
    {
        get
        {
            TestEnv.RequireDumps();
            var p = Path.Combine(TestEnv.DumpsDir, "shader_effects.json");
            Xunit.Skip.IfNot(File.Exists(p), "shader_effects.json ausente (gere com Integration\\Materials\\Tools\\make_effect_bindings.py)");
            var names = Path.Combine(TestEnv.DumpsDir, "names.json");
            return _db ??= EffectBindingsDb.Load(p, File.Exists(names) ? NameDictionary.Load(names) : null);
        }
    }

    [Theory]
    [InlineData("diffusetex", MaterialRole.Albedo)]
    [InlineData("lyr1diffusetex", MaterialRole.Albedo)]
    [InlineData("bumptex", MaterialRole.Normal)]
    [InlineData("lyr0normaltex", MaterialRole.Normal)]
    [InlineData("speculartex", MaterialRole.Specular)]
    [InlineData("roughnessmap", MaterialRole.Roughness)]
    [InlineData("translucencytex", MaterialRole.Sss)]
    [InlineData("tintpalettetex", MaterialRole.TintPalette)]
    [InlineData("dirtdiffusetex", MaterialRole.Dirt)]
    [InlineData("emissivetex", MaterialRole.Emissive)]
    [InlineData("lyr0materialatex", MaterialRole.MaterialPack)]
    [InlineData(null, MaterialRole.Unknown)]
    public void Roles_FromParameterName(string name, MaterialRole role) => Assert.Equal(role, MaterialRoles.Classify(name));

    [SkippableFact]
    public void Counts_MatchSixngSummary()
    {
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_bindings.json")), "shader_bindings.json ausente");
        var summary = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(TestEnv.DumpsDir, "shader_bindings.json")).AsSpan().StartsWith(new byte[] { 0xFF, 0xFE })
            ? System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(Path.Combine(TestEnv.DumpsDir, "shader_bindings.json")), 2, (int)new FileInfo(Path.Combine(TestEnv.DumpsDir, "shader_bindings.json")).Length - 2))
            : File.ReadAllBytes(Path.Combine(TestEnv.DumpsDir, "shader_bindings.json"))).RootElement;
        Assert.Equal(summary.GetProperty("effects").GetProperty("stated").GetInt32(), Db.EffectCount);
        Assert.Equal(932, Db.EffectCount);
        var mtp = summary.GetProperty("material_texture_parameters");
        Assert.Equal(mtp.GetProperty("total").GetInt32(), Db.MaterialParamTotal);
        Assert.Equal(mtp.GetProperty("unnamed").GetInt32(), Db.MaterialParamUnnamed);
        // soma de samplers de textura por effect, da saida completa da referencia (shader_effects_all.json)
        Assert.Equal(566, Db.Effects.Count(e => e.Textures.Count > 0));
        Assert.Equal(4490, Db.Effects.Sum(e => e.Textures.Count));
        Assert.Equal(911, Db.Effects.Sum(e => e.Textures.Count(t => t.Name == null)));
        _out.WriteLine($"effects={Db.EffectCount} comTexturas={Db.Effects.Count(e => e.Textures.Count > 0)} slots={Db.Effects.Sum(e => e.Textures.Count)} semNome={Db.Effects.Sum(e => e.Textures.Count(t => t.Name == null))}");
    }

    [SkippableFact]
    public void Every_Effect_Found_ByJoaat()
    {
        foreach (var e in Db.Effects) Assert.Same(e, Db.Find(NameHash.Joaat(e.Name)));
    }

    [SkippableTheory]
    [InlineData("ped_standard_skin", 12, 7, 8, 5, -1)]
    [InlineData("ped_standard_lod_skin", 12, 7, 8, 5, -1)]
    [InlineData("ped_standard_head", 9, 6, 7, 4, -1)]
    [InlineData("ped_standard_lod_head", 9, 6, 7, 4, -1)]
    [InlineData("ped_standard", 7, 4, 5, 2, -1)]
    [InlineData("horse_standard_hair", 7, 0, 6, 4, -1)]
    [InlineData("standard_hair_accessory", 6, 0, 5, 4, 2)]
    public void SkinAndHair_Slots(string effect, int slots, int albedo, int normal, int spec, int tint)
    {
        var fx = Db.Find(effect);
        Assert.NotNull(fx);
        Assert.Equal(slots, fx.Textures.Count);
        var s = MaterialRoles.Resolve(fx);
        Assert.Equal((albedo, normal, spec, tint), (s.Albedo, s.Normal, s.Specular, s.TintPalette));
        Assert.Equal(-1, s.Sss);
    }

    [SkippableFact]
    public void Sss_OnlyTranslucencyEffects()
    {
        var sss = Db.Effects.Where(e => MaterialRoles.Resolve(e).Sss >= 0).ToList();
        _out.WriteLine(string.Join(", ", sss.Select(e => e.Name)));
        Assert.Equal(3, sss.Count);
    }

    [SkippableTheory]
    [InlineData("packs.rpf", 0x0C89D2010L, "ped_tshirt")]
    [InlineData("levels.rpf", 0x220E64010L, "food_trailer_02a")]
    public void DrawableRecords_MatchDumpBindings(string rpf, long offset, string name)
    {
        var db = Db;
        var arc = TestEnv.OpenArchive(rpf);
        var (d1, _) = arc.LoadResourceSegments(offset);
        var recs = ShaderRecordReader.Scan(d1);
        Assert.NotEmpty(recs);
        int checkedSlots = 0, reordered = 0;
        foreach (var r in recs)
        {
            var fx = db.Find(r.EffectHash);
            Assert.True(fx != null, $"{name}: effect 0x{r.EffectHash:x8} fora do shaders.rpf");
            // todo parametro de textura do effect existe no registro do drawable (a posicao pode diferir)
            foreach (var t in fx.Textures)
            {
                Assert.Contains(t.ParamHash, r.ParamHashes);
                checkedSlots++;
                if (r.ParamHashes[t.Slot < r.ParamHashes.Length ? t.Slot : 0] != t.ParamHash) { reordered++; break; }
            }
            var s = MaterialRoles.Resolve(fx, r.ParamHashes);
            if (s.Albedo >= 0) Assert.Equal(MaterialRole.Albedo, MaterialRoles.Classify(fx.Textures.First(t => t.ParamHash == r.ParamHashes[s.Albedo])));
            if (s.Normal >= 0) Assert.Equal(MaterialRole.Normal, MaterialRoles.Classify(fx.Textures.First(t => t.ParamHash == r.ParamHashes[s.Normal])));
        }
        Assert.True(checkedSlots > 0);
        _out.WriteLine($"{name}: {recs.Count} registros ({string.Join(",", recs.Select(r => db.Find(r.EffectHash).Name).Distinct())}), {checkedSlots} slots conferidos, {reordered} registros com ordem diferente do effect");
    }

    [SkippableFact]
    public void PedTshirt_RolesByHash_NotBySlotGuess()
    {
        var arc = TestEnv.OpenArchive("packs.rpf");
        var (d1, _) = arc.LoadResourceSegments(0x0C89D2010L);
        var r = Assert.Single(ShaderRecordReader.Scan(d1));
        Assert.Equal("ped_standard_muv", Db.Find(r.EffectHash).Name);
        var s = MaterialRoles.Resolve(Db.Find(r.EffectHash), r.ParamHashes);
        // speculartex, bumptex, speculartex2: a camiseta nao tem diffusetex (cor vem da paleta/garment); slot 0 NAO e albedo
        Assert.Equal((-1, 1, 0), (s.Albedo, s.Normal, s.Specular));
    }

    [SkippableFact]
    public void DecalBlend_RecordOrderDiffersFromEffectSlots()
    {
        var fx = Db.Find("standard_decal_blend");
        var rec = new uint[] { 0xc8e8c282, 0x2c8d7182, 0x0cd27763, 0xc6f46e79, 0x1e77bf4c, 0x739e3d0d };   // ordem real num registro de food_trailer_02a
        Assert.Equal(2, MaterialRoles.Resolve(fx).Albedo);              // registrador do effect
        Assert.Equal(0, MaterialRoles.Resolve(fx, rec).Albedo);         // posicao no drawable
    }
}
