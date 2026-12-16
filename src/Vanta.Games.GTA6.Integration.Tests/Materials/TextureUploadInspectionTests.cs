using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TextureUploadInspectionTests
{
    static MaterialInspectionRow Row(Func<Texture> load) =>
        new(0, "", "", "", "", "", "", "", "Test", load);

    [SkippableFact]
    public void Warp_ValidatesRectangularMipChainAndRejectsTruncatedData()
    {
        TextureUploadInspection probe = null;
        try { probe = new TextureUploadInspection(DriverType.Warp); }
        catch (Exception ex) { Skip.If(true, "WARP unavailable: " + ex.Message); }
        using (probe)
        {
            var tex = Texture.Create("rect", 1, 4, TextureFormat.A8R8G8B8, new byte[28], false, TextureSamplerPreset.PointClamp);
            tex.MipLevels = 3;
            var result = probe.Check(Row(() => tex));
            Assert.True(result.State == "D3D11 upload OK", result.Detail);
            tex.Data = new byte[24];
            Assert.Equal("Incomplete payload", probe.Check(Row(() => tex)).State);
            Assert.Equal("Unavailable", probe.Check(Row(null)).State);
            tex.MipLevels = 4;
            Assert.Equal("Invalid metadata", probe.Check(Row(() => tex)).State);
        }
    }

    [SkippableFact]
    public void Hardware_BowlingPreviewInputsUpload()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        TextureUploadInspection probe = null;
        try { probe = new TextureUploadInspection(); }
        catch (Exception ex) { Skip.If(true, "Hardware D3D11 unavailable: " + ex.Message); }
        using (probe)
        {
            new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
            var (s,g) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x104a6d6010L);
            var d = Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_bowling_ball_01a");
            var wanted = d.ShaderSamplers[0].Values.ToHashSet();
            var index = new Dictionary<ulong,Rpf9FileEntry>();
            foreach (var store in Directory.EnumerateFiles(Path.Combine(TestEnv.GameDir,"data","ttdb"),"*.ttpf",SearchOption.AllDirectories))
                foreach (var e in TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,store)).AllEntries.OfType<Rpf9FileEntry>())
                    if (e.TextureInfo is { } t && wanted.Contains(t.Hash64)) index[t.Hash64] = e;
            Texture Resolve(ulong h) => index.TryGetValue(h,out var e) ?
                DDSIO.GetTexture(((Rpf9File)e.Archive).ExtractEtpfTextureWithMips(e)) : null;
            var sourceRows = DrawableMaterialInspection.Describe(d, index, Resolve);
            Assert.Equal(6, sourceRows.Length);
            foreach (var row in sourceRows)
            {
                var result = probe.Check(row);
                System.Console.WriteLine($"Source {row.Parameter}: {result.State} ({result.Detail})");
                Assert.True(result.State == (row.Parameter == "diffusetex" ? "Unavailable" : "D3D11 upload OK"), result.Detail);
            }
            var piece = Gta6DrawableDecoder.BuildPiece(d, Resolve, index);
            var pack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(d.Name)] = piece } };
            var rows = PreviewTextureInspection.Describe(pack).Where(x => x.LoadTexture != null).ToArray();
            Assert.NotEmpty(rows);
            foreach (var row in rows)
            {
                var result = probe.Check(row);
                System.Console.WriteLine($"{row.Parameter} {row.Hash}: {result.State} ({result.Detail})");
                Assert.True(result.State == "D3D11 upload OK", result.Detail);
            }
        }
    }
}
