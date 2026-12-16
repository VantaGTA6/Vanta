using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer.Tools;

public class BinarySearchResult
{
	public GameArchiveFileInfo FileEntry { get; set; }

	public int Offset { get; set; }

	public int Length { get; set; }

	public BinarySearchResult(GameArchiveFileInfo entry, int offset, int length)
	{
		FileEntry = entry;
		Offset = offset;
		Length = length;
	}
}
