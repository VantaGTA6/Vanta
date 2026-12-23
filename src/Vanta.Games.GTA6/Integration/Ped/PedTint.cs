using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

// A Palette e construida
// a partir de RGBA ja decodificado (<see cref="PedTint.Untile"/> destila o layout Gfx10 SW_4KB_S).

/// <summary>Tint de uma peca de roupa: paleta (joaat do nome da textura) e as tres linhas de tint (255 = desligado).</summary>
public sealed record Tint(uint Palette, byte[] Rows, uint Item, bool DefaultPalette)
{
    /// <summary>Valor de <c>outfit --tint</c>: <c>&lt;paleta hex&gt;:&lt;r0&gt;.&lt;r1&gt;.&lt;r2&gt;</c>.</summary>
    public string Spec => $"{Palette:x8}:{Rows[0]}.{Rows[1]}.{Rows[2]}";
}

/// <summary>Um item de uma cadeia (item, depois os pais): id, hash da paleta e bytes de tint.</summary>
public readonly record struct ChainItem(uint Id, uint Palette, byte[] Rows);

/// <summary>Paleta decodificada: <c>W</c> x <c>H</c> RGBA8 sRGB, linha a linha.</summary>
public sealed class Palette
{
    public int W, H;
    public byte[] Rgba = Array.Empty<byte>();

    /// <summary>A linha <paramref name="row"/> no tom <paramref name="v"/> (0..255), interpolada entre texels da rampa.</summary>
    public byte[] Sample(byte row, byte v)
    {
        int y = Math.Min((int)row, H - 1);
        float x = PedTint.Ramp.First + v * (PedTint.Ramp.Last - PedTint.Ramp.First) / 255f;
        int x0 = (int)MathF.Floor(x);
        float f = x - MathF.Floor(x);
        byte[] Px(int xx)
        {
            int o = (y * W + Math.Min(xx, W - 1)) * 4;
            return new[] { Rgba[o], Rgba[o + 1], Rgba[o + 2] };
        }
        var a = Px(x0);
        var b = Px(x0 + 1);
        return new[] { 0, 1, 2 }.Select(k => (byte)MathF.Round(a[k] + (b[k] - a[k]) * f, MidpointRounding.AwayFromZero)).ToArray();
    }
}

public static class PedTint
{
    /// <summary>Slot do mapa de dados cuja G e o tom.</summary>
    public const string ShadeParam = "739e3d0d";
    public const string DefaultPalette = "ped_tint_vstation_generic";
    /// <summary>Primeiro e ultimo texel da rampa de cor de uma linha.</summary>
    public static readonly (int First, int Last) Ramp = (2, 55);

    public static readonly string[] Names =
    {
        "ped_tint_generic_clean", "ped_tint_generic_desaturated", "ped_tint_generic_vibrant",
        "ped_tint_garment_clean", "ped_tint_garment_desaturated", "ped_tint_garment_vibrant",
        "ped_tint_hair", "ped_tint_vstation_generic", "ped_tint_vstation_generic_desat",
        "ped_tint_vstation_special", "ped_tint_vstation_special_desat",
        "ped_tint_vstation_master1", "ped_tint_vstation_master2", "ped_tint_vstation_master3", "ped_tint_vstation_master4",
        "animal_tint_generic", "animal_tint_generic_1", "animal_tint_vibrant", "animal_tint_vibrant_1", "animal_tint_desaturated",
        "proxytint_palette",
    };

    public static string? PaletteName(uint h) => Names.FirstOrDefault(n => NameHash.Joaat(n) == h);

    /// <summary>Tint de um item pela cadeia: o primeiro cujos bytes nao sejam 255,255,255 (herda) nem 0,0,0 (nao definido).</summary>
    public static Tint? Resolve(IReadOnlyList<ChainItem> chain)
    {
        foreach (var c in chain)
        {
            if (c.Rows.All(b => b == 255) || c.Rows.All(b => b == 0)) continue;
            bool def = c.Palette == 0;
            return new Tint(def ? NameHash.Joaat(DefaultPalette) : c.Palette, c.Rows, c.Id, def);
        }
        return null;
    }

    /// <summary>Valores de <c>--tint</c>: <c>&lt;drawable&gt;=&lt;paleta hex&gt;:&lt;r0&gt;.&lt;r1&gt;.&lt;r2&gt;</c>.</summary>
    public static (string Name, uint Palette, byte[] Rows)? ParseSpec(string s)
    {
        int eq = s.IndexOf('=');
        if (eq < 0) return null;
        var v = s[(eq + 1)..];
        int c = v.IndexOf(':');
        if (c < 0) return null;
        var pal = v[..c].Trim();
        if (pal.StartsWith("0x")) pal = pal[2..];
        if (!uint.TryParse(pal, System.Globalization.NumberStyles.HexNumber, null, out var p)) return null;
        var parts = v[(c + 1)..].Split('.');
        if (parts.Length != 3) return null;
        var rows = new byte[3];
        for (int i = 0; i < 3; i++) if (!byte.TryParse(parts[i].Trim(), out rows[i])) return null;
        return (s[..eq].Trim(), p, rows);
    }

    /// <summary>Destila uma paleta Gfx10 SW_4KB_S (um mip, texels de 4 bytes).</summary>
    public static byte[] Untile(byte[] raw, int w, int h)
    {
        // gfx10.rs: SW_4KB_S, texels de 4 bytes: ordem dos bits do elemento dentro do bloco (eixo, bit) do menos significativo ao mais
        // (X0 X1 Y0 Y1 Y2 X2 Y3 X3 Y4 X4) = bloco de 32 x 32 texels = 4 KiB; os blocos ficam em linhas, sem mip tail (um mip)
        var eq = new (bool X, int Bit)[] { (true, 0), (true, 1), (false, 0), (false, 1), (false, 2), (true, 2), (false, 3), (true, 3), (false, 4), (true, 4) };
        const int bw = 32, bh = 32, bpe = 4;
        int blocksX = (w + bw - 1) / bw;
        var o = new byte[w * h * bpe];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int e = 0;
                for (int b = 0; b < eq.Length; b++)
                    e |= (((eq[b].X ? x : y) >> eq[b].Bit) & 1) << b;
                long s = ((long)(y / bh) * blocksX + x / bw) * (bw * bh * bpe) + (long)e * bpe;
                if (s + bpe <= raw.Length) Array.Copy(raw, s, o, (y * w + x) * bpe, bpe);
            }
        return o;
    }

    /// <summary>The named tint palettes (<see cref="Names"/>) of the texture dictionaries of textures.rpf, by name hash.</summary>
    public static Dictionary<uint, Palette> LoadPalettes(string texturesRpf, string texturesJsonIndex)
    {
        var want = Names.Select(NameHash.Joaat).ToHashSet();
        var o = new Dictionary<uint, Palette>();
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(texturesJsonIndex));
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            if (!e.TryGetProperty("rtype", out var rt) || rt.GetString() != "txd") continue;
            long off = e.GetProperty("off").GetInt64();
            if (Find(PedResource.Load(texturesRpf, off, sysOnly: true)).Count == 0) continue;
            var r = PedResource.Load(texturesRpf, off);
            foreach (var (name, w, h, data) in Find(r))
                if (data < r.Gfx.Length) o[name] = new Palette { W = w, H = h, Rgba = Untile(r.Gfx[data..], w, h) };
        }
        return o;

        // texture structs of a dictionary: +0x18 data, +0x30 name record, +0x38 size, +0x3F format, +0x42 mips
        List<(uint Name, int W, int H, int Data)> Find(PedResource r)
        {
            var v = new List<(uint, int, int, int)>();
            for (int p = 0; p + 0x48 <= r.Sys.Length; p += 8)
            {
                ulong data = r.U64(p + 0x18);
                int w = r.U16(p + 0x38), h = r.U16(p + 0x3A);
                if (r.U16(p + 0x0E) != 8 || data >> 28 != 6 || w is 0 or > 16384 || h is 0 or > 16384 || r.Sys[p + 0x3F] != 29 || r.Sys[p + 0x42] != 1) continue;
                if (r.SysOff(r.U64(p + 0x30)) is not int rec || rec + 8 >= r.Sys.Length) continue;
                int end = Array.IndexOf(r.Sys, (byte)0, rec + 8);
                if (end < 0) continue;
                uint name = NameHash.Joaat(System.Text.Encoding.ASCII.GetString(r.Sys, rec + 8, end - rec - 8).ToLowerInvariant());
                if (want.Contains(name)) v.Add((name, w, h, (int)(data & 0x0FFFFFFF)));
            }
            return v;
        }
    }

    /// <summary>Colore um mapa de tom (RGBA8): cada texel e a linha da paleta no G do texel; sem paleta, G como cinza.</summary>
    public static byte[] Bake(byte[] shade, (Palette Pal, byte Row)? tint)
    {
        var lut = new byte[256][];
        for (int v = 0; v < 256; v++) lut[v] = tint is { } t ? t.Pal.Sample(t.Row, (byte)v) : new[] { (byte)v, (byte)v, (byte)v };
        var o = new byte[shade.Length / 4 * 4];
        for (int i = 0; i + 3 < shade.Length; i += 4)
        {
            var c = lut[shade[i + 1]];
            o[i] = c[0]; o[i + 1] = c[1]; o[i + 2] = c[2]; o[i + 3] = 255;
        }
        return o;
    }

    /// <summary>As 18 palavras de cor do tag de cor do guarda-roupa (<c>e60617ae</c>); os RGB sao nossos, nao do jogo.</summary>
    public static readonly (string Word, byte[] Rgb)[] ColourWords =
    {
        ("black", new byte[] { 28, 28, 30 }), ("blue", new byte[] { 52, 84, 150 }), ("white", new byte[] { 235, 235, 232 }),
        ("brown", new byte[] { 104, 72, 48 }), ("gold", new byte[] { 201, 162, 74 }), ("grey", new byte[] { 128, 130, 133 }),
        ("khaki", new byte[] { 176, 158, 116 }), ("red", new byte[] { 170, 36, 40 }), ("silver", new byte[] { 186, 188, 192 }),
        ("navy", new byte[] { 30, 42, 84 }), ("pink", new byte[] { 224, 140, 168 }), ("green", new byte[] { 56, 118, 70 }),
        ("purple", new byte[] { 110, 62, 140 }), ("olive", new byte[] { 98, 104, 58 }), ("yellow", new byte[] { 224, 196, 64 }),
        ("orange", new byte[] { 220, 120, 40 }), ("cream", new byte[] { 236, 226, 198 }), ("beige", new byte[] { 212, 196, 164 }),
    };

    /// <summary>A palavra de cor que o valor do tag nomeia (joaat exato da palavra em minusculas, capitalizada ou maiuscula).</summary>
    public static string? ColourWord(uint h)
    {
        foreach (var (w, _) in ColourWords)
        {
            var cap = char.ToUpperInvariant(w[0]) + w[1..];
            if (NameHash.JoaatExact(w) == h || NameHash.JoaatExact(cap) == h || NameHash.JoaatExact(w.ToUpperInvariant()) == h) return w;
        }
        return null;
    }

    /// <summary>A palavra de cor mais proxima de uma cor sRGB.</summary>
    public static string NearestWord(byte[] c) =>
        ColourWords.OrderBy(x => Enumerable.Range(0, 3).Sum(k => (x.Rgb[k] - c[k]) * (x.Rgb[k] - c[k]))).First().Word;
}

