#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Vanta.Games.GTA6.Integration.Timecycle;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Water;

// Port de SixNG (GPL-3.0), commit 9a248114: crates/sixng-core/src/water.rs (xml_docs, grids, timecycle_keys, settings_json, SETTINGS_ROOTS). Ver Integration\World\NOTICE.md.

/// <summary>Um tile de uma camada de agua: dicionario de texturas (id "textures.rpf@..."), posicao na ordem guardada e celula (null se nao colocado).</summary>
public sealed record WaterTile(int StoredIndex, string Entry, int? Cell);

/// <summary>Dados de agua do common.rpf: as grades (`GridAtlasInfo`), os ajustes (oceano, ondas de costa) e as chaves `water_*` do timecycle.</summary>
public sealed class WaterData
{
    public static readonly string[] SettingsRoots = { "OceanSimPresets", "OceanWaveCalmingCurves", "PatchConstants", "ShoreWavePlacementData", "EnvironmentalWaterDisturbManager" };

    /// <summary>Origem do documento ("common.rpf@206000#1" no SixNG; no TOC os documentos colados viram entradas proprias) e a grade.</summary>
    public List<(string Source, WaterGrid Grid)> Grids { get; } = new();
    /// <summary>Raiz, origem e JSON de cada documento de ajustes.</summary>
    public List<(string Root, string Source, JsonNode? Json)> Settings { get; } = new();
    /// <summary>Chaves `water_*` do timecycle (ver <see cref="TimecycleKeys"/>).</summary>
    public JsonObject? Keys { get; set; }

    public WaterGrid? Grid(string client) => Grids.Select(g => g.Grid).FirstOrDefault(g => g.Client.Equals(client, StringComparison.OrdinalIgnoreCase));

    /// <summary>Todo elemento raiz das entradas XML, com a origem (id da entrada ou "id#n" para o n-esimo documento colado), em ordem de offset.</summary>
    public static List<(string Source, XmlNode Root)> XmlDocs(IEnumerable<(string Id, byte[] Data)> entries)
    {
        var docs = new List<(long Off, string Source, XmlNode Root)>();
        foreach (var (id, data) in entries)
        {
            if (!TimecycleDecoder.LooksLikeXml(data)) continue;
            var roots = XmlReaderLite.ParseAll(Encoding.UTF8.GetString(data)) ?? new();
            long off = Convert.ToInt64(id[(id.LastIndexOf('@') + 1)..], 16);
            for (int n = 0; n < roots.Count; n++) docs.Add((off, n == 0 ? id : $"{id}#{n}", roots[n]));
        }
        return docs.OrderBy(d => d.Off).ThenBy(d => d.Source, StringComparer.Ordinal).Select(d => (d.Source, d.Root)).ToList();
    }

    public static WaterData FromDocs(IReadOnlyList<(string Source, XmlNode Root)> docs)
    {
        var w = new WaterData();
        foreach (var (s, n) in docs)
        {
            if (WaterGrid.FromNode(n) is { } g) w.Grids.Add((s, g));
            if (SettingsRoots.Contains(n.Name)) w.Settings.Add((n.Name, s, XmlReaderLite.ToJson(n)));
        }
        return w;
    }

    /// <summary>
    /// Chaves `water_*` do timecycle: toda variavel `water_*` dos ciclos de clima (por ciclo e regiao, um numero por amostra de tempo) e dos modificadores que
    /// definem alguma (valor e keyframes dos animados). Usa o resultado de <see cref="TimecycleDecoder.Decode"/> (feature Timecycle).
    /// </summary>
    public static JsonObject TimecycleKeys(DecodedTimecycle d)
    {
        static JsonObject Filt(JsonNode? o)
        {
            var r = new JsonObject();
            if (o is JsonObject m) foreach (var (k, v) in m) if (k.StartsWith("water_", StringComparison.Ordinal)) r[k] = v?.DeepClone();
            return r;
        }
        var cycles = new JsonArray();
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var c in d.Cycles)
        {
            var j = c.Cycle.ToJson();
            var regions = new JsonObject();
            foreach (var (k, v) in j["regions"]!.AsObject())
            {
                var f = Filt(v);
                regions[k] = f;
                foreach (var kk in f.Select(x => x.Key)) names.Add(kk);
            }
            cycles.Add(new JsonObject { ["name"] = c.Cycle.Name, ["file"] = c.File, ["regions"] = regions });
        }
        var mods = new JsonArray();
        foreach (var m in d.Modifiers)
        {
            var j = m.Modifier.ToJson();
            var vars = Filt(j["vars"]);
            var axes = new JsonArray();
            if (j["axes"] is JsonArray aa)
                foreach (var x in aa)
                {
                    var v = Filt(x!["vars"]);
                    if (v.Count == 0) continue;
                    axes.Add(new JsonObject { ["control_value"] = x["control_value"]?.DeepClone(), ["blend_type"] = x["blend_type"]?.DeepClone(), ["keyframe_t_value"] = x["vars"]?["keyframe_t_value"]?.DeepClone(), ["vars"] = v });
                    foreach (var kk in v.Select(q => q.Key)) names.Add(kk);
                }
            if (vars.Count == 0 && axes.Count == 0) continue;
            foreach (var kk in vars.Select(q => q.Key)) names.Add(kk);
            mods.Add(new JsonObject { ["name"] = m.Modifier.Name, ["file"] = m.File, ["vars"] = vars, ["axes"] = axes });
        }
        var hours = new JsonArray();
        if (d.Time?["samples"] is JsonArray samples) foreach (var s in samples) hours.Add(s?["hour"]?.DeepClone());
        var vn = new JsonArray();
        foreach (var n in names) vn.Add(n);
        return new JsonObject { ["hours"] = hours, ["variables"] = vn, ["cycles"] = cycles, ["modifiers"] = mods };
    }

    /// <summary>
    /// Posicionamento por celulas sem decodificar pixels: o archive guarda os tiles em ordem de nome, que poe as celulas na ordem de string decimal
    /// (<see cref="WaterGrid.StringOrder"/>). Uma camada cujos tiles cobrem uma faixa continua de celulas (a nevoa: 800..2111) tem o tile i na i-esima celula da faixa.
    /// shortcut: so vale para faixas continuas; os mapas de altura e de costa tem celulas esparsas e o SixNG as acha comparando pixels com a textura de reserva (nao portado).
    /// </summary>
    public static int[] StringOrderRun(WaterGrid g, int firstCell, int lastCell) => WaterGrid.StringOrder(g.Cells).Where(c => c >= firstCell && c <= lastCell).ToArray();

    /// <summary>A ordem guardada dos tiles colocados e estritamente crescente na ordem de string decimal das suas celulas (propriedade em que o alinhamento do SixNG se apoia).</summary>
    public static bool IsMonotoneInStringOrder(WaterGrid g, IEnumerable<WaterTile> tiles)
    {
        var rank = new Dictionary<int, int>();
        var order = WaterGrid.StringOrder(g.Cells);
        for (int i = 0; i < order.Length; i++) rank[order[i]] = i;
        int prev = -1;
        foreach (var t in tiles.Where(t => t.Cell != null).OrderBy(t => t.StoredIndex))
        {
            int r = rank[t.Cell!.Value];
            if (r <= prev) return false;
            prev = r;
        }
        return true;
    }

    /// <summary>Le os `tile_records` de um `cells.json` / `*_tiles.json` do `sixng water -o` (referencia do SixNG).</summary>
    public static List<WaterTile> ReadTiles(string jsonPath)
    {
        var root = JsonNode.Parse(File.ReadAllText(jsonPath, Encoding.UTF8))!;
        return ParseTiles(root["tile_records"]!.AsArray());
    }

    public static List<WaterTile> ParseTiles(JsonArray records) =>
        records.Select(r => new WaterTile((int)(long)r!["stored_index"]!, (string)r["entry"]!, r["cell"] == null ? null : (int)(long)r["cell"]!)).ToList();
}

/// <summary>
/// Agua (common.rpf): grades, ajustes e chaves de timecycle. Leitor, sem decodificar pixels: o BC6H (nevoa), o R16 (altura) e o B8G8R8A8 (costa) estao em paginas SW_4KB_S
/// do gfx10 e ficam com o SixNG. Sem jogo ou TOC, <see cref="Data"/> fica null.
/// </summary>
public sealed class WaterIntegration : IGta6Integration
{
    public string Name => "Water";

    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");

    public static WaterData? Data { get; private set; }

    string? _archive;
    TocArchive? _toc;

    public void Register(Rpf9FileManager manager)
    {
        Data = null;
        _archive = null;
        _toc = null;
        if (string.IsNullOrEmpty(DumpsDir) || string.IsNullOrEmpty(GameDir)) return;
        var path = Path.Combine(GameDir, "common.rpf");
        if (!File.Exists(path)) return;
        _toc = new JsonTocProvider(DumpsDir).Get("common.rpf");
        if (_toc != null) _archive = path;
    }

    /// <summary>Le grades, ajustes e chaves de agua (alguns segundos). Null se o Register nao achou jogo/TOC.</summary>
    public WaterData? Load()
    {
        if (_archive == null || _toc == null) return null;
        var entries = TimecycleIntegration.ReadXmlEntries(_archive, _toc);
        var w = WaterData.FromDocs(WaterData.XmlDocs(entries));
        w.Keys = WaterData.TimecycleKeys(TimecycleDecoder.Decode(entries));
        return Data = w;
    }
}
