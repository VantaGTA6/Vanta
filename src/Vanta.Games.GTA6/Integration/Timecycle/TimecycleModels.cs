#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace Vanta.Games.GTA6.Integration.Timecycle;

// Port de SixNG (GPL-3.0), commit 9a248114: crates/sixng-core/src/timecycle.rs (DocKind, Modifier, Axis, Cycle, time_samples, to_json). Ver Integration\World\NOTICE.md.

public enum DocKind { Modifiers, Cycle, TimeSamples, Weather, CustomClouds, FileList }

/// <summary>Variavel -> numeros do registro, em ordem de arquivo.</summary>
public sealed class VarList : List<KeyValuePair<string, List<double>>>
{
    public void Add(string k, params double[] v) => Add(new KeyValuePair<string, List<double>>(k, v.ToList()));
}

public sealed class Axis
{
    public List<KeyValuePair<string, string>> Attrs { get; init; } = new();
    /// <summary>Variavel -> um numero por keyframe (keyframe_t_value incluso).</summary>
    public VarList Vars { get; init; } = new();
}

/// <summary>Um modificador do timecycle. As duas primeiras variaveis do registro: o valor que ele fixa e um segundo numero de sentido desconhecido (0 ou 1 na maioria).</summary>
public sealed class Modifier
{
    public string Name { get; init; } = "";
    /// <summary>Atributos em ordem de arquivo (description, groupApplyTag, ...), sem o nome.</summary>
    public List<KeyValuePair<string, string>> Attrs { get; init; } = new();
    public List<string> Submodifiers { get; init; } = new();
    public VarList Vars { get; init; } = new();
    public List<Axis> Axes { get; init; } = new();
    /// <summary>Blocos estruturados (modulos de clima: `&lt;Fog&gt;&lt;input_min&gt;...`), como JSON generico.</summary>
    public List<KeyValuePair<string, JsonNode?>> Blocks { get; init; } = new();

    static string Snake(string k)
    {
        var o = new StringBuilder();
        for (int i = 0; i < k.Length; i++)
        {
            char c = k[i];
            if (c is >= 'A' and <= 'Z') { if (i > 0) o.Append('_'); o.Append((char)(c + 32)); }
            else o.Append(c);
        }
        return o.ToString();
    }

    internal static void AttrJson(List<KeyValuePair<string, string>> attrs, JsonObject m)
    {
        foreach (var (k, v) in attrs)
            m[Snake(k)] = long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var i) ? JsonValue.Create(i) : JsonValue.Create(v);
    }

    public JsonObject ToJson()
    {
        var m = new JsonObject { ["name"] = Name };
        AttrJson(Attrs, m);
        if (Submodifiers.Count > 0) { var a = new JsonArray(); foreach (var s in Submodifiers) a.Add(s); m["submodifiers"] = a; }
        // variavel escrita duas vezes com numeros diferentes: o JSON guarda a ultima e `repeated` lista todas as copias (qual o jogo usa nao se sabe)
        var vars = new JsonObject();
        var repeated = new JsonObject();
        foreach (var (k, v) in Vars)
        {
            var copies = Vars.Where(x => x.Key == k).Select(x => x.Value).ToList();
            if (copies.Any(c => !c.SequenceEqual(v)))
            {
                var r = new JsonArray();
                foreach (var c in copies) r.Add(XmlReaderLite.NumsValue(c));
                repeated[k] = r;
            }
            var o = new JsonObject { ["value"] = v.Count > 0 ? JsonValue.Create(XmlReaderLite.Round6(v[0])) : null };
            if (v.Count > 1) o["b"] = XmlReaderLite.Round6(v[1]);
            if (v.Count > 2) o["extra"] = XmlReaderLite.NumsValue(v.Skip(2));
            vars[k] = o;
        }
        m["vars"] = vars;
        if (repeated.Count > 0) m["repeated"] = repeated;
        if (Blocks.Count > 0)
        {
            var h = new JsonObject();
            foreach (var (k, v) in Blocks) h[k] = v?.DeepClone();
            m["high_level_vars"] = h;
        }
        if (Axes.Count > 0)
        {
            var axes = new JsonArray();
            foreach (var a in Axes)
            {
                var o = new JsonObject();
                AttrJson(a.Attrs, o);
                var av = new JsonObject();
                foreach (var (k, v) in a.Vars) av[k] = XmlReaderLite.NumsValue(v);
                o["vars"] = av;
                axes.Add(o);
            }
            m["axes"] = axes;
        }
        return m;
    }
}

/// <summary>Um ciclo de clima (um arquivo de keyframes).</summary>
public sealed class Cycle
{
    public string Name { get; init; } = "";
    public VarList HighLevel { get; init; } = new();
    /// <summary>Regiao -> variavel -> um numero por amostra de tempo.</summary>
    public List<KeyValuePair<string, VarList>> Regions { get; init; } = new();

    public JsonObject ToJson()
    {
        var hl = new JsonObject();
        foreach (var (k, v) in HighLevel) hl[k] = v.Count == 1 ? JsonValue.Create(XmlReaderLite.Round6(v[0])) : (JsonNode)XmlReaderLite.NumsValue(v);
        var regions = new JsonObject();
        foreach (var (r, vars) in Regions)
        {
            var o = new JsonObject();
            foreach (var (k, v) in vars) o[k] = XmlReaderLite.NumsValue(v);
            regions[r] = o;
        }
        return new JsonObject { ["name"] = Name, ["high_level_vars"] = hl, ["regions"] = regions };
    }
}

/// <summary>Porta das funcoes livres de timecycle.rs: tipo de documento, leitura de modificadores, ciclos e amostras de tempo.</summary>
public static class TimecycleParser
{
    public static DocKind? Kind(XmlNode root) => root.Name switch
    {
        "timecycle_modifier_data" => DocKind.Modifiers,
        "timecycle_keyframe_data" => DocKind.Cycle,
        "time_data" => DocKind.TimeSamples,
        "CContentsOfWeatherXmlFile" => DocKind.Weather,
        "CustomClouds" => DocKind.CustomClouds,
        "CDataFileMgr__ContentChangeSetDef" when ModifierFileList(root).Count > 0 => DocKind.FileList,
        _ => null,
    };

    /// <summary>Nomes dos arquivos TIMECYCLEMOD_FILE de um content change set, em ordem.</summary>
    public static List<string> ModifierFileList(XmlNode root)
    {
        var fl = root.Child("fileList");
        if (fl == null) return new();
        return fl.Children.Where(it => it.Child("fileType")?.Text == "TIMECYCLEMOD_FILE").Select(it => it.Child("filename")?.Text).OfType<string>().ToList();
    }

    static VarList VarListOf(XmlNode n)
    {
        var l = new VarList();
        foreach (var c in n.Children)
        {
            if (c.Children.Count != 0) continue;
            var v = XmlReaderLite.Numbers(c.Text);
            if (v != null) l.Add(new KeyValuePair<string, List<double>>(c.Name, v));
        }
        return l;
    }

    public static List<Modifier> Modifiers(XmlNode root) =>
        root.Children.Where(m => m.Name == "modifier").Select(m => new Modifier
        {
            Name = m.Attr("name") ?? "",
            Attrs = m.Attrs.Where(a => a.Key != "name").ToList(),
            Submodifiers = m.Child("submodifiers")?.Children.Select(c => c.Text).Where(t => t.Length > 0).ToList() ?? new(),
            Vars = VarListOf(m),
            Axes = m.Children.Where(c => c.Name == "axis").Select(a => new Axis { Attrs = a.Attrs.ToList(), Vars = VarListOf(a) }).ToList(),
            Blocks = m.Children.Where(c => c.Children.Count > 0 && c.Name != "axis" && c.Name != "submodifiers").Select(c => new KeyValuePair<string, JsonNode?>(c.Name, XmlReaderLite.ToJson(c))).ToList(),
        }).ToList();

    public static Cycle? Cycle(XmlNode root)
    {
        var c = root.Child("cycle");
        if (c == null) return null;
        return new Cycle
        {
            Name = c.Attr("name") ?? "",
            HighLevel = root.Child("High_Level_Vars") is { } h ? VarListOf(h) : new(),
            Regions = c.Children.Where(r => r.Name == "region").Select(r => new KeyValuePair<string, VarList>(r.Attr("name") ?? "", VarListOf(r))).ToList(),
        };
    }

    /// <summary>As amostras de tempo: {mode, samples:[{name, hour, uw_tc_mod, interpolation_type}], regions}.</summary>
    public static JsonObject TimeSamples(XmlNode root)
    {
        var samples = new JsonArray();
        foreach (var s in root.Children.Where(s => s.Name == "sample"))
        {
            var m = new JsonObject();
            Modifier.AttrJson(s.Attrs, m);
            samples.Add(m);
        }
        var regions = new JsonArray();
        foreach (var r in root.Children.Where(s => s.Name == "region").Select(r => r.Attr("name")).OfType<string>()) regions.Add(r);
        return new JsonObject { ["mode"] = root.Attr("mode"), ["samples"] = samples, ["regions"] = regions };
    }
}
