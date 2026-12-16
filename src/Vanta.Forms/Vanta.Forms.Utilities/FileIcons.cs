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
		ComponentResourceManager componentResourceManager = new ComponentResourceManager(typeof(FileIcons));
		FileImageList16 = new ImageList(components);
		FileImageList16.ColorDepth = ColorDepth.Depth32Bit;
		FileImageList16.TransparentColor = Color.Transparent;
		try
		{
			FileImageList16.ImageStream = (ImageListStreamer)componentResourceManager.GetObject("FileImageList16.ImageStream");
		}
		catch
		{
			FileImageList16.ImageSize = new Size(16, 16);
			for (int i = 0; i < 32; i++)
			{
				FileImageList16.Images.Add(new Bitmap(16, 16));
			}
		}
		FileImageList16.Images.SetKeyName(0, "Vanta.Hotdog.ico");
		FileImageList16.Images.SetKeyName(1, "Vanta.Icons.Cowboy_16.png");
		FileImageList16.Images.SetKeyName(2, "Folder_16x16.png");
		FileImageList16.Images.SetKeyName(3, "FolderOpen_16x16_72.png");
		FileImageList16.Images.SetKeyName(4, "OrganizerHS.png");
		FileImageList16.Images.SetKeyName(5, "document_16xLG.png");
		FileImageList16.Images.SetKeyName(6, "Textfile_818_16x.png");
		FileImageList16.Images.SetKeyName(7, "XMLFile_828_16x.png");
		FileImageList16.Images.SetKeyName(8, "ImageMapFile(map)_459.png");
		FileImageList16.Images.SetKeyName(9, "ChangeNodeURLfromFile_358.png");
		FileImageList16.Images.SetKeyName(10, "ID_FILE_PAGE_SETUP.png");
		FileImageList16.Images.SetKeyName(11, "WindowsForm_817_16x.png");
		FileImageList16.Images.SetKeyName(12, "ASCube_16xLG.png");
		FileImageList16.Images.SetKeyName(13, "3DScene_16x.png");
		FileImageList16.Images.SetKeyName(14, "script_16xLG.png");
		FileImageList16.Images.SetKeyName(15, "manifest_16xLG.png");
		FileImageList16.Images.SetKeyName(16, "filmstrip_16xLG.png");
		FileImageList16.Images.SetKeyName(17, "resource_16xLG.png");
		FileImageList16.Images.SetKeyName(18, "CanvasElement_10701.png");
		FileImageList16.Images.SetKeyName(19, "animation_16xLG.png");
		FileImageList16.Images.SetKeyName(20, "Assembly_6212.png");
		FileImageList16.Images.SetKeyName(21, "Library_6213.png");
		FileImageList16.Images.SetKeyName(22, "process_16xLG.png");
		FileImageList16.Images.SetKeyName(23, "Soundfile_461.png");
		FileImageList16.Images.SetKeyName(24, "AudioPlayback_AudioDRMSupport.png");
	}
}
