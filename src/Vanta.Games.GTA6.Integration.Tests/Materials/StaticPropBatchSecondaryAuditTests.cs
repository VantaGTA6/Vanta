using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticPropBatchSecondaryAuditTests
{
    [SkippableFact]
    public void NonflatSecondary_ResolveAcrossAllTextureStoresAndEmbedded()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var samples=new[]{
            ("prop_am_fence_chainlink_01c_nc",70271361040L,0x98413178265AACF1UL),
            ("prop_am_fence_wire_01a",70290669584L,0x98413178265AACF1UL),
            ("prop_am_fencetech_wood_log_04_2m",70340870160L,0xF0ABE4823DE743DAUL),
            ("prop_am_gate_compound_02b_r_nc",70363840528L,0x98413178265AACF1UL)};
        var wanted=samples.Select(x=>x.Item3).ToHashSet();
        var matches=new Dictionary<ulong,List<(string,Rpf9FileEntry)>>();
        int archives=0;
        foreach(var file in Directory.EnumerateFiles(TestEnv.GameDir,"*.ttpf",SearchOption.AllDirectories)){
            var arc=TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,file));archives++;
            foreach(var e in arc.AllEntries.OfType<Rpf9FileEntry>()){
                if(e.TextureInfo is not{} info||!wanted.Contains(info.Hash64))continue;
                if(!matches.TryGetValue(info.Hash64,out var list))matches[info.Hash64]=list=new();
                list.Add((file,e));
            }
        }
        Assert.True(archives>0);
        var levels=TestEnv.OpenArchive("levels.rpf");
        int records=0,meshes=0,missing=0,unused=0;
        foreach(var (name,offset,hash) in samples){
            var(s,g)=levels.LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            Assert.NotNull(d);Assert.Empty(d.StandardPrimaryPbrControls);
            var descriptors=EmbeddedTextureDescriptors.FindReferenced(s,g.Length,d.EmbeddedTextures.Keys.ToHashSet());
            foreach(var (index,rec) in d.ShaderRecords){
                if(StandardDirtBindings.Resolve(rec,d.ShaderSamplers.GetValueOrDefault(index)) is not{} binding||binding.SecondarySpecular!=hash)continue;
                records++;
                var geoms=d.Geometries.Where(x=>x.ShaderIndex==index).ToArray();meshes+=geoms.Length;
                bool embedded=d.EmbeddedTextures.ContainsKey(hash)||descriptors.ContainsKey(hash);
                int external=matches.GetValueOrDefault(hash)?.Count??0;
                var constants=TwoLayerBlendParameters.ReadConstants(s,rec);
                string C(uint key)=>constants?.TryGetValue(key,out var v)==true?string.Join(",",v):"missing";
                if(geoms.Length==0)unused++;
                if(!embedded&&external==0)missing++;
                System.Console.WriteLine($"BATCH_SECONDARY {name} mat={index} hash={hash:X16} lods={string.Join(",",geoms.Select(x=>x.LodIndex).Distinct().OrderBy(x=>x))} embedded={embedded} stores={external} c244={C(0x381999F3)} c248={C(0x73511514)} uvscale={C(0xDC50E20B)}");
            }
        }
        Assert.Equal(6,records-unused);
        Assert.Equal(27,meshes);
        System.Console.WriteLine($"BATCH_SECONDARY_TOTAL archives={archives} records={records} meshes={meshes} missing={missing} unused={unused}");
        // No substitution: if a future corpus resolves these sources, this census
        // reports it and the actual decoded GPU control must be added separately.
    }
}
