using System;
using System.Linq;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticDictionaryInspectorTests
{
    [SkippableTheory]
    [InlineData(0x1d9d8f010L,"ap_01_e_slod_children_ap_01_blastfence_06_lod_cln")]
    [InlineData(0x8c49b2010L,"n07_w04_045_lod")]
    [InlineData(0xce62b4010L,"s03_e01_041_lod")]
    [InlineData(0xfb7be3010L,"s17_w12_064_lod")]
    public void NamedDictionaryInspector_MatchesIndependentMemberDecode(long offset,string alias)
    {
        TestEnv.RequireGame();        ShaderEffectsFile.Register();
        var levels=TestEnv.OpenArchive("levels.rpf");
        var(s,g)=levels.LoadResourceSegments(offset);
        var members=Gta6DrawableDecoder.FindDictionaryMembers(s);
        Assert.True(members.Count>1);
        var manager=new Rpf9FileManager(new GTA6Game());
        string Signature(MaterialInspectionRow r)=>$"{r.DrawableMember}|{r.Material}|{r.Effect}|{r.Parameter}|{r.Role}|{r.Hash}|{r.Source}|{r.Size}|{r.Format}|{r.Status}|{r.SourceDxgiFormat}";
        var expected=new List<MaterialInspectionRow>();
        foreach(var member in members.Keys.OrderBy(x=>x,StringComparer.Ordinal)){
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,member,member,members);
            if(d?.Geometries.Count is not >0)continue;
            var wanted=d.ShaderSamplers.Values.SelectMany(x=>x.Values).ToHashSet();
            var descriptors=EmbeddedTextureDescriptors.FindReferenced(s,g.Length,wanted);
            var rows=DrawableMaterialInspection.Describe(d,manager.TexturesByHash,embeddedDescriptors:descriptors);
            expected.AddRange(rows.Select(r=>r with{DrawableMember=member}));
        }
        foreach(var suffix in new[]{".ydd",".ydr",".rsc.bin"}){
            var entry=new Rpf9FileEntry{Archive=levels,Name=alias+suffix,Offset=(ulong)offset,IsResource=true};
            Assert.True(manager.CanInspectMaterials(entry));
            var rows=manager.InspectMaterials(entry);
            Assert.Equal(expected.Select(Signature),rows.Select(Signature));
            Assert.All(rows,r=>Assert.Contains(r.DrawableMember,members.Keys));
            var pack=manager.LoadPiecePack(entry,loadDependencies:false);
            var inputs=PreviewTextureInspection.Describe(pack);
            Assert.All(rows,r=>Assert.Contains(r.DrawableMember,pack.Pieces.Values.Select(x=>x.Name)));
            Assert.All(inputs,r=>Assert.Contains(r.Source,pack.Pieces.Values.Select(x=>x.Name)));
            foreach(var row in rows.Where(r=>r.Status=="Decoded embedded")){
                var match=expected.First(x=>Signature(x)==Signature(row));
                Assert.Equal(match.LoadTexture().Data,row.LoadTexture().Data);
            }
            System.Console.WriteLine($"YDD_INSPECT {offset:X} {suffix} members={members.Count} materialMembers={rows.Select(x=>x.DrawableMember).Distinct().Count()} refs={rows.Length} inputs={inputs.Length}");
        }
    }

    /// <summary>Whole-island distant models stored as a dictionary of one: they used to fall to the raw scan, white and without materials.</summary>
    [SkippableTheory]
    [InlineData(0x2f035f010L,"nm_lod_s3_03")]
    [InlineData(0x205e89010L,"bk_lod_s2_01_02_03_04")]
    public void DictionaryOfOne_KeepsItsMaterials(long offset,string name)
    {
        TestEnv.RequireGame();
        var levels=TestEnv.OpenArchive("levels.rpf");
        var(s,g)=levels.LoadResourceSegments(offset);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
        Assert.Equal("dict",d.LayoutKind);
        Assert.NotEmpty(d.Geometries);
        Assert.All(d.Geometries,x=>Assert.NotEmpty(d.ShaderSamplers[x.ShaderIndex]));
    }

    [SkippableFact]
    public void StructuredStaticInspector_RetainsSingleDrawableSemantics()
    {
        TestEnv.RequireGame();        ShaderEffectsFile.Register();
        var levels=TestEnv.OpenArchive("levels.rpf");
        var manager=new Rpf9FileManager(new GTA6Game());
        var entry=new Rpf9FileEntry{Archive=levels,Name="prop_am_bowling_ball_01a.ydr",Offset=0x104a6d6010UL,IsResource=true};
        var rows=manager.InspectMaterials(entry);
        Assert.NotEmpty(rows);
        Assert.All(rows,r=>Assert.Null(r.DrawableMember));
        var diffuse=Assert.Single(rows,r=>r.Parameter=="diffusetex");
        Assert.Equal("0xB9F80AF0614A9AC6",diffuse.Hash);
        Assert.Equal("Not indexed / not decoded",diffuse.Status);
        Assert.Null(diffuse.LoadTexture);
    }
}
