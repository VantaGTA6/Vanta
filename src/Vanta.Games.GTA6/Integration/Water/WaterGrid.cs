#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Vanta.Games.GTA6.Integration.Timecycle;

namespace Vanta.Games.GTA6.Integration.Water;

// Port de SixNG (GPL-3.0), commit 9a248114: crates/sixng-core/src/water.rs (Grid, string_order, height_m, shore_b, HEIGHT_*). Ver Integration\World\NOTICE.md.

/// <summary>
/// Um documento `GridAtlasInfo` do common.rpf. As quatro grades (`waterfogatlas`, `waterfogatlas2`, `WaterSystemHeightMap`, `shorelinegrid1`) dividem a mesma caixa:
/// `origin` e o CENTRO de uma caixa width x height (16384 x 33792 m em torno de (-5120, 7680): x -13312..3072, y -9216..24576), cortada em celulas de `tileSize` (512 m):
/// 32 colunas por 66 linhas. A celula n e linha * colunas + coluna, contada do canto noroeste (linha 0 = borda norte).
/// </summary>
public sealed class WaterGrid
{
    public string Client { get; init; } = "";
    public string Prefix { get; init; } = "";
    /// <summary>Nome da textura de tile (`tileTextureNameSuffix`).</summary>
    public string Suffix { get; init; } = "";
    public string Fallback { get; init; } = "";
    /// <summary>Centro da caixa (x, y).</summary>
    public float[] Origin { get; init; } = new float[2];
    public float Width { get; init; }
    public float Height { get; init; }
    public float Tile { get; init; }
    public float StreamRadius { get; init; }

    static float? Val(XmlNode n, string k) =>
        n.Child(k)?.Attr("value") is { } s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    static string Text(XmlNode n, string k) => n.Child(k)?.Text.Trim() ?? "";

    /// <summary>Le um elemento `GridAtlasInfo`; null se nao for um ou se faltar campo / a grade for vazia.</summary>
    public static WaterGrid? FromNode(XmlNode n)
    {
        if (n.Name != "GridAtlasInfo") return null;
        var o = n.Child("origin");
        if (o == null) return null;
        if (!float.TryParse(o.Attr("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out var ox) ||
            !float.TryParse(o.Attr("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out var oy)) return null;
        if (Val(n, "width") is not { } w || Val(n, "height") is not { } h || Val(n, "tileSize") is not { } t) return null;
        var g = new WaterGrid
        {
            Client = Text(n, "clientSystemName"),
            Prefix = Text(n, "tileTextureNamePrefix"),
            Suffix = Text(n, "tileTextureNameSuffix"),
            Fallback = Text(n, "globalFallbackTextureName"),
            Origin = new[] { ox, oy },
            Width = w,
            Height = h,
            Tile = t,
            StreamRadius = Val(n, "streamRadius") ?? 0f,
        };
        return g.Tile > 0 && g.Cols > 0 && g.Rows > 0 ? g : null;
    }

    public int Cols => (int)MathF.Round(Width / Tile, MidpointRounding.AwayFromZero);
    public int Rows => (int)MathF.Round(Height / Tile, MidpointRounding.AwayFromZero);
    public int Cells => Cols * Rows;

    /// <summary>Caixa do mundo: min x, min y, max x, max y.</summary>
    public float[] WorldBox()
    {
        float hw = Width / 2f, hh = Height / 2f;
        return new[] { Origin[0] - hw, Origin[1] - hh, Origin[0] + hw, Origin[1] + hh };
    }

    /// <summary>(coluna, linha) de uma celula, linha 0 no norte.</summary>
    public (int Col, int Row) ColRow(int cell) => (cell % Cols, cell / Cols);

    /// <summary>Caixa do mundo de uma celula: min x, min y, max x, max y.</summary>
    public float[] CellBox(int cell)
    {
        var (c, r) = ColRow(cell);
        var b = WorldBox();
        float x0 = b[0] + c * Tile;
        float y1 = b[3] - r * Tile;
        return new[] { x0, y1 - Tile, x0 + Tile, y1 };
    }

    /// <summary>Celula que contem o ponto do mundo (x, y), ou null se fora da grade.</summary>
    public int? CellAt(float x, float y)
    {
        var b = WorldBox();
        float c = MathF.Floor((x - b[0]) / Tile), r = MathF.Floor((b[3] - y) / Tile);
        return c >= 0 && r >= 0 && (int)c < Cols && (int)r < Rows ? (int)r * Cols + (int)c : null;
    }

    /// <summary>Celulas 0..n-1 na ordem em que seus nomes decimais ordenam como texto ("1000" &lt; "1001" &lt; ... &lt; "2111" &lt; "800" &lt; ... &lt; "999").</summary>
    public static int[] StringOrder(int n) => Enumerable.Range(0, n).OrderBy(c => c.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal).ToArray();
}

public static class WaterMath
{
    public const float HeightZero = 0.5f;
    public const float HeightRangeM = 1600f;

    /// <summary>Altura em metros de um texel do mapa de altura (R16_UNORM em 0..1): (v - 0.5) * 1600; 0.5 e o nivel do mar.</summary>
    public static float HeightM(float v) => (v - HeightZero) * HeightRangeM;

    /// <summary>
    /// Canal B de um texel da grade de costa: grupo de onda nos 2 bits de cima e distancia na faixa abaixo. Grupos 0..2: 64 * grupo + 63 * distancia;
    /// grupo 3: 192 + 32 * flag + 31 * distancia.
    /// </summary>
    public static (int Group, bool Flag, float Distance) ShoreB(byte b)
    {
        int g = b >> 6;
        return g < 3 ? (g, false, (b & 63) / 63f) : (3, (b & 32) != 0, (b & 31) / 31f);
    }
}
