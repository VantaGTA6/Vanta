#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Vanta.Games.GTA6.Integration.Timecycle;

// Port de SixNG (GPL-3.0), commit 9a248114: crates/sixng-core/src/timecycle.rs (Node, parse_xml, parse_xml_all, numbers, to_json). Ver Integration\World\NOTICE.md.

/// <summary>Elemento XML lido.</summary>
public sealed class XmlNode
{
    public string Name { get; set; } = "";
    public List<KeyValuePair<string, string>> Attrs { get; } = new();
    public List<XmlNode> Children { get; } = new();
    public string Text { get; set; } = "";

    public string? Attr(string k) { foreach (var a in Attrs) if (a.Key == k) return a.Value; return null; }
    public XmlNode? Child(string k) => Children.FirstOrDefault(c => c.Name == k);
}

/// <summary>
/// Leitor minimo dos XML do jogo: elementos, atributos, texto, comentarios, declaracoes e CDATA.
/// Nao usa System.Xml: uma entrada do common.rpf pode trazer varios documentos colados (`...&lt;/a&gt;&lt;?xml ...?&gt;...`).
/// </summary>
public static class XmlReaderLite
{
    static bool Ws(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';

    static string Unescape(string s) =>
        s.IndexOf('&') < 0 ? s : s.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");

    /// <summary>Primeiro elemento raiz, ou null.</summary>
    public static XmlNode? Parse(string src) => ParseAll(src)?.FirstOrDefault();

    /// <summary>Todos os elementos raiz de <paramref name="src"/>; null se o texto for malformado (tag sem fim, fechamento sobrando).</summary>
    public static List<XmlNode>? ParseAll(string src)
    {
        var s = src.TrimStart('\uFEFF');
        var stack = new List<XmlNode> { new() };
        int i = 0;
        while (i < s.Length)
        {
            if (s[i] != '<')
            {
                int j0 = s.IndexOf('<', i);
                if (j0 < 0) j0 = s.Length;
                var t = s[i..j0].Trim();
                if (t.Length > 0)
                {
                    var top = stack[^1];
                    if (top.Text.Length > 0) top.Text += " ";
                    top.Text += Unescape(t);
                }
                i = j0;
                continue;
            }
            if (string.CompareOrdinal(s, i, "<!--", 0, 4) == 0)
            {
                int e = s.IndexOf("-->", i, StringComparison.Ordinal);
                if (e < 0) return null;
                i = e + 3;
            }
            else if (string.CompareOrdinal(s, i, "<![CDATA[", 0, 9) == 0)
            {
                int e = s.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                if (e < 0) return null;
                stack[^1].Text += s[(i + 9)..e];
                i = e + 3;
            }
            else if (string.CompareOrdinal(s, i, "<?", 0, 2) == 0 || string.CompareOrdinal(s, i, "<!", 0, 2) == 0)
            {
                int e = s.IndexOf('>', i);
                if (e < 0) return null;
                i = e + 1;
            }
            else if (string.CompareOrdinal(s, i, "</", 0, 2) == 0)
            {
                int e = s.IndexOf('>', i);
                if (e < 0) return null;
                i = e + 1;
                if (stack.Count < 2) return null; // fechamento sem abertura
                var n = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                stack[^1].Children.Add(n);
            }
            else
            {
                int j = i + 1;
                while (j < s.Length && !Ws(s[j]) && s[j] != '>' && s[j] != '/') j++;
                var n = new XmlNode { Name = s[(i + 1)..j] };
                bool closed = false;
                while (true)
                {
                    while (j < s.Length && Ws(s[j])) j++;
                    if (j >= s.Length) return null;
                    if (s[j] == '>') { j++; break; }
                    if (s[j] == '/') { closed = true; j++; continue; }
                    int k0 = j;
                    while (j < s.Length && s[j] != '=' && !Ws(s[j]) && s[j] != '>') j++;
                    var key = s[k0..j];
                    while (j < s.Length && (Ws(s[j]) || s[j] == '=')) j++;
                    if (j >= s.Length) return null;
                    char q = s[j];
                    if (q == '"' || q == '\'')
                    {
                        int e = s.IndexOf(q, j + 1);
                        if (e < 0) return null;
                        // normalizacao de valor de atributo: quebras de linha e tabs viram espaco
                        var raw = s[(j + 1)..e].Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
                        n.Attrs.Add(new(key, Unescape(raw)));
                        j = e + 1;
                    }
                    else n.Attrs.Add(new(key, ""));
                }
                i = j;
                if (closed) stack[^1].Children.Add(n);
                else stack.Add(n);
            }
        }
        while (stack.Count > 1)
        {
            var n = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            stack[^1].Children.Add(n);
        }
        return stack[0].Children;
    }

    /// <summary>Numeros separados por espaco; null se algum token nao for numero (ou a lista for vazia).</summary>
    public static List<double>? Numbers(string t)
    {
        var parts = t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        var v = new List<double>(parts.Length);
        foreach (var p in parts)
        {
            if (!double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return null;
            v.Add(d);
        }
        return v;
    }

    /// <summary>Valor em f32 gravado com 6 casas: guarda como esta escrito.</summary>
    public static double Round6(double x) => Math.Round(x * 1e6, MidpointRounding.AwayFromZero) / 1e6;
    static JsonNode NumValue(double x) => JsonValue.Create(Round6(x));
    public static JsonArray NumsValue(IEnumerable<double> v) { var a = new JsonArray(); foreach (var x in v) a.Add(NumValue(x)); return a; }

    static JsonNode? Scalar(string t)
    {
        if (t == "true") return JsonValue.Create(true);
        if (t == "false") return JsonValue.Create(false);
        var v = Numbers(t);
        if (v == null) return JsonValue.Create(t);
        return v.Count == 1 ? NumValue(v[0]) : NumsValue(v);
    }

    static readonly string[] Xyzw = { "x", "y", "z", "w" };

    /// <summary>Elemento -> JSON para os arquivos de clima e nuvens: `value="..."` vira o valor, atributos x/y/z/w um array, `Item` uma lista, filhos repetidos um array, outros atributos chaves `@nome`.</summary>
    public static JsonNode? ToJson(XmlNode n)
    {
        if (n.Children.Count == 0)
        {
            if (n.Attrs.Count == 1 && n.Attrs[0].Key == "value" && n.Text.Length == 0) return Scalar(n.Attrs[0].Value);
            if (n.Attrs.Count > 0 && n.Text.Length == 0 && n.Attrs.Select((a, i) => i < 4 && Xyzw[i] == a.Key).All(x => x))
            {
                var v = new List<double>();
                bool ok = true;
                foreach (var a in n.Attrs)
                {
                    if (double.TryParse(a.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) v.Add(d); else { ok = false; break; }
                }
                if (ok) return NumsValue(v);
            }
            if (n.Attrs.Count == 0) return n.Text.Length == 0 ? null : Scalar(n.Text);
        }
        bool itemList = n.Children.Count > 0 && n.Children.All(c => c.Name.Equals("item", StringComparison.OrdinalIgnoreCase));
        if (itemList && n.Attrs.Count == 0)
        {
            var arr = new JsonArray();
            foreach (var c in n.Children) arr.Add(ToJson(c));
            return arr;
        }
        var m = new JsonObject();
        foreach (var a in n.Attrs) m["@" + a.Key] = Scalar(a.Value);
        if (n.Text.Length > 0) m["#text"] = Scalar(n.Text);
        foreach (var c in n.Children)
        {
            var v = ToJson(c);
            if (n.Children.Count(x => x.Name == c.Name) > 1)
            {
                if (m[c.Name] is not JsonArray a) { a = new JsonArray(); m[c.Name] = a; }
                a.Add(v);
            }
            else m[c.Name] = v;
        }
        return m;
    }
}
