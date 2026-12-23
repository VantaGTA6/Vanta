using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Gallery view: the same list with a picture for each texture and model. Pictures are made in the background, one at a time,
/// and only for the files on screen; scrolling past a file drops its request.
/// </summary>
public partial class ExploreForm
{
	public static Setting GallerySetting = Settings.Register("Explorer.Gallery", SettingType.Bool, false);

	private const long MaxThumbnailFile = 64L << 20;

	private readonly ThumbnailCache thumbnails = new();

	private readonly List<(MainListItem Item, int Index)> wanted = new();

	private readonly ToolStripMenuItem galleryMenu = new("Gallery") { Name = "ViewGalleryMenu", ShortcutKeys = Keys.Control | Keys.G };

	private readonly ToolStripButton galleryButton = new("Gallery") { Name = "GalleryButton", DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = "Gallery: pictures of textures and models (Ctrl+G)" };

	private bool gallery;

	private bool drawing;

	private bool choosing;

	private void InitGallery()
	{
		galleryMenu.Click += (_, _) => ShowGallery(!gallery);
		galleryButton.Click += (_, _) => ShowGallery(!gallery);
		ViewMenu.DropDownItems.Insert(ViewMenu.DropDownItems.IndexOf(ViewDetailsMenu) + 1, galleryMenu);
		MainToolbar.Items.Insert(MainToolbar.Items.IndexOf(SelectionPreviewButton), galleryButton);
		GalleryThemeChanged(null, null);
		Theme.Changed += GalleryThemeChanged;
		FormClosed += (_, _) =>
		{
			Theme.Changed -= GalleryThemeChanged;
			wanted.Clear();
		};
		if (GallerySetting.GetBool()) ShowGallery(true);
	}

	private void GalleryThemeChanged(object sender, EventArgs e)
	{
		Theme theme = Theme.GetTheme();
		thumbnails.SetTheme(theme);
		Image old = galleryButton.Image;
		galleryButton.Image = Glyph.Render("\uE8A9", theme.Fore, 16);
		old?.Dispose();
		if (gallery) MainListView.Invalidate();
	}

	private void ShowGallery(bool show)
	{
		SetView(show ? System.Windows.Forms.View.LargeIcon : System.Windows.Forms.View.Details);
		if (!show) return;
		ViewLargeIconsMenu.Checked = false;
		gallery = galleryMenu.Checked = galleryButton.Checked = true;
		GallerySetting.Set(true);
		MainListView.LargeImageList = thumbnails.Images;
	}

	/// <summary>Every other view comes through here first.</summary>
	private void LeaveGallery()
	{
		if (!gallery) return;
		gallery = galleryButton.Checked = false;
		GallerySetting.Set(false);
		wanted.Clear();
		MainListView.LargeImageList = largeIcons;
	}

	private static object ThumbnailKey(MainListItem item) => (object)item.File ?? item.FullPath ?? item.Path;

	private int ImageIndexOf(MainListItem item, int index)
	{
		if (!gallery || item.Folder != null || ExplorerFile.KindOf(item.FileType) is not ("image" or "model")) return (int)item.Icon;
		if (thumbnails.TryGet(ThumbnailKey(item), out int slot)) return slot >= 0 ? slot : (int)item.Icon;
		if (!choosing && !wanted.Any(w => w.Item == item))
		{
			wanted.Add((item, index));
			if (!drawing) BeginInvoke(DrawThumbnails);
		}
		return (int)item.Icon;
	}

	private async void DrawThumbnails()
	{
		if (drawing) return;
		drawing = true;
		try
		{
			while (NextThumbnail() is { } next)
			{
				Bitmap picture = null;
				await PreviewPane.Work.WaitAsync();
				try { picture = await Task.Run(() => MakeThumbnail(next.Item)); }
				catch (Exception ex) when (ex is not OutOfMemoryException) { }
				finally { PreviewPane.Work.Release(); }
				if (IsDisposed) return;
				thumbnails.Add(ThumbnailKey(next.Item), picture);
				picture?.Dispose();
				if (IsShown(next.Item, next.Index)) MainListView.RedrawItems(next.Index, next.Index, true);
			}
		}
		finally { drawing = false; }
	}

	private bool IsShown(MainListItem item, int index)
	{
		if (!gallery || CurrentFiles == null || index >= CurrentFiles.Count || index >= MainListView.VirtualListSize || CurrentFiles[index] != item) return false;
		return MainListView.GetItemRect(index).IntersectsWith(MainListView.ClientRectangle);
	}

	private (MainListItem Item, int Index)? NextThumbnail()
	{
		// Asking where an item is can make the list ask for its picture again.
		choosing = true;
		try
		{
			while (wanted.Count > 0)
			{
				var next = wanted[0];
				wanted.RemoveAt(0);
				if (IsShown(next.Item, next.Index)) return next;
			}
			return null;
		}
		finally { choosing = false; }
	}

	private Bitmap MakeThumbnail(MainListItem item)
	{
		if (GetFileManager(item) is not { } manager || item.FileSize > MaxThumbnailFile) return null;
		GameArchiveFileInfo file = item.File;
		byte[] data = null;
		if (file == null)
		{
			data = File.ReadAllBytes(item.FullPath);
			file = manager.CreateFileEntry(item.Name, item.FullPath, ref data);
		}
		if (ExplorerFile.KindOf(item.FileType) == "model")
		{
			data ??= file.Archive?.ExtractFile(file);
			return data == null ? null : ModelThumbnail.Render(manager.LoadPiecePack(file, data), ThumbnailCache.TileSize);
		}
		Texture texture = data == null && manager is ITextureLibrary library && library.DescribeTexture(file) is { } entry ? library.LoadTexture(entry)
			: manager.LoadTexturePack(file, data ?? file.Archive?.ExtractFile(file))?.Textures?.Values.FirstOrDefault();
		if (texture == null) return null;
		using Bitmap image = TextureBitmap.Decode(texture, ThumbnailCache.TileSize);
		return TextureBitmap.Tile(image, ThumbnailCache.TileSize);
	}
}
