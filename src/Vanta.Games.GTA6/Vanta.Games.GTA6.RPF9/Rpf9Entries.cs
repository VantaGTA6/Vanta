using System.Collections.Generic;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.RPF9;

public class Rpf9DirectoryEntry : GameArchiveEntryBase, GameArchiveDirectory, GameArchiveEntry
{
	public List<GameArchiveDirectory> Directories { get; set; } = new List<GameArchiveDirectory>();

	public List<GameArchiveFileInfo> Files { get; set; } = new List<GameArchiveFileInfo>();

	public override string ToString() => "Directory: " + Path;
}

public class Rpf9FileEntry : GameArchiveEntryBase, GameArchiveFileInfo, GameArchiveEntry
{
	public ulong Offset { get; set; }

	public uint FileHash { get; set; }

	/// <summary>Id de 64 bits do TOC (Murmur3 do nome); 0 se o dump nao traz a coluna.</summary>
	public ulong FileId64 { get; set; }

	public uint Flags { get; set; }

	public uint UncompressedSize { get; set; }

	public bool IsEncrypted { get; set; }

	public bool IsCompressed { get; set; }

	public bool IsResource { get; set; }

	public EtpfTextureInfo TextureInfo { get; set; }

	public bool IsArchive => NameLower?.EndsWith(".rpf") ?? false;

	public long GetFileSize() => Size > 0 ? Size : UncompressedSize;

	public override string ToString() => "File: " + Path;
}
