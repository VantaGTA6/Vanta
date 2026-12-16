using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Export;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Export;

/// <summary>
/// Etapas 1 e 2 do export para Blender, comparadas com o SixNG no mesmo arquivo do jogo.
/// Referências: VANTA_BLENDER_REF (or the same key in TestEnv.local.json), geradas com
///   sixng extract levels.rpf --id levels.rpf@fe720c010 -o &lt;ref&gt;\ft      (porta com esqueleto)
///   sixng extract levels.rpf --id levels.rpf@220e64010 -o &lt;ref&gt;\trailer (objeto estático)
/// </summary>
[Trait("Category", "BlenderExport")]
public class BlenderExportTests
{
    readonly ITestOutputHelper _out;
    public BlenderExportTests(ITestOutputHelper o) => _out = o;

    const long DoorOffset = 0xFE720C010;
    const string DoorName = "prop_am_door_sliding_modshop_01a_l";
    const long TrailerOffset = 0x220E64010;

    static string RefDir => TestEnv.Setting("VANTA_BLENDER_REF");
    static string DoorRef => Path.Combine(RefDir, "ft", "models", "levels", "prop_am_door_sliding_modshop_01a_l_fe720c010");
    static string TrailerRef => Path.Combine(RefDir, "trailer", "models", "levels", "dn_27_prefab_am_food_trailer_02a_cln_220e64010");

    static string OutDir(string tag)
    {
        // C: is tight; write next to the references
        var d = Path.Combine(RefDir, "_vanta_out", tag);
        if (Directory.Exists(d)) Directory.Delete(d, true);
        Directory.CreateDirectory(d);
        return d;
    }

    static void RequireRef(string dir) =>
        Xunit.Skip.IfNot(File.Exists(Path.Combine(dir, "model.glb")), $"Referência SixNG ausente: {dir} (ver o comentário da classe).");

    static void EnsureMaterialsDb()
    {
        TestEnv.RequireDumps();
        if (NamesIntegration.Dictionary == null) new NamesIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        if (MaterialsIntegration.Db == null) new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        Xunit.Skip.If(MaterialsIntegration.Db == null, "shader_effects.json ausente nos dumps");
    }

    static Dictionary<ulong, Rpf9FileEntry> _props;
    /// <summary>Texture index of the prop stores (where the door's textures live), as Rpf9FileManager.TexturesByHash.</summary>
    static Dictionary<ulong, Rpf9FileEntry> PropTextures()
    {
        if (_props != null) return _props;
        var root = Path.Combine(TestEnv.GameDir, "data", "ttdb");
        var map = new Dictionary<ulong, Rpf9FileEntry>();
        foreach (var f in Directory.EnumerateFiles(root, "ttdb_props_*.ttpf", SearchOption.AllDirectories))
        {
            var arc = TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir, f));
            foreach (var e in arc.AllEntries.OfType<Rpf9FileEntry>())
                if (e.TextureInfo != null && e.TextureInfo.Hash64 != 0)
                    map[e.TextureInfo.Hash64] = e;
        }
        return _props = map;
    }

    static byte[] Png(Dictionary<ulong, Rpf9FileEntry> index, ulong hash)
    {
        if (!index.TryGetValue(hash, out var e)) return null;
        var dds = e.Archive.ExtractFile(e);
        if (dds == null || dds.Length < 148) return null;
        var tex = DDSIO.GetTexture(dds);
        return tex == null ? null : Gta6Png.FromTexture(tex);
    }

    static Gta6BlenderExport.Result ExportDoor(string outDir, bool textures)
    {
        var arc = TestEnv.OpenArchive("levels.rpf");
        var idx = textures ? PropTextures() : null;
        return Gta6BlenderExport.ExportDrawable(arc, DoorOffset, DoorName, outDir,
            textures ? h => Png(idx, h) : null, idx);
    }

    [SkippableFact]
    public void Door_SkinMatchesSixng()
    {
        RequireRef(DoorRef);
        var r = ExportDoor(OutDir("door_skin"), textures: false);
        foreach (var w in r.Warnings) _out.WriteLine("warning: " + w);
        var ours = new GlbFile(r.Files[0]);
        var refg = new GlbFile(Path.Combine(DoorRef, "model.glb"));

        // joints: same bones, same order
        var oj = ours.Json.GetProperty("skins")[0].GetProperty("joints").EnumerateArray().Select(j => j.GetInt32()).ToArray();
        var rj = refg.Json.GetProperty("skins")[0].GetProperty("joints").EnumerateArray().Select(j => j.GetInt32()).ToArray();
        string Name(GlbFile g, int node) => g.Json.GetProperty("nodes")[node].GetProperty("name").GetString();
        var oNames = oj.Select(j => Name(ours, j)).ToArray();
        var rNames = rj.Select(j => Name(refg, j)).ToArray();
        _out.WriteLine("joints: " + string.Join(", ", oNames));
        Assert.Equal(rNames, oNames);

        // inverse bind matrices and joint local matrices
        var oIbm = ours.Read(ours.Json.GetProperty("skins")[0].GetProperty("inverseBindMatrices").GetInt32());
        var rIbm = refg.Read(refg.Json.GetProperty("skins")[0].GetProperty("inverseBindMatrices").GetInt32());
        Assert.Equal(rIbm.Length, oIbm.Length);
        float ibmDiff = oIbm.Zip(rIbm, (a, b) => MathF.Abs(a - b)).Max();
        float matDiff = 0;
        for (int i = 0; i < oj.Length; i++)
        {
            var om = ours.Json.GetProperty("nodes")[oj[i]].GetProperty("matrix").EnumerateArray().Select(x => x.GetSingle()).ToArray();
            var rm = refg.Json.GetProperty("nodes")[rj[i]].GetProperty("matrix").EnumerateArray().Select(x => x.GetSingle()).ToArray();
            matDiff = MathF.Max(matDiff, om.Zip(rm, (a, b) => MathF.Abs(a - b)).Max());
        }
        _out.WriteLine($"max |IBM diff| = {ibmDiff:E2}, max |joint matrix diff| = {matDiff:E2}");
        Assert.True(ibmDiff < 1e-4f, $"IBM diff {ibmDiff}");
        Assert.True(matDiff < 1e-4f, $"joint matrix diff {matDiff}");

        // vertices: same count; every vertex's dominant joint (by name) matches SixNG at the same position
        var refDom = DominantJointByPosition(refg, rNames);
        int total = 0, matched = 0, missing = 0;
        foreach (var (name, attrs, _) in ours.Primitives())
        {
            Assert.True(attrs.TryGetProperty("JOINTS_0", out _), $"{name}: sem JOINTS_0");
            var pos = ours.Read(attrs.GetProperty("POSITION").GetInt32());
            var jn = ours.Read(attrs.GetProperty("JOINTS_0").GetInt32());
            var wt = ours.Read(attrs.GetProperty("WEIGHTS_0").GetInt32());
            for (int v = 0; v < pos.Length / 3; v++)
            {
                total++;
                string dom = oNames[Dominant(jn, wt, v)];
                var set = Near(refDom, Key(pos, v));
                if (set == null) missing++;
                else if (set.Contains(dom)) matched++;
            }
        }
        int refTotal = refg.Primitives().Sum(p => (int)refg.Json.GetProperty("accessors")[p.Attrs.GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32());
        _out.WriteLine($"vertices: Vanta {total}, SixNG {refTotal}; dominant joint equal {matched}, position not found {missing}");
        Assert.Equal(refTotal, total);
        Assert.Equal(0, missing);
        Assert.Equal(total, matched);
    }

    static int Dominant(float[] joints, float[] weights, int v)
    {
        int best = 0;
        for (int k = 1; k < 4; k++) if (weights[v * 4 + k] > weights[v * 4 + best]) best = k;
        return (int)joints[v * 4 + best];
    }

    /// <summary>Joint names at this 1 mm cell or a neighbouring one (a value on a rounding edge lands in either).</summary>
    static HashSet<string> Near(Dictionary<(int, int, int), HashSet<string>> d, (int X, int Y, int Z) k)
    {
        HashSet<string> all = null;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                    if (d.TryGetValue((k.X + dx, k.Y + dy, k.Z + dz), out var s))
                        (all ??= new HashSet<string>()).UnionWith(s);
        return all;
    }

    static (int, int, int) Key(float[] pos, int v) =>
        ((int)MathF.Round(pos[v * 3] * 1000), (int)MathF.Round(pos[v * 3 + 1] * 1000), (int)MathF.Round(pos[v * 3 + 2] * 1000));

    static Dictionary<(int, int, int), HashSet<string>> DominantJointByPosition(GlbFile g, string[] jointNames)
    {
        var d = new Dictionary<(int, int, int), HashSet<string>>();
        foreach (var (_, attrs, _) in g.Primitives())
        {
            var pos = g.Read(attrs.GetProperty("POSITION").GetInt32());
            var jn = g.Read(attrs.GetProperty("JOINTS_0").GetInt32());
            var wt = g.Read(attrs.GetProperty("WEIGHTS_0").GetInt32());
            for (int v = 0; v < pos.Length / 3; v++)
            {
                var k = Key(pos, v);
                if (!d.TryGetValue(k, out var s)) d[k] = s = new HashSet<string>();
                s.Add(jointNames[Dominant(jn, wt, v)]);
            }
        }
        return d;
    }

    [SkippableFact]
    public void Door_MaterialsAndTexturesMatchSixng()
    {
        RequireRef(DoorRef);
        EnsureMaterialsDb();
        var r = ExportDoor(OutDir("door_tex"), textures: true);
        foreach (var w in r.Warnings) _out.WriteLine("warning: " + w);
        var ours = new GlbFile(r.Files[0]);
        var refg = new GlbFile(Path.Combine(DoorRef, "model.glb"));

        // SixNG: per material the hash of the diffusetex / bumptex parameter
        var refAlbedo = new HashSet<string>();
        var refNormal = new HashSet<string>();
        foreach (var m in refg.Arr("materials").EnumerateArray())
            foreach (var t in m.GetProperty("extras").GetProperty("textures").EnumerateArray())
            {
                string param = t.TryGetProperty("param_name", out var pn) && pn.ValueKind == System.Text.Json.JsonValueKind.String ? pn.GetString() : null;
                if (param == "diffusetex") refAlbedo.Add(t.GetProperty("hash64").GetString());
                if (param == "bumptex") refNormal.Add(t.GetProperty("hash64").GetString());
            }
        var ourAlbedo = new HashSet<string>();
        var ourNormal = new HashSet<string>();
        foreach (var m in ours.Arr("materials").EnumerateArray())
        {
            var ex = m.GetProperty("extras");
            _out.WriteLine($"{m.GetProperty("name").GetString()}: albedo {ex.GetProperty("albedo")} normal {ex.GetProperty("normal")}");
            if (ex.GetProperty("albedo").ValueKind == System.Text.Json.JsonValueKind.String) ourAlbedo.Add(ex.GetProperty("albedo").GetString());
            if (ex.GetProperty("normal").ValueKind == System.Text.Json.JsonValueKind.String) ourNormal.Add(ex.GetProperty("normal").GetString());
        }
        Assert.Equal(refAlbedo.OrderBy(x => x), ourAlbedo.OrderBy(x => x));
        Assert.Equal(refNormal.OrderBy(x => x), ourNormal.OrderBy(x => x));

        // base colour pixels: our PNG against SixNG's PNG of the same texture
        int compared = 0;
        foreach (var h in refAlbedo)
        {
            string ourPng = Path.Combine(Path.GetDirectoryName(r.Files[0]), DoorName + "_tex", h + ".png");
            string refPng = Path.Combine(RefDir, "ft", "textures", "ttpf", h + ".png");
            Assert.True(File.Exists(ourPng), $"PNG não gravado: {ourPng}");
            if (!File.Exists(refPng)) { _out.WriteLine($"sem PNG de referência para {h}"); continue; }
            var a = PngRead.Rgba(ourPng, out int aw, out int ah);
            var b = PngRead.Rgba(refPng, out int bw, out int bh);
            Assert.Equal((bw, bh), (aw, ah));
            double sum = 0;
            int maxd = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (i % 4 == 3) continue; // alpha: SixNG may drop it on opaque textures
                int d = Math.Abs(a[i] - b[i]);
                sum += d;
                maxd = Math.Max(maxd, d);
            }
            double mean = sum / (a.Length / 4 * 3);
            _out.WriteLine($"{h}: {aw}x{ah}, mean |diff| {mean:F3}, max {maxd}");
            Assert.True(mean < 1.0, $"{h}: diferença média {mean}");
            compared++;
        }
        Assert.True(compared > 0, "nenhuma textura comparada");
        Assert.True(r.Stats.Images >= ourAlbedo.Count + ourNormal.Count);
    }

    /// <summary>Tint (paleta embutida -> COLOR_0) e alphaMode iguais ao SixNG.</summary>
    [SkippableFact]
    public void Door_TintAndAlphaMatchSixng()
    {
        RequireRef(DoorRef);
        EnsureMaterialsDb();
        var r = ExportDoor(OutDir("door_tint"), textures: false);
        var ours = new GlbFile(r.Files[0]);
        var refg = new GlbFile(Path.Combine(DoorRef, "model.glb"));

        // palette PNG written from the embedded texture
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(r.Files[0]), DoorName + "_tex", "6127c7bd926ad0ed.png")), "paleta embutida não gravada");

        // COLOR_0 by position
        var refTint = new Dictionary<(int, int, int), HashSet<(int, int, int)>>();
        foreach (var (_, attrs, _) in refg.Primitives())
        {
            var pos = refg.Read(attrs.GetProperty("POSITION").GetInt32());
            var col = refg.Read(attrs.GetProperty("COLOR_0").GetInt32());
            for (int v = 0; v < pos.Length / 3; v++)
            {
                var k = Key(pos, v);
                if (!refTint.TryGetValue(k, out var s)) refTint[k] = s = new();
                s.Add(((int)MathF.Round(col[v * 4] * 255), (int)MathF.Round(col[v * 4 + 1] * 255), (int)MathF.Round(col[v * 4 + 2] * 255)));
            }
        }
        int total = 0, equal = 0;
        var seen = new HashSet<(int, int, int)>();
        foreach (var (name, attrs, _) in ours.Primitives())
        {
            Assert.True(attrs.TryGetProperty("COLOR_0", out var c0), $"{name}: sem COLOR_0");
            var pos = ours.Read(attrs.GetProperty("POSITION").GetInt32());
            var col = ours.Read(c0.GetInt32());
            for (int v = 0; v < pos.Length / 3; v++)
            {
                total++;
                var c = ((int)MathF.Round(col[v * 4] * 255), (int)MathF.Round(col[v * 4 + 1] * 255), (int)MathF.Round(col[v * 4 + 2] * 255));
                seen.Add(c);
                var k = Key(pos, v);
                bool ok = false;
                for (int dx = -1; dx <= 1 && !ok; dx++)
                    for (int dy = -1; dy <= 1 && !ok; dy++)
                        for (int dz = -1; dz <= 1 && !ok; dz++)
                            ok = refTint.TryGetValue((k.Item1 + dx, k.Item2 + dy, k.Item3 + dz), out var s) && s.Contains(c);
                if (ok) equal++;
            }
        }
        _out.WriteLine($"COLOR_0 igual ao SixNG em {equal}/{total} vértices; cores: {string.Join(" ", seen)}");
        Assert.Equal(total, equal);

        // alphaMode per material, matched by base colour hash
        string Albedo(System.Text.Json.JsonElement m, bool sixng)
        {
            if (!sixng) return m.GetProperty("extras").GetProperty("albedo").GetString();
            foreach (var t in m.GetProperty("extras").GetProperty("textures").EnumerateArray())
                if (t.TryGetProperty("param_name", out var pn) && pn.ValueKind == System.Text.Json.JsonValueKind.String && pn.GetString() == "diffusetex")
                    return t.GetProperty("hash64").GetString();
            return null;
        }
        string Alpha(System.Text.Json.JsonElement m) => m.TryGetProperty("alphaMode", out var a) ? a.GetString() : "OPAQUE";
        // two SixNG materials (decal and glass) share a base colour texture: both blended
        var refAlpha = refg.Arr("materials").EnumerateArray().Where(m => Albedo(m, true) != null)
            .GroupBy(m => Albedo(m, true)).ToDictionary(g => g.Key, g => Alpha(g.First()));
        foreach (var m in ours.Arr("materials").EnumerateArray())
        {
            string a = Albedo(m, false);
            _out.WriteLine($"{m.GetProperty("name").GetString()}: {Alpha(m)} (SixNG {refAlpha.GetValueOrDefault(a)})");
            Assert.Equal(refAlpha[a], Alpha(m));
        }
    }

    [SkippableFact]
    public void Trailer_StaticGeometryMatchesSixng()
    {
        RequireRef(TrailerRef);
        var arc = TestEnv.OpenArchive("levels.rpf");
        var r = Gta6BlenderExport.ExportDrawable(arc, TrailerOffset, "food_trailer_02a", OutDir("trailer"), null, null);
        var ours = new GlbFile(r.Files[0]);
        var refg = new GlbFile(Path.Combine(TrailerRef, "model.glb"));
        Assert.Equal(0, ours.Count("skins"));
        int Verts(GlbFile g) => g.Primitives().Sum(p => g.Json.GetProperty("accessors")[p.Attrs.GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32());
        int Tris(GlbFile g) => g.Json.GetProperty("meshes").EnumerateArray().SelectMany(m => m.GetProperty("primitives").EnumerateArray())
            .Sum(p => g.Json.GetProperty("accessors")[p.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3);
        _out.WriteLine($"Vanta: {Verts(ours)} vértices, {Tris(ours)} triângulos; SixNG: {Verts(refg)}, {Tris(refg)}");
        Assert.Equal(Verts(refg), Verts(ours));
        Assert.Equal(Tris(refg), Tris(ours));
    }

    /// <summary>
    /// Etapa 2: Lucia pelo caminho do Vanta (Gta6BlenderExport.ExportPed -> sixng outfit --hair) contra o export
    /// de referência em export\lucia_sixng. Precisa de SIXNG_EXE (ou a cópia em tools\SixNG). Leva ~1 min.
    /// </summary>
    [SkippableFact]
    public void Lucia_PedExportMatchesReference()
    {
        TestEnv.RequireGame();
        string exe = Gta6BlenderExport.FindSixng() ?? "";
        Xunit.Skip.IfNot(File.Exists(exe), "sixng.exe não encontrado (defina SIXNG_EXE)");
        TestEnv.RequireDumps();
        string refDir = Path.Combine(Path.GetDirectoryName(TestEnv.DumpsDir), "lucia_sixng");
        Xunit.Skip.IfNot(File.Exists(Path.Combine(refDir, "lucia.glb")), $"referência ausente: {refDir}");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = Gta6BlenderExport.ExportPed("player_story000_00", null, OutDir("ped"), TestEnv.GameDir, exe);
        _out.WriteLine($"sixng outfit: {sw.Elapsed.TotalSeconds:F0} s; " + string.Join(" | ", r.Files));
        foreach (var w in r.Warnings) _out.WriteLine("warning: " + w);
        Assert.Equal(2, r.Files.Count);

        var ours = new GlbFile(r.Files[0]);
        var refg = new GlbFile(Path.Combine(refDir, "lucia.glb"));
        int Joints(GlbFile g) => g.Json.GetProperty("skins")[0].GetProperty("joints").GetArrayLength();
        int Verts(GlbFile g) => g.Primitives().Sum(p => g.Json.GetProperty("accessors")[p.Attrs.GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32());
        _out.WriteLine($"corpo: Vanta {Joints(ours)} juntas, {ours.Count("meshes")} malhas, {Verts(ours)} vértices; referência {Joints(refg)}, {refg.Count("meshes")}, {Verts(refg)}");
        Assert.Equal(Joints(refg), Joints(ours));
        Assert.Equal(refg.Count("meshes"), ours.Count("meshes"));
        Assert.Equal(Verts(refg), Verts(ours));

        var hairOurs = new GlbFile(r.Files[1]);
        var hairRef = new GlbFile(Path.Combine(refDir, "lucia.hair.glb"));
        _out.WriteLine($"cabelo: Vanta {hairOurs.Count("meshes")} malhas, {Verts(hairOurs)} pontos; referência {hairRef.Count("meshes")}, {Verts(hairRef)}");
        Assert.Equal(hairRef.Count("meshes"), hairOurs.Count("meshes"));
        Assert.Equal(Verts(hairRef), Verts(hairOurs));
    }

    /// <summary>Árvore do Explorer pelo índice do SixNG: a porta aparece pelo nome e exporta pela entrada.</summary>
    [SkippableFact]
    public void SixngIndexTree_NamesEntriesAndExports()
    {
        TestEnv.RequireGame();
        string idx = Vanta.Games.GTA6.Integration.Toc.SixngIndexTree.FindIndexDir(TestEnv.DumpsDir);
        Xunit.Skip.If(idx == null, "índice do SixNG não encontrado (SIXNG_INDEX)");
        var full = Path.Combine(TestEnv.GameDir, "levels.rpf");
        var arc = new Rpf9File(full, "levels.rpf") { IsConsoleTiled = true };
        var prev = Rpf9File.TocProvider;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Rpf9File.TocProvider = new Vanta.Games.GTA6.Integration.Toc.SixngIndexTree(idx, null);
            arc.ReadStructure();
        }
        finally { Rpf9File.TocProvider = prev; }
        var files = arc.AllEntries.OfType<Rpf9FileEntry>().ToList();
        _out.WriteLine($"levels.rpf: {files.Count} entradas em {sw.Elapsed.TotalSeconds:F1} s; pastas: " +
            string.Join(", ", ((Rpf9DirectoryEntry)arc.Root).Directories.Select(d => $"{((Rpf9DirectoryEntry)d).Name} ({((Rpf9DirectoryEntry)d).Files.Count})")));
        Assert.True(files.Count > 10000);
        var door = files.Single(f => f.Name == DoorName + ".yft");
        Assert.Equal((ulong)DoorOffset, door.Offset);

        var r = Gta6BlenderExport.ExportDrawable(arc, (long)door.Offset, DoorName, OutDir("door_tree"), null, null);
        Assert.Equal(5, r.Stats.Joints);
        Assert.Equal(4041, r.Stats.Vertices);
    }

    [Theory]
    [InlineData("char_bipedbounds_female_player_story000_00_jacketbiker_fr1_000_regular_o_hl_long_full", "player_story000_00")]
    [InlineData("player_story000_00_head_000", "player_story000_00")]
    [InlineData("prop_am_door_sliding_modshop_01a_l", null)]
    [InlineData("food_trailer_02a", null)]
    public void PedModelFromName(string file, string model) => Assert.Equal(model, Gta6BlenderExport.PedModelFromName(file));
}
