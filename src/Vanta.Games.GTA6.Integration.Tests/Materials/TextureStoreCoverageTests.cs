using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TextureStoreCoverageTests
{
    [SkippableFact]
    public void AllInstalledStores_CompareMissingHashes()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("VANTA_MATERIAL_AUDIT") == "1", "Opt-in local audit.");
        TestEnv.RequireGame();
        var repo = Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        var output = Path.Combine(repo,"export","diagnostics","material-audit-2026-12-03");
        var samplePath = Path.Combine(output,"sample.json");
        Skip.IfNot(File.Exists(samplePath), "Run SampleNamedPropsAudit first.");
        using var sample = JsonDocument.Parse(File.ReadAllBytes(samplePath));
        var missing = sample.RootElement.GetProperty("results").EnumerateArray()
            .Where(x => x.TryGetProperty("slots",out _))
            .SelectMany(x => x.GetProperty("slots").EnumerateArray())
            .Where(x => x.GetProperty("Status").GetString() == "Not indexed / not decoded")
            .Select(x => Convert.ToUInt64(x.GetProperty("Hash").GetString()[2..],16)).ToList();
        missing.Add(0xB9F80AF0614A9AC6UL);
        var wanted = missing.ToHashSet();
        var baseHashes = new HashSet<ulong>();
        var allHashes = new HashSet<ulong>();
        var matches = new Dictionary<ulong,List<string>>();
        var stores = new List<object>();
        var baseRoot = Path.Combine(TestEnv.GameDir,"data","ttdb") + Path.DirectorySeparatorChar;
        foreach (var file in Directory.EnumerateFiles(TestEnv.GameDir,"*.ttpf",SearchOption.AllDirectories).OrderBy(x=>x))
        {
            var path = Path.GetRelativePath(TestEnv.GameDir,file);
            bool isBase = file.StartsWith(baseRoot,StringComparison.OrdinalIgnoreCase);
            try
            {
                var archive = TestEnv.OpenArchive(path);
                var hashes = archive.AllEntries.OfType<Rpf9FileEntry>()
                    .Where(e=>e.TextureInfo is { Hash64: not 0 }).Select(e=>e.TextureInfo.Hash64).Distinct().ToArray();
                allHashes.UnionWith(hashes);
                if(isBase) baseHashes.UnionWith(hashes);
                foreach(var h in hashes.Where(wanted.Contains))
                {
                    if(!matches.TryGetValue(h,out var found)) matches[h]=found=new();
                    found.Add(path);
                }
                stores.Add(new {path,isBase,hashes=hashes.Length});
            }
            catch(Exception ex) { stores.Add(new {path,isBase,error=ex.Message}); }
        }
        var recovered = wanted.Where(h=>!baseHashes.Contains(h) && allHashes.Contains(h)).Order().ToArray();
        var report = new {
            stores, baseHashes=baseHashes.Count, allHashes=allHashes.Count,
            uniqueMissing=wanted.Count, references=missing.Count,
            recovered=recovered.Select(h=>new {hash=$"0x{h:X16}",paths=matches[h]}),
            recoveredReferences=missing.Count(recovered.Contains),
            stillMissing=wanted.Count(h=>!allHashes.Contains(h)),
            bowling=matches.GetValueOrDefault(0xB9F80AF0614A9AC6UL)
        };
        File.WriteAllText(Path.Combine(output,"all-store-coverage.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        System.Console.WriteLine($"Stores {stores.Count}; base hashes {baseHashes.Count}; all hashes {allHashes.Count}; unique missing {wanted.Count}; recovered {recovered.Length}; recovered refs {report.recoveredReferences}; still missing {report.stillMissing}; bowling found {report.bowling!=null}");
        Assert.NotEmpty(allHashes);
    }
}
