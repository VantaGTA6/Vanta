#nullable enable
using System;
using System.IO;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Text;

/// <summary>
/// Texto localizado do jogo (data.rpf). Sem jogo ou sem o toc_data.json dos dumps, <see cref="Catalog"/> fica null e nada muda.
/// Registrada por Integrations.RegisterAll.
/// </summary>
public sealed class TextIntegration : IGta6Integration
{
    public string Name => "Text";

    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");

    public static TextCatalog? Catalog { get; private set; }

    public void Register(Rpf9FileManager manager)
    {
        Catalog = null;
        if (string.IsNullOrEmpty(DumpsDir) || string.IsNullOrEmpty(GameDir)) return;
        var path = Path.Combine(GameDir, "data.rpf");
        if (!File.Exists(path)) return;
        var toc = new JsonTocProvider(DumpsDir).Get("data.rpf");
        if (toc != null) Catalog = new TextCatalog(path, toc);
    }
}
