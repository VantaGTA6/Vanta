#nullable enable
using System;
using System.IO;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Text;

/// <summary>
/// Localized game text (data.rpf). The tables are found on first use of <see cref="Catalog"/>: from the archive index
/// of data.rpf, or, without one, from an imported table of contents (toc_data.json) when a dumps folder is set.
/// Without the game or either source, <see cref="Catalog"/> is null. Registered by Integrations.RegisterAll.
/// </summary>
public sealed class TextIntegration : IGta6Integration
{
    public string Name => "Text";

    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");

    static readonly object Gate = new();
    static string? _gameDir, _dumpsDir;
    static bool _resolved;
    static TextCatalog? _catalog;

    /// <summary>The text tables of data.rpf, found on first use (a second or two); null without the game or an index.</summary>
    public static TextCatalog? Catalog
    {
        get
        {
            lock (Gate)
            {
                if (!_resolved)
                {
                    _resolved = true;
                    _catalog = Open(_gameDir, _dumpsDir);
                }
                return _catalog;
            }
        }
    }

    public void Register(Rpf9FileManager manager)
    {
        lock (Gate)
        {
            _gameDir = GameDir;
            _dumpsDir = DumpsDir;
            _resolved = false;
            _catalog = null;
        }
    }

    /// <summary>The catalog of data.rpf in <paramref name="gameDir"/>: archive index first, then the imported table of contents.</summary>
    public static TextCatalog? Open(string? gameDir, string? dumpsDir)
    {
        if (string.IsNullOrEmpty(gameDir)) return null;
        var path = Path.Combine(gameDir, "data.rpf");
        if (!File.Exists(path)) return null;
        var ix = ArchiveIndexes.Get("data.rpf", path, dumpsDir);
        if (ix != null) return new TextCatalog(path, ix);
        if (string.IsNullOrEmpty(dumpsDir)) return null;
        var toc = new JsonTocProvider(dumpsDir).Get("data.rpf");
        return toc != null ? new TextCatalog(path, toc) : null;
    }
}
