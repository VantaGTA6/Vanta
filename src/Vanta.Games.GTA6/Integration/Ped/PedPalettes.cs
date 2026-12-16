using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/pedtint.rs::palettes + texture.rs (plausible, find_textures,
// campos do grcTexture). Ver Integration\Ped\NOTICE.md.

/// <summary>As paletas de tint de roupa de textures.rpf (64 x 256 RGBA8 sRGB, layout Gfx10 SW_4KB_S), por joaat do nome.</summary>
public static class PedPalettes
{
    sealed record Tex(string Name, int W, int H, int Mips, int Fmt, int DataOff);

    static Tex? Plausible(PedResource r, int p)
    {
        if (p + 0x48 > r.Sys.Length || r.U16(p + 0x0E) != 8) return null;
        ulong data = r.U64(p + 0x18);
        if (data >> 28 != 6) return null;
        int w = r.U16(p + 0x38), h = r.U16(p + 0x3A), depth = r.U16(p + 0x3C), fmt = r.Sys[p + 0x3F], mips = r.Sys[p + 0x42];
        if (w == 0 || h == 0 || w > 16384 || h > 16384 || depth == 0 || depth > 256 || mips == 0 || mips > 15 || fmt == 0 || fmt > 132) return null;
        string name = "";
        if (r.SysOff(r.U64(p + 0x30)) is int o && o + 8 < r.Sys.Length)
        {
            int s = o + 8, e = s;
            while (e < r.Sys.Length && r.Sys[e] != 0) e++;
            var len = e - s;
            if (e < r.Sys.Length && len > 0 && len <= 256 && r.Sys.AsSpan(s, len).ToArray().All(c => c >= 0x20 && c < 0x7f))
                name = System.Text.Encoding.ASCII.GetString(r.Sys, s, len);
        }
        return new Tex(name, w, h, mips, fmt, (int)(data & 0x0FFFFFFF));
    }

    static List<Tex> FindTextures(PedResource r)
    {
        var v = new List<Tex>();
        int p = 0;
        while (p + 0x48 <= r.Sys.Length)
        {
            if (Plausible(r, p) is { } t) { v.Add(t); p += 0x70; } else p += 8;
        }
        return v;
    }

    /// <summary>Le as paletas dos dicionarios <c>txd</c> de textures.rpf listados no indice <c>textures.json</c> do SixNG (DXGI 29 = R8G8B8A8_UNORM_SRGB, 1 mip).</summary>
    public static Dictionary<uint, Palette> Load(string texturesRpf, string texturesJsonIndex)
    {
        var want = PedTint.Names.ToDictionary(NameHash.Joaat, n => n);
        bool Hit(Tex t) => want.ContainsKey(NameHash.Joaat(t.Name)) && t.Fmt == 29 && t.Mips == 1;
        var o = new Dictionary<uint, Palette>();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(texturesJsonIndex));
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            if (!e.TryGetProperty("rtype", out var rt) || rt.GetString() != "txd") continue;
            long off = e.GetProperty("off").GetInt64();
            PedResource sys;
            try { sys = PedResource.Load(texturesRpf, off, 1, sysOnly: true); } catch { continue; }
            if (!FindTextures(sys).Any(Hit)) continue;
            var r = PedResource.Load(texturesRpf, off);
            foreach (var t in FindTextures(r).Where(Hit))
            {
                if (t.DataOff > r.Gfx.Length) continue;
                var raw = r.Gfx[t.DataOff..];
                var rgba = PedTint.Untile(raw, t.W, t.H);
                o[NameHash.Joaat(t.Name)] = new Palette { W = t.W, H = t.H, Rgba = rgba };
            }
        }
        return o;
    }
}
