#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Ai;
using Vanta.Games.GTA6.Integration.Toc;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ai;

/// <summary>
/// Feature 08 (navmesh). Nao ha testes independentes de navmesh e o formato tem campos desconhecidos:
/// comparar com a referencia prova a decodificacao, nao o formato. Por isso ha dois tipos de teste:
/// (1) referencia gerada pelo binario Rust: Data\navmesh_ref.jsonl, ver Data\README.md (linha de comando);
/// (2) invariantes que nao dependem da referencia (indices &lt; vertices, vertices dentro da caixa do tile).
/// </summary>
[Collection("Ai")] // AiIntegration guarda estado estatico: nao roda em paralelo
public class NavMeshTests
{
    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);

    sealed record Ref(string Id, long Off, float[][] Bbox, uint AreaId, int Vertices, int Polygons, int RoadPolygons, JsonElement ByFlags);

    static Ref[] Refs() => File.ReadLines(Path.Combine(DataDir(), "navmesh_ref.jsonl")).Where(l => l.Length > 0).Select(l =>
    {
        var e = JsonDocument.Parse(l).RootElement;
        var id = e.GetProperty("id").GetString()!;
        float[][] bb = e.GetProperty("bbox").EnumerateArray().Select(a => a.EnumerateArray().Select(x => x.GetSingle()).ToArray()).ToArray();
        return new Ref(id, Convert.ToInt64(id[(id.IndexOf('@') + 1)..], 16), bb, e.GetProperty("area_id").GetUInt32(),
            e.GetProperty("vertices").GetInt32(), e.GetProperty("polygons").GetInt32(), e.GetProperty("road_polygons").GetInt32(), e.GetProperty("by_flags").Clone());
    }).ToArray();

    static NavMeshTile Open(Ref r)
    {
        TestEnv.RequireGame();
        new AiIntegration { GameDir = TestEnv.GameDir }.Register(null!);
        Skip.If(AiIntegration.NavMeshesArchive is null, "navmeshes.rpf ausente");
        var t = AiIntegration.LoadTile(r.Off);
        Assert.NotNull(t);
        return t!;
    }

    [SkippableFact]
    public void Reference_HasTheExpectedShape()
    {
        var refs = Refs();
        Assert.Equal(29, refs.Length);
        Assert.All(refs, r => Assert.True(r.Polygons > 0 && r.Vertices > 0));
        Assert.Contains(refs, r => r.RoadPolygons > 0);
    }

    [SkippableFact]
    public void Tiles_MatchSixngReference()
    {
        foreach (var r in Refs())
        {
            var t = Open(r);
            Assert.Equal(r.AreaId, t.AreaId);
            Assert.Equal(r.Vertices, t.Vertices.Length);
            Assert.Equal(r.Polygons, t.Polys.Count);
            Assert.Equal(r.RoadPolygons, t.RoadPolygons);
            Assert.Equal(r.Bbox[0][0], t.Min.X, 1e-3f); Assert.Equal(r.Bbox[0][1], t.Min.Y, 1e-3f); Assert.Equal(r.Bbox[0][2], t.Min.Z, 1e-3f);
            Assert.Equal(r.Bbox[1][0], t.Max.X, 1e-3f); Assert.Equal(r.Bbox[1][1], t.Max.Y, 1e-3f); Assert.Equal(r.Bbox[1][2], t.Max.Z, 1e-3f);
            var counts = t.FlagCounts();
            var want = r.ByFlags.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
            Assert.Equal(want.OrderBy(k => k.Key, StringComparer.Ordinal), counts.OrderBy(k => k.Key, StringComparer.Ordinal));
        }
    }

    /// <summary>Invariantes sem a referencia: indices dentro dos vertices, 3..15 indices por poligono, vertices dentro do bbox (+ folga de 1 mm de quantizacao).</summary>
    [SkippableFact]
    public void Tiles_SatisfyInvariants()
    {
        foreach (var r in Refs())
        {
            var t = Open(r);
            Assert.All(t.Polys, p =>
            {
                Assert.InRange(p.Indices.Length, 3, 15);
                Assert.All(p.Indices, i => Assert.InRange(i, 0, t.Vertices.Length - 1));
            });
            // O bbox em +0xA0 e a origem da quantizacao; a caixa vai de min a min + tamanho em +0x60 (128 x 128 x altura).
            Assert.All(t.Vertices, v =>
            {
                Assert.InRange(v.X, t.Min.X - 1e-3f, t.Min.X + 128.001f);
                Assert.InRange(v.Y, t.Min.Y - 1e-3f, t.Min.Y + 128.001f);
                Assert.InRange(v.Z, t.Min.Z - 1e-3f, t.Max.Z + 1e-3f);
            });
            Assert.Equal(128f, t.Max.X - t.Min.X, 1e-2f);
            Assert.Equal(128f, t.Max.Y - t.Min.Y, 1e-2f);
        }
    }

    /// <summary>O TOC de navmeshes.rpf (dump da referencia) tem uma entrada de recurso em offset+0x10 de cada tile da referencia.</summary>
    [SkippableFact]
    public void Tiles_AreListedByTheToc()
    {
        TestEnv.RequireDumps();
        var path = Path.Combine(TestEnv.DumpsDir, "toc_navmeshes.json");
        Skip.IfNot(File.Exists(path), "toc_navmeshes.json ausente");
        var offs = AiIntegration.ResourceOffsets(JsonTocProvider.Load(path)).ToHashSet();
        foreach (var r in Refs()) Assert.Contains(r.Off, offs);
    }

    [Fact]
    public void NotANavMesh_ReturnsNull()
    {
        Assert.Null(NavMeshTile.Decode(new Vanta.Games.GTA6.Integration.Ped.PedResource { Sys = new byte[0x200] }));
        Assert.False(NavMeshTile.IsNavMesh(new Vanta.Games.GTA6.Integration.Ped.PedResource { Sys = new byte[16] }));
    }
}
