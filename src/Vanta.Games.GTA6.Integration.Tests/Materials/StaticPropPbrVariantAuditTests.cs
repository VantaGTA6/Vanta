using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticPropPbrVariantAuditTests
{
    [SkippableFact]
    public void RealMaterialVariants_AuthoredConstantsAndSecondaryBindings()
    {
        var output=Environment.GetEnvironmentVariable("VANTA_PBR_VARIANT_DIR");
        Skip.IfNot(!string.IsNullOrWhiteSpace(output),"Opt-in authored material census.");
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var repo=Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        using var matrix=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo,"export","diagnostics","static-rc2-clip-2026-12-04","rc3-matrix","matrix.json")));
        var target=matrix.RootElement.GetProperty("rows").EnumerateArray().Where(r=>r.GetProperty("effect").GetString() is "standard" or "standard_dirt" or "prop_batch_dirt").ToArray();
        var rows=new List<object>();
        foreach(var model in target.GroupBy(r=>r.GetProperty("Offset").GetInt64())){
            string name=model.First().GetProperty("model").GetString();
            var(s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(model.Key);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            Assert.NotNull(d);
            foreach(var mat in model.GroupBy(r=>r.GetProperty("material").GetInt32())){
                var rec=d.ShaderRecords[mat.Key];
                var samplers=d.ShaderSamplers[mat.Key];
                ulong H(uint h){int slot=Array.IndexOf(rec.ParamHashes,h);return slot>=0&&samplers.TryGetValue(slot,out var t)?t:0;}
                var c=TwoLayerBlendParameters.ReadConstants(s,rec);
                rows.Add(new {model=name,offset=model.Key,material=mat.Key,effect=mat.First().GetProperty("effect").GetString(),
                    primary=H(0xC6F46E79).ToString("X16"),secondary=H(0x739E3D0D).ToString("X16"),
                    meshes=mat.Count(),lods=mat.Select(r=>r.GetProperty("lod").GetInt32()).Distinct().OrderBy(v=>v).ToArray(),
                    constants=c?.OrderBy(k=>k.Key).ToDictionary(k=>k.Key.ToString("x8"),k=>k.Value)});
            }
        }
        Assert.Equal(target.Length,rows.Sum(r=>(int)r.GetType().GetProperty("meshes").GetValue(r)));
        Assert.True(rows.Count>150);
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"variants.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
        System.Console.WriteLine($"RC3_VARIANTS records={rows.Count} meshes={target.Length}");
    }

    [SkippableTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndexedPalette_RuntimeUploadViewsAndOriginalBytes(bool batch)
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var(s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(batch?0x1056490010L:0x1077708010L);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,batch?"prop_am_construction_chute_01b":"prop_am_container_flatrack_lowered");
        Assert.Empty(d.StandardPrimaryPbrControls);
        var textures=new Dictionary<ulong,Texture>();var index=new Dictionary<ulong,Rpf9FileEntry>();
        var resources=batch?new[]{("ttdb_props_0_3",0x6E181D81D907C4C4UL),("ttdb_maps_3_7",0x528C40CA9226D2BBUL),("ttdb_props_2_3",0x872F9E656E0DADC6UL),("ttdb_props_0_3",0xF7ACED72F82AD618UL)}
            :new[]{("ttdb_props_1_3",0x73E2EC86EF59FAB1UL),("ttdb_props_0_3",0x61FE038C0CFA3860UL),("ttdb_maps_0_7",0x4E4E2F7736D060E0UL),("ttdb_props_1_3",0x348C74CDE6158E99UL),("ttdb_props_3_3",0x05AC530020E73923UL)};
        foreach(var (store,h) in resources){
            var archive=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var e=Assert.Single(archive.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==h);
            index[h]=e;textures[h]=DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(e));
        }
        Piece Build(bool on)=>Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,previewStandardDirt:true,previewBatchDirt:batch,
            previewPropTint:true,previewDirtProperties:true,previewDirtRgNormals:true,previewDirtSecondaryTint:true,previewDirtColorSpace:true,
            previewStandardPrimaryPbr:on,previewBowlingWear:false);
        var piece=Build(false);var alternative=Build(true);
        var before=piece.AllModels.SelectMany(m=>m.Meshes).ToArray();var after=alternative.AllModels.SelectMany(m=>m.Meshes).ToArray();
        Assert.Equal(before.Length,after.Length);
        foreach(var m in before){
            var x=Assert.Single(after,t=>t.Name==m.Name);
            Assert.Equal(m.VertexData,x.VertexData);Assert.Equal(m.Indices,x.Indices);Assert.Equal(m.ShaderInputs?.Data,x.ShaderInputs?.Data);
            Assert.Equal(m.Textures?.Length,x.Textures?.Length);
            for(int k=0;k<(m.Textures?.Length??0);k++){
                var l=m.Textures[k];var r=x.Textures[k];
                Assert.Equal(l?.Format,r?.Format);Assert.Equal(l?.Data,r?.Data);
            }
        }
        System.Console.WriteLine($"RC3_DIRT_UNCHANGED {d.Name} meshes={before.Length}");
        using var device=new SharpDX.Direct3D11.Device(DriverType.Warp);
        var descriptors=EmbeddedTextureDescriptors.FindReferenced(s,g.Length,d.EmbeddedTextures.Keys.ToHashSet());
        int count=0;
        foreach(var m in piece.AllModels.SelectMany(m=>m.Meshes).Where(m=>m.Textures?.Length>4&&m.Textures[4]!=null)){
            var geom=d.Geometries[m.Index];var rec=d.ShaderRecords[geom.ShaderIndex];
            int slot=Array.IndexOf(rec.ParamHashes,0x2C8D7182u);Assert.True(slot>=0);
            ulong hash=d.ShaderSamplers[geom.ShaderIndex][slot];Assert.Equal(29u,descriptors[hash].DxgiFormat);
            var pal=m.Textures[4];var gpu=new RenderableTexture();gpu.Init(pal);gpu.Load(device);
            try{
                Assert.NotNull(gpu.ShaderResourceView);
                Assert.Equal(SharpDX.DXGI.Format.B8G8R8A8_UNorm,gpu.ShaderResourceView.Description.Format);
                var alternate=Texture.Create("palette_srgb_audit",pal.Width,pal.Height,TextureFormat.A8R8G8B8SRGB,pal.Data,false,TextureSamplerPreset.PointClamp);
                Assert.Same(pal.Data,alternate.Data);var view=new RenderableTexture();view.Init(alternate);view.Load(device);
                try{
                    Assert.Equal(SharpDX.DXGI.Format.B8G8R8A8_UNorm_SRgb,view.ShaderResourceView.Description.Format);
                    System.Console.WriteLine($"RC3_PALETTE_VIEW {m.Name} authored=29 current={gpu.ShaderResourceView.Description.Format} candidate={view.ShaderResourceView.Description.Format}");
                }finally{view.Unload();}
            }finally{gpu.Unload();}
            count++;
        }
        Assert.True(count>=4);
    }
}
