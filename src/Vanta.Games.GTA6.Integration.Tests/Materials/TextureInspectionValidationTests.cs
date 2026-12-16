using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TextureInspectionValidationTests
{
    static MaterialInspectionRow Row(Func<Texture> load) =>
        new(0, "", "", "", "", "", "", "", "Test", load);

    [Fact]
    public void DistinguishesMissingPayloadInvalidMetadataAndPixels()
    {
        Assert.Equal("Unavailable", TextureInspectionValidation.Check(Row(null)).State);
        Assert.Equal("Load failed", TextureInspectionValidation.Check(Row(() => null)).State);
        Assert.Equal("Invalid metadata", TextureInspectionValidation.Check(Row(() => new Texture { Data = [1] })).State);
        Assert.Equal("Decode error", TextureInspectionValidation.Check(Row(() => throw new IOException("test"))).State);
        var texture = Texture.Create("test", 1, 1, TextureFormat.A8R8G8B8, [1,2,3,255], false, TextureSamplerPreset.PointClamp);
        Assert.Equal("Mip 0 decoded", TextureInspectionValidation.Check(Row(() => texture)).State);
        texture.Data = [1];
        Assert.NotEqual("Mip 0 decoded", TextureInspectionValidation.Check(Row(() => texture)).State);
    }

    [SkippableFact]
    public void Bowling_RealTextureReferencesValidate()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (s,g) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x104a6d6010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_bowling_ball_01a");
        var wanted = drawable.ShaderSamplers[0].Values.ToHashSet();
        var index = new Dictionary<ulong,Rpf9FileEntry>();
        foreach (var store in Directory.EnumerateFiles(Path.Combine(TestEnv.GameDir,"data","ttdb"),"*.ttpf",SearchOption.AllDirectories))
            foreach (var e in TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,store)).AllEntries.OfType<Rpf9FileEntry>())
                if (e.TextureInfo is { } t && wanted.Contains(t.Hash64)) index[t.Hash64] = e;
        Texture Resolve(ulong h) => index.TryGetValue(h,out var e) ?
            DDSIO.GetTexture(((Rpf9File)e.Archive).ExtractEtpfTextureWithMips(e)) : null;
        var rows = DrawableMaterialInspection.Describe(drawable,index,Resolve);
        Assert.Equal(6,rows.Length);
        foreach (var row in rows)
        {
            var result = TextureInspectionValidation.Check(row);
            System.Console.WriteLine($"{row.Parameter}: {result.State} ({result.Detail})");
            Assert.Equal(row.Parameter == "diffusetex" ? "Unavailable" : "Mip 0 decoded",result.State);
            if (row.Parameter == "diffusetex2")
            {
                Assert.Equal(78u, row.SourceDxgiFormat);
                Assert.Contains("Source DXGI 78", result.Detail);
                Assert.Contains("decoded DXGI 77", result.Detail);
                Assert.Contains("sRGB flag removed", result.Detail);
            }
        }
    }
}
