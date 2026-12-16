using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using Vanta.Core.Engine;
using Vanta.Forms.Controls.FCTB;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

public class MetaForm : Form
{
	private string _TextValue;

	private Language _TextLanguage;

	private string _FileName;

	public FileManager FileMan;

	private bool Modified;

	private bool LoadingText;

	private bool DelayHighlight;

	private Style BlueStyle = new TextStyle(Brushes.Blue, null, FontStyle.Regular);

	private Style RedStyle = new TextStyle(Brushes.Red, null, FontStyle.Regular);

	private Style MaroonStyle = new TextStyle(Brushes.Maroon, null, FontStyle.Regular);

	private ExploreForm ExploreForm;

	private IContainer components;

	private MenuStrip MainMenu;

	private ToolStripMenuItem FileMenu;

	private ToolStripMenuItem FileNewMenu;

	private ToolStripMenuItem FileOpenMenu;

	private ToolStripMenuItem FileSaveMenu;

	private ToolStripMenuItem FileSaveAsMenu;

	private ToolStripSeparator toolStripSeparator1;

	private ToolStripMenuItem FileCloseMenu;

	private ToolStripMenuItem EditMenu;

	private ToolStripMenuItem wIPToolStripMenuItem;

	private ToolStripMenuItem ViewMenu;

	private ToolStripMenuItem wIPToolStripMenuItem1;

	private ToolStrip MainToolbar;

	private ToolStripSplitButton NewButton;

	private ToolStripSplitButton OpenButton;

	private ToolStripSplitButton SaveButton;

	private StatusStrip MainStatusStrip;

	private ToolStripStatusLabel StatusLabel;

	private TabControl MainTabControl;

	private TabPage TextTabPage;

	private TabPage DetailsTabPage;

	private PropertyGrid DetailsPropertyGrid;

	private FastColoredTextBox MainTextBox;

	private OpenFileDialog OpenFileDialog;

	private SaveFileDialog SaveFileDialog;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string TextValue
	{
		get
		{
			return _TextValue;
		}
		set
		{
			_TextValue = value;
			UpdateTextBoxFromData();
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Language TextLanguage
	{
		get
		{
			return _TextLanguage;
		}
		set
		{
			_TextLanguage = value;
			UpdateTextBoxFromData();
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string FileName
	{
		get
		{
			return _FileName;
		}
		set
		{
			_FileName = value;
			UpdateFormTitle();
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string FilePath { get; set; }

	public GameArchiveFileInfo FileEntry { get; private set; }

	public MetaForm(ExploreForm exploreForm)
	{
		LoadingText = true;
		InitializeComponent();
		LoadingText = false;
		ExploreForm = exploreForm;
		Theme.Apply(this);
	}

	public void LoadText(GameArchiveFileInfo file, string text, string filename, FileManager fman, object obj = null)
	{
		FileEntry = file;
		FileName = ((!string.IsNullOrEmpty(filename)) ? filename : (file?.Name ?? string.Empty));
		FilePath = file?.Path ?? string.Empty;
		FileMan = fman ?? ExploreForm.GetFileManager(FileEntry);
		_TextLanguage = Language.Custom;
		_TextValue = text;
		UpdateTextBoxFromData();
		TextTabPage.Text = "Text";
		DetailsPropertyGrid.SelectedObject = obj ?? file;
	}

	public void LoadXml(GameArchiveFileInfo file, string xml, string filename, FileManager fman, object obj = null)
	{
		FileEntry = file;
		FileName = ((!string.IsNullOrEmpty(filename)) ? filename : (file?.Name ?? string.Empty));
		FilePath = file?.Path ?? string.Empty;
		FileMan = fman ?? ExploreForm.GetFileManager(FileEntry);
		_TextLanguage = Language.XML;
		_TextValue = xml;
		UpdateTextBoxFromData();
		TextTabPage.Text = "XML";
		DetailsPropertyGrid.SelectedObject = obj ?? file;
	}

	public void LoadDetailsOnly(GameArchiveFileInfo file, object obj, FileManager fman)
	{
		FileEntry = file;
		FileName = file?.Name ?? string.Empty;
		FilePath = file?.Path ?? string.Empty;
		FileMan = fman ?? ExploreForm.GetFileManager(FileEntry);
		_TextLanguage = Language.Custom;
		_TextValue = string.Empty;
		UpdateTextBoxFromData();
		MainTabControl.TabPages.Remove(TextTabPage);
		DetailsPropertyGrid.SelectedObject = obj;
	}

	private bool CloseDocument()
	{
		if (Modified)
		{
			switch (MessageBoxEx.Show(this, "Do you want to save the current document before closing it?", "Save before closing", MessageBoxButtons.YesNoCancel))
			{
			case DialogResult.Yes:
				SaveDocument();
				break;
			case DialogResult.Cancel:
				return false;
			}
		}
		FilePath = "";
		FileName = "";
		TextLanguage = Language.Custom;
		TextValue = "";
		DetailsPropertyGrid.SelectedObject = null;
		Modified = false;
		FileEntry = null;
		return true;
	}

	private void NewDocument()
	{
		if (CloseDocument())
		{
			FileName = "New.xml";
			FileEntry = null;
		}
	}

	private void OpenDocument()
	{
		OpenFileDialog.Filter = ((TextLanguage == Language.XML) ? "XML files|*.xml|" : "") + "All files|*.*";
		if (OpenFileDialog.ShowDialog() != DialogResult.OK || !CloseDocument())
		{
			return;
		}
		string fileName = OpenFileDialog.FileName;
		if (File.Exists(fileName))
		{
			if (fileName.ToLowerInvariant().EndsWith(".xml"))
			{
				_TextLanguage = Language.XML;
			}
			else
			{
				_TextLanguage = Language.Custom;
			}
			TextValue = File.ReadAllText(fileName);
			Modified = false;
			FilePath = fileName;
			FileName = new FileInfo(fileName).Name;
			DetailsPropertyGrid.SelectedObject = null;
			FileEntry = null;
		}
	}

	private void SaveDocument(bool saveAs = false)
	{
		ExploreForm exploreForm = ExploreForm;
		if (exploreForm == null || !exploreForm.EditMode)
		{
			saveAs = true;
		}
		string value = FileMan?.Folder?.ToLowerInvariant() ?? "";
		bool flag = false;
		GameArchiveFileInfo fileEntry = FileEntry;
		if (fileEntry == null)
		{
			saveAs = true;
		}
		else if (fileEntry?.Parent != null)
		{
			if (!saveAs)
			{
				flag = true;
				string text = FileMan?.GetFileEditWarning(fileEntry);
				if (!string.IsNullOrEmpty(text))
				{
					text += " - Are you SURE you want to save this file?\r\nWARNING: This could cause permanent damage to your game!!!";
					if (MessageBoxEx.Show(this, text, "WARNING: Are you sure about this?", MessageBoxButtons.YesNo) != DialogResult.Yes)
					{
						saveAs = true;
						flag = false;
					}
				}
			}
		}
		else if (!string.IsNullOrEmpty(fileEntry?.Path))
		{
			flag = false;
		}
		else
		{
			saveAs = true;
		}
		if (flag && !saveAs)
		{
			if (SaveToArchive())
			{
				return;
			}
			saveAs = true;
		}
		if (string.IsNullOrEmpty(FileName))
		{
			saveAs = true;
		}
		if (string.IsNullOrEmpty(FilePath))
		{
			saveAs = true;
		}
		else if (FilePath.ToLowerInvariant().StartsWith(value))
		{
			saveAs = true;
		}
		if (!File.Exists(FilePath))
		{
			saveAs = true;
		}
		string text2 = FilePath;
		string text3 = "xml";
		if (saveAs)
		{
			if (!string.IsNullOrEmpty(text2))
			{
				string text4 = new FileInfo(text2).DirectoryName;
				if (!Directory.Exists(text4))
				{
					text4 = "";
				}
				SaveFileDialog.InitialDirectory = text4;
			}
			if (TextLanguage == Language.XML)
			{
				string fileName = Path.GetFileName(FilePath);
				string fileName2 = Path.GetFileName(FileName);
				string text5 = Path.GetExtension(fileName).Substring(1).ToLowerInvariant();
				string text6 = ((fileName2.Length > fileName.Length) ? fileName2.Substring(fileName.Length) : Path.GetExtension(fileName2)).Substring(1).ToLowerInvariant();
				text3 = text6;
				if (text5 != "xml")
				{
					string value2 = text5.ToUpperInvariant();
					string value3 = text6.ToUpperInvariant().Replace(".", " ");
					SaveFileDialog.Filter = $"{value2} files|*.{text5}|{value3} files|*.{text6}|All files|*.*";
					SaveFileDialog.FileName = fileName;
				}
				else
				{
					SaveFileDialog.Filter = "XML files|*.xml|All files|*.*";
					SaveFileDialog.FileName = FileName;
				}
			}
			else
			{
				SaveFileDialog.Filter = "All files|*.*";
				SaveFileDialog.FileName = FileName;
			}
			if (SaveFileDialog.ShowDialog() != DialogResult.OK)
			{
				return;
			}
			text2 = SaveFileDialog.FileName;
		}
		else if (TextLanguage == Language.XML)
		{
			string fileName3 = Path.GetFileName(FilePath);
			string fileName4 = Path.GetFileName(FileName);
			text3 = ((fileName4.Length > fileName3.Length) ? fileName4.Substring(fileName3.Length) : Path.GetExtension(fileName4)).Substring(1).ToLowerInvariant();
		}
		bool flag2 = true;
		string text7 = Path.GetExtension(text2).ToLowerInvariant();
		string text8 = Path.GetFileName(text2);
		if (TextLanguage == Language.XML)
		{
			flag2 = text7 != ".xml";
			if (flag2 && !text8.ToLowerInvariant().EndsWith(text3))
			{
				text8 = text8 + "." + text3;
			}
		}
		else
		{
			flag2 = text7 != ".txt";
		}
		byte[] fileData = GetFileData(flag2, text8);
		if (fileData != null)
		{
			File.WriteAllBytes(text2, fileData);
			StatusLabel.Text = Path.GetFileName(text2) + " saved successfully at " + DateTime.Now;
			Modified = false;
			FilePath = text2;
			FileName = text8;
		}
	}

	private bool SaveToArchive()
	{
		FileManager fileMan = FileMan;
		string fileName = FileName;
		bool binary = true;
		if (TextLanguage == Language.XML)
		{
			if (Path.GetExtension(FileEntry?.NameLower ?? "null.xml") == Path.GetExtension(fileName.ToLowerInvariant()))
			{
				binary = false;
			}
		}
		else
		{
			binary = false;
		}
		byte[] fileData = GetFileData(binary, fileName);
		if (fileData == null)
		{
			return false;
		}
		if (FileEntry?.Parent != null)
		{
			try
			{
				ExploreForm exploreForm = ExploreForm;
				if (exploreForm == null || !exploreForm.EnsureArchiveEditable(FileEntry.Archive))
				{
					return false;
				}
				GameArchiveFileInfo fileEntry = fileMan.CreateFile(FileEntry.Parent, FileEntry.Name, fileData);
				_ = FileEntry;
				FileEntry = fileEntry;
				ExploreForm?.RefreshMainListViewInvoke();
				Modified = false;
				StatusLabel.Text = FileEntry.Name + " saved successfully at " + DateTime.Now;
				return true;
			}
			catch (Exception ex)
			{
				string archiveTypeName = fileMan.ArchiveTypeName;
				MessageBoxEx.Show(this, "Error saving file to " + archiveTypeName + "! The " + archiveTypeName + " archive may be corrupted...\r\n" + ex.ToString(), "Really Bad Error");
			}
		}
		else if (!string.IsNullOrEmpty(FileEntry?.Path))
		{
			try
			{
				File.WriteAllBytes(FileEntry.Path, fileData);
				ExploreForm?.RefreshMainListViewInvoke();
				Modified = false;
				StatusLabel.Text = fileName + " saved successfully at " + DateTime.Now;
				return true;
			}
			catch (Exception ex2)
			{
				MessageBoxEx.Show(this, "Error saving file to filesystem!\r\n" + ex2.ToString(), "File I/O Error");
			}
		}
		return false;
	}

	private byte[] GetFileData(bool binary, string name)
	{
		string textValue = _TextValue;
		byte[] array;
		if (binary)
		{
			if (TextLanguage == Language.XML)
			{
				XmlDocument xmlDocument = new XmlDocument();
				try
				{
					xmlDocument.LoadXml(textValue);
				}
				catch (Exception ex)
				{
					MessageBoxEx.Show(this, "There's something wrong with your XML document:\r\n" + ex.Message, "Unable to parse XML");
					return null;
				}
				array = FileMan?.ConvertFromXml(textValue, name);
			}
			else
			{
				array = FileMan.ConvertFromText(textValue, name);
			}
		}
		else
		{
			array = Encoding.UTF8.GetBytes(textValue);
		}
		if (array == null)
		{
			MessageBoxEx.Show(this, "There was an error converting the file for saving.");
		}
		return array;
	}

	private void UpdateFormTitle()
	{
		ExploreForm exploreForm = ExploreForm;
		string text = ((exploreForm != null && exploreForm.EditMode) ? "" : " [Read-Only]");
		base.Text = _FileName + " - Meta Editor" + text + " - Vanta";
	}

	private void UpdateTextBoxFromData()
	{
		LoadingText = true;
		MainTextBox.Text = "";
		MainTextBox.Language = TextLanguage;
		DelayHighlight = false;
		if (string.IsNullOrEmpty(_TextValue))
		{
			LoadingText = false;
			return;
		}
		if (_TextValue.Length > 524288 && TextLanguage != Language.Custom)
		{
			MainTextBox.Language = Language.Custom;
			DelayHighlight = true;
		}
		Cursor = Cursors.WaitCursor;
		MainTextBox.Text = _TextValue;
		MainTextBox.IsChanged = false;
		MainTextBox.ClearUndo();
		Cursor = Cursors.Default;
		LoadingText = false;
	}

	private void XmlSyntaxHighlight(Vanta.Forms.Controls.FCTB.Range range)
	{
		range.ClearStyle(BlueStyle, MaroonStyle, RedStyle);
		range.SetStyle(BlueStyle, "<|/>|</|>");
		range.SetStyle(MaroonStyle, "<(?<range>[!\\w]+)");
		range.SetStyle(MaroonStyle, "</(?<range>\\w+)>");
		range.SetStyle(RedStyle, "(?<range>\\S+?)='[^']*'|(?<range>\\S+)=\"[^\"]*\"|(?<range>\\S+)=\\S+");
		range.SetStyle(BlueStyle, "\\S+?=(?<range>'[^']*')|\\S+=(?<range>\"[^\"]*\")|\\S+=(?<range>\\S+)");
	}

	private void MainTextBox_VisibleRangeChangedDelayed(object sender, EventArgs e)
	{
		if (DelayHighlight)
		{
			XmlSyntaxHighlight(MainTextBox.VisibleRange);
		}
	}

	private void MainTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (!LoadingText)
		{
			_TextValue = MainTextBox.Text;
			Modified = true;
		}
	}

	private void FileNewMenu_Click(object sender, EventArgs e)
	{
		NewDocument();
	}

	private void FileOpenMenu_Click(object sender, EventArgs e)
	{
		OpenDocument();
	}

	private void FileSaveMenu_Click(object sender, EventArgs e)
	{
		SaveDocument();
	}

	private void FileSaveAsMenu_Click(object sender, EventArgs e)
	{
		SaveDocument(saveAs: true);
	}

	private void FileCloseMenu_Click(object sender, EventArgs e)
	{
		Close();
	}

	private void NewButton_ButtonClick(object sender, EventArgs e)
	{
		NewDocument();
	}

	private void OpenButton_ButtonClick(object sender, EventArgs e)
	{
		OpenDocument();
	}

	private void SaveButton_ButtonClick(object sender, EventArgs e)
	{
		SaveDocument();
	}

	private void MetaForm_FormClosing(object sender, FormClosingEventArgs e)
	{
		e.Cancel = !CloseDocument();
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
		this.components = new System.ComponentModel.Container();
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.MetaForm));
		this.MainMenu = new System.Windows.Forms.MenuStrip();
		this.FileMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileNewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileOpenMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveAsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator1 = new System.Windows.Forms.ToolStripSeparator();
		this.FileCloseMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.wIPToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.wIPToolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
		this.MainToolbar = new System.Windows.Forms.ToolStrip();
		this.NewButton = new System.Windows.Forms.ToolStripSplitButton();
		this.OpenButton = new System.Windows.Forms.ToolStripSplitButton();
		this.SaveButton = new System.Windows.Forms.ToolStripSplitButton();
		this.MainStatusStrip = new System.Windows.Forms.StatusStrip();
		this.StatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.MainTabControl = new System.Windows.Forms.TabControl();
		this.TextTabPage = new System.Windows.Forms.TabPage();
		this.MainTextBox = new Vanta.Forms.Controls.FCTB.FastColoredTextBox();
		this.DetailsTabPage = new System.Windows.Forms.TabPage();
		this.DetailsPropertyGrid = new System.Windows.Forms.PropertyGrid();
		this.OpenFileDialog = new System.Windows.Forms.OpenFileDialog();
		this.SaveFileDialog = new System.Windows.Forms.SaveFileDialog();
		this.MainMenu.SuspendLayout();
		this.MainToolbar.SuspendLayout();
		this.MainStatusStrip.SuspendLayout();
		this.MainTabControl.SuspendLayout();
		this.TextTabPage.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.MainTextBox).BeginInit();
		this.DetailsTabPage.SuspendLayout();
		base.SuspendLayout();
		this.MainMenu.Items.AddRange(this.FileMenu, this.EditMenu, this.ViewMenu);
		this.MainMenu.Location = new System.Drawing.Point(0, 0);
		this.MainMenu.Name = "MainMenu";
		this.MainMenu.Padding = new System.Windows.Forms.Padding(7, 2, 0, 2);
		this.MainMenu.Size = new System.Drawing.Size(985, 24);
		this.MainMenu.TabIndex = 6;
		this.MainMenu.Text = "Main Menu";
		this.FileMenu.DropDownItems.AddRange(this.FileNewMenu, this.FileOpenMenu, this.FileSaveMenu, this.FileSaveAsMenu, this.toolStripSeparator1, this.FileCloseMenu);
		this.FileMenu.Name = "FileMenu";
		this.FileMenu.Size = new System.Drawing.Size(37, 20);
		this.FileMenu.Text = "File";
		this.FileNewMenu.Name = "FileNewMenu";
		this.FileNewMenu.Size = new System.Drawing.Size(145, 22);
		this.FileNewMenu.Text = "New";
		this.FileNewMenu.Click += new System.EventHandler(this.FileNewMenu_Click);
		this.FileOpenMenu.Name = "FileOpenMenu";
		this.FileOpenMenu.Size = new System.Drawing.Size(145, 22);
		this.FileOpenMenu.Text = "Open...";
		this.FileOpenMenu.Click += new System.EventHandler(this.FileOpenMenu_Click);
		this.FileSaveMenu.Name = "FileSaveMenu";
		this.FileSaveMenu.Size = new System.Drawing.Size(145, 22);
		this.FileSaveMenu.Text = "Save";
		this.FileSaveMenu.Click += new System.EventHandler(this.FileSaveMenu_Click);
		this.FileSaveAsMenu.Name = "FileSaveAsMenu";
		this.FileSaveAsMenu.Size = new System.Drawing.Size(145, 22);
		this.FileSaveAsMenu.Text = "Save As...";
		this.FileSaveAsMenu.Click += new System.EventHandler(this.FileSaveAsMenu_Click);
		this.toolStripSeparator1.Name = "toolStripSeparator1";
		this.toolStripSeparator1.Size = new System.Drawing.Size(142, 6);
		this.FileCloseMenu.Name = "FileCloseMenu";
		this.FileCloseMenu.ShortcutKeys = System.Windows.Forms.Keys.F4 | System.Windows.Forms.Keys.Alt;
		this.FileCloseMenu.Size = new System.Drawing.Size(145, 22);
		this.FileCloseMenu.Text = "Close";
		this.FileCloseMenu.Click += new System.EventHandler(this.FileCloseMenu_Click);
		this.EditMenu.DropDownItems.AddRange(this.wIPToolStripMenuItem);
		this.EditMenu.Enabled = false;
		this.EditMenu.Name = "EditMenu";
		this.EditMenu.Size = new System.Drawing.Size(39, 20);
		this.EditMenu.Text = "Edit";
		this.wIPToolStripMenuItem.Name = "wIPToolStripMenuItem";
		this.wIPToolStripMenuItem.Size = new System.Drawing.Size(106, 22);
		this.wIPToolStripMenuItem.Text = "[WIP!]";
		this.ViewMenu.DropDownItems.AddRange(this.wIPToolStripMenuItem1);
		this.ViewMenu.Enabled = false;
		this.ViewMenu.Name = "ViewMenu";
		this.ViewMenu.Size = new System.Drawing.Size(44, 20);
		this.ViewMenu.Text = "View";
		this.wIPToolStripMenuItem1.Name = "wIPToolStripMenuItem1";
		this.wIPToolStripMenuItem1.Size = new System.Drawing.Size(106, 22);
		this.wIPToolStripMenuItem1.Text = "[WIP!]";
		this.MainToolbar.Items.AddRange(this.NewButton, this.OpenButton, this.SaveButton);
		this.MainToolbar.Location = new System.Drawing.Point(0, 24);
		this.MainToolbar.Name = "MainToolbar";
		this.MainToolbar.Size = new System.Drawing.Size(985, 25);
		this.MainToolbar.TabIndex = 7;
		this.MainToolbar.Text = "Main Toolbar";
		this.NewButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.NewButton.Image = (System.Drawing.Image)resources.GetObject("NewButton.Image");
		this.NewButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.NewButton.Name = "NewButton";
		this.NewButton.Size = new System.Drawing.Size(32, 22);
		this.NewButton.Text = "New...";
		this.NewButton.ButtonClick += new System.EventHandler(this.NewButton_ButtonClick);
		this.OpenButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.OpenButton.Image = (System.Drawing.Image)resources.GetObject("OpenButton.Image");
		this.OpenButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.OpenButton.Name = "OpenButton";
		this.OpenButton.Size = new System.Drawing.Size(32, 22);
		this.OpenButton.Text = "Open...";
		this.OpenButton.ButtonClick += new System.EventHandler(this.OpenButton_ButtonClick);
		this.SaveButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SaveButton.Image = (System.Drawing.Image)resources.GetObject("SaveButton.Image");
		this.SaveButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SaveButton.Name = "SaveButton";
		this.SaveButton.Size = new System.Drawing.Size(32, 22);
		this.SaveButton.Text = "Save";
		this.SaveButton.ButtonClick += new System.EventHandler(this.SaveButton_ButtonClick);
		this.MainStatusStrip.Items.AddRange(this.StatusLabel);
		this.MainStatusStrip.Location = new System.Drawing.Point(0, 625);
		this.MainStatusStrip.Name = "MainStatusStrip";
		this.MainStatusStrip.Padding = new System.Windows.Forms.Padding(1, 0, 16, 0);
		this.MainStatusStrip.Size = new System.Drawing.Size(985, 22);
		this.MainStatusStrip.TabIndex = 8;
		this.MainStatusStrip.Text = "Main Status Strip";
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(968, 17);
		this.StatusLabel.Spring = true;
		this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.MainTabControl.Controls.Add(this.TextTabPage);
		this.MainTabControl.Controls.Add(this.DetailsTabPage);
		this.MainTabControl.Dock = System.Windows.Forms.DockStyle.Fill;
		this.MainTabControl.Location = new System.Drawing.Point(0, 49);
		this.MainTabControl.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainTabControl.Name = "MainTabControl";
		this.MainTabControl.SelectedIndex = 0;
		this.MainTabControl.Size = new System.Drawing.Size(985, 576);
		this.MainTabControl.TabIndex = 9;
		this.TextTabPage.Controls.Add(this.MainTextBox);
		this.TextTabPage.Location = new System.Drawing.Point(4, 24);
		this.TextTabPage.Margin = new System.Windows.Forms.Padding(0);
		this.TextTabPage.Name = "TextTabPage";
		this.TextTabPage.Size = new System.Drawing.Size(977, 548);
		this.TextTabPage.TabIndex = 0;
		this.TextTabPage.Text = "Text";
		this.TextTabPage.UseVisualStyleBackColor = true;
		this.MainTextBox.AutoCompleteBracketsList = new char[10] { '(', ')', '{', '}', '[', ']', '"', '"', '\'', '\'' };
		this.MainTextBox.AutoIndentCharsPatterns = "^\\s*[\\w\\.]+(\\s\\w+)?\\s*(?<range>=)\\s*(?<range>[^;=]+);\n^\\s*(case|default)\\s*[^:]*(?<range>:)\\s*(?<range>[^;]+);";
		this.MainTextBox.AutoScrollMinSize = new System.Drawing.Size(27, 14);
		this.MainTextBox.BackBrush = null;
		this.MainTextBox.CharHeight = 14;
		this.MainTextBox.CharWidth = 8;
		this.MainTextBox.Cursor = System.Windows.Forms.Cursors.IBeam;
		this.MainTextBox.DefaultMarkerSize = 8;
		this.MainTextBox.DisabledColor = System.Drawing.Color.FromArgb(100, 180, 180, 180);
		this.MainTextBox.Dock = System.Windows.Forms.DockStyle.Fill;
		this.MainTextBox.Font = new System.Drawing.Font("Courier New", 9.75f, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
		this.MainTextBox.IsReplaceMode = false;
		this.MainTextBox.Location = new System.Drawing.Point(0, 0);
		this.MainTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainTextBox.Name = "MainTextBox";
		this.MainTextBox.Paddings = new System.Windows.Forms.Padding(0);
		this.MainTextBox.SelectionColor = System.Drawing.Color.FromArgb(60, 0, 0, 255);
		this.MainTextBox.ServiceColors = (Vanta.Forms.Controls.FCTB.ServiceColors)resources.GetObject("MainTextBox.ServiceColors");
		this.MainTextBox.Size = new System.Drawing.Size(977, 548);
		this.MainTextBox.TabIndex = 0;
		this.MainTextBox.Zoom = 100;
		this.MainTextBox.TextChanged += new System.EventHandler<Vanta.Forms.Controls.FCTB.TextChangedEventArgs>(this.MainTextBox_TextChanged);
		this.MainTextBox.VisibleRangeChangedDelayed += new System.EventHandler(this.MainTextBox_VisibleRangeChangedDelayed);
		this.DetailsTabPage.Controls.Add(this.DetailsPropertyGrid);
		this.DetailsTabPage.Location = new System.Drawing.Point(4, 24);
		this.DetailsTabPage.Margin = new System.Windows.Forms.Padding(0);
		this.DetailsTabPage.Name = "DetailsTabPage";
		this.DetailsTabPage.Size = new System.Drawing.Size(977, 548);
		this.DetailsTabPage.TabIndex = 1;
		this.DetailsTabPage.Text = "Details";
		this.DetailsTabPage.UseVisualStyleBackColor = true;
		this.DetailsPropertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
		this.DetailsPropertyGrid.HelpVisible = false;
		this.DetailsPropertyGrid.Location = new System.Drawing.Point(0, 0);
		this.DetailsPropertyGrid.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.DetailsPropertyGrid.Name = "DetailsPropertyGrid";
		this.DetailsPropertyGrid.Size = new System.Drawing.Size(977, 548);
		this.DetailsPropertyGrid.TabIndex = 0;
		this.OpenFileDialog.AddExtension = false;
		this.OpenFileDialog.Filter = "XML files|*.xml|All files|*.*";
		this.OpenFileDialog.SupportMultiDottedExtensions = true;
		this.SaveFileDialog.AddExtension = false;
		this.SaveFileDialog.Filter = "XML files|*.xml|All files|*.*";
		this.SaveFileDialog.SupportMultiDottedExtensions = true;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(985, 647);
		base.Controls.Add(this.MainTabControl);
		base.Controls.Add(this.MainStatusStrip);
		base.Controls.Add(this.MainToolbar);
		base.Controls.Add(this.MainMenu);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		base.Name = "MetaForm";
		this.Text = "MetaForm";
		base.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.MetaForm_FormClosing);
		this.MainMenu.ResumeLayout(false);
		this.MainMenu.PerformLayout();
		this.MainToolbar.ResumeLayout(false);
		this.MainToolbar.PerformLayout();
		this.MainStatusStrip.ResumeLayout(false);
		this.MainStatusStrip.PerformLayout();
		this.MainTabControl.ResumeLayout(false);
		this.TextTabPage.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize)this.MainTextBox).EndInit();
		this.DetailsTabPage.ResumeLayout(false);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
