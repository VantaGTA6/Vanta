#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Ai;

/// <summary>
/// Feature 08: navmesh (navmeshes.rpf) e grafo de ruas/paths (levels.rpf). So leitor: nenhum consumidor no motor
/// Register so guarda os caminhos dos archives; nao le nada no registro.
/// </summary>
public sealed class AiIntegration : IGta6Integration
{
    public string Name => "Ai";

    /// <summary>Pasta do jogo (a que contem navmeshes.rpf e levels.rpf).</summary>
    public string? GameDir { get; set; }

    public static string? NavMeshesArchive { get; private set; }
    public static string? LevelsArchive { get; private set; }

    public void Register(Rpf9FileManager manager)
    {
        NavMeshesArchive = LevelsArchive = null;
        if (string.IsNullOrEmpty(GameDir) || !Directory.Exists(GameDir)) return;
        var n = Path.Combine(GameDir, "navmeshes.rpf");
        var l = Path.Combine(GameDir, "levels.rpf");
        if (File.Exists(n)) NavMeshesArchive = n;
        if (File.Exists(l)) LevelsArchive = l;
    }

    /// <summary>Offsets de recurso (offset do TOC + base da tabela + 0x10) de todas as entradas de recurso do TOC; candidatos a tile.</summary>
    public static IEnumerable<long> ResourceOffsets(TocArchive toc)
    {
        foreach (var t in toc.Tables)
            foreach (var e in t.Entries)
                if (e.ResourceType.HasValue && !e.IsProtected)
                    yield return (long)(t.Base + e.Offset) + 0x10;
    }

    public static NavMeshTile? LoadTile(long offset) =>
        NavMeshesArchive is null ? null : NavMeshTile.Load(NavMeshesArchive, offset);

    /// <summary>
    /// Le o grafo de ruas a partir dos recursos de levels.rpf (offsets de recurso): o dos nos, o das ligacoes e, opcional, o das juncoes.
    /// shortcut: os tres offsets vem de fora (o SixNG os acha varrendo os 188 mil recursos de levels.rpf; aqui nao ha indice).
    /// Subir para uma varredura do TOC com Meta7a se o jogo precisar achar sozinho (ver 08_ai.md).
    /// </summary>
    public static PathGraphData? LoadPaths(long nodeOffset, long linkOffset, long? junctionOffset = null)
    {
        if (LevelsArchive is null) return null;
        var nodes = PathGraph.Nodes(PedResource.Load(LevelsArchive, nodeOffset, sysOnly: true));
        var recs = PathGraph.LinkRecords(PedResource.Load(LevelsArchive, linkOffset, sysOnly: true));
        var links = PathGraph.Links(nodes, recs, out int bad);
        var junctions = new List<Junction>();
        if (junctionOffset is long jo)
        {
            // a pagina de sistema da juncao vai pelos dois streams (as luzes das fases ficam no segundo): le tudo como sys, como read_entry do SixNG
            var w = PedResource.Load(LevelsArchive, jo);
            var all = new byte[w.Sys.Length + w.Gfx.Length];
            Buffer.BlockCopy(w.Sys, 0, all, 0, w.Sys.Length);
            Buffer.BlockCopy(w.Gfx, 0, all, w.Sys.Length, w.Gfx.Length);
            junctions = PathGraph.Junctions(new PedResource { Sys = all }, nodes);
        }
        return new PathGraphData(nodes, links, bad, junctions);
    }
}

public sealed record PathGraphData(List<PathNode> Nodes, List<PathLink> Links, int UnresolvedLinks, List<Junction> Junctions);