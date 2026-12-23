using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Utilities;

/// <summary>File type icons drawn at any size, with one colour per family that reads on light and dark backgrounds.</summary>
public static class FileGlyphs
{
	/// <summary>Replaces the images of the list, one per <see cref="FileTypeIcon"/>.</summary>
	public static void Fill(ImageList list, int size, Theme theme)
	{
		list.Images.Clear();
		list.ColorDepth = ColorDepth.Depth32Bit;
		list.ImageSize = new Size(size, size);
		foreach (FileTypeIcon icon in Enum.GetValues<FileTypeIcon>()) list.Images.Add(Render(icon, size, theme));
	}

	public static Bitmap Render(FileTypeIcon icon, int size, Theme theme)
	{
		var (glyph, dark, light) = Describe(icon);
		Color color = ColorTranslator.FromHtml(theme.IsDark ? dark : light);
		return glyph == null ? Folder(size, color) : Glyph.Render(glyph, color, size);
	}

	private static (string Glyph, string Dark, string Light) Describe(FileTypeIcon icon) => icon switch
	{
		FileTypeIcon.Folder or FileTypeIcon.FolderOpen => (null, "#E8B75A", "#C98A16"),
		FileTypeIcon.Archive => ("\uE7B8", "#E0A070", "#A8541A"),
		FileTypeIcon.TextFile => ("\uE8A4", "#A8C7E8", "#3A6EA5"),
		FileTypeIcon.XmlFile or FileTypeIcon.Manifest => ("\uE943", "#8FD3A8", "#1F7A45"),
		FileTypeIcon.ImageFile or FileTypeIcon.Image or FileTypeIcon.Canvas => ("\uEB9F", "#D79BEA", "#8A35A8"),
		FileTypeIcon.LinkFile => ("\uE8A7", "#A3A6B0", "#5C606B"),
		FileTypeIcon.SystemFile or FileTypeIcon.Process => ("\uE713", "#A3A6B0", "#5C606B"),
		FileTypeIcon.Application => ("\uE737", "#A3A6B0", "#5C606B"),
		FileTypeIcon.Piece => ("\uF158", "#7AB8F5", "#1D62C8"),
		FileTypeIcon.Level => ("\uE707", "#6FD0C4", "#0F7D70"),
		FileTypeIcon.Script => ("\uE756", "#E6D57A", "#7E6A00"),
		FileTypeIcon.Movie => ("\uE8B2", "#F09CB5", "#B02A57"),
		FileTypeIcon.Animation => ("\uE805", "#F2A35E", "#B5560B"),
		FileTypeIcon.Collisions => ("\uE809", "#9FB4C8", "#4A647C"),
		FileTypeIcon.Library => ("\uE8F1", "#A3A6B0", "#5C606B"),
		FileTypeIcon.Audio or FileTypeIcon.AudioPlayback => ("\uE8D6", "#7FD6E8", "#0B7488"),
		_ => ("\uE7C3", "#A3A6B0", "#5C606B"),
	};

	private static Bitmap Folder(int size, Color color)
	{
		var bitmap = new Bitmap(size, size);
		using var g = Graphics.FromImage(bitmap);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		float u = size / 16f;
		using var back = new SolidBrush(Color.FromArgb(170, color));
		using var front = new SolidBrush(color);
		g.FillPolygon(back, new[] { new PointF(1 * u, 3 * u), new PointF(6 * u, 3 * u), new PointF(7.5f * u, 4.5f * u), new PointF(15 * u, 4.5f * u), new PointF(15 * u, 7 * u), new PointF(1 * u, 7 * u) });
		g.FillRectangle(front, 1 * u, 6 * u, 14 * u, 7.5f * u);
		return bitmap;
	}
}
