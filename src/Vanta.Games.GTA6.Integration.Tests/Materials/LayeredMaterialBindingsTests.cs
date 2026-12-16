using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class LayeredMaterialBindingsTests
{
    [Theory]
    [InlineData("standard_2lyr")]
    [InlineData("standard_2lyr_pxm")]
    public void TwoLayers_UseDrawableParameterOrder_AndSeparateMask(string name)
    {
        var hashes = new uint[] { 0x38ebcdb3u, 0x7d4f12e2u, 0x346394eau, 0x58b6e707u, 0x84c69350u };
        var samplers = new Dictionary<int, ulong> { [0] = 90, [1] = 20, [2] = 10, [3] = 21, [4] = 11 };
        var result = LayeredMaterialBindings.Resolve(new EffectBindings { Name = name }, hashes, samplers);
        Assert.Equal(new ulong[] { 10, 20 }, result.Layers.Select(x => x.Albedo));
        Assert.Equal(new ulong[] { 11, 21 }, result.Layers.Select(x => x.Normal));
        Assert.Equal(90UL, result.BlendMask);
        Assert.Equal(0UL, result.Layers[0].MaterialA);
        samplers.Remove(0);
        Assert.Equal(0UL, LayeredMaterialBindings.Resolve(new EffectBindings { Name = name }, hashes, samplers).BlendMask);
    }

    [Fact]
    public void UnsupportedEffects_AreNotGuessed()
    {
        Assert.Null(LayeredMaterialBindings.Resolve(new EffectBindings { Name = "standard_2lyr_interior" },
            new uint[0], new Dictionary<int, ulong>()));
    }

    [SkippableFact]
    public void Pegassi_ResolvesFourLayersAndAuxiliaryTextures()
    {
        var path = Path.Combine(TestEnv.DumpsDir, "shader_effects.json");
        Skip.IfNot(File.Exists(path), "Shader bindings absent.");
        var archive = TestEnv.OpenArchive("levels.rpf");
        var (v, p) = archive.LoadResourceSegments(0xd37492010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(v, p, "s02_w01_016_hd");
        Assert.NotNull(drawable);
        var geometry = Assert.Single(drawable.Geometries, g => g.GeomIndex == 24 && g.ShaderIndex == 24 && g.LodIndex == 0);
        var record = drawable.ShaderRecords[geometry.ShaderIndex];
        var result = LayeredMaterialBindings.Resolve(EffectBindingsDb.Load(path).Find(record.EffectHash),
            record.ParamHashes, drawable.ShaderSamplers[geometry.ShaderIndex]);
        Assert.NotNull(result);
        Assert.Equal(new ulong[] { 0x004B536BB723EFA5, 0x44AEE3FFAABA793B, 0x51FAE9BEC75A17AB, 0xCBA0EC6770498248 },
            result.Layers.Select(x => x.Albedo));
        Assert.Equal(0xC1261C73B50210E2UL, result.GrassMask);
        Assert.Equal(0xB25FF2B8F846E24FUL, result.Lookup);
        Assert.Equal(0x594E6CD58C9CAC8BUL, result.Layers[1].Normal);
    }

    [SkippableFact]
    public void JasonHouse_HasTwoLayerInputsAndVertexChannels()
    {
        var path = Path.Combine(TestEnv.DumpsDir, "shader_effects.json");
        Skip.IfNot(File.Exists(path), "Shader bindings absent.");
        var archive = TestEnv.OpenArchive("levels.rpf");
        var (v, p) = archive.LoadResourceSegments(0x70015f010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(v, p, "ky_35_playerhousec_01_a");
        Assert.NotNull(drawable);
        var db = EffectBindingsDb.Load(path);
        int checkedGeometries = 0;
        foreach (var geometry in drawable.Geometries.Where(g => g.LodIndex == 0))
        {
            if (!drawable.ShaderRecords.TryGetValue(geometry.ShaderIndex, out var record) ||
                !drawable.ShaderSamplers.TryGetValue(geometry.ShaderIndex, out var samplers))
                continue;
            var fx = db.Find(record.EffectHash);
            if (fx?.Name is not ("standard_2lyr" or "standard_2lyr_pxm")) continue;
            var result = LayeredMaterialBindings.Resolve(fx, record.ParamHashes, samplers);
            Assert.NotNull(result);
            Assert.Equal(2, result.Layers.Count);
            Assert.All(result.Layers, l => Assert.NotEqual(0UL, l.Albedo));
            Assert.Equal(geometry.Positions.Length, geometry.Uv1.Length);
            Assert.Equal(geometry.Positions.Length, geometry.Colors1.Length);
            checkedGeometries++;
        }
        Assert.True(checkedGeometries > 0);
    }
}
