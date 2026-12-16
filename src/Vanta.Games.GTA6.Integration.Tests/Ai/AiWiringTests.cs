#nullable enable
using System.Linq;
using Vanta.Games.GTA6.Integration.Ai;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ai;

/// <summary>
/// Fiacao: o gerenciador sai de new GTA6Game().CreateFileManager() (caminho do produto) e a feature Ai se registra nele.
/// shortcut: Integrations.RegisterAll ainda nao chama AiIntegration, entao o teste registra a mao.
/// </summary>
[Collection("Ai")] // AiIntegration guarda estado estatico: nao roda em paralelo
public class AiWiringTests
{
    [SkippableFact]
    public void RegisteredOnTheProductFileManager_LoadsATileFoundByTheToc()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Rpf9FileManager m;
        lock (typeof(AiWiringTests))
        {
            GTA6Game.GameFolderSetting.Set(TestEnv.GameDir);
            GTA6Game.DumpsFolderSetting.Set(TestEnv.DumpsDir);
            m = (Rpf9FileManager)new GTA6Game().CreateFileManager();
        }
        Assert.NotNull(m);
        var ai = new AiIntegration { GameDir = TestEnv.GameDir };
        Assert.Equal("Ai", ai.Name);
        ai.Register(m);
        Assert.NotNull(AiIntegration.NavMeshesArchive);
        Assert.NotNull(AiIntegration.LevelsArchive);

        // Use the reference TOC to locate the tile, then load it through the product integration.
        var toc = new JsonTocProvider(TestEnv.DumpsDir).Get("navmeshes.rpf");
        Assert.Contains(0x1001e5010L, AiIntegration.ResourceOffsets(toc));
        var t = AiIntegration.LoadTile(0x1001e5010L);
        Assert.NotNull(t);
        Assert.Equal(554, t!.RoadPolygons);
        Assert.Equal(25132, t.Polys.Count);
    }

    [Fact]
    public void WithoutGameDir_NothingIsRegistered()
    {
        new AiIntegration { GameDir = @"Z:\nao_existe" }.Register(null!);
        Assert.Null(AiIntegration.NavMeshesArchive);
        Assert.Null(AiIntegration.LevelsArchive);
        Assert.Null(AiIntegration.LoadTile(0x1001e5010L));
        Assert.Null(AiIntegration.LoadPaths(0, 0));
    }
}
