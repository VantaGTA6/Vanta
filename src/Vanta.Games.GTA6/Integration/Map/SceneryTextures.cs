using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Textures for models seen small: read without the mips nobody would see, and shared by the models read about the same time.</summary>
internal sealed class SceneryTextures(Func<ulong, int, Texture> load)
{
    /// <summary>Up to this size a texture is read whole: it costs little, and some effects of the materials take only the size they know.</summary>
    internal const int Whole = 512;
    const int Kept = 1024;

    ConcurrentDictionary<(ulong, int), Lazy<Texture>> _recent = new(), _older = new();

    /// <summary>Whether a texture may lose its larger mips before its model is put together: only pictures in compressed blocks,
    /// and not the curtains, whose windows are looked for pixel by pixel.</summary>
    internal static bool MayReduce(ulong hash, uint dxgiFormat) =>
        dxgiFormat is (>= 70 and <= 84) or (>= 94 and <= 99) && hash != Gta6WindowPreview.CurtainAtlasHash;

    /// <summary>What one model asks for its textures. The same one is the same object every time within the model.</summary>
    public Func<ulong, Texture> For(int size)
    {
        size = Math.Max(size, Whole);
        var own = new Dictionary<ulong, Texture>();
        return hash =>
        {
            if (hash == 0) return null;
            if (!own.TryGetValue(hash, out var texture)) own[hash] = texture = Shared(hash, size);
            return texture;
        };
    }

    Texture Shared(ulong hash, int size)
    {
        var older = Volatile.Read(ref _older);
        return Volatile.Read(ref _recent).GetOrAdd((hash, size), key => older.TryGetValue(key, out var known) ? known
            : new Lazy<Texture>(() => load(hash, size) is { Width: >= 4, Height: >= 4, Data.Length: > 0 } t ? t : null)).Value;
    }

    /// <summary>Lets go of what has not been asked for lately. One thread at a time.</summary>
    public void Trim()
    {
        if (_recent.Count < Kept) return;
        Volatile.Write(ref _older, _recent);
        Volatile.Write(ref _recent, new());
    }
}
