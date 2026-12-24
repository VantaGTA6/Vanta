#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.World;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.World;

public class GroundMeshTests
{
    static GroundIndex? _index;

    static GroundIndex Index()
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(IndexStore.IndexPath("levels.rpf")), "the game index is not built");
        return _index ??= GroundIndex.Open(TestEnv.GameDir, IndexStore.Folder)!;
    }

    /// <summary>One part, moved 100 m in x: a triangle, a box and a sphere, each of its own material.</summary>
    static PedResource Synthetic()
    {
        var b = new byte[0x800];
        void F(int o, params float[] v) { foreach (float x in v) { BitConverter.TryWriteBytes(b.AsSpan(o), x); o += 4; } }
        void P(int o, int to) => BitConverter.TryWriteBytes(b.AsSpan(o), 0x5000_0000UL + (ulong)to);
        void S(int o, params int[] v) { foreach (int x in v) { BitConverter.TryWriteBytes(b.AsSpan(o), (short)x); o += 2; } }
        b[0x10] = 6; b[0x3C] = 1; b[0x98] = 1;
        F(0x20, 110, 10, 10); F(0x30, 90, -10, -10);
        P(0x70, 0x140); P(0x140, 0x200);
        P(0x78, 0x180); F(0x180, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 100, 0, 0, 0);
        const int g = 0x200;
        b[g + 0x10] = 5; b[g + 0x3C] = 1; b[g + 0xD0] = 7; b[g + 0xD4] = 3; b[g + 0x120] = 3;
        F(g + 0x90, 0.5f, 0.5f, 0.5f);
        P(g + 0xB0, 0x400); P(g + 0x88, 0x500); P(g + 0xF0, 0x600); P(g + 0x118, 0x640);
        S(0x400, 0, 0, 0, 2, 0, 0, 0, 2, 0); // the triangle
        S(0x412, 0, 0, 0, 2, 2, 0, 2, 0, 2, 0, 2, 2); // alternate corners of a 1 m box
        S(0x504, 0, 1, 2);
        b[0x513] = 3; S(0x514, 3, 4, 5, 6);
        b[0x523] = 1; F(0x524, 2);
        S(0x600, 0x1C31); S(0x608, 0x2EA2); S(0x610, 7);
        b[0x641] = 1; b[0x642] = 2;
        return new PedResource { Sys = b };
    }

    [Fact]
    public void Collision_ReadsPartsShapesAndMaterials()
    {
        var m = GroundMesh.Collision(Synthetic())!;
        Assert.Equal(new[] { 1, 12, 8 }, new uint[] { 0x1C31, 0x2EA2, 7 }.Select(i => m.Surfaces[i].Count / 3));
        Assert.Equal(new[] { new Vector3(100, 0, 0), new Vector3(101, 0, 0), new Vector3(100, 1, 0) }, m.Surfaces[0x1C31]);
        var box = m.Surfaces[0x2EA2];
        Assert.Equal(8, box.Distinct().Count());
        Assert.All(box, p => Assert.True(p.X is 100 or 101 && p.Y is 0 or 1 && p.Z is 0 or 1));
        Assert.Equal(6.0, Area(box), 3);
        // every face looks outwards
        for (int i = 0; i < box.Count; i += 3)
            Assert.True(Vector3.Dot(GroundGlb.Normal(box[i], box[i + 1], box[i + 2]), box[i] - new Vector3(100.5f, 0.5f, 0.5f)) > 0);
        Assert.All(m.Surfaces[7], p => Assert.Equal(2, Vector3.Distance(p, new Vector3(100, 0, 0)), 3));
    }

    static double Area(IReadOnlyList<Vector3> t)
    {
        double a = 0;
        for (int i = 0; i < t.Count; i += 3) a += Vector3.Cross(t[i + 1] - t[i], t[i + 2] - t[i]).Length() / 2;
        return a;
    }

    [Fact]
    public void Cut_KeepsWhatIsInsideTheSquare()
    {
        var o = new List<Vector3>();
        GroundMesh.Cut(new(-100, -100, 0), new(300, -100, 0), new(-100, 300, 0), Vector3.Zero, 10, o);
        Assert.Equal(400, Area(o), 1);
        Assert.All(o, p => Assert.True(MathF.Abs(p.X) <= 10.001f && MathF.Abs(p.Y) <= 10.001f));
        o.Clear();
        GroundMesh.Cut(new(50, 0, 0), new(60, 0, 0), new(50, 9, 0), Vector3.Zero, 10, o);
        Assert.Empty(o);
        GroundMesh.Cut(new(0, 0, 1), new(1, 0, 1), new(0, 1, 1), Vector3.Zero, 10, o);
        Assert.Equal(3, o.Count);
    }

    [Fact]
    public void SurfaceIds_ComeFromTheMaterialNames()
    {
        Assert.Equal(0x1C31, GroundIndex.SurfaceId("ROAD_TARMAC"));
        Assert.Equal(0x2EA2, GroundIndex.SurfaceId("TERRAIN_SAND_WET"));
        Assert.Equal(new[] { "ROAD_TARMAC", "DEFORM_CLAY" }, GroundIndex.MaterialNames(
            "<Item>\n<name>ROAD_TARMAC</name>\n<friction value=\"1\"/></Item><PhysicsMaterials>\n<Item>DEFORM_CLAY</Item>\n</PhysicsMaterials>"));
        Assert.Empty(GroundIndex.MaterialNames("<name>ROAD_TARMAC</name>"));
    }

    [SkippableFact]
    public void Game_MapIsCoveredAndNamed()
    {
        var ix = Index();
        var at = new Vector3(1390, -1210, 0);
        var here = ix.Items.Select(i => i.Item).Where(i => i.OnMap && at.X >= i.Min.X && at.X <= i.Max.X && at.Y >= i.Min.Y && at.Y <= i.Max.Y && i.Max.X - i.Min.X < 500).ToList();
        Assert.Contains(here, i => i.Kind == GroundKind.Navigation);
        Assert.Contains(here, i => i.Kind == GroundKind.Collision);
        int named = 0, all = 0;
        foreach (var item in here)
        {
            var m = ix.Read(item)!;
            Assert.True(m.Triangles > 0, item.Location);
            foreach (var (id, corners) in m.Surfaces)
            {
                // a little slack: positions are stored in steps
                Assert.All(corners, p => Assert.True(Vector3.Distance(p, Vector3.Clamp(p, item.Min, item.Max)) < 0.6f, $"{item.Location} {p}"));
                if (item.Kind != GroundKind.Collision) continue;
                all += corners.Count;
                if (ix.SurfaceNames.ContainsKey(id)) named += corners.Count;
            }
        }
        Assert.True(named > 0.9 * all, $"{named} of {all}");
    }

    [Fact]
    public void Glb_HoldsOneMaterialPerSurface()
    {
        string path = Path.Combine(Path.GetTempPath(), $"vanta-ground-{Guid.NewGuid():N}.glb");
        try
        {
            GroundGlb.Write(path, "ground", GroundMesh.Collision(Synthetic())!.Surfaces.Select(s => ($"s{s.Key:x}", 0xFF8000u, (IReadOnlyList<Vector3>)s.Value)));
            using var r = new BinaryReader(File.OpenRead(path));
            r.BaseStream.Position = 12;
            using var doc = System.Text.Json.JsonDocument.Parse(r.ReadBytes(r.ReadInt32() + 4)[4..]);
            Assert.Equal(3, doc.RootElement.GetProperty("materials").GetArrayLength());
            Assert.Equal(3, doc.RootElement.GetProperty("meshes")[0].GetProperty("primitives").GetArrayLength());
        }
        finally { File.Delete(path); }
    }
}
