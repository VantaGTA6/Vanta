using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class EmbeddedTextureDescriptorTests
{
    [Fact]
    public void FindsOnlyReferencedStructurallyPlausibleDescriptors()
    {
        const ulong hash = 0x123456789ABCDEF0;
        byte[] s = new byte[0x100];
        void U16(int p,ushort v)=>BinaryPrimitives.WriteUInt16LittleEndian(s.AsSpan(p),v);
        void U64(int p,ulong v)=>BinaryPrimitives.WriteUInt64LittleEndian(s.AsSpan(p),v);
        U16(0x0e,8); U64(0x18,0x60000010); U64(0x30,0x50000080);
        U16(0x38,64); U16(0x3a,64); U16(0x3c,1); s[0x3f]=78; s[0x42]=1;
        U64(0x88,hash);
        var wanted = new HashSet<ulong>{hash};
        var found = EmbeddedTextureDescriptors.FindReferenced(s,4096,wanted);
        Assert.Equal(64,found[hash].Width);
        Assert.Equal(78u,found[hash].DxgiFormat);
        Assert.Empty(EmbeddedTextureDescriptors.FindReferenced(s,16,wanted));
        Assert.Empty(EmbeddedTextureDescriptors.FindReferenced(s,4096,new HashSet<ulong>{1}));
        var d = new Gta6DecodedDrawable();
        d.ShaderSamplers[0] = new Dictionary<int,ulong>{{0,hash}};
        var row = Assert.Single(DrawableMaterialInspection.Describe(d,new Dictionary<ulong,Rpf9FileEntry>(),embeddedDescriptors:found));
        Assert.Equal("Embedded descriptor (pixels not decoded)",row.Status);
        Assert.Null(row.LoadTexture);
        s[0x42]=0;
        Assert.Empty(EmbeddedTextureDescriptors.FindReferenced(s,4096,wanted));
    }

    [SkippableFact]
    public void Sample_InspectPreviouslyMissingEmbeddedDescriptors()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("VANTA_MATERIAL_AUDIT") == "1", "Opt-in audit.");
        TestEnv.RequireGame();
        var repo = System.IO.Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        var output = System.IO.Path.Combine(repo,"export","diagnostics","material-audit-2026-12-03");
        var samplePath = System.IO.Path.Combine(output,"sample.json");
        Skip.IfNot(System.IO.File.Exists(samplePath), "Run SampleNamedPropsAudit first.");
        using var sample = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(samplePath));
        using var index = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(System.IO.Path.Combine(repo,"tools","SixNG","work","index","levels.json")));
        var entries = index.RootElement.GetProperty("entries").EnumerateArray()
            .Where(x=>x.TryGetProperty("name",out var n)&&n.ValueKind==System.Text.Json.JsonValueKind.String)
            .ToLookup(x=>x.GetProperty("name").GetString());
        var archive = TestEnv.OpenArchive("levels.rpf");
        int checkedModels=0, checkedRefs=0;
        var hits = new List<object>();
        foreach(var model in sample.RootElement.GetProperty("results").EnumerateArray())
        {
            if (!model.TryGetProperty("slots",out var slots)) continue;
            var missing = slots.EnumerateArray().Where(x=>x.GetProperty("Status").GetString()=="Not indexed / not decoded")
                .Select(x=>Convert.ToUInt64(x.GetProperty("Hash").GetString()[2..],16)).ToArray();
            if (missing.Length==0) continue;
            var name=model.GetProperty("name").GetString();
            var kind=model.GetProperty("kind").GetString();
            var candidates=entries[name].Where(x=>x.TryGetProperty("rtype",out var t)&&t.GetString()==kind).ToArray();
            if(candidates.Length!=1) continue;
            var (s,g)=archive.LoadResourceSegments(candidates[0].GetProperty("off").GetInt64());
            if(s.Length==0||g.Length==0) continue;
            checkedModels++; checkedRefs+=missing.Length;
            foreach(var d in EmbeddedTextureDescriptors.FindReferenced(s,g.Length,missing.ToHashSet()).Values)
                hits.Add(new {name,kind,descriptor=d});
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(output,"embedded-missing-coverage.json"),
            System.Text.Json.JsonSerializer.Serialize(new {checkedModels,checkedRefs,hits},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        System.Console.WriteLine($"Embedded: checked models {checkedModels}, references {checkedRefs}, candidates {hits.Count}");
        Assert.True(checkedModels>0);
    }

    [SkippableFact]
    public void Bowling_PaletteDescriptorIsPresent()
    {
        TestEnv.RequireGame();
        var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x104a6d6010L);
        var wanted=new HashSet<ulong>{0xB9F80AF0614A9AC6,0x3F5F4D96F56969B1};
        var found=EmbeddedTextureDescriptors.FindReferenced(s,g.Length,wanted);
        Assert.Equal(133,found[0x3F5F4D96F56969B1].Width);
        Assert.DoesNotContain(0xB9F80AF0614A9AC6UL,found.Keys);
    }
}
