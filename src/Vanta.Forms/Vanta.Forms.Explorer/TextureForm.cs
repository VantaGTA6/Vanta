using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

public class TextureForm : Form
{
	public ExploreForm ExploreForm;

	public TexturePack Pack;

	public FileManager FileMan;

	private string FileName;

	private Texture CurrentTexture;
	private Texture ViewerSlice;
	private int ViewerSliceIndex = -1;
	private Texture ViewerSliceRoot;

	private void SetViewerImage(Image image)
	{
		var old = SelTexturePictureBox.Image;
		SelTexturePictureBox.Image = image;
		if (!ReferenceEquals(old, image)) old?.Dispose();
	}

	private void ResetViewerSlice()
	{
		ViewerSlice = null;
		ViewerSliceRoot = null;
		ViewerSliceIndex = -1;
	}

	private float CurrentZoom;

	private bool Modified;

	private bool LoadingTexture;

	private readonly bool InspectionOnly;

	public static Setting GammaCorrectionSetting = Settings.Register("TextureForm.GammaCorrection", SettingType.Bool, true);

	private IContainer components;

	private StatusStrip MainStatusBar;

	private ToolStripStatusLabel StatusLabel;

	private ToolStrip MainToolbar;

	private ToolStripSplitButton ToolbarNewButton;

	private ToolStripSplitButton ToolbarOpenButton;

	private ToolStripSplitButton ToolbarSaveButton;

	private ToolStripMenuItem ToolbarSaveMenu;

	private ToolStripMenuItem ToolbarSaveAsMenu;

	private ToolStripMenuItem ToolbarSaveTextureAsMenu;

	private ToolStripMenuItem ToolbarSaveAllTexturesMenu;

	private MenuStrip MainMenu;

	private ToolStripMenuItem FileMenu;

	private ToolStripMenuItem FileSaveMenu;

	private ToolStripMenuItem FileSaveAsMenu;

	private ToolStripMenuItem FileSaveTextureAsMenu;

	private ToolStripMenuItem FileSaveAllTexturesMenu;

	private ToolStripMenuItem EditMenu;

	private ToolStripMenuItem ViewMenu;

	private SaveFileDialog SaveDDSFileDialog;

	private FolderBrowserDialog FolderBrowserDialog;

	private OpenFileDialog OpenImageFileDialog;

	private SaveFileDialog SavePackFileDialog;

	private SplitContainer MainSplitContainer;

	private ListView TexturesListView;

	private ColumnHeader TextureNameColumnHeader;

	private ColumnHeader TextureSizeColumnHeader;

	private Label label5;

	private TextBox SelTextureNameTextBox;

	private TabControl TextureTabControl;

	private TabPage TextureTabPage;

	private ComboBox SelTextureZoomCombo;

	private ThemePanel SelTexturePanel;

	private PictureBox SelTexturePictureBox;

	private Label SelTextureMipLabel;

	private Label label4;

	private TabPage DetailsTabPage;

	private PropertyGrid DetailsPropertyGrid;

	private Label SelTextureSliceLabel;

	private Label label3;

	private ComboBox SelTextureSliceCombo;

	private ComboBox SelTextureMipCombo;

	private ComboBox SelTextureMaskCombo;

	private ToolStripSeparator toolStripSeparator1;

	private ToolStripButton ToolbarAddButton;

	private ToolStripButton ToolbarRemoveButton;

	private ToolStripButton ToolbarReplaceButton;

	private ToolStripButton ToolbarSaveSelectedButton;

	private ToolStripMenuItem EditAddMenu;

	private ToolStripMenuItem EditRemoveMenu;

	private ToolStripMenuItem EditReplaceMenu;

	private ToolStripMenuItem ViewZoomMenu;

	private ToolStripMenuItem ViewZoomFillMenu;

	private ToolStripMenuItem ViewZoom100Menu;

	private ToolStripMenuItem ViewZoom200Menu;

	private ToolStripMenuItem ViewZoom400Menu;

	private ToolStripMenuItem OptionsMenu;

	private ToolStripMenuItem OptionsGammaCorrectionMenu;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public GameArchiveFileInfo FileEntry { get; set; }

	public TextureForm(ExploreForm exploreForm, bool inspectionOnly = false)
	{
		InspectionOnly = inspectionOnly;
		ExploreForm = exploreForm;
		InitializeComponent();
		Theme.Apply(this);
		SelTextureMaskCombo.SelectedIndex = 0;
		OptionsGammaCorrectionMenu.Checked = GammaCorrectionSetting.GetBool();
		if (InspectionOnly)
		{
			SelTextureNameTextBox.ReadOnly = true;
			EditMenu.Visible = false;
			ToolbarNewButton.Visible = false;
			ToolbarOpenButton.Visible = false;
			ToolbarAddButton.Visible = false;
			ToolbarRemoveButton.Visible = false;
			ToolbarReplaceButton.Visible = false;
			ToolbarSaveButton.Visible = false;
			FileSaveMenu.Visible = false;
			FileSaveAsMenu.Visible = false;
		}
	}

	public void LoadTexturePack(TexturePack pack, FileManager fman, string filename = "")
	{
		ResetViewerSlice();
		SetViewerImage(null);
		Pack = pack;
		// Array export is intentionally selected-layer only; never label slice zero as all.
		FileSaveAllTexturesMenu.Visible = pack?.ViewerSliceCount <= 1;
		ToolbarSaveAllTexturesMenu.Visible = pack?.ViewerSliceCount <= 1;
		FileEntry = pack?.FileInfo;
		FileMan = fman ?? ExploreForm?.GetFileManager(FileEntry);
		if (pack == null)
		{
			return;
		}
		if (string.IsNullOrEmpty(filename))
		{
			if (FileEntry != null)
			{
				filename = FileEntry.Name;
			}
			else if (pack.FileInfo != null)
			{
				filename = Path.GetFileName(pack.FileInfo.Path);
			}
			if (string.IsNullOrEmpty(filename))
			{
				filename = "Texture Pack";
			}
		}
		FileName = filename;
		TexturesListView.Items.Clear();
		if (pack.Textures != null)
		{
			List<Texture> list = new List<Texture>(Pack.Textures.Values);
			list.Sort((Texture a, Texture b) => a.Name?.CompareTo(b.Name) ?? 0);
			foreach (Texture item in list)
			{
				ListViewItem listViewItem = TexturesListView.Items.Add(item.Name);
				listViewItem.ToolTipText = item.Name;
				listViewItem.Tag = item;
				listViewItem.SubItems.Add(item.Width + " x " + item.Height + ((item.Depth > 1) ? (" x " + item.Depth) : ""));
			}
			if (TexturesListView.Items.Count > 0)
			{
				TexturesListView.Items[0].Selected = true;
			}
			UpdateStatus(GetTexCountStr());
		}
		UpdateFormTitle();
		UpdateSaveAs();
	}

	private string GetTexCountStr()
	{
		Dictionary<string, Texture> dictionary = Pack?.Textures;
		if (dictionary == null)
		{
			return "";
		}
		return dictionary.Count + " texture" + ((dictionary.Count != 1) ? "s" : "");
	}

	private void SelectTexture(Texture tex)
	{
		TexturesListView.SelectedItems.Clear();
		if (tex == null)
		{
			return;
		}
		foreach (ListViewItem item in TexturesListView.Items)
		{
			if (item.Tag == tex)
			{
				item.Selected = true;
				break;
			}
		}
	}

	private void ShowTextureMip(Texture tex, int slice, int mip, bool mipchange)
	{
		if (LoadingTexture)
		{
			return;
		}
		LoadingTexture = true;
		CurrentTexture = tex;
		UpdateSelectedTextureMenus();
		if (tex == null)
		{
			SetViewerImage(null);
			ResetViewerSlice();
			SelTextureNameTextBox.Text = string.Empty;
			UpdateTextureSlicesCombo(0);
			UpdateTextureMipsCombo(0, 0, 0);
			DetailsPropertyGrid.SelectedObject = null;
			UpdateStatus(GetTexCountStr());
			LoadingTexture = false;
			return;
		}
		if (mipchange)
		{
			int slices = Pack?.LoadViewerSlice != null ? Pack.ViewerSliceCount : tex.Depth;
			slice = Math.Clamp(slice, 0, Math.Max(0, slices - 1));
			if (mip >= tex.MipLevels)
			{
				mip = tex.MipLevels - 1;
			}
		}
		else
		{
			ResetViewerSlice();
			UpdateTextureSlicesCombo(Pack?.LoadViewerSlice != null ? Pack.ViewerSliceCount : tex.Depth);
			UpdateTextureMipsCombo(tex.MipLevels, tex.Width, tex.Height);
		}
		SelTextureNameTextBox.Text = tex.Name;
		DetailsPropertyGrid.SelectedObject = tex;
		uint selectedTextureMask = GetSelectedTextureMask();
		bool gammaCorrection = GammaCorrectionSetting.GetBool();
		try
		{
			Texture display = tex;
			int localSlice = slice;
			if (Pack?.LoadViewerSlice != null)
			{
				if (!ReferenceEquals(ViewerSliceRoot, tex) || ViewerSliceIndex != slice)
				{
					ResetViewerSlice();
					ViewerSlice = slice == 0 ? tex : Pack.LoadViewerSlice(slice);
					if (ViewerSlice == null) throw new IOException("Source slice unavailable");
					ViewerSliceRoot = tex;
					ViewerSliceIndex = slice;
				}
				display = ViewerSlice;
				localSlice = 0;
			}
			int num = Math.Min(Math.Max(mip, 0), display.MipLevels - 1);
			byte[] pixels = DDSIO.GetPixels(display, num, localSlice, selectedTextureMask, gammaCorrection);
			int width = Math.Max(1, display.Width >> num);
			int height = Math.Max(1, display.Height >> num);
			if (pixels == null || pixels.Length != checked(width * height * 4))
				throw new IOException("Invalid decoded pixel buffer");
			Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
			try
			{
				Rectangle rect = new Rectangle(0, 0, width, height);
				BitmapData bitmapData = bitmap.LockBits(rect, ImageLockMode.WriteOnly, bitmap.PixelFormat);
				try
				{
					for (int y = 0; y < height; y++)
						Marshal.Copy(pixels, y * width * 4, bitmapData.Scan0 + y * bitmapData.Stride, width * 4);
				}
				finally { bitmap.UnlockBits(bitmapData); }
			}
			catch { bitmap.Dispose(); throw; }
			string text = width + " x " + height;
			SetViewerImage(bitmap);
			string texCountStr = GetTexCountStr();
			string text2 = tex.Name + ", slice " + slice + ", mip " + num + ", " + text;
			if (!string.IsNullOrEmpty(texCountStr))
			{
				UpdateStatus(texCountStr + ". " + text2);
			}
			else
			{
				UpdateStatus(text2);
			}
		}
		catch (Exception ex)
		{
			UpdateStatus("Error reading texture mip: " + ex.ToString());
			SetViewerImage(null);
		}
		UpdateZoom();
		LoadingTexture = false;
	}

	private void ShowCurrentTexture()
	{
		int selectedIndex = SelTextureSliceCombo.SelectedIndex;
		int selectedIndex2 = SelTextureMipCombo.SelectedIndex;
		ShowTextureMip(CurrentTexture, selectedIndex, selectedIndex2, mipchange: true);
	}

	private void AddTextures()
	{
		if (Pack?.Textures != null)
		{
			Texture[] array = OpenImageFiles(multi: true);
			if (array != null && array.Length != 0)
			{
				Texture tex = array[0];
				List<Texture> list = new List<Texture>();
				list.AddRange(Pack.Textures.Values);
				list.AddRange(array);
				Pack.BuildFromTextureList(list);
				Modified = true;
				LoadTexturePack(Pack, FileMan, FileName);
				SelectTexture(tex);
				UpdateModelFormTextures();
			}
		}
	}

	private void RemoveTexture()
	{
		if (Pack?.Textures == null || CurrentTexture == null)
		{
			return;
		}
		List<Texture> list = new List<Texture>();
		foreach (Texture value in Pack.Textures.Values)
		{
			if (value != CurrentTexture)
			{
				list.Add(value);
			}
		}
		Pack.BuildFromTextureList(list);
		Modified = true;
		LoadTexturePack(Pack, FileMan, FileName);
		SelectTexture(null);
		UpdateModelFormTextures();
	}

	private void ReplaceTexture()
	{
		if (Pack?.Textures == null || CurrentTexture == null)
		{
			return;
		}
		Texture[] array = OpenImageFiles(multi: false);
		if (array == null || array.Length == 0)
		{
			return;
		}
		Texture texture = array[0];
		if (texture == null)
		{
			return;
		}
		texture.Name = CurrentTexture.Name;
		List<Texture> list = new List<Texture>();
		foreach (Texture value in Pack.Textures.Values)
		{
			if (value != CurrentTexture)
			{
				list.Add(value);
			}
		}
		list.Add(texture);
		Pack.BuildFromTextureList(list);
		Modified = true;
		LoadTexturePack(Pack, FileMan, FileName);
		SelectTexture(texture);
		UpdateModelFormTextures();
	}

	private void RenameTexture(string name)
	{
		if (InspectionOnly || string.IsNullOrEmpty(name) || Pack?.Textures == null || CurrentTexture == null || CurrentTexture.Name == name)
		{
			return;
		}
		Texture currentTexture = CurrentTexture;
		currentTexture.Name = name;
		List<Texture> list = new List<Texture>();
		list.AddRange(Pack.Textures.Values);
		Pack.BuildFromTextureList(list);
		Modified = true;
		foreach (ListViewItem item in TexturesListView.Items)
		{
			if (item.Tag == currentTexture)
			{
				item.Text = currentTexture.Name;
				item.ToolTipText = currentTexture.Name;
				break;
			}
		}
		UpdateFormTitle();
		UpdateSaveAs();
		UpdateModelFormTextures();
	}

	private Texture[] OpenImageFiles(bool multi)
	{
		OpenImageFileDialog.Multiselect = multi;
		if (OpenImageFileDialog.ShowDialog() != DialogResult.OK)
		{
			return null;
		}
		string[] fileNames = OpenImageFileDialog.FileNames;
		if (fileNames == null)
		{
			return null;
		}
		List<Texture> list = new List<Texture>();
		string[] array = fileNames;
		foreach (string text in array)
		{
			if (File.Exists(text))
			{
				string text2 = Path.GetExtension(text).ToLowerInvariant();
				string text3 = "";
				Texture texture = null;
				try
				{
					texture = ((!(text2 == ".dds")) ? OpenImageFile(text) : OpenDDSFile(text));
				}
				catch (Exception ex)
				{
					text3 = ex.Message;
				}
				if (texture != null)
				{
					list.Add(texture);
				}
				else if (!string.IsNullOrEmpty(text3))
				{
					MessageBoxEx.Show(this, "Unable to load " + text + ".\nInfo: " + text3);
				}
			}
		}
		if (list.Count > 0)
		{
			return list.ToArray();
		}
		return null;
	}

	private Texture OpenDDSFile(string fn)
	{
		Texture texture = DDSIO.GetTexture(File.ReadAllBytes(fn));
		texture.Name = Path.GetFileNameWithoutExtension(fn);
		JenkIndex.Ensure(texture.Name?.ToLowerInvariant());
		return texture;
	}

	private Texture OpenImageFile(string fn)
	{
		Texture texture = Texture.CreateFromImageFile(fn);
		string fileName = Path.GetFileName(fn);
		string text = Path.GetExtension(fn).ToLowerInvariant();
		Form frm = new Form();
		frm.Text = "Import Image Options";
		frm.Size = new Size(300, 200);
		frm.FormBorderStyle = FormBorderStyle.FixedDialog;
		frm.MinimizeBox = false;
		frm.MaximizeBox = false;
		frm.StartPosition = FormStartPosition.CenterParent;
		Label value = new Label
		{
			AutoSize = true,
			Text = "File: " + fileName,
			Location = new Point(10, 10)
		};
		Label value2 = new Label
		{
			AutoSize = true,
			Text = $"Size: {texture.Width} x {texture.Height}",
			Location = new Point(10, 30)
		};
		Label value3 = new Label
		{
			AutoSize = true,
			Text = "Format:",
			Location = new Point(10, 60)
		};
		ComboBox comboBox = new ComboBox
		{
			Width = 160,
			Location = new Point(70, 57),
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		comboBox.Items.Add("DXT1/BC1 (RGB no alpha)");
		comboBox.Items.Add("DXT5/BC3 (RGBA)");
		comboBox.Items.Add("Uncompressed (RGBA)");
		comboBox.SelectedIndex = ((text == ".png" || text == ".gif") ? 1 : 0);
		CheckBox checkBox = new CheckBox
		{
			AutoSize = true,
			Text = "Generate Mips",
			Location = new Point(70, 90),
			Checked = true
		};
		Button button = new Button
		{
			Width = 80,
			Height = 23,
			Text = "Ok",
			Location = new Point(190, 130)
		};
		Button button2 = new Button
		{
			Width = 80,
			Height = 23,
			Text = "Cancel",
			Location = new Point(15, 130)
		};
		frm.Controls.Add(value);
		frm.Controls.Add(value3);
		frm.Controls.Add(value2);
		frm.Controls.Add(comboBox);
		frm.Controls.Add(checkBox);
		frm.Controls.Add(button);
		frm.Controls.Add(button2);
		frm.CancelButton = button2;
		button.Select();
		button.Click += (object? obj, EventArgs e) =>
		{
			frm.DialogResult = DialogResult.OK;
			frm.Close();
		};
		if (frm.ShowDialog(this) == DialogResult.Cancel)
		{
			return null;
		}
		int selectedIndex = comboBox.SelectedIndex;
		if (checkBox.Checked)
		{
			DDSIO.GenerateMips(texture);
		}
		switch (selectedIndex)
		{
		case 0:
			DDSIO.ConvertRGBA8ToBC1(texture);
			break;
		case 1:
			DDSIO.ConvertRGBA8ToBC3(texture);
			break;
		}
		return texture;
	}

	private void UpdateModelFormTextures()
	{
	}

	private void UpdateFormTitle()
	{
		Text = FileName + (Modified ? "*" : "") + " - Texture Pack - Vanta";
	}

	private void UpdateStatus(string text)
	{
		StatusLabel.Text = text;
	}

	private void UpdateZoom()
	{
		Image image = SelTexturePictureBox.Image;
		if (CurrentZoom <= 0f)
		{
			SelTexturePanel.AutoScroll = false;
			SelTexturePictureBox.SizeMode = PictureBoxSizeMode.Zoom;
			SelTexturePictureBox.Width = SelTexturePanel.Width - 2;
			SelTexturePictureBox.Height = SelTexturePanel.Height - 2;
			SelTexturePictureBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		}
		else
		{
			if (image == null) return;
			int width = Math.Max(1, (int)((float)image.Width * CurrentZoom));
			int height = Math.Max(1, (int)((float)image.Height * CurrentZoom));
			SelTexturePictureBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
			SelTexturePictureBox.SizeMode = PictureBoxSizeMode.StretchImage;
			SelTexturePictureBox.Width = width;
			SelTexturePictureBox.Height = height;
			SelTexturePanel.AutoScroll = true;
		}
	}

	private void UpdateSaveAs()
	{
		string text = Path.GetExtension(FileName ?? string.Empty).TrimStart('.').ToUpperInvariant();
		if (string.IsNullOrEmpty(text)) text = "Texture Pack";
		FileSaveMenu.Text = "Save " + text;
		FileSaveAsMenu.Text = "Save " + text + " As...";
		ToolbarSaveButton.Text = FileSaveMenu.Text;
		ToolbarSaveMenu.Text = FileSaveMenu.Text;
		ToolbarSaveAsMenu.Text = FileSaveAsMenu.Text;
	}

	private void UpdateSelectedTextureMenus()
	{
		if (CurrentTexture == null)
		{
			FileSaveTextureAsMenu.Text = "Save Texture As...";
			ToolbarSaveTextureAsMenu.Text = "Save Texture As...";
			ToolbarSaveSelectedButton.Text = "Save Selected Texture As...";
			FileSaveTextureAsMenu.Enabled = false;
			EditRemoveMenu.Enabled = false;
			EditReplaceMenu.Enabled = false;
			ToolbarSaveTextureAsMenu.Enabled = false;
			ToolbarSaveSelectedButton.Enabled = false;
			ToolbarRemoveButton.Enabled = false;
			ToolbarReplaceButton.Enabled = false;
		}
		else
		{
			string text = CurrentTexture.Name + ".dds";
			string text2 = "Save " + text + " As...";
			FileSaveTextureAsMenu.Text = text2;
			ToolbarSaveTextureAsMenu.Text = text2;
			ToolbarSaveSelectedButton.Text = text2;
			FileSaveTextureAsMenu.Enabled = true;
			EditRemoveMenu.Enabled = true;
			EditReplaceMenu.Enabled = true;
			ToolbarSaveTextureAsMenu.Enabled = true;
			ToolbarSaveSelectedButton.Enabled = true;
			ToolbarRemoveButton.Enabled = true;
			ToolbarReplaceButton.Enabled = true;
		}
	}

	private void SaveTexturePack(bool saveas = false)
	{
		if (InspectionOnly || Pack == null || string.IsNullOrEmpty(Path.GetExtension(FileName)))
		{
			return;
		}
		ExploreForm exploreForm = ExploreForm;
		if (exploreForm == null || !exploreForm.EditMode)
		{
			saveas = true;
		}
		bool flag = false;
		GameArchiveFileInfo fileInfo = Pack.FileInfo;
		if (fileInfo == null)
		{
			saveas = true;
		}
		else if (fileInfo?.Parent != null)
		{
			if (!saveas)
			{
				flag = true;
				string text = FileMan?.GetFileEditWarning(fileInfo);
				if (!string.IsNullOrEmpty(text))
				{
					text += " - Are you SURE you want to save this file?\r\nWARNING: This could cause permanent damage to your game!!!";
					if (MessageBoxEx.Show(this, text, "WARNING: Are you sure about this?", MessageBoxButtons.YesNo) != DialogResult.Yes)
					{
						saveas = true;
						flag = false;
					}
				}
			}
		}
		else if (!string.IsNullOrEmpty(fileInfo?.Path))
		{
			flag = false;
		}
		else
		{
			saveas = true;
		}
		byte[] array = Pack.Save();
		if (saveas)
		{
			string text2 = Path.GetExtension(FileName).Substring(1).ToUpperInvariant();
			string text3 = text2.ToLowerInvariant();
			SavePackFileDialog.Filter = text2 + " files|*." + text3 + "|All files|*.*";
			SavePackFileDialog.FileName = FileName;
			if (SavePackFileDialog.ShowDialog() != DialogResult.OK)
			{
				return;
			}
			File.WriteAllBytes(SavePackFileDialog.FileName, array);
		}
		else if (!flag)
		{
			File.WriteAllBytes(fileInfo.Path, array);
			ExploreForm?.RefreshMainListViewInvoke();
		}
		else
		{
			ExploreForm exploreForm2 = ExploreForm;
			if (exploreForm2 == null || !exploreForm2.EnsureArchiveEditable(fileInfo.Archive))
			{
				MessageBoxEx.Show(this, "Unable to save file, selected game archive is not in an editable state!");
				return;
			}
			FileManager fileManager = ExploreForm?.GetFileManager(fileInfo);
			if (fileManager != null)
			{
				Pack.FileInfo = fileManager.CreateFile(fileInfo.Parent, fileInfo.Name, array);
				ExploreForm?.RefreshMainListViewInvoke();
			}
		}
		Modified = false;
		UpdateStatus(FileName + " saved successfully at " + DateTime.Now);
		UpdateFormTitle();
	}

	private void SaveTextureAs()
	{
		if (CurrentTexture != null)
		{
			var exportTexture = Pack?.LoadViewerSlice != null ? ViewerSlice : CurrentTexture;
			if (exportTexture == null) return;
			string fileName = CurrentTexture.Name + (Pack?.ViewerSliceCount > 1 ? $"_slice{ViewerSliceIndex}" : "") + ".dds";
			SaveDDSFileDialog.FileName = fileName;
			if (SaveDDSFileDialog.ShowDialog() == DialogResult.OK)
			{
				string fileName2 = SaveDDSFileDialog.FileName;
				byte[] dDSFile = DDSIO.GetDDSFile(exportTexture);
				File.WriteAllBytes(fileName2, dDSFile);
			}
		}
	}

	private void SaveAllTextures()
	{
		if (Pack.Textures == null || FolderBrowserDialog.ShowDialog() != DialogResult.OK)
		{
			return;
		}
		string selectedPath = FolderBrowserDialog.SelectedPath;
		foreach (Texture value in Pack.Textures.Values)
		{
			byte[] dDSFile = DDSIO.GetDDSFile(value);
			string text = selectedPath + "\\" + value.Name;
			string path = text + ".dds";
			int num = 1;
			while (File.Exists(path))
			{
				path = text + "_Copy" + num + ".dds";
				num++;
			}
			File.WriteAllBytes(path, dDSFile);
		}
	}

	private void UpdateTextureSlicesCombo(int slices)
	{
		SelTextureSliceCombo.Items.Clear();
		for (int i = 0; i < slices; i++)
		{
			SelTextureSliceCombo.Items.Add(i);
		}
		if (SelTextureSliceCombo.Items.Count > 0)
		{
			SelTextureSliceCombo.SelectedIndex = 0;
		}
		SelTextureSliceLabel.Text = $"({SelTextureSliceCombo.Items.Count})";
	}

	private void UpdateTextureMipsCombo(int mips, int width, int height)
	{
		SelTextureMipCombo.Items.Clear();
		for (int i = 0; i < mips; i++)
		{
			SelTextureMipCombo.Items.Add($"{i}: {width} x {height}");
			width /= 2;
			height /= 2;
		}
		if (SelTextureMipCombo.Items.Count > 0)
		{
			SelTextureMipCombo.SelectedIndex = 0;
		}
		SelTextureMipLabel.Text = $"({SelTextureMipCombo.Items.Count})";
	}

	private uint GetSelectedTextureMask()
	{
		return SelTextureMaskCombo.SelectedIndex switch
		{
			1 => 4294967040u, 
			2 => 4278190080u, 
			3 => 16711680u, 
			4 => 65280u, 
			5 => 255u, 
			_ => uint.MaxValue, 
		};
	}

	private void TexturesListView_SelectedIndexChanged(object sender, EventArgs e)
	{
		Texture tex = null;
		if (TexturesListView.SelectedItems.Count == 1)
		{
			tex = TexturesListView.SelectedItems[0].Tag as Texture;
		}
		ShowTextureMip(tex, 0, 0, mipchange: false);
	}

	private void SelTextureSliceCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		ShowCurrentTexture();
	}

	private void SelTextureMipCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		ShowCurrentTexture();
	}

	private void SelTextureMaskCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		ShowCurrentTexture();
	}

	private void SelTextureZoomCombo_TextChanged(object sender, EventArgs e)
	{
		string text = SelTextureZoomCombo.Text;
		if (text.EndsWith("%"))
		{
			text = text.Substring(0, text.Length - 1);
		}
		if (!float.TryParse(text, out var result))
		{
			CurrentZoom = 0f;
		}
		else
		{
			CurrentZoom = Math.Min(Math.Max(result, 0f), 5000f) * 0.01f;
		}
		UpdateZoom();
	}

	private void SelTextureNameTextBox_TextChanged(object sender, EventArgs e)
	{
		RenameTexture(SelTextureNameTextBox.Text);
	}

	private void FileSaveMenu_Click(object sender, EventArgs e)
	{
		SaveTexturePack();
	}

	private void FileSaveAsMenu_Click(object sender, EventArgs e)
	{
		SaveTexturePack(saveas: true);
	}

	private void FileSaveTextureAsMenu_Click(object sender, EventArgs e)
	{
		SaveTextureAs();
	}

	private void FileSaveAllTexturesMenu_Click(object sender, EventArgs e)
	{
		SaveAllTextures();
	}

	private void EditAddMenu_Click(object sender, EventArgs e)
	{
		AddTextures();
	}

	private void EditRemoveMenu_Click(object sender, EventArgs e)
	{
		RemoveTexture();
	}

	private void EditReplaceMenu_Click(object sender, EventArgs e)
	{
		ReplaceTexture();
	}

	private void ViewZoomFillMenu_Click(object sender, EventArgs e)
	{
		SelTextureZoomCombo.Text = "Fill";
	}

	private void ViewZoom100Menu_Click(object sender, EventArgs e)
	{
		SelTextureZoomCombo.Text = "100%";
	}

	private void ViewZoom200Menu_Click(object sender, EventArgs e)
	{
		SelTextureZoomCombo.Text = "200%";
	}

	private void ViewZoom400Menu_Click(object sender, EventArgs e)
	{
		SelTextureZoomCombo.Text = "400%";
	}

	private void OptionsGammaCorrectionMenu_Click(object sender, EventArgs e)
	{
		OptionsGammaCorrectionMenu.Checked = !OptionsGammaCorrectionMenu.Checked;
		GammaCorrectionSetting.Set(OptionsGammaCorrectionMenu.Checked);
		ShowCurrentTexture();
	}

	private void ToolbarSaveButton_ButtonClick(object sender, EventArgs e)
	{
		if (Pack != null)
		{
			SaveTexturePack();
		}
		else
		{
			SaveTextureAs();
		}
	}

	private void ToolbarSaveMenu_Click(object sender, EventArgs e)
	{
		SaveTexturePack();
	}

	private void ToolbarSaveAsMenu_Click(object sender, EventArgs e)
	{
		SaveTexturePack(saveas: true);
	}

	private void ToolbarSaveTextureAsMenu_Click(object sender, EventArgs e)
	{
		SaveTextureAs();
	}

	private void ToolbarSaveAllTexturesMenu_Click(object sender, EventArgs e)
	{
		SaveAllTextures();
	}

	private void ToolbarSaveSelectedButton_Click(object sender, EventArgs e)
	{
		SaveTextureAs();
	}

	private void ToolbarAddButton_Click(object sender, EventArgs e)
	{
		AddTextures();
	}

	private void ToolbarRemoveButton_Click(object sender, EventArgs e)
	{
		RemoveTexture();
	}

	private void ToolbarReplaceButton_Click(object sender, EventArgs e)
	{
		ReplaceTexture();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			if (SelTexturePictureBox != null) SetViewerImage(null);
			ResetViewerSlice();
			components?.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.TextureForm));
		this.MainStatusBar = new System.Windows.Forms.StatusStrip();
		this.StatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.MainToolbar = new System.Windows.Forms.ToolStrip();
		this.ToolbarNewButton = new System.Windows.Forms.ToolStripSplitButton();
		this.ToolbarOpenButton = new System.Windows.Forms.ToolStripSplitButton();
		this.ToolbarSaveButton = new System.Windows.Forms.ToolStripSplitButton();
		this.ToolbarSaveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolbarSaveAsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolbarSaveTextureAsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolbarSaveAllTexturesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolbarSaveSelectedButton = new System.Windows.Forms.ToolStripButton();
		this.toolStripSeparator1 = new System.Windows.Forms.ToolStripSeparator();
		this.ToolbarAddButton = new System.Windows.Forms.ToolStripButton();
		this.ToolbarRemoveButton = new System.Windows.Forms.ToolStripButton();
		this.ToolbarReplaceButton = new System.Windows.Forms.ToolStripButton();
		this.MainMenu = new System.Windows.Forms.MenuStrip();
		this.FileMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveAsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveTextureAsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveAllTexturesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditAddMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditRemoveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditReplaceMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewZoomMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewZoomFillMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewZoom100Menu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewZoom200Menu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewZoom400Menu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsGammaCorrectionMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.SaveDDSFileDialog = new System.Windows.Forms.SaveFileDialog();
		this.FolderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
		this.OpenImageFileDialog = new System.Windows.Forms.OpenFileDialog();
		this.SavePackFileDialog = new System.Windows.Forms.SaveFileDialog();
		this.MainSplitContainer = new System.Windows.Forms.SplitContainer();
		this.TexturesListView = new System.Windows.Forms.ListView();
		this.TextureNameColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.TextureSizeColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.label5 = new System.Windows.Forms.Label();
		this.SelTextureNameTextBox = new System.Windows.Forms.TextBox();
		this.TextureTabControl = new System.Windows.Forms.TabControl();
		this.TextureTabPage = new System.Windows.Forms.TabPage();
		this.SelTextureMaskCombo = new System.Windows.Forms.ComboBox();
		this.SelTextureMipCombo = new System.Windows.Forms.ComboBox();
		this.SelTextureSliceCombo = new System.Windows.Forms.ComboBox();
		this.SelTextureSliceLabel = new System.Windows.Forms.Label();
		this.label3 = new System.Windows.Forms.Label();
		this.SelTextureZoomCombo = new System.Windows.Forms.ComboBox();
		this.SelTexturePanel = new Vanta.Forms.Themes.ThemePanel();
		this.SelTexturePictureBox = new System.Windows.Forms.PictureBox();
		this.SelTextureMipLabel = new System.Windows.Forms.Label();
		this.label4 = new System.Windows.Forms.Label();
		this.DetailsTabPage = new System.Windows.Forms.TabPage();
		this.DetailsPropertyGrid = new System.Windows.Forms.PropertyGrid();
		this.MainStatusBar.SuspendLayout();
		this.MainToolbar.SuspendLayout();
		this.MainMenu.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.MainSplitContainer).BeginInit();
		this.MainSplitContainer.Panel1.SuspendLayout();
		this.MainSplitContainer.Panel2.SuspendLayout();
		this.MainSplitContainer.SuspendLayout();
		this.TextureTabControl.SuspendLayout();
		this.TextureTabPage.SuspendLayout();
		this.SelTexturePanel.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.SelTexturePictureBox).BeginInit();
		this.DetailsTabPage.SuspendLayout();
		base.SuspendLayout();
		this.MainStatusBar.Items.AddRange(this.StatusLabel);
		this.MainStatusBar.Location = new System.Drawing.Point(0, 707);
		this.MainStatusBar.Name = "MainStatusBar";
		this.MainStatusBar.Padding = new System.Windows.Forms.Padding(1, 0, 16, 0);
		this.MainStatusBar.Size = new System.Drawing.Size(1008, 22);
		this.MainStatusBar.TabIndex = 5;
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(991, 17);
		this.StatusLabel.Spring = true;
		this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.MainToolbar.Items.AddRange(this.ToolbarNewButton, this.ToolbarOpenButton, this.ToolbarSaveButton, this.ToolbarSaveSelectedButton, this.toolStripSeparator1, this.ToolbarAddButton, this.ToolbarRemoveButton, this.ToolbarReplaceButton);
		this.MainToolbar.Location = new System.Drawing.Point(0, 24);
		this.MainToolbar.Name = "MainToolbar";
		this.MainToolbar.Size = new System.Drawing.Size(1008, 25);
		this.MainToolbar.TabIndex = 4;
		this.MainToolbar.Text = "toolStrip1";
		this.ToolbarNewButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarNewButton.Enabled = false;
		this.ToolbarNewButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarNewButton.Image");
		this.ToolbarNewButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarNewButton.Name = "ToolbarNewButton";
		this.ToolbarNewButton.Size = new System.Drawing.Size(32, 22);
		this.ToolbarNewButton.Text = "New Texture Pack";
		this.ToolbarOpenButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarOpenButton.Enabled = false;
		this.ToolbarOpenButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarOpenButton.Image");
		this.ToolbarOpenButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarOpenButton.Name = "ToolbarOpenButton";
		this.ToolbarOpenButton.Size = new System.Drawing.Size(32, 22);
		this.ToolbarOpenButton.Text = "Open Texture Pack...";
		this.ToolbarSaveButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarSaveButton.DropDownItems.AddRange(this.ToolbarSaveMenu, this.ToolbarSaveAsMenu, this.ToolbarSaveTextureAsMenu, this.ToolbarSaveAllTexturesMenu);
		this.ToolbarSaveButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarSaveButton.Image");
		this.ToolbarSaveButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarSaveButton.Name = "ToolbarSaveButton";
		this.ToolbarSaveButton.Size = new System.Drawing.Size(32, 22);
		this.ToolbarSaveButton.Text = "Save Texture Pack";
		this.ToolbarSaveButton.ButtonClick += new System.EventHandler(this.ToolbarSaveButton_ButtonClick);
		this.ToolbarSaveMenu.Image = (System.Drawing.Image)resources.GetObject("ToolbarSaveMenu.Image");
		this.ToolbarSaveMenu.Name = "ToolbarSaveMenu";
		this.ToolbarSaveMenu.Size = new System.Drawing.Size(192, 22);
		this.ToolbarSaveMenu.Text = "Save Texture Pack";
		this.ToolbarSaveMenu.Click += new System.EventHandler(this.ToolbarSaveMenu_Click);
		this.ToolbarSaveAsMenu.Name = "ToolbarSaveAsMenu";
		this.ToolbarSaveAsMenu.Size = new System.Drawing.Size(192, 22);
		this.ToolbarSaveAsMenu.Text = "Save Texture Pack As...";
		this.ToolbarSaveAsMenu.Click += new System.EventHandler(this.ToolbarSaveAsMenu_Click);
		this.ToolbarSaveTextureAsMenu.Name = "ToolbarSaveTextureAsMenu";
		this.ToolbarSaveTextureAsMenu.Size = new System.Drawing.Size(192, 22);
		this.ToolbarSaveTextureAsMenu.Text = "Save Texture As...";
		this.ToolbarSaveTextureAsMenu.Click += new System.EventHandler(this.ToolbarSaveTextureAsMenu_Click);
		this.ToolbarSaveAllTexturesMenu.Image = (System.Drawing.Image)resources.GetObject("ToolbarSaveAllTexturesMenu.Image");
		this.ToolbarSaveAllTexturesMenu.Name = "ToolbarSaveAllTexturesMenu";
		this.ToolbarSaveAllTexturesMenu.Size = new System.Drawing.Size(192, 22);
		this.ToolbarSaveAllTexturesMenu.Text = "Save All Textures...";
		this.ToolbarSaveAllTexturesMenu.Click += new System.EventHandler(this.ToolbarSaveAllTexturesMenu_Click);
		this.ToolbarSaveSelectedButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarSaveSelectedButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarSaveSelectedButton.Image");
		this.ToolbarSaveSelectedButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarSaveSelectedButton.Name = "ToolbarSaveSelectedButton";
		this.ToolbarSaveSelectedButton.Size = new System.Drawing.Size(23, 22);
		this.ToolbarSaveSelectedButton.Text = "Save Selected Texture As...";
		this.ToolbarSaveSelectedButton.Click += new System.EventHandler(this.ToolbarSaveSelectedButton_Click);
		this.toolStripSeparator1.Name = "toolStripSeparator1";
		this.toolStripSeparator1.Size = new System.Drawing.Size(6, 25);
		this.ToolbarAddButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarAddButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarAddButton.Image");
		this.ToolbarAddButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarAddButton.Name = "ToolbarAddButton";
		this.ToolbarAddButton.Size = new System.Drawing.Size(23, 22);
		this.ToolbarAddButton.Text = "Add Textures...";
		this.ToolbarAddButton.Click += new System.EventHandler(this.ToolbarAddButton_Click);
		this.ToolbarRemoveButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarRemoveButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarRemoveButton.Image");
		this.ToolbarRemoveButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarRemoveButton.Name = "ToolbarRemoveButton";
		this.ToolbarRemoveButton.Size = new System.Drawing.Size(23, 22);
		this.ToolbarRemoveButton.Text = "Remove Selected Texture";
		this.ToolbarRemoveButton.Click += new System.EventHandler(this.ToolbarRemoveButton_Click);
		this.ToolbarReplaceButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ToolbarReplaceButton.Image = (System.Drawing.Image)resources.GetObject("ToolbarReplaceButton.Image");
		this.ToolbarReplaceButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ToolbarReplaceButton.Name = "ToolbarReplaceButton";
		this.ToolbarReplaceButton.Size = new System.Drawing.Size(23, 22);
		this.ToolbarReplaceButton.Text = "Replace Selected Texture...";
		this.ToolbarReplaceButton.Click += new System.EventHandler(this.ToolbarReplaceButton_Click);
		this.MainMenu.Items.AddRange(this.FileMenu, this.EditMenu, this.ViewMenu, this.OptionsMenu);
		this.MainMenu.Location = new System.Drawing.Point(0, 0);
		this.MainMenu.Name = "MainMenu";
		this.MainMenu.Padding = new System.Windows.Forms.Padding(7, 2, 0, 2);
		this.MainMenu.Size = new System.Drawing.Size(1008, 24);
		this.MainMenu.TabIndex = 3;
		this.MainMenu.Text = "menuStrip1";
		this.FileMenu.DropDownItems.AddRange(this.FileSaveMenu, this.FileSaveAsMenu, this.FileSaveTextureAsMenu, this.FileSaveAllTexturesMenu);
		this.FileMenu.Name = "FileMenu";
		this.FileMenu.Size = new System.Drawing.Size(37, 20);
		this.FileMenu.Text = "File";
		this.FileSaveMenu.Image = (System.Drawing.Image)resources.GetObject("FileSaveMenu.Image");
		this.FileSaveMenu.Name = "FileSaveMenu";
		this.FileSaveMenu.ShortcutKeys = System.Windows.Forms.Keys.S | System.Windows.Forms.Keys.Control;
		this.FileSaveMenu.Size = new System.Drawing.Size(242, 22);
		this.FileSaveMenu.Text = "Save Texture Pack";
		this.FileSaveMenu.Click += new System.EventHandler(this.FileSaveMenu_Click);
		this.FileSaveAsMenu.Name = "FileSaveAsMenu";
		this.FileSaveAsMenu.Size = new System.Drawing.Size(242, 22);
		this.FileSaveAsMenu.Text = "Save Texture Pack As...";
		this.FileSaveAsMenu.Click += new System.EventHandler(this.FileSaveAsMenu_Click);
		this.FileSaveTextureAsMenu.Name = "FileSaveTextureAsMenu";
		this.FileSaveTextureAsMenu.Size = new System.Drawing.Size(242, 22);
		this.FileSaveTextureAsMenu.Text = "Save Texture As...";
		this.FileSaveTextureAsMenu.Click += new System.EventHandler(this.FileSaveTextureAsMenu_Click);
		this.FileSaveAllTexturesMenu.Image = (System.Drawing.Image)resources.GetObject("FileSaveAllTexturesMenu.Image");
		this.FileSaveAllTexturesMenu.Name = "FileSaveAllTexturesMenu";
		this.FileSaveAllTexturesMenu.ShortcutKeys = System.Windows.Forms.Keys.S | System.Windows.Forms.Keys.Shift | System.Windows.Forms.Keys.Control;
		this.FileSaveAllTexturesMenu.Size = new System.Drawing.Size(242, 22);
		this.FileSaveAllTexturesMenu.Text = "Save All Textures...";
		this.FileSaveAllTexturesMenu.Click += new System.EventHandler(this.FileSaveAllTexturesMenu_Click);
		this.EditMenu.DropDownItems.AddRange(this.EditAddMenu, this.EditRemoveMenu, this.EditReplaceMenu);
		this.EditMenu.Name = "EditMenu";
		this.EditMenu.Size = new System.Drawing.Size(39, 20);
		this.EditMenu.Text = "Edit";
		this.EditAddMenu.Name = "EditAddMenu";
		this.EditAddMenu.Size = new System.Drawing.Size(212, 22);
		this.EditAddMenu.Text = "Add Textures...";
		this.EditAddMenu.Click += new System.EventHandler(this.EditAddMenu_Click);
		this.EditRemoveMenu.Name = "EditRemoveMenu";
		this.EditRemoveMenu.Size = new System.Drawing.Size(212, 22);
		this.EditRemoveMenu.Text = "Remove Selected Texture";
		this.EditRemoveMenu.Click += new System.EventHandler(this.EditRemoveMenu_Click);
		this.EditReplaceMenu.Name = "EditReplaceMenu";
		this.EditReplaceMenu.Size = new System.Drawing.Size(212, 22);
		this.EditReplaceMenu.Text = "Replace Selected Texture...";
		this.EditReplaceMenu.Click += new System.EventHandler(this.EditReplaceMenu_Click);
		this.ViewMenu.DropDownItems.AddRange(this.ViewZoomMenu);
		this.ViewMenu.Name = "ViewMenu";
		this.ViewMenu.Size = new System.Drawing.Size(44, 20);
		this.ViewMenu.Text = "View";
		this.ViewZoomMenu.DropDownItems.AddRange(this.ViewZoomFillMenu, this.ViewZoom100Menu, this.ViewZoom200Menu, this.ViewZoom400Menu);
		this.ViewZoomMenu.Name = "ViewZoomMenu";
		this.ViewZoomMenu.Size = new System.Drawing.Size(106, 22);
		this.ViewZoomMenu.Text = "Zoom";
		this.ViewZoomFillMenu.Name = "ViewZoomFillMenu";
		this.ViewZoomFillMenu.Size = new System.Drawing.Size(102, 22);
		this.ViewZoomFillMenu.Text = "Fill";
		this.ViewZoomFillMenu.Click += new System.EventHandler(this.ViewZoomFillMenu_Click);
		this.ViewZoom100Menu.Name = "ViewZoom100Menu";
		this.ViewZoom100Menu.Size = new System.Drawing.Size(102, 22);
		this.ViewZoom100Menu.Text = "100%";
		this.ViewZoom100Menu.Click += new System.EventHandler(this.ViewZoom100Menu_Click);
		this.ViewZoom200Menu.Name = "ViewZoom200Menu";
		this.ViewZoom200Menu.Size = new System.Drawing.Size(102, 22);
		this.ViewZoom200Menu.Text = "200%";
		this.ViewZoom200Menu.Click += new System.EventHandler(this.ViewZoom200Menu_Click);
		this.ViewZoom400Menu.Name = "ViewZoom400Menu";
		this.ViewZoom400Menu.Size = new System.Drawing.Size(102, 22);
		this.ViewZoom400Menu.Text = "400%";
		this.ViewZoom400Menu.Click += new System.EventHandler(this.ViewZoom400Menu_Click);
		this.OptionsMenu.DropDownItems.AddRange(this.OptionsGammaCorrectionMenu);
		this.OptionsMenu.Name = "OptionsMenu";
		this.OptionsMenu.Size = new System.Drawing.Size(61, 20);
		this.OptionsMenu.Text = "Options";
		this.OptionsGammaCorrectionMenu.Checked = true;
		this.OptionsGammaCorrectionMenu.CheckState = System.Windows.Forms.CheckState.Checked;
		this.OptionsGammaCorrectionMenu.Name = "OptionsGammaCorrectionMenu";
		this.OptionsGammaCorrectionMenu.Size = new System.Drawing.Size(205, 22);
		this.OptionsGammaCorrectionMenu.Text = "sRGB Gamma Correction";
		this.OptionsGammaCorrectionMenu.Click += new System.EventHandler(this.OptionsGammaCorrectionMenu_Click);
		this.SaveDDSFileDialog.Filter = "DDS files|*.dds|All files|*.*";
		this.OpenImageFileDialog.Filter = "Supported formats|*.dds;*.png;*.jpg;*.gif;*.bmp|All files|*.*";
		this.SavePackFileDialog.Filter = "All files|*.*";
		this.MainSplitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
		this.MainSplitContainer.Location = new System.Drawing.Point(0, 49);
		this.MainSplitContainer.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainSplitContainer.Name = "MainSplitContainer";
		this.MainSplitContainer.Panel1.Controls.Add(this.TexturesListView);
		this.MainSplitContainer.Panel2.Controls.Add(this.label5);
		this.MainSplitContainer.Panel2.Controls.Add(this.SelTextureNameTextBox);
		this.MainSplitContainer.Panel2.Controls.Add(this.TextureTabControl);
		this.MainSplitContainer.Size = new System.Drawing.Size(1008, 658);
		this.MainSplitContainer.SplitterDistance = 306;
		this.MainSplitContainer.SplitterWidth = 5;
		this.MainSplitContainer.TabIndex = 6;
		this.TexturesListView.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.TexturesListView.Columns.AddRange(this.TextureNameColumnHeader, this.TextureSizeColumnHeader);
		this.TexturesListView.FullRowSelect = true;
		this.TexturesListView.Location = new System.Drawing.Point(4, 3);
		this.TexturesListView.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.TexturesListView.Name = "TexturesListView";
		this.TexturesListView.ShowItemToolTips = true;
		this.TexturesListView.Size = new System.Drawing.Size(298, 651);
		this.TexturesListView.TabIndex = 0;
		this.TexturesListView.UseCompatibleStateImageBehavior = false;
		this.TexturesListView.View = System.Windows.Forms.View.Details;
		this.TexturesListView.SelectedIndexChanged += new System.EventHandler(this.TexturesListView_SelectedIndexChanged);
		this.TextureNameColumnHeader.Text = "Name";
		this.TextureNameColumnHeader.Width = 185;
		this.TextureSizeColumnHeader.Text = "Size";
		this.TextureSizeColumnHeader.Width = 90;
		this.label5.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.label5.AutoSize = true;
		this.label5.Location = new System.Drawing.Point(324, 5);
		this.label5.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label5.Name = "label5";
		this.label5.Size = new System.Drawing.Size(42, 15);
		this.label5.TabIndex = 50;
		this.label5.Text = "Name:";
		this.SelTextureNameTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.SelTextureNameTextBox.Location = new System.Drawing.Point(375, 1);
		this.SelTextureNameTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTextureNameTextBox.Name = "SelTextureNameTextBox";
		this.SelTextureNameTextBox.Size = new System.Drawing.Size(316, 23);
		this.SelTextureNameTextBox.TabIndex = 46;
		this.SelTextureNameTextBox.TextChanged += new System.EventHandler(this.SelTextureNameTextBox_TextChanged);
		this.TextureTabControl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.TextureTabControl.Controls.Add(this.TextureTabPage);
		this.TextureTabControl.Controls.Add(this.DetailsTabPage);
		this.TextureTabControl.Location = new System.Drawing.Point(4, 3);
		this.TextureTabControl.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.TextureTabControl.Name = "TextureTabControl";
		this.TextureTabControl.SelectedIndex = 0;
		this.TextureTabControl.Size = new System.Drawing.Size(690, 651);
		this.TextureTabControl.TabIndex = 0;
		this.TextureTabPage.Controls.Add(this.SelTextureMaskCombo);
		this.TextureTabPage.Controls.Add(this.SelTextureMipCombo);
		this.TextureTabPage.Controls.Add(this.SelTextureSliceCombo);
		this.TextureTabPage.Controls.Add(this.SelTextureSliceLabel);
		this.TextureTabPage.Controls.Add(this.label3);
		this.TextureTabPage.Controls.Add(this.SelTextureZoomCombo);
		this.TextureTabPage.Controls.Add(this.SelTexturePanel);
		this.TextureTabPage.Controls.Add(this.SelTextureMipLabel);
		this.TextureTabPage.Controls.Add(this.label4);
		this.TextureTabPage.Location = new System.Drawing.Point(4, 24);
		this.TextureTabPage.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.TextureTabPage.Name = "TextureTabPage";
		this.TextureTabPage.Padding = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.TextureTabPage.Size = new System.Drawing.Size(682, 623);
		this.TextureTabPage.TabIndex = 0;
		this.TextureTabPage.Text = "Texture";
		this.TextureTabPage.UseVisualStyleBackColor = true;
		this.SelTextureMaskCombo.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
		this.SelTextureMaskCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.SelTextureMaskCombo.FormattingEnabled = true;
		this.SelTextureMaskCombo.Items.AddRange("RGBA", "RGB", "R", "G", "B", "A");
		this.SelTextureMaskCombo.Location = new System.Drawing.Point(515, 594);
		this.SelTextureMaskCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTextureMaskCombo.Name = "SelTextureMaskCombo";
		this.SelTextureMaskCombo.Size = new System.Drawing.Size(68, 23);
		this.SelTextureMaskCombo.TabIndex = 60;
		this.SelTextureMaskCombo.SelectedIndexChanged += new System.EventHandler(this.SelTextureMaskCombo_SelectedIndexChanged);
		this.SelTextureMipCombo.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.SelTextureMipCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.SelTextureMipCombo.FormattingEnabled = true;
		this.SelTextureMipCombo.Location = new System.Drawing.Point(218, 594);
		this.SelTextureMipCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTextureMipCombo.Name = "SelTextureMipCombo";
		this.SelTextureMipCombo.Size = new System.Drawing.Size(119, 23);
		this.SelTextureMipCombo.TabIndex = 59;
		this.SelTextureMipCombo.SelectedIndexChanged += new System.EventHandler(this.SelTextureMipCombo_SelectedIndexChanged);
		this.SelTextureSliceCombo.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.SelTextureSliceCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.SelTextureSliceCombo.FormattingEnabled = true;
		this.SelTextureSliceCombo.Location = new System.Drawing.Point(58, 594);
		this.SelTextureSliceCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTextureSliceCombo.Name = "SelTextureSliceCombo";
		this.SelTextureSliceCombo.Size = new System.Drawing.Size(68, 23);
		this.SelTextureSliceCombo.TabIndex = 58;
		this.SelTextureSliceCombo.SelectedIndexChanged += new System.EventHandler(this.SelTextureSliceCombo_SelectedIndexChanged);
		this.SelTextureSliceLabel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.SelTextureSliceLabel.AutoSize = true;
		this.SelTextureSliceLabel.ForeColor = System.Drawing.Color.Black;
		this.SelTextureSliceLabel.Location = new System.Drawing.Point(134, 597);
		this.SelTextureSliceLabel.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.SelTextureSliceLabel.Name = "SelTextureSliceLabel";
		this.SelTextureSliceLabel.Size = new System.Drawing.Size(13, 15);
		this.SelTextureSliceLabel.TabIndex = 57;
		this.SelTextureSliceLabel.Text = "0";
		this.label3.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.label3.AutoSize = true;
		this.label3.ForeColor = System.Drawing.Color.Black;
		this.label3.Location = new System.Drawing.Point(13, 597);
		this.label3.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label3.Name = "label3";
		this.label3.Size = new System.Drawing.Size(34, 15);
		this.label3.TabIndex = 55;
		this.label3.Text = "Slice:";
		this.SelTextureZoomCombo.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
		this.SelTextureZoomCombo.FormattingEnabled = true;
		this.SelTextureZoomCombo.Items.AddRange("Fill", "100%", "200%");
		this.SelTextureZoomCombo.Location = new System.Drawing.Point(603, 594);
		this.SelTextureZoomCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTextureZoomCombo.Name = "SelTextureZoomCombo";
		this.SelTextureZoomCombo.Size = new System.Drawing.Size(70, 23);
		this.SelTextureZoomCombo.TabIndex = 53;
		this.SelTextureZoomCombo.Text = "Fill";
		this.SelTextureZoomCombo.TextChanged += new System.EventHandler(this.SelTextureZoomCombo_TextChanged);
		this.SelTexturePanel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.SelTexturePanel.AutoScroll = true;
		this.SelTexturePanel.BackColor = System.Drawing.Color.DarkGray;
		this.SelTexturePanel.BackgroundImage = (System.Drawing.Image)resources.GetObject("SelTexturePanel.BackgroundImage");
		this.SelTexturePanel.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch;
		this.SelTexturePanel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
		this.SelTexturePanel.Controls.Add(this.SelTexturePictureBox);
		this.SelTexturePanel.Location = new System.Drawing.Point(7, 7);
		this.SelTexturePanel.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTexturePanel.Name = "SelTexturePanel";
		this.SelTexturePanel.Size = new System.Drawing.Size(668, 579);
		this.SelTexturePanel.TabIndex = 52;
		this.SelTexturePictureBox.BackColor = System.Drawing.Color.Transparent;
		this.SelTexturePictureBox.Location = new System.Drawing.Point(0, 0);
		this.SelTexturePictureBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SelTexturePictureBox.Name = "SelTexturePictureBox";
		this.SelTexturePictureBox.Size = new System.Drawing.Size(133, 96);
		this.SelTexturePictureBox.SizeMode = System.Windows.Forms.PictureBoxSizeMode.AutoSize;
		this.SelTexturePictureBox.TabIndex = 45;
		this.SelTexturePictureBox.TabStop = false;
		this.SelTextureMipLabel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.SelTextureMipLabel.AutoSize = true;
		this.SelTextureMipLabel.ForeColor = System.Drawing.Color.Black;
		this.SelTextureMipLabel.Location = new System.Drawing.Point(345, 597);
		this.SelTextureMipLabel.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.SelTextureMipLabel.Name = "SelTextureMipLabel";
		this.SelTextureMipLabel.Size = new System.Drawing.Size(13, 15);
		this.SelTextureMipLabel.TabIndex = 51;
		this.SelTextureMipLabel.Text = "0";
		this.label4.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.label4.AutoSize = true;
		this.label4.ForeColor = System.Drawing.Color.Black;
		this.label4.Location = new System.Drawing.Point(180, 597);
		this.label4.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label4.Name = "label4";
		this.label4.Size = new System.Drawing.Size(31, 15);
		this.label4.TabIndex = 47;
		this.label4.Text = "Mip:";
		this.DetailsTabPage.Controls.Add(this.DetailsPropertyGrid);
		this.DetailsTabPage.Location = new System.Drawing.Point(4, 24);
		this.DetailsTabPage.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.DetailsTabPage.Name = "DetailsTabPage";
		this.DetailsTabPage.Padding = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.DetailsTabPage.Size = new System.Drawing.Size(799, 724);
		this.DetailsTabPage.TabIndex = 1;
		this.DetailsTabPage.Text = "Details";
		this.DetailsTabPage.UseVisualStyleBackColor = true;
		this.DetailsPropertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
		this.DetailsPropertyGrid.HelpVisible = false;
		this.DetailsPropertyGrid.Location = new System.Drawing.Point(4, 3);
		this.DetailsPropertyGrid.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.DetailsPropertyGrid.Name = "DetailsPropertyGrid";
		this.DetailsPropertyGrid.Size = new System.Drawing.Size(791, 718);
		this.DetailsPropertyGrid.TabIndex = 1;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(1008, 729);
		base.Controls.Add(this.MainSplitContainer);
		base.Controls.Add(this.MainStatusBar);
		base.Controls.Add(this.MainToolbar);
		base.Controls.Add(this.MainMenu);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		base.Name = "TextureForm";
		this.Text = "TextureForm";
		this.MainStatusBar.ResumeLayout(false);
		this.MainStatusBar.PerformLayout();
		this.MainToolbar.ResumeLayout(false);
		this.MainToolbar.PerformLayout();
		this.MainMenu.ResumeLayout(false);
		this.MainMenu.PerformLayout();
		this.MainSplitContainer.Panel1.ResumeLayout(false);
		this.MainSplitContainer.Panel2.ResumeLayout(false);
		this.MainSplitContainer.Panel2.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.MainSplitContainer).EndInit();
		this.MainSplitContainer.ResumeLayout(false);
		this.TextureTabControl.ResumeLayout(false);
		this.TextureTabPage.ResumeLayout(false);
		this.TextureTabPage.PerformLayout();
		this.SelTexturePanel.ResumeLayout(false);
		this.SelTexturePanel.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.SelTexturePictureBox).EndInit();
		this.DetailsTabPage.ResumeLayout(false);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
