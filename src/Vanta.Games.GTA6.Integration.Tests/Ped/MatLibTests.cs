using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class MatLibTests
{
    static string Work => Path.Combine(TestEnv.DumpsDir, "..", "..", "tools", "SixNG", "work", "index");

    // ---- sem jogo (vetores fixos) ----

    [Fact]
    public void Rgba_IsLittleEndianAbgr()
    {
        Assert.Equal(new byte[] { 0x26, 0x4a, 0x68, 0xff }, MatLib.Rgba(0xff684a26));
    }

    [Fact]
    public void Stops_AreDarkColourAndADesaturatedLight()
    {
        var s = MatLib.Stops(new byte[] { 255, 255, 255 });
        Assert.Equal(new[] { 0.1f, 0.1f, 0.1f }, s[0]);
        Assert.Equal(new[] { 1f, 1f, 1f }, s[1]);
        Assert.True(s[2].All(c => MathF.Abs(c - 1f) < 1e-6f));
        var black = MatLib.Stops(new byte[] { 0, 0, 0 });
        Assert.Equal(new[] { 0.45f, 0.45f, 0.45f }, black[2]);
    }

    [Fact]
    public void PartTypeName_ResolvesWeaponPartHashes()
    {
        Assert.Equal("barrel", MatLib.PartTypeName(NameHash.Joaat("barrel").ToString("x8")));
        Assert.Null(MatLib.PartTypeName("00000001"));
    }

    // ---- contra o jogo e a referencia: material_presets.json (gerado pela exportacao de referencia) ----

    static MatLib? _lib;
    internal static MatLib Lib()
    {
        TestEnv.RequireGame();
        new NamesIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null!);
        var idx = Path.Combine(Work, "data.json");
        Skip.IfNot(File.Exists(idx) && File.Exists(Path.Combine(Work, "material_presets.json")), "Indices importados (data.json, material_presets.json) ausentes");
        return _lib ??= MatLib.LoadFromData(Path.Combine(TestEnv.GameDir, "data.rpf"), idx);
    }

    [SkippableFact]
    public void Library_LoadsThePresetsTheReferenceIndexListed()
    {
        var lib = Lib();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Work, "material_presets.json")));
        var presets = doc.RootElement.GetProperty("presets");
        int n = presets.EnumerateObject().Count();
        Assert.True(lib.Presets.Count >= n, $"presets {lib.Presets.Count} x indice {n}");
        Assert.True(lib.Base.Count > 5000);
        // bibliotecas lidas: roupas (7.994 base / 13.071 presets) + armas (556 / 2.635), segundo a propria referencia
        Assert.Equal(n, lib.Presets.Count);
    }

    [SkippableFact]
    public void Colours_Surfaces_AndTiles_MatchReferenceForEveryPreset()
    {
        var lib = Lib();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Work, "material_presets.json")));
        var root = doc.RootElement;
        int colours = 0, surfaces = 0, tiles = 0;
        foreach (var kv in root.GetProperty("presets").EnumerateObject())
        {
            uint preset = Convert.ToUInt32(kv.Name, 16);
            var subs = kv.Value.EnumerateArray().ToList();
            for (int s = 0; s < subs.Count; s++)
                for (byte i = 0; i < 4; i++)
                {
                    var want = subs[s][i].GetString() ?? "";
                    var c = lib.Colour(preset, s, i);
                    var got = c is null ? "" : string.Concat(c.Select(b => b.ToString("x2")));
                    Assert.True(want == got, $"preset {kv.Name} sub {s} cor {i}: {want} x {got}");
                    colours++;
                }
        }
        foreach (var kv in root.GetProperty("surfaces").EnumerateObject())
        {
            uint preset = Convert.ToUInt32(kv.Name, 16);
            var subs = kv.Value.EnumerateArray().ToList();
            for (int s = 0; s < subs.Count; s++)
            {
                var got = lib.Surface(preset, s) ?? new[] { 0f, 0.5f };
                Assert.True(MathF.Abs(subs[s][0].GetSingle() - got[0]) < 1e-6f && MathF.Abs(subs[s][1].GetSingle() - got[1]) < 1e-6f, $"surface {kv.Name}/{s}");
                surfaces++;
            }
        }
        foreach (var kv in root.GetProperty("tiles").EnumerateObject())
        {
            uint preset = Convert.ToUInt32(kv.Name, 16);
            var subs = kv.Value.EnumerateArray().ToList();
            for (int s = 0; s < subs.Count; s++)
            {
                var got = lib.Tile(preset, s);
                if (subs[s].ValueKind == JsonValueKind.Null) { Assert.Null(got); continue; }
                Assert.True(got is not null, $"tile {kv.Name}/{s}: indice {subs[s].GetRawText()} presets={lib.Presets.ContainsKey(preset)} tiles={lib.Tiles.Count} base={lib.Base.Count}");
                Assert.Equal(subs[s].GetProperty("tile").GetString(), got!.Tile);
                Assert.Equal(subs[s].GetProperty("material_map").GetString(), got.MaterialMap);
                Assert.Equal(subs[s].GetProperty("normal_map").GetString(), got.NormalMap);
                tiles++;
            }
        }
        Assert.Equal(502560, colours);
        Assert.Equal(125640, surfaces);
        Assert.Equal(125640, tiles);
    }

    [SkippableFact]
    public void Lucia_PresetColours_MatchReferencePedLook()
    {
        var lib = Lib();
        using var look = PedRef.Json("ped_look.json");
        int parts = 0;
        foreach (var o in look.RootElement.GetProperty("look").GetProperty("outfits").EnumerateArray())
            foreach (var p in o.GetProperty("parts").EnumerateArray())
            {
                if (!p.TryGetProperty("preset", out var ps)) continue;
                uint preset = Convert.ToUInt32(ps.GetString(), 16);
                var want = p.GetProperty("preset_colours").EnumerateArray().Select(a => a.EnumerateArray().Select(x => x.GetInt32()).ToArray()).ToList();
                for (int s = 0; s < want.Count; s++)
                {
                    var c = lib.Colour(preset, s, 0)!;
                    Assert.NotNull(c);
                    Assert.True(want[s][0] == c[0] && want[s][1] == c[1] && want[s][2] == c[2], $"preset {ps.GetString()} sub {s}");
                }
                parts++;
            }
        Assert.True(parts > 500, $"pecas com preset: {parts}");
    }
}




