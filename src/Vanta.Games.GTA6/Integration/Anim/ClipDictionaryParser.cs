using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Anim;

// Layout (ponteiros de pagina de sistema 0x5xxxxxxx):
// - Dicionario: +0x38 nome, +0x48/+0x50 atMap de clipes (baldes de nos de 24 bytes {u32 hash, u32, ptr valor, ptr prox}),
//   +0x70/+0x78 dicionarios de animacao (cada um: +0x38 nome, +0x48/+0x50 atMap de animacoes).
// - Clipe (0x88): +0x28 nome, +0x68 ponteiro p/ {ptr janelas, u16 n}, +0x78 duracao. Janela (0x38): ptr animacao, +0x28 start, +0x2C end, +0x30 rate.
// - Animacao: +0x24 frames, +0x28 duracao, +0x50/+0x58 blocos, +0x60/+0x68 tracks de 12 bytes {u32 osso, u32 tipo, u32 valor}.
// - Bloco (crAnimSequence): cabecalho 0x20, descritores por classe, bitstream por frame, 11 contagens u16 e a lista de slots por classe.
//   Classes: 0 quaternion estatico, 1 vector3 estatico, 2 float estatico, 4 quantizado por frame, 5 quantizado via tabela,
//   7 reconstroi componente de quaternion, 8 normaliza quaternion, 10 curva de segunda ordem em superblocos de 64 frames.

internal static class ClipDictionaryParser
{
    static InvalidDataException Bad(string m) => new(m);

    static ushort U16(byte[] b, int o) =>
        o >= 0 && o + 2 <= b.Length ? BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o, 2)) : throw Bad($"read past end at 0x{o:x}");
    static uint U32(byte[] b, int o) =>
        o >= 0 && o + 4 <= b.Length ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o, 4)) : throw Bad($"read past end at 0x{o:x}");
    static float F32(byte[] b, int o) => BitConverter.UInt32BitsToSingle(U32(b, o));

    /// <summary>Ponteiro de pagina de sistema em <paramref name="o"/> -> offset em <paramref name="b"/>, ou -1.</summary>
    static int Ptr(byte[] b, int o)
    {
        if (o < 0 || o + 8 > b.Length) return -1;
        ulong v = BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(o, 8));
        ulong off = v & 0x0fffffffUL;
        return v >> 28 == 5 && off < (ulong)b.Length ? (int)off : -1;
    }

    /// <summary>Campo de string de 16 bytes: ponteiro (u64 + u16 tamanho/capacidade) ou, ate 15 bytes, o texto inline (byte 15 = 0x80 | tamanho).</summary>
    internal static string StrField(byte[] b, int o)
    {
        if (o < 0 || o + 16 > b.Length) return null;
        byte tag = b[o + 15];
        if ((tag & 0x80) != 0)
        {
            int n = tag & 0x7f;
            if (n > 15) return null;
            for (int i = 0; i < n; i++) { byte c = b[o + i]; if (!(c > 0x20 && c < 0x7f) && c != (byte)' ') return null; }
            return Encoding.UTF8.GetString(b, o, n);
        }
        int p = Ptr(b, o);
        return p < 0 ? null : CStr(b, p);
    }

    static string CStr(byte[] b, int o)
    {
        if (o < 0 || o > b.Length) return null;
        int end = Array.IndexOf(b, (byte)0, o);
        return end < 0 ? null : Encoding.UTF8.GetString(b, o, end - o);
    }

    /// <summary>n (0..32) bits LSB-first a partir do bit <paramref name="bit"/>.</summary>
    static uint Bits(ReadOnlySpan<byte> b, int bit, int n)
    {
        if (n == 0) return 0;
        int byt = bit >> 3, shift = bit & 7;
        ulong acc = 0;
        for (int i = 0; i < 8; i++)
            if (byt + i < b.Length) acc |= (ulong)b[byt + i] << (8 * i);
        return (uint)((acc >> shift) & (n >= 32 ? uint.MaxValue : (1UL << n) - 1));
    }

    public static bool IsClipDictionary(byte[] b)
    {
        if (b.Length <= 0x88) return false;
        for (int i = 0x10; i < 0x38; i++) if (b[i] != 0) return false;
        if (Ptr(b, 0x08) < 0 || Ptr(b, 0x48) < 0) return false;
        var s = StrField(b, 0x38);
        return !string.IsNullOrEmpty(s) && s.Length < 256;
    }

    public static string DictionaryName(byte[] b) => IsClipDictionary(b) ? StrField(b, 0x38) : null;

    /// <summary>(hash da chave, offset do valor) de cada no de um atMap.</summary>
    static List<(uint Key, int Value)> WalkMap(byte[] b, int buckets, int count)
    {
        var res = new List<(uint, int)>();
        for (int i = 0; i < count; i++)
        {
            int node = Ptr(b, buckets + 8 * i);
            int guard = 0;
            while (node >= 0)
            {
                if (node + 24 > b.Length || guard > 4096) break;
                int v = Ptr(b, node + 8);
                if (v >= 0) res.Add((U32(b, node), v));
                node = Ptr(b, node + 16);
                guard++;
            }
        }
        return res;
    }

    /// <summary>Chaves do mapa de clipes lidas da pagina de sistema, sem decodificar nada.</summary>
    public static List<uint> MapKeys(byte[] b)
    {
        int buckets = IsClipDictionary(b) ? Ptr(b, 0x48) : -1;
        if (buckets < 0) return new List<uint>();
        return WalkMap(b, buckets, U16(b, 0x50)).Select(x => x.Key).ToList();
    }

    /// <summary>
    /// Short clip names of a dictionary in the order <see cref="Parse"/> lists its clips (by stored name), read from the
    /// system page alone: animation entries of the clip map (section dictionaries) are skipped, clips of another kind
    /// keep the <c>clip_&lt;hash&gt;</c> placeholder. Empty when <paramref name="b"/> is not a clip dictionary.
    /// </summary>
    public static List<string> ClipNames(byte[] b)
    {
        var res = new List<(string Name, string Short)>();
        int buckets = IsClipDictionary(b) ? Ptr(b, 0x48) : -1;
        if (buckets < 0) return new List<string>();
        foreach (var (h, co) in WalkMap(b, buckets, U16(b, 0x50)))
        {
            var n30 = StrField(b, co + 0x30);
            if (n30 != null && n30.EndsWith(".anim", StringComparison.Ordinal)) continue;
            string name = co + 0x14 <= b.Length && U32(b, co + 0x10) == 1 ? StrField(b, co + 0x28) ?? $"clip_{h:x8}" : $"clip_{h:x8}";
            res.Add((name, new Clip { Name = name }.ShortName));
        }
        return res.OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => x.Short).ToList();
    }

    // ---- classe 10 ----
    static float[] Class10(int frames, byte[] raw)
    {
        int dw = (int)U32(raw, 0);
        int b4 = raw[4], b5 = raw[5], b6 = raw[6];
        float q = F32(raw, 8), off = F32(raw, 12);
        if (dw < 4 || (long)dw * 4 > raw.Length || 4 + 8 * b6 > dw) throw Bad("class 10 sizes out of range");
        int npref = dw - 4 - 8 * b6;
        var pref = raw.AsSpan(16, 4 * npref);
        int laneBase = 16 + 4 * npref;
        var lanes = new byte[8][];
        for (int l = 0; l < 8; l++)
        {
            var lane = new byte[4 * b6];
            for (int s = 0; s < b6; s++) Array.Copy(raw, laneBase + 4 * (8 * s + l), lane, 4 * s, 4);
            lanes[l] = lane;
        }
        int nsuper = (frames + 63) / 64;
        var offsets = new int[nsuper];
        var anchors = new int[nsuper];
        for (int i = 0; i < nsuper; i++) offsets[i] = (int)Bits(pref, i * b4, b4);
        for (int i = 0; i < nsuper; i++) anchors[i] = (int)Bits(pref, nsuper * b4 + i * b5, b5);
        // larguras de grupo unarias ate o bit mais alto do prefixo
        int top = 0;
        for (int i = pref.Length - 1; i >= 0; i--)
            if (pref[i] != 0) { top = 8 * i + 8 - (BitOperations_LeadingZeros8(pref[i])); break; }
        int ngroups = (Math.Max(frames - 1, 0) + 7) / 8;
        var runs = new List<int>(ngroups);
        int p = nsuper * (b4 + b5);
        while (p < top)
        {
            int z = 0;
            while (p < top && Bits(pref, p, 1) == 0) { z++; p++; }
            if (p < top) { p++; runs.Add(z); }
        }
        bool ok = runs.Count == ngroups;
        if (ok)
            for (int sb = 0; sb < nsuper && ok; sb++)
            {
                int sum = 0, n = Math.Min(8 * sb, runs.Count);
                for (int i = 0; i < n; i++) sum += runs[i];
                if (sum != offsets[sb]) ok = false;
            }
        if (!ok) throw Bad("class 10 group widths do not match the superblock offsets");
        var d = new List<int>(8 * runs.Count);
        int bp = 0;
        foreach (int w in runs)
        {
            foreach (var lane in lanes)
            {
                uint u = Bits(lane, bp, w);
                d.Add((int)(u >> 1) ^ -(int)(u & 1));
            }
            bp += w;
        }
        var v = new int[frames];
        unchecked
        {
            for (int sb = 0; sb < nsuper; sb++)
            {
                int t0 = 64 * sb;
                int pos = anchors[sb], vel = 0;
                v[t0] = pos;
                for (int t = t0 + 1; t < Math.Min(frames, t0 + 64); t++)
                {
                    vel += t - 1 < d.Count ? d[t - 1] : 0;
                    pos += vel;
                    v[t] = pos;
                }
                if (sb + 1 < nsuper)
                {
                    vel += t0 + 63 < d.Count ? d[t0 + 63] : 0;
                    if (pos + vel != anchors[sb + 1]) throw Bad($"class 10 superblock {sb} misses the next anchor");
                }
            }
        }
        var res = new float[frames];
        for (int i = 0; i < frames; i++) res[i] = off + (float)v[i] * q;
        return res;
    }

    static int BitOperations_LeadingZeros8(byte x) => System.Numerics.BitOperations.LeadingZeroCount((uint)x) - 24;

    /// <summary>Decodifica um bloco: slots de float x frames.</summary>
    static (int Frames, float[][] Slots) Block(byte[] b, int o, int ntracks)
    {
        int size = (int)U32(b, o + 4);
        int dataOff = (int)U32(b, o + 0x0c);
        int indexEnd = (int)U32(b, o + 0x10);
        int nf = U16(b, o + 0x16);
        int stride = U16(b, o + 0x18);
        int bpf = U16(b, o + 0x1c);
        if (o + 0x1e >= b.Length || b[o + 0x1e] != 11 || (long)o + 0x20 + size > b.Length)
            throw Bad($"block at 0x{o:x}: not an 11-class sequence");
        var blk = new byte[0x20 + size];
        Array.Copy(b, o, blk, 0, blk.Length);
        int countsAt = 0x20 + dataOff + nf * stride;
        var counts = new int[11];
        for (int i = 0; i < 11; i++) counts[i] = U16(blk, countsAt + 2 * i);
        int ip = countsAt + 22;
        var idx = new int[11][];
        for (int c = 0; c < 11; c++)
        {
            idx[c] = Array.Empty<int>();
            if (counts[c] > 0)
            {
                idx[c] = new int[counts[c]];
                for (int k = 0; k < counts[c]; k++) idx[c][k] = U16(blk, ip + 2 * k);
                ip += 2 * ((counts[c] + 3) & ~3);
            }
        }
        if (ip != indexEnd) throw Bad($"block at 0x{o:x}: index table ends at 0x{ip:x}, header says 0x{indexEnd:x}");
        int maxIdx = 0;
        bool any = false;
        foreach (var l in idx) foreach (int s in l) { maxIdx = any ? Math.Max(maxIdx, s) : s; any = true; }
        int nslots = Math.Max(4 * ntracks, any ? (maxIdx + 4) & ~3 : 0);
        var sl = new float[nslots][];
        for (int i = 0; i < nslots; i++) sl[i] = new float[nf];
        int pos = 0x20;
        foreach (int s in idx[0])
        {
            float x = F32(blk, pos), y = F32(blk, pos + 4), z = F32(blk, pos + 8);
            pos += 12;
            float w = MathF.Sqrt(MathF.Max(1.0f - (x * x + y * y + z * z), 0.0f));
            var q = new[] { x, y, z, w };
            for (int k = 0; k < 4; k++) if (s + k < nslots) Array.Fill(sl[s + k], q[k]);
        }
        foreach (int s in idx[1])
        {
            for (int k = 0; k < 3; k++)
            {
                float v = F32(blk, pos + 4 * k);
                if (s + k < nslots) Array.Fill(sl[s + k], v);
            }
            pos += 12;
        }
        foreach (int s in idx[2])
        {
            float v = F32(blk, pos);
            pos += 4;
            if (s < nslots) Array.Fill(sl[s], v);
        }
        var q4 = new List<(int N, float Q, float Off)>();
        for (int i = 0; i < idx[4].Length; i++)
        {
            q4.Add(((int)U32(blk, pos), F32(blk, pos + 4), F32(blk, pos + 8)));
            pos += 12;
        }
        if (q4.Sum(x => (long)x.N) != bpf) throw Bad($"block at 0x{o:x}: class 4 bits do not add up to the header's bits per frame");
        var c5 = new List<(int Bits, float[] Lut)>();
        for (int i = 0; i < idx[5].Length; i++)
        {
            int ib = (int)U32(blk, pos), vb = (int)U32(blk, pos + 4), dw = (int)U32(blk, pos + 8);
            float q = F32(blk, pos + 12), off = F32(blk, pos + 16);
            if (dw < 0 || pos + 20 + 4 * (long)dw > blk.Length) throw Bad("class 5 table past the block");
            var lutRaw = blk.AsSpan(pos + 20, 4 * dw);
            float[] lut;
            if (vb == 0) lut = Array.Empty<float>();
            else
            {
                lut = new float[32 * dw / vb];
                for (int k = 0; k < lut.Length; k++) lut[k] = off + (float)Bits(lutRaw, k * vb, vb) * q;
            }
            c5.Add((ib, lut));
            pos += 20 + 4 * dw;
        }
        foreach (int s in idx[10])
        {
            int dw = (int)U32(blk, pos);
            if (dw < 0 || pos + 4 * (long)dw > blk.Length) throw Bad("class 10 channel past the block");
            var raw = new byte[4 * dw];
            Array.Copy(blk, pos, raw, 0, raw.Length);
            var v = Class10(nf, raw);
            if (s < nslots) sl[s] = v;
            pos += 4 * dw;
        }
        if (pos != 0x20 + dataOff) throw Bad($"block at 0x{o:x}: channel descriptors end at 0x{pos:x}, expected 0x{0x20 + dataOff:x}");
        if (q4.Count > 0 || c5.Count > 0)
        {
            int baseOff = 0x20 + dataOff;
            for (int f = 0; f < nf; f++)
            {
                var fr = blk.AsSpan(baseOff + f * stride, stride);
                int bp = 0;
                for (int k = 0; k < q4.Count; k++)
                {
                    var (n, q, off) = q4[k];
                    uint u = Bits(fr, bp, n);
                    bp += n;
                    if (idx[4][k] < nslots) sl[idx[4][k]][f] = off + (float)u * q;
                }
                for (int k = 0; k < c5.Count; k++)
                {
                    var (n, lut) = c5[k];
                    int u = (int)Bits(fr, bp, n);
                    bp += n;
                    if (idx[5][k] < nslots && u < lut.Length) sl[idx[5][k]][f] = lut[u];
                }
            }
        }
        // classe 7: o componente slot & 3 foi descartado; reconstroi e normaliza
        foreach (int s in idx[7])
        {
            int bs = s & ~3, k = s & 3;
            if (bs + 3 >= nslots) continue;
            for (int f = 0; f < nf; f++)
            {
                float a = sl[bs][f], b2 = sl[bs + 1][f], c = sl[bs + 2][f];
                float r = MathF.Sqrt(MathF.Max(1.0f - (a * a + b2 * b2 + c * c), 0.0f));
                float[] q = k switch { 0 => new[] { r, a, b2, c }, 1 => new[] { a, r, b2, c }, 2 => new[] { a, b2, r, c }, _ => new[] { a, b2, c, r } };
                float n = MathF.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
                for (int i = 0; i < 4; i++) sl[bs + i][f] = n > 1e-8f ? q[i] / n : q[i];
            }
        }
        foreach (int s in idx[8])
        {
            int bs = s & ~3;
            if (bs + 3 >= nslots) continue;
            for (int f = 0; f < nf; f++)
            {
                float n = 0;
                for (int i = 0; i < 4; i++) n += sl[bs + i][f] * sl[bs + i][f];
                n = MathF.Sqrt(n);
                if (n > 1e-8f) for (int i = 0; i < 4; i++) sl[bs + i][f] /= n;
            }
        }
        return (nf, sl);
    }

    static Animation ParseAnimation(byte[] b, int o, uint hash)
    {
        int frames = U16(b, o + 0x24);
        float duration = F32(b, o + 0x28);
        string name = StrField(b, o + 0x30) ?? $"anim_{hash:x8}";
        // animacoes sem blocos/tracks (vazias ou guardadas em outro lugar) decodificam sem frames
        int blocks = Ptr(b, o + 0x50), tracksAt = Ptr(b, o + 0x60);
        if (blocks < 0 || tracksAt < 0) return new Animation { Hash = hash, Name = name, Frames = 0, Duration = duration };
        int nblocks = U16(b, o + 0x58);
        int ntracks = U16(b, o + 0x68);
        var tracks = new List<AnimTrack>(ntracks);
        for (int t = 0; t < ntracks; t++)
        {
            int p = tracksAt + 12 * t;
            var vt = U32(b, p + 8) switch { 0 => TrackValueType.Quaternion, 2 => TrackValueType.Vector3, _ => TrackValueType.Float };
            tracks.Add(new AnimTrack { Bone = U32(b, p), Kind = U32(b, p + 4), Value = vt, Frames = new List<float[]>(frames) });
        }
        for (int k = 0; k < nblocks; k++)
        {
            int bo = Ptr(b, blocks + 8 * k);
            if (bo < 0) throw Bad($"bad block pointer at 0x{blocks + 8 * k:x}");
            var (nf, sl) = Block(b, bo, ntracks);
            // os blocos compartilham um frame de fronteira
            for (int f = k == 0 ? 0 : 1; f < nf; f++)
                for (int t = 0; t < tracks.Count; t++)
                {
                    float G(int i, float d) => 4 * t + i < sl.Length ? sl[4 * t + i][f] : d;
                    tracks[t].Frames.Add(new[] { G(0, 0f), G(1, 0f), G(2, 0f), G(3, tracks[t].Value == TrackValueType.Quaternion ? 1f : 0f) });
                }
        }
        return new Animation { Hash = hash, Name = name, Frames = frames, Duration = duration, Tracks = tracks };
    }

    public static ClipDictionary Parse(byte[] b)
    {
        if (!IsClipDictionary(b)) throw Bad("not a clip dictionary");
        string name = StrField(b, 0x38) ?? "";
        var animations = new List<Animation>();
        var animAt = new Dictionary<int, int>();
        int arr = Ptr(b, 0x70);
        if (arr >= 0)
        {
            int n = U16(b, 0x78);
            for (int i = 0; i < n; i++)
            {
                int ad = Ptr(b, arr + 16 * i);
                if (ad < 0) continue;
                int buckets0 = Ptr(b, ad + 0x48);
                if (buckets0 < 0) continue;
                foreach (var (h, ao) in WalkMap(b, buckets0, U16(b, ad + 0x50)))
                {
                    animAt[ao] = animations.Count; // Rust: HashMap::insert sobrescreve
                    animations.Add(ParseAnimation(b, ao, h));
                }
            }
        }
        int buckets = Ptr(b, 0x48);
        if (buckets < 0) throw Bad("clip map missing");
        var clips = new List<Clip>();
        var rawClips = new List<(uint H, int Co)>();
        foreach (var (h, co) in WalkMap(b, buckets, U16(b, 0x50)))
        {
            // dicionarios de secao de cutscene (cin@cena-N) guardam as animacoes no proprio mapa de clipes (nome em +0x30, .anim)
            var n30 = StrField(b, co + 0x30);
            if (n30 != null && n30.EndsWith(".anim", StringComparison.Ordinal))
            {
                if (!animAt.ContainsKey(co))
                {
                    animAt[co] = animations.Count;
                    animations.Add(ParseAnimation(b, co, h));
                }
                continue;
            }
            uint kind = U32(b, co + 0x10);
            if (kind == 1) { rawClips.Add((h, co)); continue; }
            clips.Add(new Clip { Hash = h, Kind = kind, Name = $"clip_{h:x8}", Sections = 0 });
        }
        var byHash = new Dictionary<uint, int>();
        for (int i = 0; i < animations.Count; i++) byHash[animations[i].Hash] = i; // o ultimo vence, como collect() em HashMap
        foreach (var (h, co) in rawClips)
        {
            string cname = StrField(b, co + 0x28) ?? $"clip_{h:x8}";
            float duration = F32(b, co + 0x78);
            var bindings = new List<Binding>();
            var pending = new List<PendingWindow>();
            int sections = 1;
            // clipes de animacao unica (objetos de mapa): +0x68 aponta a propria animacao; start/end/rate em +0x90
            int p68 = Ptr(b, co + 0x68);
            if (p68 >= 0 && animAt.TryGetValue(p68, out int single))
            {
                float start = F32(b, co + 0x90), end = F32(b, co + 0x94), rate = F32(b, co + 0x98);
                if (duration <= 0f) duration = (end - start) / (MathF.Abs(rate) > 1e-6f ? rate : 1.0f);
                bindings.Add(new Binding { Animation = single, Start = start, End = end, Rate = rate, Offset = 0f });
            }
            else if (p68 >= 0)
            {
                // +0x68/+0x70: secoes do clipe, 0x18 bytes cada {ptr janelas, u16 n, u16, f32 duracao}, tocadas em sequencia
                float offset = 0f;
                int read = 0;
                int nsec = U16(b, co + 0x70);
                for (int s = 0; s < nsec; s++)
                {
                    int sec = p68 + 0x18 * s;
                    int warr = Ptr(b, sec);
                    if (warr < 0) break;
                    read++;
                    int nw = U16(b, sec + 8);
                    for (int i = 0; i < nw; i++)
                    {
                        int e = warr + 0x38 * i;
                        float start = F32(b, e + 0x28), end = F32(b, e + 0x2c), rate = F32(b, e + 0x30);
                        uint key = U32(b, e + 8);
                        int ao = Ptr(b, e);
                        int a = -1;
                        if (ao >= 0 && animAt.TryGetValue(ao, out int x)) a = x;
                        else if (byHash.TryGetValue(key, out int y)) a = y;
                        if (a >= 0) bindings.Add(new Binding { Animation = a, Start = start, End = end, Rate = rate, Offset = offset });
                        else if (key != 0) pending.Add(new PendingWindow { Animation = key, Start = start, End = end, Rate = rate, Offset = offset });
                    }
                    offset += F32(b, sec + 0x10);
                }
                sections = Math.Max(read, 1);
            }
            clips.Add(new Clip { Hash = h, Kind = 1, Name = cname, Duration = duration, Bindings = bindings, Pending = pending, Sections = sections });
        }
        clips = clips.OrderBy(c => c.Name, StringComparer.Ordinal).ToList(); // estavel, como sort_by do Rust
        return new ClipDictionary { Name = name, Clips = clips, Animations = animations };
    }
}
