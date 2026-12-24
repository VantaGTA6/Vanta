#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Vanta.Games.GTA6;

/// <summary>
/// The user's own versions of game textures: one DDS per texture in a folder, named <c>&lt;name&gt;.&lt;hash&gt;.dds</c>. Vanta shows them in
/// place of the originals; the game's archives are never written.
/// </summary>
public sealed class TextureReplacements
{
    readonly object _lock = new();
    Dictionary<ulong, string>? _files;

    public string Folder { get; }
    public TextureReplacements(string? folder = null) =>
        Folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Vanta", "Textures");

    Dictionary<ulong, string> Files()
    {
        if (_files is not null) return _files;
        _files = new();
        if (Directory.Exists(Folder))
            foreach (var f in Directory.EnumerateFiles(Folder, "*.dds"))
                if (HashOf(f) is { } h) _files[h] = f;
        return _files;
    }

    static ulong? HashOf(string file)
    {
        string stem = Path.GetFileNameWithoutExtension(file);
        int dot = stem.LastIndexOf('.');
        string hex = stem[(dot + 1)..];
        return hex.Length == 16 && ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h) ? h : null;
    }

    /// <summary>Forget the list of files, so that changes made in the folder are seen.</summary>
    public void Refresh() { lock (_lock) _files = null; }

    public string? FileOf(ulong hash) { lock (_lock) return Files().GetValueOrDefault(hash); }

    /// <summary>The DDS that stands in for a texture, or null when it has none (or its file is gone).</summary>
    public byte[]? Read(ulong hash)
    {
        if (FileOf(hash) is not { } f) return null;
        try { return File.ReadAllBytes(f); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public string Set(ulong hash, string name, byte[] dds)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        lock (_lock)
        {
            Directory.CreateDirectory(Folder);
            var files = Files();
            string path = files.GetValueOrDefault(hash) ?? Path.Combine(Folder, $"{name}.{hash:x16}.dds");
            File.WriteAllBytes(path, dds);
            return files[hash] = path;
        }
    }

    public bool Remove(ulong hash)
    {
        lock (_lock)
        {
            if (!Files().Remove(hash, out var f)) return false;
            File.Delete(f);
            return true;
        }
    }
}
