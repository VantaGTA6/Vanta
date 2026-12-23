using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>Where a list of textures comes from: a texture archive (.ttpf, a texture container) or the textures a model uses.</summary>
public sealed record TextureSourceItem(string Name, string Kind, int Count, object Handle)
{
	public override string ToString() => $"{Name} ({Count})";
}

/// <summary>One texture of a source. <see cref="Handle"/> belongs to the provider.</summary>
public sealed record TextureListItem(string Name, ulong Hash, int Width, int Height, int Mips, int Slices, string Format, string Source, object Handle)
{
	/// <summary>A file name without extension for exports: the name, or the hash when the name is only an index.</summary>
	public string FileStem
	{
		get
		{
			string s = string.IsNullOrWhiteSpace(Name) ? $"{Hash:x16}" : Name;
			foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
			return s;
		}
	}
}

/// <summary>
/// A game whose textures can be browsed as dictionaries, searched across every archive and exported in bulk.
/// GTA VI: Rpf9FileManager (ETPF entries of .ttpf and texture containers, BCPack included).
/// </summary>
public interface ITextureLibrary
{
	/// <summary>Null when textures can be listed; otherwise why not (no game loaded, still loading).</summary>
	string TexturesUnavailableReason { get; }

	/// <summary>Every loaded archive that holds textures.</summary>
	IReadOnlyList<TextureSourceItem> TextureSources();

	/// <summary>The source for an Explorer file: its own archive for a texture or a texture archive, the textures it uses for a model; null otherwise.</summary>
	TextureSourceItem TextureSourceOf(GameArchiveFileInfo file);

	IReadOnlyList<TextureListItem> Textures(TextureSourceItem source);

	/// <summary>Size and format of <paramref name="file"/> when it is a single texture, or null. Reads nothing from disk.</summary>
	TextureListItem DescribeTexture(GameArchiveFileInfo file) => null;

	/// <summary>Textures of every archive whose name contains <paramref name="text"/> or whose hash is <paramref name="text"/> (hex).</summary>
	IReadOnlyList<TextureListItem> SearchTextures(string text, int limit);

	/// <summary>The texture with its whole mip chain (one array slice), or null.</summary>
	Texture LoadTexture(TextureListItem item, int slice = 0);

	/// <summary>DDS file bytes of one slice with every mip, or null.</summary>
	byte[] ExportDds(TextureListItem item, int slice = 0);
}
