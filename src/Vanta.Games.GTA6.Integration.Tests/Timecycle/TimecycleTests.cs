#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Vanta.Games.GTA6.Integration.Tests.Text;
using Vanta.Games.GTA6.Integration.Timecycle;
using Vanta.Games.GTA6.Integration.Toc;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Timecycle;

/// <summary>
/// Feature World/Timecycle: XML de clima do common.rpf contra o SixNG (9a248114, `sixng timecycle common`).
/// Referencias pequenas em Data\ (files.json, time_samples.json, amostras de modificadores e ciclos); os dumps inteiros ficam em E:
/// (variavel TC_DUMP, ou a mesma chave em TestEnv.local.json) e so entram nos testes de comparacao total.
/// </summary>
[Trait("Category", "World")]
public class TimecycleTests
{
    readonly ITestOutputHelper _out;
    public TimecycleTests(ITestOutputHelper o) => _out = o;

    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);
    static JsonNode Ref(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(DataDir(), name), Encoding.UTF8))!;

    static string BigDir => TestEnv.Setting("TC_DUMP");

    // ---- comparacao numerica de JSON: 1 == 1.0, tolerancia de 1e-6 (o SixNG grava 6 casas) ----

    static double Num(JsonValue v) =>
        v.TryGetValue<double>(out var d) ? d : v.TryGetValue<long>(out var l) ? l : v.TryGetValue<int>(out var i) ? i : (double)v.GetValue<decimal>();

    public static string? Diff(JsonNode? a, JsonNode? b, string path = "$")
    {
        if (a is null || b is null) return a is null && b is null ? null : $"{path}: {(a is null ? "null" : "valor")} vs {(b is null ? "null" : "valor")}";
        if (a is JsonObject oa)
        {
            if (b is not JsonObject ob) return $"{path}: objeto vs {b.GetValueKind()}";
            foreach (var k in oa.Select(x => x.Key).Union(ob.Select(x => x.Key)))
            {
                bool ha = oa.ContainsKey(k), hb = ob.ContainsKey(k);
                if (ha != hb) return $"{path}.{k}: so em {(ha ? "C#" : "SixNG")}";
                var d = Diff(oa[k], ob[k], path + "." + k);
                if (d != null) return d;
            }
            return null;
        }
        if (a is JsonArray aa)
        {
            if (b is not JsonArray ab) return $"{path}: array vs {b.GetValueKind()}";
            if (aa.Count != ab.Count) return $"{path}: {aa.Count} vs {ab.Count} itens";
            for (int i = 0; i < aa.Count; i++) { var d = Diff(aa[i], ab[i], $"{path}[{i}]"); if (d != null) return d; }
            return null;
        }
        var va = (JsonValue)a;
        if (va.GetValueKind() == JsonValueKind.Number)
        {
            if (b.GetValueKind() != JsonValueKind.Number) return $"{path}: numero vs {b.GetValueKind()}";
            double x = Num(va), y = Num((JsonValue)b);
            return Math.Abs(x - y) <= 1e-6 ? null : $"{path}: {x} vs {y}";
        }
        return a.ToJsonString() == b.ToJsonString() ? null : $"{path}: {a.ToJsonString()} vs {b.ToJsonString()}";
    }

    static void VarIs(KeyValuePair<string, List<double>> v, string name, params double[] nums) { Assert.Equal(name, v.Key); Assert.Equal(nums, v.Value.ToArray()); }

    // ---- sem jogo: portados de timecycle.rs:678-748 ----

    const string Mods = "\uFEFF<?xml version=\"1.0\"?>\n<timecycle_modifier_data version=\"1.000000\">\n  <!-- c -->\n  <modifier\n    name=\"Overlay_ArcadeCabinetCRT\"\n    description=\"\"\n    groupApplyTag=\"animpostfx\"\n    localApplyIndex=\"0\"\n    userFlags=\"0\"\n  >\n    <postfx_noise_size>0.600000 0.000000</postfx_noise_size>\n    <postfx_noise>1.000000 0.000000</postfx_noise>\n  </modifier>\n  <modifier name=\"Empty\" userFlags=\"4\"\n   />\n  <modifier name=\"Module\">\n    <Fog>\n      <input_min>0.7</input_min>\n      <output_max>0.9</output_max>\n    </Fog>\n  </modifier>\n  <modifier name=\"Anim\" numAxes=\"1\" numKeyframes=\"2\">\n    <submodifiers>\n      <item>Sub_A</item>\n    </submodifiers>\n    <axis controlValue=\"heartbeat\" blendType=\"cubicEaseIn\">\n      <keyframe_t_value>0.0 1.0</keyframe_t_value>\n      <voltage_fluctuation_range>10.0 20.0</voltage_fluctuation_range>\n    </axis>\n  </modifier>\n</timecycle_modifier_data>\n";

    [Fact]
    public void XmlReader()
    {
        Assert.Equal("p ", XmlReaderLite.Parse("<a n=\"p\r\n\"/>")!.Attr("n"));
        var r = XmlReaderLite.Parse("<a x=\"1\" y='&amp;2'><b>t &lt; u</b><c/><!-- no --><d><![CDATA[<raw>]]></d></a>")!;
        Assert.Equal("a", r.Name);
        Assert.Equal("&2", r.Attr("y"));
        Assert.Equal("t < u", r.Child("b")!.Text);
        Assert.Empty(r.Child("c")!.Children);
        Assert.Equal("<raw>", r.Child("d")!.Text);
        Assert.Null(XmlReaderLite.Parse("<a b=\"x"));       // aspas sem fim
        Assert.Null(XmlReaderLite.ParseAll("</a>"));        // fechamento sem abertura
    }

    [Fact]
    public void SeveralDocuments()
    {
        var v = XmlReaderLite.ParseAll("<?xml version=\"1.0\"?>\n<a><m name=\"x\"/></a><?xml version=\"1.0\"?>\r\n<a><m name=\"y\"/></a>")!;
        Assert.Equal(2, v.Count);
        Assert.Equal("y", v[1].Children[0].Attr("name"));
    }

    [Fact]
    public void ModifierRecords()
    {
        var r = XmlReaderLite.Parse(Mods)!;
        Assert.Equal(DocKind.Modifiers, TimecycleParser.Kind(r));
        var m = TimecycleParser.Modifiers(r);
        Assert.Equal(4, m.Count);
        Assert.Equal("Overlay_ArcadeCabinetCRT", m[0].Name);
        Assert.Equal(2, m[0].Vars.Count);
        VarIs(m[0].Vars[0], "postfx_noise_size", 0.6, 0.0);
        VarIs(m[0].Vars[1], "postfx_noise", 1.0, 0.0);
        var j = m[0].ToJson();
        Assert.Equal("animpostfx", (string)j["group_apply_tag"]!);
        Assert.Equal(0L, (long)j["user_flags"]!);
        Assert.Equal(0.6, (double)j["vars"]!["postfx_noise_size"]!["value"]!);
        Assert.Empty(m[1].Vars);
        var d = new Modifier { Name = m[0].Name, Attrs = m[0].Attrs, Vars = new VarList { m[0].Vars[0], m[0].Vars[1] } };
        d.Vars.Add("postfx_noise", 2.0, 0.0);
        var jd = d.ToJson();
        Assert.Equal(2.0, (double)jd["vars"]!["postfx_noise"]!["value"]!);
        Assert.Null(Diff(jd["repeated"], JsonNode.Parse("{\"postfx_noise\":[[1.0,0.0],[2.0,0.0]]}")));
        Assert.False(m[0].ToJson().ContainsKey("repeated"));
        Assert.Empty(m[2].Vars);
        Assert.Null(Diff(m[2].ToJson()["high_level_vars"]!["Fog"], JsonNode.Parse("{\"input_min\":0.7,\"output_max\":0.9}")));
        Assert.Equal(new[] { "Sub_A" }, m[3].Submodifiers);
        VarIs(m[3].Axes[0].Vars[1], "voltage_fluctuation_range", 10.0, 20.0);
        Assert.Equal("heartbeat", (string)m[3].ToJson()["axes"]![0]!["control_value"]!);
    }

    [Fact]
    public void CycleAndSamples()
    {
        var r = XmlReaderLite.Parse("<timecycle_keyframe_data><High_Level_Vars><Fog> 0.5</Fog></High_Level_Vars><cycle name=\"Sunny\" regions=\"2\"><region name=\"GLOBAL\"><fog_density> 0.1 0.2 0.3</fog_density></region><region name=\"URBAN\"/></cycle></timecycle_keyframe_data>")!;
        Assert.Equal(DocKind.Cycle, TimecycleParser.Kind(r));
        var c = TimecycleParser.Cycle(r)!;
        Assert.Equal("Sunny", c.Name);
        VarIs(c.Regions[0].Value[0], "fog_density", 0.1, 0.2, 0.3);
        Assert.Equal(0.5, (double)c.ToJson()["high_level_vars"]!["Fog"]!);
        var t = XmlReaderLite.Parse("<time_data mode=\"dynamic\"><sample name=\"00:00\" hour=\"0\" uw_tc_mod=\"underwater\"/><region name=\"URBAN\"/></time_data>")!;
        var s = TimecycleParser.TimeSamples(t);
        Assert.Equal(0L, (long)s["samples"]![0]!["hour"]!);
        Assert.Equal("underwater", (string)s["samples"]![0]!["uw_tc_mod"]!);
        Assert.Equal("URBAN", (string)s["regions"]![0]!);
    }

    [Fact]
    public void GenericJson()
    {
        var r = XmlReaderLite.Parse("<G><Name>arcade</Name><Position x=\"1.5\" y=\"2\"/><Density value=\"-10.0\"/><On value=\"true\"/><L><Item>a</Item><Item>b</Item></L></G>")!;
        var j = XmlReaderLite.ToJson(r)!;
        Assert.Equal("arcade", (string)j["Name"]!);
        Assert.Null(Diff(j["Position"], JsonNode.Parse("[1.5,2.0]")));
        Assert.Equal(-10.0, (double)j["Density"]!);
        Assert.True((bool)j["On"]!);
        Assert.Null(Diff(j["L"], JsonNode.Parse("[\"a\",\"b\"]")));
    }

    [Fact]
    public void FileNaming()
    {
        var listed = new[] { "timecycle_mods_1.xml", "TC_mods_area_DN.xml", "TC_mods_Arcade_Games.xml", "TC_mods_APFX.xml", "TC_mods_area_DS.xml", "TC_mods_area_BK.xml" }.Select(s => "$(common)/data/timecycle/" + s).ToList();
        var files = new List<List<string>> { new() { "Access_HighContrast" }, new() { "ARCADE_A_1", "ARCADE_B_1" }, new() { "bk04_foy_1" }, new() { "dn28_off_1" }, new() { "NoAmbientmult" } };
        var n = TimecycleDecoder.NameFiles(listed, files);
        // em ordem de offset: APFX, Arcade, BK, DN, (DS ausente), timecycle_mods_1
        Assert.Equal(new[] { "TC_mods_APFX.xml", "TC_mods_Arcade_Games.xml", "TC_mods_area_BK.xml", "TC_mods_area_DN.xml", "timecycle_mods_1.xml" }, n.Select(x => x!.Value.Name.Split('/').Last()).ToArray());
        Assert.Equal(1.0, n[1]!.Value.Fit);
        Assert.True(TimecycleDecoder.Fit("TC_mods_area_TW2.xml", new[] { "tw2_06_cnv" }) == 1.0 && TimecycleDecoder.Fit("TC_mods_area_TW2.xml", new[] { "tw3_08_trl" }) < 0.0);
    }

    [Fact]
    public void Decode_NamesAndCycles_FromSyntheticEntries()
    {
        var list = "<CDataFileMgr__ContentChangeSetDef><fileList><Item><fileType>TIMECYCLEMOD_FILE</fileType><filename>$(common)/data/timecycle/TC_mods_Arcade_Games.xml</filename></Item><Item><fileType>TIMECYCLEMOD_FILE</fileType><filename>$(common)/data/timecycle/W_SUNNY.XML</filename></Item></fileList><id>TC_Files.meta</id></CDataFileMgr__ContentChangeSetDef>";
        var cyc = "<timecycle_keyframe_data><cycle name=\"Sunny\"><region name=\"GLOBAL\"><a>1 2</a></region></cycle></timecycle_keyframe_data>";
        var mods = "<timecycle_modifier_data><modifier name=\"ARCADE_A_1\"><x>1 0</x></modifier><modifier name=\"ARCADE_A_2\"><submodifiers><item>ARCADE_A_1</item></submodifiers></modifier></timecycle_modifier_data>";
        var d = TimecycleDecoder.Decode(new[] { ("common.rpf@1000", Encoding.UTF8.GetBytes(mods)), ("common.rpf@2000", Encoding.UTF8.GetBytes(cyc)), ("common.rpf@3000", Encoding.UTF8.GetBytes(list)), ("common.rpf@4000", new byte[] { 1, 2, 3 }) });
        Assert.Equal(2, d.Modifiers.Count);
        Assert.Equal("TC_mods_Arcade_Games.xml", d.Modifiers[0].File);
        Assert.Single(d.Cycles);
        Assert.Equal("W_SUNNY.XML", d.Cycles[0].File);
        Assert.Equal(new[] { "W_SUNNY.XML" }, d.Missing.ToArray()); // o SixNG so tira da lista os ciclos de nome igual ao do arquivo (underwater_deep); W_SUNNY fica como "faltando"
        Assert.Equal(new[] { "common.rpf@1000", "common.rpf@2000", "common.rpf@3000" }, d.Files.Select(f => f.Source).ToArray());
        var sel = TimecycleDecoder.Select(d.Modifiers, new Regex("a_2", RegexOptions.IgnoreCase));
        Assert.Equal(new[] { "ARCADE_A_2", "ARCADE_A_1" }, sel.Select(x => x.Modifier.Name).ToArray());
    }

    // ---- com jogo ----

    static (string Archive, TocArchive Toc) Common()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var path = Path.Combine(TestEnv.GameDir, "common.rpf");
        Skip.IfNot(File.Exists(path), "common.rpf ausente");
        var toc = new JsonTocProvider(TestEnv.DumpsDir).Get("common.rpf");
        Skip.If(toc == null, "toc_common.json ausente nos dumps");
        return (path, toc!);
    }

    static List<(string Id, byte[] Data)>? _xml;

    /// <summary>The XML files of common.rpf as the feature reads them: archive index first, else the imported TOC.</summary>
    internal static List<(string Id, byte[] Data)> CommonXml()
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.GameDir, "common.rpf")), "common.rpf missing");
        if (_xml != null) return _xml;
        var x = TimecycleIntegration.ReadCommonXml(TestEnv.GameDir, TestEnv.DumpsDir);
        Skip.If(x == null, "No archive index of common.rpf (build the index) and no toc_common.json");
        return _xml = x!;
    }

    static DecodedTimecycle? _decoded;
    static DecodedTimecycle Decoded() => _decoded ??= TimecycleDecoder.Decode(CommonXml());

    /// <summary>
    /// The archive index yields the same XML as the imported table of contents. Small files stored back to back are one
    /// carved entry (their documents are split again by the readers), so the bytes are compared joined in offset order.
    /// </summary>
    [SkippableFact]
    public void IndexXml_MatchesTocXml()
    {
        var (a, toc) = Common();
        var ix = Vanta.Games.GTA6.Integration.Index.ArchiveIndexes.Get("common.rpf", a);
        Skip.If(ix == null, "No archive index of common.rpf");
        var fromIndex = TimecycleIntegration.ReadXmlEntries(a, ix!);
        var fromToc = TimecycleIntegration.ReadXmlEntries(a, toc);
        _out.WriteLine($"index: {fromIndex.Count} XML entries, TOC: {fromToc.Count}");
        static byte[] Joined(List<(string Id, byte[] Data)> l) =>
            l.OrderBy(x => Convert.ToInt64(x.Id[(x.Id.IndexOf('@') + 1)..], 16)).SelectMany(x => x.Data).ToArray();
        Assert.True(Joined(fromToc).AsSpan().SequenceEqual(Joined(fromIndex)), "joined XML bytes differ");
        var di = TimecycleDecoder.Decode(fromIndex);
        var dt = TimecycleDecoder.Decode(fromToc);
        Assert.Equal(dt.Modifiers.Count, di.Modifiers.Count);
        Assert.Equal(dt.Cycles.Select(c => c.Cycle.Name).OrderBy(n => n), di.Cycles.Select(c => c.Cycle.Name).OrderBy(n => n));
    }

    /// <summary>Os XML de clima estao entre as entradas legiveis do common.rpf (418 entradas, 149 protegidas).</summary>
    [SkippableFact]
    public void XmlEntries_AreAmongTheReadableOnes()
    {
        var (_, toc) = Common();
        var all = toc.Tables.SelectMany(t => t.Entries.Select(e => (Abs: t.Base + e.Offset, e))).ToList();
        int prot = all.Count(x => x.e.IsProtected);
        _out.WriteLine($"common.rpf: {all.Count} entradas, {prot} protegidas");
        Assert.Equal(418, all.Count);
        Assert.Equal(149, prot);
        var byOff = all.ToDictionary(x => x.Abs, x => x.e);
        var d = Decoded();
        foreach (var f in d.Files)
        {
            var off = Convert.ToUInt64(f.Source.Split('#')[0].Split('@')[1], 16);
            Assert.True(byOff.TryGetValue(off, out var e), $"{f.Source}: sem entrada no TOC");
            Assert.False(e!.IsProtected, $"{f.Source}: entrada protegida");
        }
        var sources = d.Files.Select(f => f.Source.Split('#')[0]).Distinct().Count();
        _out.WriteLine($"{d.Files.Count} documentos em {sources} entradas legiveis, todas nao protegidas");
    }

    [SkippableFact]
    public void Files_MatchSixng()
    {
        var d = Decoded();
        var want = Ref("files.json");
        Assert.Equal((int)want["modifiers"]!, d.Modifiers.Count);                                     // 4593
        Assert.Equal(want["cycles"]!.AsArray().Count, d.Cycles.Count);                                // 27
        Assert.Equal(want["listed_missing"]!.AsArray().Select(x => (string)x!).ToArray(), d.Missing.ToArray());
        var wf = want["files"]!.AsArray();
        Assert.Equal(wf.Count, d.Files.Count);
        for (int i = 0; i < wf.Count; i++)
        {
            var w = wf[i]!;
            var f = d.Files[i];
            // o SixNG carimba "32b000#1" nos documentos colados na mesma entrada; o TOC os separa em entradas proprias (32baf0): so a identidade das que nao tem "#" e comparavel
            if (!((string)w["source"]!).Contains('#')) Assert.Equal((string)w["source"]!, f.Source);
            Assert.Equal((string)w["kind"]!, f.Kind);
            Assert.Equal((string?)w["file"], f.File);
            if (w["fit"] != null) Assert.Equal((double)w["fit"]!, f.Fit!.Value, 6);
            if (w["count"] != null) Assert.Equal((int)w["count"]!, f.Count);
            if (w["cycle"] != null) Assert.Equal((string)w["cycle"]!, f.CycleName);
        }
        Assert.Equal(want["cycles"]!.AsArray().Select(x => (string)x!).ToArray(), d.Cycles.Select(c => c.Cycle.Name).ToArray());
    }

    [SkippableFact]
    public void TimeSamples_MatchSixng()
    {
        var d = Decoded();
        Assert.NotNull(d.Time);
        Assert.Null(Diff(d.Time, Ref("time_samples.json")));
        var hours = Ref("cycles_sample.json")["hours"]!.AsArray().Select(x => (double)x!).ToArray();
        Assert.Equal(hours.Length, d.Time!["samples"]!.AsArray().Count);
    }

    [SkippableFact]
    public void ModifierSamples_MatchSixngJson()
    {
        var d = Decoded();
        var samples = Ref("modifiers_sample.json").AsArray();
        Assert.True(samples.Count >= 10);
        int axes = 0, repeated = 0, high = 0, subs = 0;
        foreach (var w in samples)
        {
            var o = w!.AsObject();
            var m = d.Modifiers.FirstOrDefault(x => x.Modifier.Name == (string)o["name"]! && x.File == (string?)o["file"] && (!((string)o["source"]!).Contains('#') ? x.Source == (string)o["source"]! : true));
            Assert.NotNull(m);
            var j = m!.Modifier.ToJson();
            j["file"] = m.File;
            j.Remove("source");
            var oc = (JsonObject)o.DeepClone(); oc.Remove("source");
            Assert.Null(Diff(j, oc, "$" + (string)o["name"]!));
            axes += o.ContainsKey("axes") ? 1 : 0; repeated += o.ContainsKey("repeated") ? 1 : 0; high += o.ContainsKey("high_level_vars") ? 1 : 0; subs += o.ContainsKey("submodifiers") ? 1 : 0;
        }
        _out.WriteLine($"{samples.Count} modificadores iguais ao SixNG (axes {axes}, repeated {repeated}, high_level_vars {high}, submodifiers {subs})");
        Assert.True(axes > 0 && repeated > 0 && high > 0 && subs > 0, "a amostra deve cobrir axes, repeated, high_level_vars e submodifiers");
    }

    [SkippableFact]
    public void SunnyCycle_MatchesSixngSample()
    {
        var d = Decoded();
        var r = Ref("cycles_sample.json");
        var want = r["sunny"]!.AsObject();
        var c = d.Cycles.Single(x => x.Cycle.Name == "Sunny");
        var j = c.Cycle.ToJson();
        Assert.Null(Diff(j["high_level_vars"], want["high_level_vars"], "high_level_vars"));
        foreach (var (region, vars) in want["regions"]!.AsObject())
            foreach (var (k, v) in vars!.AsObject())
                Assert.Null(Diff(j["regions"]![region]![k], v, $"{region}.{k}"));
        foreach (var (region, n) in r["regionVarCounts"]!.AsObject())
            Assert.Equal((int)n!, j["regions"]![region]!.AsObject().Count);
        Assert.Equal((string?)want["file"], c.File);
    }

    /// <summary>Compara os 4593 modificadores, os 27 ciclos, clima e nuvens com o dump inteiro do SixNG em E:.</summary>
    [SkippableFact]
    public void AllDocuments_MatchSixngDump()
    {
        var dir = BigDir;
        Skip.IfNot(File.Exists(Path.Combine(dir, "modifiers.json")), $"dump grande ausente em {dir} (TC_DUMP)");
        var d = Decoded();
        var mods = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "modifiers.json")))!.AsArray();
        Assert.Equal(mods.Count, d.Modifiers.Count);
        for (int i = 0; i < mods.Count; i++)
        {
            var j = d.Modifiers[i].Modifier.ToJson();
            j["file"] = d.Modifiers[i].File;
            var wm = (JsonObject)mods[i]!.DeepClone(); wm.Remove("source"); // ver Files_MatchSixng: ids "#n" do SixNG x entradas do TOC
            var diff = Diff(j, wm, $"mod[{i}]");
            Assert.True(diff == null, diff);
        }
        var cyc = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "cycles.json")))!["cycles"]!.AsArray();
        Assert.Equal(cyc.Count, d.Cycles.Count);
        for (int i = 0; i < cyc.Count; i++)
        {
            var j = d.Cycles[i].Cycle.ToJson();
            j["file"] = d.Cycles[i].File;
            var wc = (JsonObject)cyc[i]!.DeepClone(); wc.Remove("source");
            var diff = Diff(j, wc, $"cycle[{i}]");
            Assert.True(diff == null, diff);
        }
        var weather = Diff(d.Weather, JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "weather.json"))), "weather");
        Assert.True(weather == null, weather);
        var clouds = Diff(d.Clouds, JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "custom_clouds.json"))), "clouds");
        Assert.True(clouds == null, clouds);
        var sel = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "selected.json")))!["modifiers"]!.AsArray();
        var mine = TimecycleDecoder.Select(d.Modifiers, new Regex("arcade", RegexOptions.IgnoreCase));
        Assert.Equal(sel.Select(x => (string)x!["name"]!).ToArray(), mine.Select(x => x.Modifier.Name).ToArray());
        _out.WriteLine($"{mods.Count} modificadores, {cyc.Count} ciclos, clima, nuvens e {sel.Count} selecionados iguais ao SixNG");
    }

    /// <summary>Fiacao: o gerenciador sai de GTA6Game.CreateFileManager e a feature se registra nele.</summary>
    [SkippableFact]
    public void Wiring_CreateFileManager_RegistersTimecycle()
    {
        var m = WorldBoot.Manager();
        var f = new TimecycleIntegration { DumpsDir = TestEnv.DumpsDir, GameDir = TestEnv.GameDir };
        f.Register(m);
        Assert.Equal("Timecycle", f.Name);
        var d = f.Load();
        Assert.NotNull(d);
        Assert.Same(d, TimecycleIntegration.Data);
        Assert.Equal(4593, d!.Modifiers.Count);
        Assert.Equal(27, d.Cycles.Count);
    }
}
