using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class MaterialInspectionTests
{
    [SkippableFact]
    public void BowlingInspector_DistinguishesEmbeddedAndMissing()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (s, g) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x104a6d6010L);
        var d = Gta6DrawableDecoder.DecodeDrawable(s, g, "prop_am_bowling_ball_01a");
        var rows = DrawableMaterialInspection.Describe(d, new Dictionary<ulong, Rpf9FileEntry>());
        var diffuse = Assert.Single(rows.Where(r => r.Parameter == "diffusetex"));
        Assert.Equal("0xB9F80AF0614A9AC6", diffuse.Hash);
        Assert.Equal("Not indexed / not decoded", diffuse.Status);
        Assert.Null(diffuse.LoadTexture);
        var secondary = Assert.Single(rows, r => r.Parameter == "diffusetex2");
        Assert.Equal("0x5A9724764444D0D1", secondary.Hash);
        Assert.Equal("SecondaryAlbedo", secondary.Role);
        var tint = Assert.Single(rows.Where(r => r.Role == "TintPalette"));
        Assert.Equal("Decoded embedded", tint.Status);
        Assert.Equal("133 x 1", tint.Size);
        Assert.Equal(new byte[] {41,41,41,255}, tint.LoadTexture().Data.Take(4));
    }

    [SkippableFact]
    public void SampleNamedPropsAudit()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("VANTA_MATERIAL_AUDIT") == "1", "Opt-in local audit.");
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var repo = Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo, "tools", "SixNG", "work", "index", "levels.json")));
        var all = doc.RootElement.GetProperty("entries").EnumerateArray()
            .Where(e => e.TryGetProperty("name",out var n) && n.ValueKind == JsonValueKind.String &&
                n.GetString().StartsWith("prop_am_", StringComparison.OrdinalIgnoreCase) &&
                e.TryGetProperty("rtype",out var t) && t.ValueKind == JsonValueKind.String &&
                (t.GetString() == "dr" || t.GetString() == "ft"))
            .ToArray();
        var stores = Directory.EnumerateFiles(Path.Combine(TestEnv.GameDir, "data", "ttdb"), "*.ttpf", SearchOption.AllDirectories).ToArray();
        var index = new Dictionary<ulong, Rpf9FileEntry>();
        foreach (var store in stores)
            foreach (var e in TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,store)).AllEntries.OfType<Rpf9FileEntry>())
                if (e.TextureInfo is { Hash64: not 0 } info) index[info.Hash64] = e;
        var archive = TestEnv.OpenArchive("levels.rpf");
        var results = new List<object>();
        foreach (var kind in new[] {"dr","ft"})
        {
            var candidates = all.Where(e => e.GetProperty("rtype").GetString() == kind)
                .Where(e => e.GetProperty("usize").GetInt64() <= 4_000_000 &&
                    !e.GetProperty("name").GetString().Contains("batch", StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.GetProperty("name").GetString(), StringComparer.Ordinal).ToArray();
            int n = Math.Min(64,candidates.Length);
            for (int i = 0; i < n; i++)
            {
                var e = candidates[n == 1 ? 0 : i*(candidates.Length-1)/(n-1)];
                string name = e.GetProperty("name").GetString();
                try
                {
                    var (s,g) = archive.LoadResourceSegments(e.GetProperty("off").GetInt64());
                    var d = Gta6DrawableDecoder.DecodeDrawable(s,g,name);
                    var rows = DrawableMaterialInspection.Describe(d,index);
                    results.Add(new { name, kind, decoded = d?.Geometries.Count > 0,
                        slots = rows.Select(r => new { r.Material,r.Effect,r.Parameter,r.Role,r.Hash,r.Source,r.Size,r.Format,r.Status }).ToArray() });
                }
                catch (Exception ex) { results.Add(new { name, kind, decoded = false, error = ex.GetType().Name }); }
            }
        }
        var output = Path.Combine(repo,"export","diagnostics","material-audit-2026-12-03");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"sample.json"),JsonSerializer.Serialize(new {
            namedDrawables = all.Count(e => e.GetProperty("rtype").GetString()=="dr"),
            namedFragments = all.Count(e => e.GetProperty("rtype").GetString()=="ft"),
            stores=stores.Length, indexedHashes=index.Count, results
        },new JsonSerializerOptions {WriteIndented=true}));
        Assert.NotEmpty(results);
    }
}
