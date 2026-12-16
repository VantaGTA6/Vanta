using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Tests.Export;

/// <summary>Minimal .glb reader for the tests: JSON + typed accessor reads.</summary>
public sealed class GlbFile
{
    public JsonElement Json { get; }
    readonly byte[] _bin;
    readonly JsonDocument _doc;

    public GlbFile(string path)
    {
        var data = File.ReadAllBytes(path);
        if (BinaryPrimitives.ReadUInt32LittleEndian(data) != 0x46546C67u)
            throw new InvalidDataException($"not a glb: {path}");
        int pos = 12;
        while (pos + 8 <= data.Length)
        {
            int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos));
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 4));
            if (type == 0x4E4F534Au) _doc = JsonDocument.Parse(data.AsMemory(pos + 8, len));
            else if (type == 0x004E4942u) _bin = data.AsSpan(pos + 8, len).ToArray();
            pos += 8 + len;
        }
        Json = _doc.RootElement;
    }

    public JsonElement Arr(string name) => Json.TryGetProperty(name, out var a) ? a : default;
    public int Count(string name) => Json.TryGetProperty(name, out var a) ? a.GetArrayLength() : 0;

    static int Comps(string type) => type switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => throw new NotSupportedException(type) };

    /// <summary>Accessor as floats (normalized ints scaled to 0..1, plain ints as their value).</summary>
    public float[] Read(int accessor)
    {
        var acc = Json.GetProperty("accessors")[accessor];
        var bv = Json.GetProperty("bufferViews")[acc.GetProperty("bufferView").GetInt32()];
        int count = acc.GetProperty("count").GetInt32();
        int comps = Comps(acc.GetProperty("type").GetString());
        int ct = acc.GetProperty("componentType").GetInt32();
        bool norm = acc.TryGetProperty("normalized", out var n) && n.GetBoolean();
        int size = ct switch { 5126 => 4, 5125 => 4, 5123 => 2, 5122 => 2, 5121 => 1, 5120 => 1, _ => 4 };
        int off = (bv.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0) + (acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
        int stride = bv.TryGetProperty("byteStride", out var s) ? s.GetInt32() : size * comps;
        var r = new float[count * comps];
        for (int i = 0; i < count; i++)
            for (int k = 0; k < comps; k++)
            {
                int p = off + i * stride + k * size;
                r[i * comps + k] = ct switch
                {
                    5126 => BinaryPrimitives.ReadSingleLittleEndian(_bin.AsSpan(p)),
                    5125 => BinaryPrimitives.ReadUInt32LittleEndian(_bin.AsSpan(p)),
                    5123 => norm ? BinaryPrimitives.ReadUInt16LittleEndian(_bin.AsSpan(p)) / 65535f : BinaryPrimitives.ReadUInt16LittleEndian(_bin.AsSpan(p)),
                    5121 => norm ? _bin[p] / 255f : _bin[p],
                    _ => throw new NotSupportedException($"componentType {ct}"),
                };
            }
        return r;
    }

    public IEnumerable<(string Name, JsonElement Attrs, int Material)> Primitives()
    {
        foreach (var m in Json.GetProperty("meshes").EnumerateArray())
            foreach (var p in m.GetProperty("primitives").EnumerateArray())
                yield return (m.GetProperty("name").GetString(), p.GetProperty("attributes"), p.TryGetProperty("material", out var mt) ? mt.GetInt32() : -1);
    }
}

/// <summary>Minimal PNG decoder (8-bit grey / grey+alpha / RGB / RGBA, non-interlaced) to RGBA8.</summary>
public static class PngRead
{
    public static byte[] Rgba(string path, out int w, out int h)
    {
        var d = File.ReadAllBytes(path);
        int pos = 8, ct = 0, depth = 0;
        w = h = 0;
        var idat = new MemoryStream();
        while (pos + 8 <= d.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(pos));
            string type = System.Text.Encoding.ASCII.GetString(d, pos + 4, 4);
            if (type == "IHDR")
            {
                w = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(pos + 8));
                h = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(pos + 12));
                depth = d[pos + 16];
                ct = d[pos + 17];
                if (d[pos + 20] != 0) throw new NotSupportedException("interlaced png");
            }
            else if (type == "IDAT") idat.Write(d, pos + 8, len);
            else if (type == "IEND") break;
            pos += 12 + len;
        }
        if (depth != 8) throw new NotSupportedException($"png bit depth {depth}");
        int ch = ct switch { 0 => 1, 4 => 2, 2 => 3, 6 => 4, _ => throw new NotSupportedException($"png colour type {ct}") };
        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        var raw = new MemoryStream();
        z.CopyTo(raw);
        var src = raw.ToArray();
        int stride = w * ch;
        var cur = new byte[stride];
        var prev = new byte[stride];
        var outp = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int f = src[y * (stride + 1)];
            Buffer.BlockCopy(src, y * (stride + 1) + 1, cur, 0, stride);
            for (int x = 0; x < stride; x++)
            {
                int a = x >= ch ? cur[x - ch] : 0, b = prev[x], c = x >= ch ? prev[x - ch] : 0;
                cur[x] = (byte)(f switch
                {
                    0 => cur[x],
                    1 => cur[x] + a,
                    2 => cur[x] + b,
                    3 => cur[x] + ((a + b) >> 1),
                    4 => cur[x] + Paeth(a, b, c),
                    _ => throw new InvalidDataException($"png filter {f}"),
                });
            }
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4, i = x * ch;
                switch (ch)
                {
                    case 1: outp[o] = outp[o + 1] = outp[o + 2] = cur[i]; outp[o + 3] = 255; break;
                    case 2: outp[o] = outp[o + 1] = outp[o + 2] = cur[i]; outp[o + 3] = cur[i + 1]; break;
                    case 3: outp[o] = cur[i]; outp[o + 1] = cur[i + 1]; outp[o + 2] = cur[i + 2]; outp[o + 3] = 255; break;
                    default: Buffer.BlockCopy(cur, i, outp, o, 4); break;
                }
            }
            (cur, prev) = (prev, cur);
        }
        return outp;
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
