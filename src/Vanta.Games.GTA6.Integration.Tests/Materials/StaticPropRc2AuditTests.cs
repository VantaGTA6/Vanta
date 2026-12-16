using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticPropRc2AuditTests
{
    [SkippableFact]
    public void ComparableSample()
    {
        string output = Environment.GetEnvironmentVariable("VANTA_RC2_AUDIT_DIR");
        Skip.IfNot(!string.IsNullOrEmpty(output), "Opt-in RC2 audit.");
        TestEnv.RequireGame(); TestEnv.RequireDumps();
        Directory.CreateDirectory(output);
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        string repo = Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        using var old = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo,"export","diagnostics","material-audit-2026-12-03","sample.json")));
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo,"tools","SixNG","work","index","levels.json")));
        var all = doc.RootElement.GetProperty("entries").EnumerateArray()
            .Where(e => e.TryGetProperty("name",out var n) && n.ValueKind==JsonValueKind.String &&
                n.GetString().StartsWith("prop_am_",StringComparison.OrdinalIgnoreCase) &&
                e.TryGetProperty("rtype",out var t) && t.ValueKind==JsonValueKind.String &&
                (t.GetString()=="dr" || t.GetString()=="ft")).ToArray();
        var selected = new List<(string name,string kind,long offset)>();
        foreach (var kind in new[]{"dr","ft"})
        {
            var candidates=all.Where(e=>e.GetProperty("rtype").GetString()==kind &&
                e.GetProperty("usize").GetInt64()<=4_000_000 &&
                !e.GetProperty("name").GetString().Contains("batch",StringComparison.OrdinalIgnoreCase))
                .OrderBy(e=>e.GetProperty("name").GetString(),StringComparer.Ordinal).ToArray();
            int n=Math.Min(64,candidates.Length);
            for(int i=0;i<n;i++)
            {
                var e=candidates[n==1?0:i*(candidates.Length-1)/(n-1)];
                selected.Add((e.GetProperty("name").GetString(),kind,e.GetProperty("off").GetInt64()));
            }
        }
        Assert.Equal(old.RootElement.GetProperty("results").EnumerateArray().Select(x=>(x.GetProperty("name").GetString(),x.GetProperty("kind").GetString())),selected.Select(x=>(x.name,x.kind)));
        selected.Add(("prop_am_bowling_ball_01a","control",0x104a6d6010L));
        var manager=new Rpf9FileManager(new GTA6Game());
        var allSources=new Dictionary<ulong,List<Rpf9FileEntry>>();
        var baseIndex=new Dictionary<ulong,Rpf9FileEntry>();
        var stores=new List<object>();
        string baseRoot=Path.Combine(TestEnv.GameDir,"data","ttdb")+Path.DirectorySeparatorChar;
        foreach(var file in Directory.EnumerateFiles(TestEnv.GameDir,"*.ttpf",SearchOption.AllDirectories))
        {
            var path=Path.GetRelativePath(TestEnv.GameDir,file);
            var a=TestEnv.OpenArchive(path);
            manager.AllArchives.Add(a);
            int count=0;
            foreach(var e in a.AllEntries.OfType<Rpf9FileEntry>())
            {
                if(e.TextureInfo is not {Hash64:not 0} info)continue;
                count++;
                if(!allSources.TryGetValue(info.Hash64,out var list))allSources[info.Hash64]=list=new();
                list.Add(e);
                if(file.StartsWith(baseRoot,StringComparison.OrdinalIgnoreCase))baseIndex[info.Hash64]=e;
            }
            stores.Add(new {path,count});
        }
        manager.InitArchivesComplete();
        var aLevels=TestEnv.OpenArchive("levels.rpf");
        var results=new List<object>();
        var load=new Dictionary<ulong,object>();
        var textures=new Dictionary<ulong,string>();
        foreach(var m in selected)
        {
            var (s,g)=aLevels.LoadResourceSegments(m.offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,m.name);
            var wanted=d?.ShaderSamplers.Values.SelectMany(x=>x.Values).ToHashSet();
            var desc=EmbeddedTextureDescriptors.FindReferenced(s,g.Length,wanted);
            var rows=DrawableMaterialInspection.Describe(d,manager.TexturesByHash,embeddedDescriptors:desc);
            foreach(var row in rows.Where(x=>x.Parameter=="diffusetex" || x.Role=="Albedo"))
            {
                ulong h=Convert.ToUInt64(row.Hash[2..],16);
                if(!manager.TexturesByHash.TryGetValue(h,out var entry)||load.ContainsKey(h))continue;
                string state; int width=0,height=0,mips=0; string error=null; string payloadHash=null;
                try
                {
                    var t=manager.TryLoadTextureByHash(h);
                    if(t==null)state="IndexedLoadFailed";
                    else
                    {
                        width=t.Width;height=t.Height;mips=t.MipLevels;
                        state=width==entry.TextureInfo.Width && height==entry.TextureInfo.Height?"FullSizePayload":"ReducedMipPayload";
                        if(t.Data==null||t.Data.Length==0)state="EmptyPayload";
                        else payloadHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(t.Data));
                    }
                }
                catch(Exception ex){state="Exception";error=ex.GetType().Name+": "+ex.Message;}
                var candidates=allSources[h].Select(e=>new {path=e.Archive?.Path,e.Offset,e.TextureInfo.Width,e.TextureInfo.Height,e.TextureInfo.DxgiFormat,e.TextureInfo.Slices,e.TextureInfo.ResourceKind}).ToArray();
                load[h]=new {hash=row.Hash,state,width,height,mips,error,payloadHash,selected=entry.Archive?.Path,candidates};
                textures[h]=state;
            }
            results.Add(new {m.name,m.kind,m.offset,decoded=d?.Geometries.Count>0,
                slots=rows.Select(x=>new {x.Material,x.Effect,x.Parameter,x.Role,x.Hash,x.Source,x.Size,x.Format,x.Status,
                    baseIndexed=baseIndex.ContainsKey(Convert.ToUInt64(x.Hash[2..],16))}).ToArray()});
        }
        File.WriteAllText(Path.Combine(output,"sample.json"),JsonSerializer.Serialize(new {stores,baseHashes=baseIndex.Count,
            allHashes=manager.TexturesByHash.Count,duplicateHashes=allSources.Count(x=>x.Value.Count>1),results,
            primaryLoads=load.Values},new JsonSerializerOptions {WriteIndented=true}));
        Assert.Equal(129,results.Count);
    }
}
