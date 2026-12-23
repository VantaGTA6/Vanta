using System.Drawing;
using System.Drawing.Text;

namespace Vanta.Forms.Themes;

/// <summary>Monochrome icons from the symbol font that ships with Windows, tinted to the current theme.</summary>
public static class Glyph
{
	public const string Sun = "\uE706";
	public const string Moon = "\uE708";
	public const string Screen = "\uE7F4";

	public static Bitmap Render(string glyph, Color color, int size)
	{
		var bitmap = new Bitmap(size, size);
		using var g = Graphics.FromImage(bitmap);
		using var font = new Font("Segoe MDL2 Assets", size * 0.86f, GraphicsUnit.Pixel);
		using var brush = new SolidBrush(color);
		using var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
		g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
		g.DrawString(glyph, font, brush, new RectangleF(0, 0, size, size), format);
		return bitmap;
	}
}
