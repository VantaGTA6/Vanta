using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>
/// The effect table for tests: the one in an index folder (Vanta's own first, then the imported dumps), else one
/// built once from the game's shaders.rpf into a temporary folder. Skips without either.
/// </summary>
public static class ShaderEffectsFile
{
    static readonly Lazy<string> Built = new(() =>
    {
        var folder = Directory.CreateTempSubdirectory("vanta-shader-effects-").FullName;
        var ctx = new IndexContext { GameDir = TestEnv.GameDir, Folder = folder, Cancel = CancellationToken.None };
        new ShaderEffectsStep().Build(ctx);
        return ctx.OutputPath(ShaderEffectsStep.FileName);
    });

    /// <summary>A table built from the game now (never a stored one).</summary>
    public static string Fresh()
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.GameDir, "shaders.rpf")), "shaders.rpf not found in the game folder.");
        return Built.Value;
    }

    public static string Find()
    {
        var p = IndexStore.Find(ShaderEffectsStep.FileName, TestEnv.DumpsDir);
        if (p == null && TestEnv.DumpsDir.Length > 0 && File.Exists(Path.Combine(TestEnv.DumpsDir, ShaderEffectsStep.FileName)))
            p = Path.Combine(TestEnv.DumpsDir, ShaderEffectsStep.FileName);
        return p ?? Fresh();
    }

    /// <summary>Loads <see cref="Find"/> into <see cref="MaterialsIntegration.Db"/>.</summary>
    public static void Register() => new MaterialsIntegration { FilePath = Find() }.Register(null);
}

public class ShaderEffectsStepTests
{
    readonly ITestOutputHelper _out;
    public ShaderEffectsStepTests(ITestOutputHelper o) => _out = o;

    [SkippableFact]
    public void Build_ReadsEveryEffect()
    {
        var db = EffectBindingsDb.Load(ShaderEffectsFile.Fresh());
        Assert.True(db.EffectCount > 0);
        Assert.Contains(db.Effects, e => e.Textures.Count > 0);
        foreach (var e in db.Effects)
        {
            // slots are listed in order
            var slots = e.Textures.Select(t => t.Slot).ToList();
            Assert.Equal(slots.OrderBy(s => s), slots);
        }
        var std = db.Find("standard");
        Assert.NotNull(std);
        Assert.Contains(std.Textures, t => t.Name == "diffusetex");
        _out.WriteLine($"effects={db.EffectCount} withTextures={db.Effects.Count(e => e.Textures.Count > 0)} slots={db.Effects.Sum(e => e.Textures.Count)} " +
                       $"unnamed={db.Effects.Sum(e => e.Textures.Count(t => t.Name == null))} params={db.MaterialParamTotal}/{db.MaterialParamUnnamed}");
    }

    /// <summary>Same effects and per-effect texture slots as a reference table in the dumps folder, when there is one.</summary>
    [SkippableFact]
    public void Build_MatchesReferenceTable()
    {
        TestEnv.RequireDumps();
        var refPath = Path.Combine(TestEnv.DumpsDir, ShaderEffectsStep.FileName);
        Skip.IfNot(File.Exists(refPath), "No reference shader_effects.json in the dumps folder.");
        var mine = EffectBindingsDb.Load(ShaderEffectsFile.Fresh());
        var reference = EffectBindingsDb.Load(refPath);
        Assert.Equal(reference.EffectCount, mine.EffectCount);
        Assert.Equal(reference.MaterialParamTotal, mine.MaterialParamTotal);
        int names = 0, namesDiffer = 0, namesMissing = 0;
        foreach (var r in reference.Effects)
        {
            var m = mine.Find(r.Name);
            Assert.NotNull(m);
            Assert.Equal(r.Database, m.Database);
            Assert.Equal(r.Samplers, m.Samplers);
            Assert.Equal(r.ConstantBuffers, m.ConstantBuffers);
            Assert.Equal(r.ConstantMembers, m.ConstantMembers);
            Assert.Equal(r.Programs.OrderBy(x => x.Key), m.Programs.OrderBy(x => x.Key));
            Assert.Equal(r.Textures.Select(t => (t.Slot, t.ParamHash, t.VarHash, t.IsArray, t.Dimension)),
                         m.Textures.Select(t => (t.Slot, t.ParamHash, t.VarHash, t.IsArray, t.Dimension)));
            foreach (var (a, b) in r.Textures.Zip(m.Textures))
            {
                if (b.ParamName != null) names++;
                if (b.ParamName == null && a.ParamName != null) namesMissing++;
                if (b.ParamName != null && a.ParamName != null && !string.Equals(a.ParamName, b.ParamName, StringComparison.OrdinalIgnoreCase)) namesDiffer++;
            }
        }
        _out.WriteLine($"effects={mine.EffectCount} slots={mine.Effects.Sum(e => e.Textures.Count)} named params={names} differing={namesDiffer} unnamed here but named in the reference={namesMissing} " +
                       $"params={mine.MaterialParamTotal}/{mine.MaterialParamUnnamed} reference={reference.MaterialParamTotal}/{reference.MaterialParamUnnamed}");
        Assert.Equal(0, namesDiffer);
    }

    [Fact]
    public void Register_DamagedOrMissingFile_DoesNotThrow()
    {
        var tmp = Directory.CreateTempSubdirectory("vanta-shader-effects-bad-");
        try
        {
            var bad = Path.Combine(tmp.FullName, ShaderEffectsStep.FileName);
            File.WriteAllText(bad, "{\"effects\":[{\"effect\":1}");
            Assert.Null(Record.Exception(() => new MaterialsIntegration { FilePath = bad }.Register(null)));
            Assert.Null(Record.Exception(() => new MaterialsIntegration { FilePath = Path.Combine(tmp.FullName, "missing.json") }.Register(null)));
        }
        finally { tmp.Delete(true); }
    }
}
