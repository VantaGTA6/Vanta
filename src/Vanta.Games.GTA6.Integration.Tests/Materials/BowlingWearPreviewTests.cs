using System;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class BowlingWearPreviewTests
{
    [SkippableFact]
    public void RealSecondaryTexture_OptInPreservesTintAndUsesSecondUv()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x104a6d6010L);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_bowling_ball_01a");
        var archive=TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_props_1_3"));
        var entry=Assert.Single(archive.AllEntries.OfType<Rpf9FileEntry>(), e=>e.TextureInfo?.Hash64==BowlingWearPreview.SecondaryHash);
        var source=DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(entry));
        var originalData=(byte[])source.Data.Clone();
        Texture Resolve(ulong h)=>h==BowlingWearPreview.SecondaryHash?source:null;
        var baseline=Gta6DrawableDecoder.BuildPiece(d,Resolve,previewBowlingWear:false);
        var experiment=Gta6DrawableDecoder.BuildPiece(d,Resolve,previewBowlingWear:true);
        var before=baseline.AllModels.SelectMany(m=>m.Meshes).ToArray();
        var after=experiment.AllModels.SelectMany(m=>m.Meshes).ToArray();
        Assert.Equal(2,after.Length);
        Assert.Equal(originalData,source.Data);
        foreach(var mesh in after)
        {
            var old=Assert.Single(before,m=>m.Name==mesh.Name);
            var geom=Assert.Single(d.Geometries,x=>x.Name==mesh.Name);
            Assert.Equal(1,old.Textures[0].Width);
            Assert.Equal(512,mesh.Textures[0].Width);
            Assert.Equal("Experimental bowling wear multiplier",mesh.Textures[0].Name);
            Assert.Equal(old.Textures[4].Data,mesh.Textures[4].Data);
            Assert.Equal(old.Indices,mesh.Indices);
            Assert.Equal(old.VertexCount,mesh.VertexCount);
            Assert.Equal(1u,mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
            for(int v=0;v<mesh.VertexCount;v++)
            {
                int o=v*mesh.VertexStride;
                Assert.Equal(geom.Uv1[v].X,BitConverter.ToSingle(mesh.VertexData,o+32));
                Assert.Equal(geom.Uv1[v].Y,BitConverter.ToSingle(mesh.VertexData,o+36));
            }
            var pixels=DDSIO.GetPixels(mesh.Textures[0],0,0);
            Assert.Contains(Enumerable.Range(0,pixels.Length/4),i=>pixels[4*i]<245);
            Assert.Contains(Enumerable.Range(0,pixels.Length/4),i=>pixels[4*i]==255);
            Assert.All(Enumerable.Range(0,pixels.Length/4),i=>Assert.Equal(255,pixels[4*i+3]));
        }
        Assert.Same(after[0].Textures[0],after[1].Textures[0]);
        using (var probe = new TextureUploadInspection(SharpDX.Direct3D.DriverType.Warp))
        {
            var row = new MaterialInspectionRow(0,"standard_dirt","preview","Albedo","","","","","Prepared",()=>after[0].Textures[0]);
            var upload = probe.Check(row);
            Assert.True(upload.State == "D3D11 upload OK",upload.Detail);
            System.Console.WriteLine($"Wear preview: {upload.State} ({upload.Detail})");
        }
        var primary=Texture.CreateOnePx(Vanta.Core.Numerics.Colour.White);
        var withPrimary=Gta6DrawableDecoder.BuildPiece(d,h=>h==0xB9F80AF0614A9AC6UL?primary:Resolve(h),previewBowlingWear:true);
        Assert.All(withPrimary.AllModels.SelectMany(m=>m.Meshes),m=>Assert.Same(primary,m.Textures[0]));
        var otherDrawable=Gta6DrawableDecoder.DecodeDrawable(s,g,"other_prop");
        var other=Gta6DrawableDecoder.BuildPiece(otherDrawable,Resolve,previewBowlingWear:true);
        Assert.All(other.AllModels.SelectMany(m=>m.Meshes),m=>Assert.Equal(1,m.Textures[0].Width));
    }
}
