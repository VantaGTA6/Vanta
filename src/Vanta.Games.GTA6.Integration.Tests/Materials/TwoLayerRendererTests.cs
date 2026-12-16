using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TwoLayerRendererTests
{
    [Fact]
    public void PreviewShader_Compiles()
    {
        Assert.NotNull(VantaTwoLayerShader.Bytecode);
        Assert.Equal("DXBC", System.Text.Encoding.ASCII.GetString(VantaTwoLayerShader.Bytecode, 0, 4));
    }

    [Fact]
    public void Weight_UsesMaskAndSoftness()
    {
        var p = new TwoLayerBlendParameters(.35f, 1, 0, Vector4.UnitZ, false, false, false);
        Assert.Equal(0, p.Weight(0, Vector4.One));
        Assert.Equal(1, p.Weight(1, Vector4.Zero));
        Assert.InRange(p.Weight(.25f, Vector4.UnitZ), .109f, .110f);
        Assert.True(p.Weight(.25f, Vector4.UnitZ) > p.Weight(.25f, Vector4.Zero));
    }

    [SkippableFact]
    public void House_ConstantsAndExtendedMesh_AndMissingMaskFallback()
    {
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var arc = TestEnv.OpenArchive("levels.rpf");
        var (v,p) = arc.LoadResourceSegments(0x70015f010L);
        var d = Gta6DrawableDecoder.DecodeDrawable(v,p,"ky_35_playerhousec_01_a");
        Assert.True(d.TwoLayerParameters.TryGetValue(15,out var blend));
        Assert.Equal(.35f,blend.Softness,5);
        Assert.Equal(Vector4.UnitZ,blend.MaskWeights);
        Assert.False(blend.MaskUv1);
        var g = Assert.Single(d.Geometries, x => x.LodIndex == 0 && x.ShaderIndex == 15);
        var tex = new Texture { Format=TextureFormat.BC1, Width=1024, Height=1024 };
        var piece = Gta6DrawableDecoder.BuildPiece(d, _ => tex, previewTwoLayer: true);
        var m = Assert.Single(piece.AllModels.SelectMany(x=>x.Meshes), x=>x.Name==g.Name);
        Assert.Equal(80,m.VertexStride);
        Assert.Equal("PNCCCTTTX",m.VertexLayout.SemanticsString);
        Assert.Equal(g.Colors1[0],BitConverter.ToUInt32(m.VertexData,32));
        Assert.Equal(g.Colors0[0],BitConverter.ToUInt32(m.VertexData,36));
        Assert.Equal(g.Uv1[0].X,BitConverter.ToSingle(m.VertexData,48));
        Assert.Equal(g.Uv1[0].Y,BitConverter.ToSingle(m.VertexData,52));
        Assert.Equal(VantaTwoLayerShader.Marker,m.ShaderInputs.GetUInt32(JenkHash.GenHash("MeshPadding1")));
        var disabled = Gta6DrawableDecoder.BuildPiece(d, _ => tex, previewTwoLayer: false);
        var old = Assert.Single(disabled.AllModels.SelectMany(x=>x.Meshes), x=>x.Name==g.Name);
        Assert.Equal(56,old.VertexStride);
        var fallback = Gta6DrawableDecoder.BuildPiece(d, h => h == 0x898b88be773e9685UL ? null : tex, previewTwoLayer: true);
        var fm = Assert.Single(fallback.AllModels.SelectMany(x=>x.Meshes), x=>x.Name==g.Name);
        Assert.Equal(56,fm.VertexStride);
    }
}
