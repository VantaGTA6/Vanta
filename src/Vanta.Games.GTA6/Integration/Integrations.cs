using System.IO;
using Vanta.Games.GTA6.Integration.Ai;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Physics;
using Vanta.Games.GTA6.Integration.Text;
using Vanta.Games.GTA6.Integration.Timecycle;
using Vanta.Games.GTA6.Integration.Water;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration;

/// <summary>
/// Ponto unico de registro das features do GTA VI. Ordem fixa por dependencia: Names, Toc, Materials (usa Names), Anim, Map, Ped.
/// <paramref name="dumpsDir"/> vem da Setting GTA6.SixngDumps (ver <see cref="GTA6Game.DumpsFolder"/>); pasta ausente nao lanca:
/// cada feature fica sem dados (Dictionary/Db/Dump = null) e o Vanta segue com o comportamento anterior.
/// </summary>
public static class Integrations
{
    public static JsonTocProvider Toc { get; private set; }

    /// <summary>Dumps and game folders of the last registration (null when not set).</summary>
    public static string DumpsDir { get; private set; }
    public static string GameDir { get; private set; }

    public static void RegisterAll(Rpf9FileManager manager, string dumpsDir, string gameDir, bool populateTree = false)
    {
        if (string.IsNullOrEmpty(dumpsDir) || !Directory.Exists(dumpsDir)) dumpsDir = null;
        DumpsDir = dumpsDir;
        GameDir = gameDir;
        new NamesIntegration { DumpsDir = dumpsDir }.Register(manager);
        // PopulateTree=false: o carving atual continua montando a arvore (nada muda); true troca por entradas do TOC.
        Toc = dumpsDir == null ? null : new JsonTocProvider(dumpsDir) { PopulateTree = populateTree };
        Rpf9File.TocProvider = Toc;
        // Explorer tree from the archive indices (Vanta's own, then imported ones): every entry with its recovered
        // name. Without an index for an archive it falls back to the TOC import and then to the quick carving.
        // VANTA_GTA6_INDEX_TREE=0 turns it off (the TOC/carving tests use that).
        var indexDirs = IndexStore.SearchDirs(dumpsDir);
        if (System.Environment.GetEnvironmentVariable("VANTA_GTA6_INDEX_TREE") != "0" && indexDirs.Count > 0)
            Rpf9File.TocProvider = new ArchiveIndexTree(indexDirs, Toc);
        new MaterialsIntegration { DumpsDir = dumpsDir }.Register(manager);
        new AnimIntegration().Register(manager);
        new MapIntegration { DumpsDir = dumpsDir }.Register(manager);
        new PedIntegration { DumpsDir = dumpsDir, GameDir = gameDir }.Register(manager);
        new TextIntegration { DumpsDir = dumpsDir, GameDir = gameDir }.Register(manager);
        new TimecycleIntegration { DumpsDir = dumpsDir, GameDir = gameDir }.Register(manager);
        new PhysicsIntegration().Register(manager);
        new AiIntegration { GameDir = gameDir }.Register(manager);
        new WaterIntegration { DumpsDir = dumpsDir, GameDir = gameDir }.Register(manager);
    }
}
