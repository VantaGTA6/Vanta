#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Ai;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ai;

/// <summary>
/// Feature 08 (paths). Referencia: Data\paths_ref.json, resumo do graph.json de uma exportacao de referencia (ver Data\README.md).
/// Invariantes sem a referencia: 63.808 nos, 145.518 ligacoes, todo link.to aponta a um no existente.
/// O grafo inteiro e lido uma vez por processo (3 recursos de levels.rpf; sem varrer o archive).
/// </summary>
[Collection("Ai")] // AiIntegration guarda estado estatico: nao roda em paralelo
public class PathsTests
{
    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);
    static JsonElement Ref() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir(), "paths_ref.json"))).RootElement;
    static long Off(JsonElement r, string k) { var s = r.GetProperty(k).GetString()!; return Convert.ToInt64(s[(s.IndexOf('@') + 1)..], 16); }

    static readonly Lazy<PathGraphData?> Graph = new(() =>
    {
        var r = Ref();
        new AiIntegration { GameDir = TestEnv.GameDir }.Register(null!);
        return AiIntegration.LoadPaths(Off(r, "node_file"), Off(r, "link_file"), Off(r, "junction_file"));
    });

    static PathGraphData Open()
    {
        TestEnv.RequireGame();
        var g = Graph.Value;
        Skip.If(g is null, "levels.rpf ausente");
        return g!;
    }

    static void Near(double want, double got, double tol = 1e-3) => Assert.True(Math.Abs(want - got) <= tol, $"esperado {want}, obtido {got}");

    [SkippableFact]
    public void Counts_MatchReferenceAndPaperSpec()
    {
        var r = Ref(); var g = Open();
        Assert.Equal(63808, g.Nodes.Count);                                  // no total
        Assert.Equal(145518, g.Links.Count + g.UnresolvedLinks);             // ligacoes
        Assert.Equal(r.GetProperty("links").GetInt32(), g.Links.Count);
        Assert.Equal(0, g.UnresolvedLinks);
        Assert.Equal(r.GetProperty("junctions").GetInt32(), g.Junctions.Count);
    }

    [SkippableFact]
    public void Invariants_LinksPointToExistingNodes()
    {
        var g = Open();
        Assert.All(g.Links, l =>
        {
            Assert.InRange(l.From, 0, g.Nodes.Count - 1);
            Assert.InRange(l.To, 0, g.Nodes.Count - 1);
        });
        Assert.Equal(g.Nodes.Count, g.Nodes.Select(n => n.Address).Distinct().Count());   // o endereco {area, indice} e a chave das ligacoes
        Assert.All(g.Nodes, n => Assert.True(float.IsFinite(n.Speed) && n.Speed is >= 0f and <= 100f));
        Assert.All(g.Junctions, j =>
        {
            Assert.True(j.Node is null || j.Node < g.Nodes.Count);
            Assert.All(j.Entrances, e => Assert.True(e.Node is null || e.Node < g.Nodes.Count));
        });
    }

    [SkippableFact]
    public void Aggregates_MatchReference()
    {
        var r = Ref(); var g = Open();
        Assert.Equal(r.GetProperty("sum_length").GetInt64(), g.Links.Sum(l => (long)l.Length));
        Assert.Equal(r.GetProperty("sum_lanes_to").GetInt64(), g.Links.Sum(l => (long)l.LanesTo));
        Assert.Equal(r.GetProperty("nodes_with_street").GetInt32(), g.Nodes.Count(n => n.Street != 0));
        Assert.Equal(r.GetProperty("boat_nodes").GetInt32(), g.Nodes.Count(n => n.FlagNames.Contains("WaterNode")));
        foreach (var kv in r.GetProperty("road_class").EnumerateObject())
            Assert.Equal(kv.Value.GetInt32(), g.Nodes.Count(n => n.RoadClass == int.Parse(kv.Name)));
        Assert.Equal(r.GetProperty("signalised").GetInt32(), g.Junctions.Count(j => j.Phases.Count > 0));
        Assert.Equal(r.GetProperty("entrances").GetInt32(), g.Junctions.Sum(j => j.Entrances.Count));
        Assert.Equal(r.GetProperty("turn_paths").GetInt32(), g.Junctions.Sum(j => j.Entrances.Sum(e => e.Paths.Count)));
        Assert.Equal(r.GetProperty("phases").GetInt32(), g.Junctions.Sum(j => j.Phases.Count));
        Assert.Equal(r.GetProperty("lights").GetInt32(), g.Junctions.Sum(j => j.Phases.Sum(p => p.Lights.Count)));
    }

    [SkippableFact]
    public void SampledNodesAndLinks_MatchReference()
    {
        var r = Ref(); var g = Open();
        foreach (var e in r.GetProperty("node_sample").EnumerateArray())
        {
            var n = g.Nodes[e.GetProperty("i").GetInt32()];
            var p = e.GetProperty("p").EnumerateArray().Select(x => x.GetDouble()).ToArray();
            Near(p[0], n.Position.X); Near(p[1], n.Position.Y); Near(p[2], n.Position.Z);
            var a = e.GetProperty("address").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Assert.Equal((a[0], a[1]), ((int)n.Address.Area, (int)n.Address.Index));
            var k = e.GetProperty("key").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Assert.Equal((k[0], k[1]), ((int)n.Key.Area, (int)n.Key.Index));
            Near(e.GetProperty("speed").GetDouble(), n.Speed, 1e-4);
            Assert.Equal(e.GetProperty("street").GetString(), n.Street.ToString("x8"));
            Assert.Equal(e.GetProperty("flags").GetString(), n.Flags.ToString("x16"));
            Assert.Equal(e.GetProperty("kind").GetInt32(), n.Kind);
            Assert.Equal(e.GetProperty("road_class").GetInt32(), n.RoadClass);
            Assert.Equal(e.GetProperty("num_links").GetInt32(), n.NumLinks);
            Assert.Equal(e.GetProperty("density").GetInt32(), n.Density);
        }
        foreach (var e in r.GetProperty("link_sample").EnumerateArray())
        {
            var l = g.Links[e.GetProperty("i").GetInt32()];
            Assert.Equal(e.GetProperty("from").GetInt32(), l.From);
            Assert.Equal(e.GetProperty("to").GetInt32(), l.To);
            Assert.Equal(e.GetProperty("length").GetInt32(), l.Length);
            Assert.Equal(e.GetProperty("lanes_to").GetInt32(), l.LanesTo);
            Assert.Equal(e.GetProperty("lanes_from").GetInt32(), l.LanesFrom);
            Assert.Equal(e.GetProperty("flags").GetUInt32(), l.Flags);
            Assert.Equal(e.GetProperty("raw").GetString(), Convert.ToHexString(l.Raw).ToLowerInvariant());
        }
    }

    [SkippableFact]
    public void SampledJunctions_MatchReference()
    {
        var r = Ref(); var g = Open();
        foreach (var e in r.GetProperty("junction_sample").EnumerateArray())
        {
            var j = g.Junctions[e.GetProperty("i").GetInt32()];
            Assert.Equal(e.GetProperty("node").ValueKind == JsonValueKind.Null ? (int?)null : e.GetProperty("node").GetInt32(), j.Node);
            Assert.Equal(e.GetProperty("u38").GetInt32(), j.U38);
            var ents = e.GetProperty("entrances").EnumerateArray().ToArray();
            Assert.Equal(ents.Length, j.Entrances.Count);
            for (int i = 0; i < ents.Length; i++)
            {
                var en = j.Entrances[i];
                Assert.Equal(ents[i].GetProperty("lane").GetInt32(), en.Lane);
                Assert.Equal(ents[i].GetProperty("stop").GetBoolean(), en.Stop);
                Assert.Equal(ents[i].GetProperty("yield").GetBoolean(), en.Yield);
                var ps = ents[i].GetProperty("paths").EnumerateArray().ToArray();
                Assert.Equal(ps.Length, en.Paths.Count);
                for (int k = 0; k < ps.Length; k++)
                {
                    Near(ps[k].GetProperty("length").GetDouble(), en.Paths[k].Length, 1e-4);
                    Assert.Equal(ps[k].GetProperty("lane").GetInt32(), en.Paths[k].Lane);
                    var s = ps[k].GetProperty("start").EnumerateArray().Select(x => x.GetDouble()).ToArray();
                    Near(s[0], en.Paths[k].Start.X); Near(s[1], en.Paths[k].Start.Y); Near(s[2], en.Paths[k].Start.Z);
                }
            }
            var phs = e.GetProperty("phases").EnumerateArray().ToArray();
            Assert.Equal(phs.Length, j.Phases.Count);
            for (int i = 0; i < phs.Length; i++)
            {
                Near(phs[i].GetProperty("duration").GetDouble(), j.Phases[i].Duration, 1e-4);
                var ls = phs[i].GetProperty("lights").EnumerateArray().ToArray();
                Assert.Equal(ls.Length, j.Phases[i].Lights.Count);
                for (int k = 0; k < ls.Length; k++)
                {
                    Assert.Equal(ls[k][0].GetString(), j.Phases[i].Lights[k].Hash.ToString("x16"));
                    Assert.Equal(ls[k][1].GetInt32(), j.Phases[i].Lights[k].BoxId);
                }
            }
        }
    }
}
