using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>The image list of the gallery: one tile per file type, then the most recently used thumbnails.</summary>
public sealed class ThumbnailCache : IDisposable
{
	public const int TileSize = 128;

	private readonly int capacity;

	private readonly Stack<int> free = new();

	private readonly Dictionary<object, LinkedListNode<(object Key, int Slot)>> known = new();

	/// <summary>Most recently used first. A slot of -1 is a file that has no picture.</summary>
	private readonly LinkedList<(object Key, int Slot)> order = new();

	public ImageList Images { get; } = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(TileSize, TileSize) };

	public ThumbnailCache(int capacity = 512)
	{
		this.capacity = capacity;
		// Without a handle the list only keeps references to the images it is given, and they are disposed after adding.
		_ = Images.Handle;
	}

	public void SetTheme(Theme theme)
	{
		int i = 0;
		foreach (FileTypeIcon icon in Enum.GetValues<FileTypeIcon>())
		{
			using Bitmap glyph = FileGlyphs.Render(icon, 56, theme);
			using var tile = new Bitmap(TileSize, TileSize);
			using (Graphics g = Graphics.FromImage(tile)) g.DrawImage(glyph, (TileSize - 56) / 2, (TileSize - 56) / 2, 56, 56);
			if (i < Images.Images.Count) Images.Images[i] = tile;
			else Images.Images.Add(tile);
			i++;
		}
	}

	/// <summary>False when the file has not been drawn yet; a slot of -1 means that it cannot be.</summary>
	public bool TryGet(object key, out int slot)
	{
		slot = -1;
		if (!known.TryGetValue(key, out var node)) return false;
		order.Remove(node);
		order.AddFirst(node);
		slot = node.Value.Slot;
		return true;
	}

	public int Add(object key, Image image)
	{
		if (known.Remove(key, out var old)) order.Remove(old);
		if (old != null) Release(old.Value.Slot);
		if (order.Count >= capacity)
		{
			Release(order.Last.Value.Slot);
			known.Remove(order.Last.Value.Key);
			order.RemoveLast();
		}
		int slot = -1;
		if (image != null && free.TryPop(out int reused)) Images.Images[slot = reused] = image;
		else if (image != null)
		{
			Images.Images.Add(image);
			slot = Images.Images.Count - 1;
		}
		known[key] = order.AddFirst((key, slot));
		return slot;
	}

	private void Release(int slot)
	{
		if (slot >= 0) free.Push(slot);
	}

	public void Dispose() => Images.Dispose();
}
