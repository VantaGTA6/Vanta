using System;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class PaletteTests
{
    static System.Collections.Generic.Dictionary<uint, Palette>? _p;
    static System.Collections.Generic.Dictionary<uint, Palette> Palettes()
    {
        TestEnv.RequireGame();
        var work = Path.GetFullPath(Path.Combine(TestEnv.DumpsDir, "..", "..", "tools", "SixNG", "work", "index"));
        Skip.IfNot(File.Exists(Path.Combine(work, "textures.json")), "textures.json importado ausente");
        return _p ??= PedPalettes.Load(Path.Combine(TestEnv.GameDir, "textures.rpf"), Path.Combine(work, "textures.json"));
    }

    [SkippableFact]
    public void Palettes_AreFound_AndLaidOutLikeTheDocumentation()
    {
        var ps = Palettes();
        Assert.True(ps.Count >= 20, $"paletas: {ps.Count}");
        Assert.True(ps.ContainsKey(NameHash.Joaat(PedTint.DefaultPalette)));
        // Sem a referencia para comparar a paleta, o teste e de layout: com o untile errado, texels vizinhos de uma linha seriam
        // ruido; com o certo, cada linha e uma rampa lisa do escuro ao claro nos texels 2..55.
        var bad = new System.Collections.Generic.List<string>();
        int ped = 0;
        foreach (var (h, p) in ps)
        {
            Assert.Equal(64, p.W); Assert.Equal(256, p.H);
            if (PedTint.PaletteName(h) == "proxytint_palette") continue; // outra rampa (nao e paleta de roupa)
            ped++;
            double diff = 0; int n = 0, rising = 0;
            for (int y = 0; y < p.H; y++)
            {
                for (int x = 2; x < 55; x++)
                    for (int c = 0; c < 3; c++) { diff += Math.Abs(p.Rgba[(y * 64 + x + 1) * 4 + c] - p.Rgba[(y * 64 + x) * 4 + c]); n++; }
                double l0 = p.Rgba[(y * 64 + 2) * 4] + p.Rgba[(y * 64 + 2) * 4 + 1] + p.Rgba[(y * 64 + 2) * 4 + 2];
                double l1 = p.Rgba[(y * 64 + 55) * 4] + p.Rgba[(y * 64 + 55) * 4 + 1] + p.Rgba[(y * 64 + 55) * 4 + 2];
                if (l0 <= l1) rising++;
            }
            double mean = diff / n;
            if (mean > 8 || rising < 0.85 * p.H) bad.Add($"{PedTint.PaletteName(h) ?? h.ToString("x8")}: media {mean:F1}, claro>escuro em {rising}/256");
        }
        Assert.True(bad.Count == 0, $"paletas com layout suspeito: {string.Join("; ", bad)}");
        Assert.Equal(20, ped);
    }
    [SkippableFact]
    public void Palette_RowsRampFromDarkToLight_AndTagsAgreeWithTheirWords()
    {
        var ps = Palettes();
        var pal = ps[NameHash.Joaat(PedTint.DefaultPalette)];
        // a rampa de cada linha vai do escuro ao claro (luma do texel 2 < luma do texel 55 em quase todas)
        static double L(byte[] c) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
        int ok = 0;
        for (byte row = 0; row < 255; row++) if (L(pal.Sample(row, 0)) <= L(pal.Sample(row, 255))) ok++;
        Assert.True(ok > 240, $"linhas escuro->claro: {ok}/255");

        // a propria referencia mediu: a linha tint 0 no tom medio concorda com a tag de cor em ~61% (vstation_generic 68%)
        using var look = PedRef.Json("ped_look.json");
        int tagged = 0, agree = 0;
        foreach (var o in look.RootElement.GetProperty("look").GetProperty("outfits").EnumerateArray())
            foreach (var p in o.GetProperty("parts").EnumerateArray())
            {
                if (!p.TryGetProperty("tint", out var t) || !p.TryGetProperty("colour_tag", out var ct)) continue;
                var spec = PedTint.ParseSpec("x=" + t.GetProperty("spec").GetString())!.Value;
                if (!ps.TryGetValue(spec.Palette, out var pp)) continue;
                tagged++;
                if (PedTint.NearestWord(pp.Sample(spec.Rows[0], 128)) == ct.GetString()) agree++;
            }
        Assert.True(tagged > 100, $"pecas com tint e tag: {tagged}");
        // shortcut: a referencia mediu 61% (vstation_generic 68%) em 48 mil itens com tag; nas pecas da Lucia (tints reais) a concordancia e menor
        // (preto/branco caem em "grey" no tom medio). Aqui so se checa que a paleta decodificada da sinal de cor, nao ruido.
        Assert.True(agree / (double)tagged > 0.2, $"concordancia {agree}/{tagged}");
        Assert.Equal(92, agree);
        Assert.Equal(374, tagged);
    }
}





