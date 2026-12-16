using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>
/// Referencia gerada pelo SixNG (<c>sixng outfit player_story000_00 --look 0 --hair</c>, <c>sixng ped-look</c>,
/// <c>sixng ped-variations</c>) em <c>SIXNG_DUMPS\ped_ref</c>. Sem esses arquivos os testes viram Skip.
/// </summary>
public static class PedRef
{
    public static string Dir => Path.Combine(TestEnv.DumpsDir, "ped_ref");

    public static string Path_(string name) => Path.Combine(Dir, name);

    public static void Require(string name)
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(Path_(name)), $"Referencia ausente: {Path_(name)}");
    }

    public static JsonDocument Json(string name)
    {
        Require(name);
        var text = File.ReadAllText(Path_(name));
        // a saida do sixng pode ter linhas de progresso antes do JSON
        var line = text.Split('\n').Select(l => l.Trim().TrimStart('\uFEFF')).FirstOrDefault(l => l.StartsWith("{") || l.StartsWith("[")) ?? text;
        return JsonDocument.Parse(line);
    }

    public sealed record HairPiece(string Name, long Offset, int Guides, int PointsPerStrand, int Stored, int Written, string Slot);

    /// <summary>As pecas de cabelo que o SixNG escreveu para a Lucia (nome <c>slot_&lt;offset hex&gt;</c>).</summary>
    public static List<HairPiece> LuciaHair()
    {
        using var d = Json("outfit.log");
        var pieces = d.RootElement.GetProperty("result").GetProperty("hair").GetProperty("pieces");
        return pieces.EnumerateArray().Select(p =>
        {
            var n = p.GetProperty("name").GetString()!;
            return new HairPiece(n, Convert.ToInt64(n[(n.LastIndexOf('_') + 1)..], 16), p.GetProperty("guides").GetInt32(),
                p.GetProperty("points_per_strand").GetInt32(), p.GetProperty("stored").GetInt32(), p.GetProperty("written").GetInt32(),
                p.GetProperty("slot").GetString()!);
        }).ToList();
    }

    /// <summary>Entradas de <c>grooms_packs.json</c> (indice do SixNG) por offset.</summary>
    public static Dictionary<long, JsonElement> GroomIndex()
    {
        var path = Path.Combine(TestEnv.DumpsDir, "..", "..", "tools", "SixNG", "work", "index", "grooms_packs.json");
        Skip.IfNot(File.Exists(path), $"Indice do SixNG ausente: {path}");
        var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        return doc.RootElement.EnumerateArray().ToDictionary(e => e.GetProperty("off").GetInt64(), e => e);
    }

    /// <summary>Nomes de drawable (entradas rageobj com nome) do indice <c>packs.json</c> do SixNG.</summary>
    public static List<string> PackDrawableNames(string packsJson)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(packsJson));
        var names = new List<string>();
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
            if (e.TryGetProperty("kind", out var k) && k.GetString() == "rageobj" && e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                names.Add(n.GetString()!);
        return names;
    }
}
