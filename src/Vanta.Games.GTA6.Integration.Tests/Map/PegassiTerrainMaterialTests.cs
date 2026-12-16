using System;
using System.IO;
using System.Linq;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class PegassiTerrainMaterialTests
{
    private static readonly (string Parameter, ulong Hash, string Store)[] Inputs =
    {
        ("diffusetexture_layer0", 0x004B536BB723EFA5, "ttdb_terrain_image_based_1_1"),
        ("diffusetexture_layer1", 0x44AEE3FFAABA793B, "ttdb_terrain_3_7"),
        ("diffusetexture_layer2", 0x51FAE9BEC75A17AB, "ttdb_terrain_3_7"),
        ("diffusetexture_layer3", 0xCBA0EC6770498248, "ttdb_terrain_0_7"),
        ("grassmasktexture", 0xC1261C73B50210E2, "ttdb_terrain_2_7"),
        ("lookuptexture", 0xB25FF2B8F846E24F, "ttdb_terrain_7_7"),
    };

    [SkippableFact]
    public void PegassiGrassSurface_DeclaresAndDecodesFourColorLayers()
    {
        var effectsPath = Path.Combine(TestEnv.DumpsDir, "shader_effects.json");
        Skip.IfNot(File.Exists(effectsPath), $"Bindings de shader ausentes em {effectsPath}.");
        var levels = TestEnv.OpenArchive("levels.rpf");
        var (virtualData, physicalData) = levels.LoadResourceSegments(0xd37492010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(virtualData, physicalData, "s02_w01_016_hd");
        Assert.NotNull(drawable);
        var grassSurface = Assert.Single(drawable.Geometries, geometry =>
            geometry.GeomIndex == 24 && geometry.ShaderIndex == 24 && geometry.LodIndex == 0);
        var shader = drawable.ShaderRecords[grassSurface.ShaderIndex];
        var effect = EffectBindingsDb.Load(effectsPath).Find(shader.EffectHash);
        Assert.Equal(0x4A579BBFu, shader.EffectHash);
        Assert.Equal("standard_uber_4lyr_pxm_hbb", effect?.Name);

        var samplers = drawable.ShaderSamplers[grassSurface.ShaderIndex];
        foreach (var (parameter, hash, store) in Inputs)
        {
            var binding = Assert.Single(effect.Textures, texture => texture.Name == parameter);
            int parameterIndex = Array.IndexOf(shader.ParamHashes, binding.ParamHash);
            Assert.True(samplers.TryGetValue(parameterIndex, out ulong resolved), parameter);
            Assert.Equal(hash, resolved);

            var archive = TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var entry = Assert.Single(archive.AllEntries.OfType<Rpf9FileEntry>(), item => item.TextureInfo?.Hash64 == hash);
            var dds = archive.ExtractFile(entry);
            Assert.NotNull(dds);
            var texture = DDSIO.GetTexture(dds);
            Assert.NotNull(texture);
            Assert.Equal(1024, texture.Width);
            Assert.Equal(1024, texture.Height);
            Assert.NotEmpty(texture.Data);
        }
    }
}
