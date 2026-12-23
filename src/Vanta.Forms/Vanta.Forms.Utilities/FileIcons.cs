using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Utilities;

public class FileIcons : Component
{
	private IContainer components;

	private ImageList FileImageList16;

	public ImageList Icons => FileImageList16;

	public FileIcons()
	{
		InitializeComponent();
	}

	public FileIcons(IContainer container)
	{
		container.Add(this);
		InitializeComponent();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		components = new Container();
		FileImageList16 = new ImageList(components);
		FileImageList16.ColorDepth = ColorDepth.Depth32Bit;
		FileImageList16.TransparentColor = Color.Transparent;
		FileGlyphs.Fill(FileImageList16, 16, Vanta.Forms.Themes.Theme.GetTheme());
	}
}
