using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Vanta.Games.GTA6.RPF9;

internal static class EtpfTextureAliases
{
    private const uint Magic = 0x50554445; // EDUP
    private const int RecordSize = 16;
    private const int ChunkSize = 65536;
    private const int MaxPairs = 65536;
    // Xbox build 1.0.2.1. The resource can be absent from the carved index.
    private const long XboxCatalogOffset = 0xB6CA000;

    internal static void Load(Rpf9File archive, Dictionary<ulong, Rpf9FileEntry> textures)
    {
        if (archive == null || textures.Count == 0)
            return;

        try
        {
            var (first, _) = archive.LoadResourceSegments(XboxCatalogOffset, 1);
            if (!TryReadCount(first, out int count))
                return;

            int bytes = 8 + count * RecordSize;
            int chunks = (bytes + ChunkSize - 1) / ChunkSize;
            if (chunks == 1)
            {
                Apply(first, textures);
                return;
            }

            var (system, graphics) = archive.LoadResourceSegments(XboxCatalogOffset, chunks);
            if (system.Length + graphics.Length < bytes)
                return;

            var payload = new byte[bytes];
            int copied = Math.Min(system.Length, payload.Length);
            system.AsSpan(0, copied).CopyTo(payload);
            graphics.AsSpan(0, payload.Length - copied).CopyTo(payload.AsSpan(copied));
            Apply(payload, textures);
        }
        catch (IOException)
        {
            // The physical texture index stays usable if the optional catalog cannot be read.
        }
    }

    internal static int Apply(ReadOnlySpan<byte> data, Dictionary<ulong, Rpf9FileEntry> textures)
    {
        if (!TryReadCount(data, out int count) || data.Length < 8 + count * RecordSize)
            return 0;

        var aliases = new Dictionary<ulong, Rpf9FileEntry>(count);
        for (int i = 0; i < count; i++)
        {
            var record = data.Slice(8 + i * RecordSize, RecordSize);
            ulong source = BinaryPrimitives.ReadUInt64LittleEndian(record);
            ulong target = BinaryPrimitives.ReadUInt64LittleEndian(record[8..]);
            if (source == 0 || source == target || textures.ContainsKey(source) ||
                !textures.TryGetValue(target, out var entry) || entry.TextureInfo?.Hash64 != target)
                continue;
            aliases.TryAdd(source, entry);
        }

        foreach (var alias in aliases)
            textures.Add(alias.Key, alias.Value);
        return aliases.Count;
    }

    private static bool TryReadCount(ReadOnlySpan<byte> data, out int count)
    {
        count = 0;
        if (data.Length < 8 || BinaryPrimitives.ReadUInt32LittleEndian(data) != Magic)
            return false;
        count = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        return count is > 0 and <= MaxPairs;
    }
}
