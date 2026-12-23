using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Builds heightmap-masked <see cref="WaterPatch"/> quads for Leonida / Vice City so ocean and bay water
/// renders only over submerged sea/river/bay cells (never flooding inland lots, underpasses, or hollow MLO buildings),
/// while stitching cleanly into Vanta's infinite curved horizon mesh (<see cref="Water.OceanEntity"/>).
/// </summary>
public static class Gta6WaterMaskBuilder
{
    // WaterSystemHeightMap global fallback (`watersystemheightmap_gfb`, levels.rpf@11baefa010):
    // 32 x 66 cells * 512 m around (-5120, 7680) -> X [-13312..3072], Y [-9216..24576], 1024 x 2112 R16_UNORM (16 m/px).
    private const long WaterHeightGfbOffset = 0x11baefa010L;
    private const int GfbWidth = 1024;
    private const int GfbHeight = 2112;
    private const float GridMinX = -13312f;
    private const float GridMinY = -9216f;
    private const float GridMaxX = 3072f;
    private const float GridMaxY = 24576f;

    // Water.BuildLodMesh uses ushort indices (max 65535 verts = 16383 quads). Keep comfortable headroom.
    private const int MaxWaterQuads = 15000;

    // 4 m/px high-res mosaic (`height.png`, 4096 x 8448 = 4x GfbWidth x 4x GfbHeight).
    // Detailed regions in 16 m/px coordinates, aligned to the coarse grid.
    // Vice City: X [-3072..3072], Y [-4096..3072].
    // Keys: X [-3072..512], Y [-6144..-4096], where the mosaic has native tiles.
    private const int HighResWidth = 4096;
    private const int HighResHeight = 8448;
    private const int CoreGfbC0 = 640;
    private const int CoreGfbC1 = 1024;
    private const int CoreGfbR0 = 1344;
    private const int ViceCityGfbR1 = 1792;
    private const int KeysGfbR1 = 1920;
    private const int KeysGfbC1 = 864;

    private static int DetailedColumnEnd(int row) => row switch
    {
        >= CoreGfbR0 and < ViceCityGfbR1 => CoreGfbC1,
        >= ViceCityGfbR1 and < KeysGfbR1 => KeysGfbC1,
        _ => CoreGfbC0,
    };

    public static WaterPatch[] BuildMaskedPatches(
        Rpf9File levelsRpf,
        bool isConsoleTiled,
        string gameFolder,
        string dumpsFolder,
        out string sourceDescription)
    {
        // 1) Highest precision: an exported WaterSystemHeightMap mosaic in the dumps folder (4 m/px in Vice City and Keys)
        var patches = TryBuildFromHighResHeightPng(dumpsFolder, out string pngSource);
        if (patches != null && patches.Length > 0)
        {
            sourceDescription = pngSource;
            return patches;
        }

        // 2) Primary RPF fallback: WaterSystemHeightMap global fallback (16 m/px R16_UNORM, 2.4 cm Z precision) directly from levels.rpf
        patches = TryBuildFromWaterHeightGfb(levelsRpf, isConsoleTiled);
        if (patches != null && patches.Length > 0)
        {
            sourceDescription = "levels.rpf@11baefa010 (WaterSystemHeightMap 16m/px)";
            return patches;
        }

        // 3) Secondary fallback: whole-world MHIU terrain heightmap from common.rpf (9.77 m/px)
        patches = TryBuildFromCommonMhiu(gameFolder, dumpsFolder);
        if (patches != null && patches.Length > 0)
        {
            sourceDescription = "common.rpf MHIU heightmap";
            return patches;
        }

        sourceDescription = "none";
        return null;
    }

    private static string FindHighResHeightPng(string dumpsFolder)
    {
        string envWater = Environment.GetEnvironmentVariable("WATER_DUMP");
        if (!string.IsNullOrEmpty(envWater))
        {
            string p = Path.Combine(envWater, "height", "height.png");
            if (File.Exists(p)) return p;
        }

        if (!string.IsNullOrEmpty(dumpsFolder))
        {
            string trimmed = dumpsFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string parent = Path.GetDirectoryName(trimmed);
            if (!string.IsNullOrEmpty(parent))
            {
                string p = Path.Combine(parent, "refs", "sixng_world", "water", "water", "height", "height.png");
                if (File.Exists(p)) return p;
            }
            string direct = Path.Combine(trimmed, "water", "height", "height.png");
            if (File.Exists(direct)) return direct;
        }

        return null;
    }

    private static WaterPatch[] TryBuildFromHighResHeightPng(string dumpsFolder, out string sourceDescription)
    {
        sourceDescription = null;
        string pngPath = FindHighResHeightPng(dumpsFolder);
        if (string.IsNullOrEmpty(pngPath))
            return null;

        try
        {
            using var fs = new FileStream(pngPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> sig = stackalloc byte[8];
            fs.ReadExactly(sig);
            if (sig[0] != 137 || sig[1] != 80 || sig[2] != 78 || sig[3] != 71 ||
                sig[4] != 13 || sig[5] != 10 || sig[6] != 26 || sig[7] != 10)
                return null;

            int width = 0, height = 0;
            byte bitDepth = 0, colorType = 0, interlace = 0;
            using var idat = new MemoryStream(8 * 1024 * 1024);
            Span<byte> hdr = stackalloc byte[8];
            byte[] copyBuf = new byte[65536];

            while (fs.Position + 12 <= fs.Length)
            {
                fs.ReadExactly(hdr);
                int len = BinaryPrimitives.ReadInt32BigEndian(hdr.Slice(0, 4));
                uint type = BinaryPrimitives.ReadUInt32BigEndian(hdr.Slice(4, 4));
                if (len < 0 || fs.Position + len + 4 > fs.Length)
                    return null;

                if (type == 0x49484452u && len == 13) // IHDR
                {
                    Span<byte> ihdr = stackalloc byte[13];
                    fs.ReadExactly(ihdr);
                    width = BinaryPrimitives.ReadInt32BigEndian(ihdr.Slice(0, 4));
                    height = BinaryPrimitives.ReadInt32BigEndian(ihdr.Slice(4, 4));
                    bitDepth = ihdr[8];
                    colorType = ihdr[9];
                    interlace = ihdr[12];
                }
                else if (type == 0x49444154u) // IDAT
                {
                    int rem = len;
                    while (rem > 0)
                    {
                        int n = fs.Read(copyBuf, 0, Math.Min(rem, copyBuf.Length));
                        if (n <= 0) return null;
                        idat.Write(copyBuf, 0, n);
                        rem -= n;
                    }
                }
                else if (type == 0x49454E44u) // IEND
                {
                    break;
                }
                else
                {
                    fs.Seek(len, SeekOrigin.Current);
                }
                fs.Seek(4, SeekOrigin.Current); // CRC
            }

            if (width != HighResWidth || height != HighResHeight || bitDepth != 16 || colorType != 0 || interlace != 0 || idat.Length == 0)
                return null;

            const int corePxC0 = CoreGfbC0 * 4;
            const int corePxC1 = CoreGfbC1 * 4;
            const int corePxR0 = CoreGfbR0 * 4;
            const int corePxR1 = KeysGfbR1 * 4;
            const int coreCols = corePxC1 - corePxC0; // 1536
            const int coreRows = corePxR1 - corePxR0;

            var coreMask = new bool[coreCols * coreRows];
            var outerVotes = new byte[GfbWidth * GfbHeight];
            long waterCount = 0;
            long highLandCount = 0;

            int rowBytes = width * 2;
            var prev = new byte[rowBytes];
            var cur = new byte[rowBytes];
            var rawLine = new byte[rowBytes + 1];

            idat.Position = 0;
            using var zs = new ZLibStream(idat, CompressionMode.Decompress);

            for (int r = 0; r < height; r++)
            {
                ReadStreamExactly(zs, rawLine);
                byte filter = rawLine[0];
                UnfilterPngRow(filter, rawLine.AsSpan(1, rowBytes), prev, cur, bpp: 2);

                int gfbR = r >> 2;
                int detailedPxC1 = DetailedColumnEnd(gfbR) * 4;
                bool inCoreRow = detailedPxC1 > corePxC0;
                int coreRowOff = inCoreRow ? (r - corePxR0) * coreCols : 0;
                int outerRowOff = gfbR * GfbWidth;

                for (int c = 0; c < width; c++)
                {
                    ushort raw = (ushort)((cur[c * 2] << 8) | cur[c * 2 + 1]);
                    float h = (raw / 65535f - 0.5f) * 1600f;
                    if (h < -0.15f)
                    {
                        waterCount++;
                        if (inCoreRow && c >= corePxC0 && c < detailedPxC1)
                            coreMask[coreRowOff + (c - corePxC0)] = true;
                        else
                            outerVotes[outerRowOff + (c >> 2)]++;
                    }
                    else if (h > 0.5f)
                    {
                        highLandCount++;
                    }
                }

                (prev, cur) = (cur, prev);
            }

            long totalPx = (long)width * height;
            if (waterCount < totalPx / 5 || highLandCount < totalPx / 10)
                return null;

            // Build the outer 16 m/px mask from fully submerged cells outside the detailed regions.
            var outerMask = new bool[GfbWidth * GfbHeight];
            for (int r = 0; r < GfbHeight; r++)
            {
                int rowOff = r * GfbWidth;
                int detailedC1 = DetailedColumnEnd(r);
                for (int c = 0; c < GfbWidth; c++)
                {
                    if (c >= CoreGfbC0 && c < detailedC1)
                        continue;
                    outerMask[rowOff + c] = outerVotes[rowOff + c] == 16;
                }
            }

            var outerPatches = GreedyMergeRectangles(outerMask, GfbWidth, GfbHeight, GridMinX, GridMinY, GridMaxX, GridMaxY, row0IsNorth: true, seaLevelZ: 0f);
            int coreBudget = Math.Max(1024, MaxWaterQuads - outerPatches.Length);

            float coreMinX = GridMinX + CoreGfbC0 * 16f;
            float coreMaxX = GridMinX + CoreGfbC1 * 16f;
            float coreMaxY = GridMaxY - CoreGfbR0 * 16f;
            float coreMinY = GridMaxY - KeysGfbR1 * 16f;

            var corePatches = MergeMaskToPatchesWithBudget(coreMask, coreCols, coreRows, coreMinX, coreMinY, coreMaxX, coreMaxY, row0IsNorth: true, seaLevelZ: 0f, coreBudget, out int coreStepM);
            if (outerPatches.Length + corePatches.Length > MaxWaterQuads)
                return null;

            var combined = new WaterPatch[outerPatches.Length + corePatches.Length];
            int id = 0;
            for (int i = 0; i < outerPatches.Length; i++)
            {
                outerPatches[i].ID = id++;
                combined[i] = outerPatches[i];
            }
            for (int i = 0; i < corePatches.Length; i++)
            {
                corePatches[i].ID = id++;
                combined[outerPatches.Length + i] = corePatches[i];
            }

            sourceDescription = $"height.png ({coreStepM}m/px Vice City and Keys + 16m/px outer Leonida)";
            return combined;
        }
        catch
        {
            return null;
        }
    }

    private static void ReadStreamExactly(Stream s, byte[] buf)
    {
        int off = 0;
        while (off < buf.Length)
        {
            int n = s.Read(buf, off, buf.Length - off);
            if (n <= 0)
                throw new EndOfStreamException("Unexpected end of PNG IDAT stream.");
            off += n;
        }
    }

    private static void UnfilterPngRow(byte filter, ReadOnlySpan<byte> src, byte[] prev, byte[] dst, int bpp)
    {
        int len = src.Length;
        switch (filter)
        {
            case 0:
                src.CopyTo(dst);
                break;
            case 1:
                for (int i = 0; i < len; i++)
                    dst[i] = (byte)(src[i] + (i >= bpp ? dst[i - bpp] : 0));
                break;
            case 2:
                for (int i = 0; i < len; i++)
                    dst[i] = (byte)(src[i] + prev[i]);
                break;
            case 3:
                for (int i = 0; i < len; i++)
                {
                    int a = i >= bpp ? dst[i - bpp] : 0;
                    int b = prev[i];
                    dst[i] = (byte)(src[i] + ((a + b) >> 1));
                }
                break;
            case 4:
                for (int i = 0; i < len; i++)
                {
                    int a = i >= bpp ? dst[i - bpp] : 0;
                    int b = prev[i];
                    int c = i >= bpp ? prev[i - bpp] : 0;
                    int p = a + b - c;
                    int pa = Math.Abs(p - a);
                    int pb = Math.Abs(p - b);
                    int pc = Math.Abs(p - c);
                    int pr = (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
                    dst[i] = (byte)(src[i] + pr);
                }
                break;
            default:
                throw new InvalidDataException($"Unsupported PNG filter {filter}");
        }
    }

    private static WaterPatch[] TryBuildFromWaterHeightGfb(Rpf9File levelsRpf, bool isConsoleTiled)
    {
        if (levelsRpf == null)
            return null;

        try
        {
            var (_, d2) = levelsRpf.LoadResourceSegments(WaterHeightGfbOffset);
            int mip0Bytes = GfbWidth * GfbHeight * 2; // 4,325,376 bytes
            if (d2 == null || d2.Length < mip0Bytes)
                return null;

            ReadOnlySpan<byte> mip0Span = d2.Length == mip0Bytes
                ? d2.AsSpan()
                : d2.AsSpan(d2.Length - mip0Bytes, mip0Bytes);

            byte[] linear = isConsoleTiled
                ? Gta6Addrlib.Detile2D(mip0Span, GfbWidth, GfbHeight, elementBytes: 2, swizzle: Gta6Addrlib.Sw4KbS, blockTexels: 1)
                : mip0Span.ToArray();

            if (linear == null || linear.Length < mip0Bytes)
                return null;

            int count = GfbWidth * GfbHeight;
            var isWater = new bool[count];
            int waterCount = 0;
            int highLandCount = 0;

            // R16_UNORM: height_m = (v / 65535 - 0.5) * 1600; 32768 = exact Z = 0.0m sea level.
            // Mark strictly submerged seabed/bay/river (< -0.15 m -> raw < 32762) so dry coastal land (+0.5..+2.5 m) stays dry.
            for (int i = 0; i < count; i++)
            {
                ushort raw = BinaryPrimitives.ReadUInt16LittleEndian(linear.AsSpan(i * 2, 2));
                float h = (raw / 65535f - 0.5f) * 1600f;
                if (h < -0.15f)
                {
                    isWater[i] = true;
                    waterCount++;
                }
                else if (h > 0.5f)
                {
                    highLandCount++;
                }
            }

            // Sanity validation: Leonida's bounding box must contain both significant ocean (>20%) and land (>10%)
            if (waterCount < count / 5 || highLandCount < count / 10)
                return null;

            return MergeMaskToPatches(isWater, GfbWidth, GfbHeight, GridMinX, GridMinY, GridMaxX, GridMaxY, row0IsNorth: true, seaLevelZ: 0f);
        }
        catch
        {
            return null;
        }
    }

    private static WaterPatch[] TryBuildFromCommonMhiu(string gameFolder, string dumpsFolder)
    {
        if (string.IsNullOrEmpty(gameFolder))
            return null;

        string commonPath = Path.Combine(gameFolder, "common.rpf");
        if (!File.Exists(commonPath))
            return null;

        try
        {
            byte[] bestData = null;
            int bestStored = -1;
            void Consider(byte[] raw)
            {
                if (raw == null || raw.Length < 0x2C)
                    return;
                if (raw[0] != (byte)'M' || raw[1] != (byte)'H' || raw[2] != (byte)'I' || raw[3] != (byte)'U')
                    return;
                int stored = CountMhiuStored(raw);
                if (stored > bestStored)
                {
                    bestStored = stored;
                    bestData = raw;
                }
            }

            // The archive index lists the MHIU files by their first bytes (binary entries whose first u32 is "MHIU").
            var index = Vanta.Games.GTA6.Integration.Index.ArchiveIndexes.Get("common.rpf", commonPath, dumpsFolder);
            if (index != null)
            {
                foreach (var e in index.Entries)
                {
                    if (e.Kind != Vanta.Games.GTA6.Integration.Index.EntryKind.Bin || e.Sub != "5549484d" || e.USize > 16_000_000)
                        continue;
                    try { Consider(Vanta.Games.GTA6.Integration.Index.ArchiveIndexes.Read(commonPath, e)); }
                    catch (Exception ex) when (ex is IOException or InvalidDataException) { }
                }
                return bestData == null ? null : DecodeMhiuToPatches(bestData);
            }

            // Without an index: the entries of an imported table of contents of the right size.
            var toc = string.IsNullOrEmpty(dumpsFolder) ? null : new JsonTocProvider(dumpsFolder).Get("common.rpf");
            var candidates = new List<(long Offset, long Stored, long Unpacked)>();
            if (toc?.Tables == null)
            {
                // Before the index is built: where GTA6.Xbox.v1.0.2.1 keeps them (the magic is checked below).
                candidates.Add((1785856L, 334288L, 2369981L));
                candidates.Add((1327104L, 171792L, 1189171L));
            }
            else foreach (var tbl in toc.Tables)
            {
                if (tbl.Entries == null) continue;
                foreach (var e in tbl.Entries)
                {
                    if (!e.IsProtected && e.UnpackedSize >= 1_000_000UL && e.UnpackedSize <= 8_000_000UL && e.StoredSize > 0UL)
                        candidates.Add(((long)(tbl.Base + e.Offset), (long)e.StoredSize, (long)e.UnpackedSize));
                }
            }

            using var fs = new FileStream(commonPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            foreach (var c in candidates)
            {
                if (c.Offset < 0 || c.Stored <= 0 || c.Offset + c.Stored > fs.Length)
                    continue;
                fs.Position = c.Offset;
                var comp = new byte[c.Stored];
                fs.ReadExactly(comp);

                Consider(TryDecompressZlibOrRaw(comp, (int)c.Unpacked));
            }

            if (bestData == null)
                return null;

            return DecodeMhiuToPatches(bestData);
        }
        catch
        {
            return null;
        }
    }

    private static byte[] TryDecompressZlibOrRaw(byte[] comp, int expectedLen)
    {
        if (comp.Length >= 4 && comp[0] == (byte)'M' && comp[1] == (byte)'H' && comp[2] == (byte)'I' && comp[3] == (byte)'U')
            return comp;

        try
        {
            using var ms = new MemoryStream(comp);
            using var zs = new ZLibStream(ms, CompressionMode.Decompress);
            using var outMs = new MemoryStream(Math.Max(expectedLen, 4096));
            zs.CopyTo(outMs);
            return outMs.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static int CountMhiuStored(byte[] b)
    {
        int height = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(8, 4));
        if (height <= 0 || height > 16384 || b.Length < 0x2C + height * 8)
            return -1;
        int total = 0;
        for (int r = 0; r < height; r++)
            total += BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(0x2C + r * 8 + 2, 2));
        return total;
    }

    private static WaterPatch[] DecodeMhiuToPatches(byte[] b)
    {
        const int Header = 0x2C;
        int width = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(6, 2));
        int height = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(8, 4));
        if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
            return null;

        float minX = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0x0C, 4));
        float minY = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0x10, 4));
        float maxX = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0x18, 4));
        float maxY = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0x1C, 4));
        int size = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(0x24, 4));
        byte fill = b[0x28];
        int dataAt = Header + height * 8;
        if (size < height * 8 || b.Length < Header + size)
            return null;

        int dataLen = size - height * 8;
        var isWater = new bool[width * height];
        Array.Fill(isWater, true); // cells outside every run hold `fill` (sea level -0.4m)

        for (int r = 0; r < height; r++)
        {
            int o = Header + r * 8;
            int first = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o, 2));
            int count = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o + 2, 2));
            int off = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(o + 4, 4));
            if (count == 0)
                continue;
            long start = (long)off + first;
            if (first + count > width || start < 0 || start + count > dataLen)
                return null;
            int rowBase = r * width;
            int s = dataAt + (int)start;
            for (int k = 0; k < count; k++)
                isWater[rowBase + first + k] = b[s + k] <= fill;
        }

        // MHIU row 0 is south edge (min Y)
        return MergeMaskToPatches(isWater, width, height, minX, minY, maxX, maxY, row0IsNorth: false, seaLevelZ: 0f);
    }

    private static WaterPatch[] MergeMaskToPatches(
        bool[] mask,
        int cols,
        int rows,
        float minX,
        float minY,
        float maxX,
        float maxY,
        bool row0IsNorth,
        float seaLevelZ)
        => MergeMaskToPatchesWithBudget(mask, cols, rows, minX, minY, maxX, maxY, row0IsNorth, seaLevelZ, MaxWaterQuads, out _);

    private static WaterPatch[] MergeMaskToPatchesWithBudget(
        bool[] mask,
        int cols,
        int rows,
        float minX,
        float minY,
        float maxX,
        float maxY,
        bool row0IsNorth,
        float seaLevelZ,
        int maxQuads,
        out int cellMeters)
    {
        bool[] curMask = mask;
        int curCols = cols;
        int curRows = rows;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            var patches = GreedyMergeRectangles(curMask, curCols, curRows, minX, minY, maxX, maxY, row0IsNorth, seaLevelZ);
            cellMeters = (int)MathF.Round((maxX - minX) / curCols);
            if (patches.Length <= maxQuads || curCols <= 64 || curRows <= 64)
                return patches;

            // Downsample 2x2 conservatively (only mark water if ALL 4 sub-cells are water so water never bleeds inland)
            int nextCols = curCols / 2;
            int nextRows = curRows / 2;
            var nextMask = new bool[nextCols * nextRows];
            for (int r = 0; r < nextRows; r++)
            {
                int r0 = r * 2 * curCols;
                int r1 = (r * 2 + 1) * curCols;
                int dst = r * nextCols;
                for (int c = 0; c < nextCols; c++)
                {
                    int c0 = c * 2;
                    nextMask[dst + c] = curMask[r0 + c0] && curMask[r0 + c0 + 1]
                        && curMask[r1 + c0] && curMask[r1 + c0 + 1];
                }
            }
            curMask = nextMask;
            curCols = nextCols;
            curRows = nextRows;
        }

        cellMeters = (int)MathF.Round((maxX - minX) / curCols);
        return GreedyMergeRectangles(curMask, curCols, curRows, minX, minY, maxX, maxY, row0IsNorth, seaLevelZ);
    }

    private static WaterPatch[] GreedyMergeRectangles(
        bool[] mask,
        int cols,
        int rows,
        float minX,
        float minY,
        float maxX,
        float maxY,
        bool row0IsNorth,
        float seaLevelZ)
    {
        float cellW = (maxX - minX) / cols;
        float cellH = (maxY - minY) / rows;
        var visited = new bool[cols * rows];
        var list = new List<WaterPatch>(4096);
        int id = 0;

        for (int r = 0; r < rows; r++)
        {
            int rowOff = r * cols;
            for (int c = 0; c < cols; c++)
            {
                if (!mask[rowOff + c] || visited[rowOff + c])
                    continue;

                // Extend maximally rightwards
                int w = 1;
                while (c + w < cols && mask[rowOff + c + w] && !visited[rowOff + c + w])
                    w++;

                // Extend maximally downwards while full span [c .. c + w) is unvisited water
                int h = 1;
                while (r + h < rows)
                {
                    int nrOff = (r + h) * cols;
                    bool fullRow = true;
                    for (int x = c; x < c + w; x++)
                    {
                        if (!mask[nrOff + x] || visited[nrOff + x])
                        {
                            fullRow = false;
                            break;
                        }
                    }
                    if (!fullRow)
                        break;
                    h++;
                }

                for (int dy = 0; dy < h; dy++)
                {
                    int vOff = (r + dy) * cols;
                    for (int dx = 0; dx < w; dx++)
                        visited[vOff + c + dx] = true;
                }

                float x0 = minX + c * cellW;
                float x1 = minX + (c + w) * cellW;
                float y0, y1;
                if (row0IsNorth)
                {
                    y1 = maxY - r * cellH;
                    y0 = maxY - (r + h) * cellH;
                }
                else
                {
                    y0 = minY + r * cellH;
                    y1 = minY + (r + h) * cellH;
                }

                list.Add(new WaterPatch
                {
                    Shape = WaterPatchShape.Quad,
                    Min = new Vector2(x0, y0),
                    Max = new Vector2(x1, y1),
                    Height = seaLevelZ,
                    ID = id++
                });
            }
        }

        return list.ToArray();
    }
}
