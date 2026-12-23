using System.IO;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>One entry of the tree as the search sees it. Everything beyond the name is worked out only when a filter asks.</summary>
public sealed class ExplorerFile : ISearchableFile
{
	private readonly FileManager manager;

	private readonly MainTreeFolder folder;

	private readonly GameArchiveFileInfo file;

	private readonly string diskPath;

	private readonly string root;

	private TextureListItem texture;

	private bool textureRead;

	public string Name { get; }

	private ExplorerFile(FileManager manager, string name)
	{
		this.manager = manager;
		Name = name;
	}

	public ExplorerFile(FileManager manager, MainTreeFolder folder) : this(manager, folder.Name) => this.folder = folder;

	public ExplorerFile(FileManager manager, GameArchiveFileInfo file) : this(manager, file.Name) => this.file = file;

	public ExplorerFile(FileManager manager, string diskPath, string root) : this(manager, System.IO.Path.GetFileName(diskPath))
	{
		this.diskPath = diskPath;
		this.root = root;
	}

	public ExplorerFile(FileManager manager, MainListItem item) : this(manager, item.Name)
	{
		folder = item.Folder;
		file = item.File;
		if (folder == null && file == null) diskPath = item.FullPath;
	}

	/// <summary>Size and format when this is a single texture; null otherwise.</summary>
	public TextureListItem Texture
	{
		get
		{
			if (!textureRead)
			{
				textureRead = true;
				if (file != null) texture = (manager as ITextureLibrary)?.DescribeTexture(file);
			}
			return texture;
		}
	}

	public string Path => folder?.Path ?? file?.Path ?? (root != null && diskPath.StartsWith(root) ? diskPath[root.Length..] : diskPath);

	public string Kind => folder != null ? (folder.Archive != null ? "archive" : "folder") : Texture != null ? "image" : KindOf(manager?.GetFileType(Name));

	public string Format => System.IO.Path.GetExtension(Name).TrimStart('.') + (Texture != null ? " " + Texture.Format : "");

	public string Hash => Texture != null ? Texture.Hash.ToString("x16") : Name;

	public long? Size => file?.Size ?? folder?.Archive?.Size ?? (diskPath != null ? new FileInfo(diskPath) is { Exists: true } info ? info.Length : null : null);

	public int? Width => Texture?.Width;

	public int? Height => Texture?.Height;

	public int? Mips => Texture?.Mips;

	public static string KindOf(FileTypeInfo type) => type?.Icon switch
	{
		null => "file",
		FileTypeIcon.Animation => "animation",
		FileTypeIcon.Movie => "video",
		FileTypeIcon.Collisions => "collision",
		FileTypeIcon.Archive => "archive",
		_ => type.DefaultAction switch
		{
			FileTypeAction.ViewModels => "model",
			FileTypeAction.ViewTextures => "image",
			FileTypeAction.ViewAudio => "audio",
			FileTypeAction.ViewScript => "script",
			FileTypeAction.ViewText => "text",
			FileTypeAction.ViewXml => "metadata",
			_ => type.XmlConvertible ? "metadata" : "file",
		},
	};
}
