using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms;

public class ExportForm : Form
{
	private Game Game;

	private FileManager FileManager;

	private List<PiecePack> PiecePacks = new List<PiecePack>();

	private volatile bool InProcess;

	private volatile bool CancelProcess;

	public static Setting LocationSetting = Settings.Register("ExportForm.Location", SettingType.Vector2, new Vector2(0f, 0f));

	public static Setting XmlSetting = Settings.Register("ExportForm.XmlExport", SettingType.Bool, true);

	public static Setting XmlPathSetting = Settings.Register("ExportForm.XmlPath", SettingType.String, "");

	public static Setting TexturesSetting = Settings.Register("ExportForm.TexturesExport", SettingType.Bool, true);

	public static Setting TexturesXmlSetting = Settings.Register("ExportForm.TexturesXmlExport", SettingType.Bool, true);

	public static Setting TexturesPathSetting = Settings.Register("ExportForm.TexturesPath", SettingType.String, "");

	private IContainer components;

	private Button ButtonExport;

	private Button ButtonCancel;

	private CheckBox XmlCheckBox;

	private Label SelectionLabel;

	private TextBox XmlPathTextBox;

	private Button XmlBrowseButton;

	private Button TexturesBrowseButton;

	private TextBox TexturesPathTextBox;

	private CheckBox TexturesCheckBox;

	private Label StatusLabel;

	private FolderBrowserDialog FolderBrowserDialog;

	private CheckBox TexturesXmlCheckBox;

	public ExportForm()
	{
		InitializeComponent();
		Theme.Apply(this);
	}

	public void SetSelection(EditorSelectionItem[] items)
	{
		Game = null;
		FileManager = null;
		PiecePacks.Clear();
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				EditorSelectionItem editorSelectionItem = items[i];
				if (Game == null && editorSelectionItem.Level is StreamingLevelBase streamingLevelBase)
				{
					Game = streamingLevelBase.GetGame();
					FileManager = Game?.GetFileManager();
				}
				PiecePack piecePack = editorSelectionItem.Piece?.FilePack as PiecePack;
				if (piecePack?.FileInfo != null)
				{
					PiecePacks.Add(piecePack);
				}
			}
		}
		UpdateSelectionUI();
	}

	public void SetSelection(PiecePack pack, FileManager fman)
	{
		Game = fman?.Game;
		FileManager = fman;
		PiecePacks.Clear();
		if (pack?.FileInfo != null)
		{
			PiecePacks.Add(pack);
		}
		UpdateSelectionUI();
	}

	private void UpdateSelectionUI()
	{
		string text = ((Game != null) ? (Game.ShortName + " : ") : "");
		string text2 = "Selection: " + text;
		if (PiecePacks.Count == 0)
		{
			if (Game != null)
			{
				SelectionLabel.Text = text2 + "(no available items to export)";
			}
			else
			{
				SelectionLabel.Text = text2 + "(none)";
			}
			return;
		}
		if (PiecePacks.Count == 1)
		{
			PiecePack piecePack = PiecePacks[0];
			SelectionLabel.Text = text2 + piecePack.FileInfo.Name;
			return;
		}
		string name = PiecePacks[0].FileInfo.Name;
		string name2 = PiecePacks[1].FileInfo.Name;
		string value = ((PiecePacks.Count > 2) ? $" ... ({PiecePacks.Count} files)" : "");
		SelectionLabel.Text = $"{text2}{name}, {name2}{value}";
	}

	private void XmlCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		XmlPathTextBox.Enabled = XmlCheckBox.Checked;
		XmlBrowseButton.Enabled = XmlCheckBox.Checked;
	}

	private void TexturesCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		TexturesXmlCheckBox.Enabled = TexturesCheckBox.Checked;
		TexturesPathTextBox.Enabled = TexturesCheckBox.Checked;
		TexturesBrowseButton.Enabled = TexturesCheckBox.Checked;
	}

	private void XmlBrowseButton_Click(object sender, EventArgs e)
	{
		string text = XmlPathTextBox.Text;
		if (!string.IsNullOrEmpty(text))
		{
			FolderBrowserDialog.SelectedPath = text;
		}
		if (FolderBrowserDialog.ShowDialog() == DialogResult.OK)
		{
			text = FolderBrowserDialog.SelectedPath;
			XmlPathTextBox.Text = text;
			XmlPathSetting.Set(text);
		}
	}

	private void TexturesBrowseButton_Click(object sender, EventArgs e)
	{
		string text = TexturesPathTextBox.Text;
		if (!string.IsNullOrEmpty(text))
		{
			FolderBrowserDialog.SelectedPath = text;
		}
		if (FolderBrowserDialog.ShowDialog() == DialogResult.OK)
		{
			text = FolderBrowserDialog.SelectedPath;
			TexturesPathTextBox.Text = text;
			TexturesPathSetting.Set(text);
		}
	}

	private void ButtonExport_Click(object sender, EventArgs e)
	{
		if (PiecePacks.Count == 0)
		{
			MessageBoxEx.Show(this, "Unable to export - No items found to export.");
			return;
		}
		bool xmlexport = XmlCheckBox.Checked;
		string xmlpath = XmlPathTextBox.Text;
		bool texturesexport = TexturesCheckBox.Checked;
		bool texturesxmlexport = TexturesXmlCheckBox.Checked;
		string texturespath = TexturesPathTextBox.Text;
		FileManager fileman = FileManager;
		if (fileman == null)
		{
			MessageBoxEx.Show(this, "Unable to export - Please select a valid game.");
			return;
		}
		if (xmlexport && string.IsNullOrEmpty(xmlpath))
		{
			MessageBoxEx.Show(this, "Please select a folder to export XML to.");
			XmlPathTextBox.Focus();
			return;
		}
		if (xmlexport && !Path.Exists(xmlpath))
		{
			MessageBoxEx.Show(this, "Unable to export - Path doesn't exist:\n" + xmlpath);
			XmlPathTextBox.Focus();
			return;
		}
		if (texturesexport && string.IsNullOrEmpty(texturespath))
		{
			MessageBoxEx.Show(this, "Please select a folder to export textures to.");
			TexturesPathTextBox.Focus();
			return;
		}
		if (texturesexport && !Path.Exists(texturespath))
		{
			MessageBoxEx.Show(this, "Unable to export - Path doesn't exist:\n" + texturespath);
			TexturesPathTextBox.Focus();
			return;
		}
		InProcess = true;
		CancelProcess = false;
		ButtonExport.Enabled = false;
		PiecePack[] piecepacks = PiecePacks.ToArray();
		Task.Run(() =>
		{
			HashSet<GameArchiveFileInfo> hashSet = new HashSet<GameArchiveFileInfo>();
			List<GameArchiveFileInfo> list = new List<GameArchiveFileInfo>();
			List<string> errorlist = new List<string>();
			PiecePack[] array = piecepacks;
			foreach (PiecePack piecePack in array)
			{
				if (CancelProcess)
				{
					completeProcess("Process cancelled.");
					return;
				}
				if (xmlexport)
				{
					try
					{
						updateStatus("Exporting " + piecePack.FileInfo.Name + "...");
						exportXML(piecePack.FileInfo, xmlpath);
					}
					catch (Exception ex)
					{
						errorlist.Add(piecePack.FileInfo.Name + " : " + ex.Message);
					}
				}
				if (texturesexport)
				{
					GameArchiveFileInfo[] dependencyList = fileman.GetDependencyList(piecePack);
					if (dependencyList != null)
					{
						GameArchiveFileInfo[] array2 = dependencyList;
						foreach (GameArchiveFileInfo item in array2)
						{
							if (!hashSet.Contains(item))
							{
								hashSet.Add(item);
								list.Add(item);
							}
						}
					}
					if (!texturesxmlexport && piecePack.Pieces != null)
					{
						foreach (KeyValuePair<JenkHash, Piece> piece in piecePack.Pieces)
						{
							exportAllDDS(piece.Value?.TexturePack);
						}
					}
				}
			}
			if (texturesexport)
			{
				list.Reverse();
				foreach (GameArchiveFileInfo item2 in list)
				{
					if (CancelProcess)
					{
						completeProcess("Process cancelled.");
						return;
					}
					updateStatus("Exporting " + item2.Name + "...");
					try
					{
						if (texturesxmlexport)
						{
							exportXML(item2, texturespath);
						}
						else
						{
							TexturePack texturePack = fileman.LoadTexturePack(item2);
							if (texturePack == null)
							{
								errorlist.Add(item2.Name + " : Unable to load texture pack.");
							}
							else
							{
								exportAllDDS(texturePack);
							}
						}
					}
					catch (Exception ex2)
					{
						errorlist.Add(item2.Name + " : " + ex2.Message);
					}
				}
			}
			string message = "Export process completed successfully.";
			if (errorlist.Count > 0)
			{
				StringBuilder stringBuilder = new StringBuilder();
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(34, 1, stringBuilder2);
				handler.AppendFormatted(errorlist.Count);
				handler.AppendLiteral(" errors encountered during export:");
				stringBuilder2.AppendLine(ref handler);
				foreach (string item3 in errorlist)
				{
					stringBuilder.AppendLine(item3);
				}
				message = stringBuilder.ToString();
			}
			completeProcess(message);
			void exportAllDDS(TexturePack texpack)
			{
				if (texpack == null || texpack.Textures == null || string.IsNullOrEmpty(texturespath))
				{
					return;
				}
				foreach (KeyValuePair<string, Texture> texture in texpack.Textures)
				{
					Texture value = texture.Value;
					if (value != null && value.Data != null && !string.IsNullOrEmpty(value.Name))
					{
						try
						{
							byte[] dDSFile = DDSIO.GetDDSFile(value);
							if (dDSFile != null)
							{
								string text = value.Name;
								if (!text.EndsWith(".dds", StringComparison.InvariantCultureIgnoreCase))
								{
									text += ".dds";
								}
								File.WriteAllBytes(Path.Combine(texturespath, text), dDSFile);
							}
						}
						catch (Exception ex3)
						{
							errorlist.Add(value.Name + " : " + ex3.Message);
						}
					}
				}
			}
			void exportXML(GameArchiveFileInfo entry, string path)
			{
				if (entry != null)
				{
					byte[] array3 = fileman.EnsureFileData(entry, null);
					if (array3 == null)
					{
						errorlist.Add(entry.Name + " : Unable to load file.");
					}
					else
					{
						string text = fileman.ConvertToXml(entry, array3, out var newfilename, out var _, path);
						if (string.IsNullOrEmpty(text))
						{
							errorlist.Add(entry.Name + " : No XML to export.");
						}
						else
						{
							File.WriteAllText(Path.Combine(path, newfilename), text);
						}
					}
				}
			}
		});
		void completeProcess(string message)
		{
			BeginInvoke(() =>
			{
				InProcess = false;
				CancelProcess = false;
				ButtonExport.Enabled = true;
				StatusLabel.Text = message;
			});
		}
		void updateStatus(string text)
		{
			BeginInvoke(() =>
			{
				StatusLabel.Text = text;
			});
		}
	}

	private void ButtonCancel_Click(object sender, EventArgs e)
	{
		CancelProcess = true;
		if (!InProcess)
		{
			Close();
		}
	}

	private void ExportForm_Load(object sender, EventArgs e)
	{
		Vector2 vector = Vector2.Max(Vector2.Zero, LocationSetting.GetVector2());
		if (vector != Vector2.Zero)
		{
			Location = new Point((int)vector.X, (int)vector.Y);
		}
		XmlCheckBox.Checked = XmlSetting.GetBool();
		XmlPathTextBox.Text = XmlPathSetting.GetString();
		TexturesCheckBox.Checked = TexturesSetting.GetBool();
		TexturesXmlCheckBox.Checked = TexturesXmlSetting.GetBool();
		TexturesPathTextBox.Text = TexturesPathSetting.GetString();
	}

	private void ExportForm_FormClosing(object sender, FormClosingEventArgs e)
	{
		Point location = Location;
		LocationSetting.Set(new Vector2(location.X, location.Y));
		XmlSetting.Set(XmlCheckBox.Checked);
		XmlPathSetting.Set(XmlPathTextBox.Text);
		TexturesSetting.Set(TexturesCheckBox.Checked);
		TexturesXmlSetting.Set(TexturesXmlCheckBox.Checked);
		TexturesPathSetting.Set(TexturesPathTextBox.Text);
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.ExportForm));
		this.ButtonExport = new System.Windows.Forms.Button();
		this.ButtonCancel = new System.Windows.Forms.Button();
		this.XmlCheckBox = new System.Windows.Forms.CheckBox();
		this.SelectionLabel = new System.Windows.Forms.Label();
		this.XmlPathTextBox = new System.Windows.Forms.TextBox();
		this.XmlBrowseButton = new System.Windows.Forms.Button();
		this.TexturesBrowseButton = new System.Windows.Forms.Button();
		this.TexturesPathTextBox = new System.Windows.Forms.TextBox();
		this.TexturesCheckBox = new System.Windows.Forms.CheckBox();
		this.StatusLabel = new System.Windows.Forms.Label();
		this.FolderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
		this.TexturesXmlCheckBox = new System.Windows.Forms.CheckBox();
		base.SuspendLayout();
		this.ButtonExport.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
		this.ButtonExport.Location = new System.Drawing.Point(284, 244);
		this.ButtonExport.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.ButtonExport.Name = "ButtonExport";
		this.ButtonExport.Size = new System.Drawing.Size(88, 27);
		this.ButtonExport.TabIndex = 4;
		this.ButtonExport.Text = "Export";
		this.ButtonExport.UseVisualStyleBackColor = true;
		this.ButtonExport.Click += new System.EventHandler(this.ButtonExport_Click);
		this.ButtonCancel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
		this.ButtonCancel.Location = new System.Drawing.Point(407, 244);
		this.ButtonCancel.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.ButtonCancel.Name = "ButtonCancel";
		this.ButtonCancel.Size = new System.Drawing.Size(88, 27);
		this.ButtonCancel.TabIndex = 3;
		this.ButtonCancel.Text = "Cancel";
		this.ButtonCancel.UseVisualStyleBackColor = true;
		this.ButtonCancel.Click += new System.EventHandler(this.ButtonCancel_Click);
		this.XmlCheckBox.AutoSize = true;
		this.XmlCheckBox.Checked = true;
		this.XmlCheckBox.CheckState = System.Windows.Forms.CheckState.Checked;
		this.XmlCheckBox.Location = new System.Drawing.Point(20, 36);
		this.XmlCheckBox.Name = "XmlCheckBox";
		this.XmlCheckBox.Size = new System.Drawing.Size(98, 19);
		this.XmlCheckBox.TabIndex = 5;
		this.XmlCheckBox.Text = "Export: (XML)";
		this.XmlCheckBox.UseVisualStyleBackColor = true;
		this.XmlCheckBox.CheckedChanged += new System.EventHandler(this.XmlCheckBox_CheckedChanged);
		this.SelectionLabel.AutoSize = true;
		this.SelectionLabel.Location = new System.Drawing.Point(12, 9);
		this.SelectionLabel.Name = "SelectionLabel";
		this.SelectionLabel.Size = new System.Drawing.Size(96, 15);
		this.SelectionLabel.TabIndex = 6;
		this.SelectionLabel.Text = "Selection: (none)";
		this.XmlPathTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.XmlPathTextBox.Location = new System.Drawing.Point(40, 60);
		this.XmlPathTextBox.Name = "XmlPathTextBox";
		this.XmlPathTextBox.Size = new System.Drawing.Size(400, 23);
		this.XmlPathTextBox.TabIndex = 7;
		this.XmlBrowseButton.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.XmlBrowseButton.Location = new System.Drawing.Point(446, 60);
		this.XmlBrowseButton.Name = "XmlBrowseButton";
		this.XmlBrowseButton.Size = new System.Drawing.Size(30, 23);
		this.XmlBrowseButton.TabIndex = 8;
		this.XmlBrowseButton.Text = "...";
		this.XmlBrowseButton.UseVisualStyleBackColor = true;
		this.XmlBrowseButton.Click += new System.EventHandler(this.XmlBrowseButton_Click);
		this.TexturesBrowseButton.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.TexturesBrowseButton.Location = new System.Drawing.Point(446, 121);
		this.TexturesBrowseButton.Name = "TexturesBrowseButton";
		this.TexturesBrowseButton.Size = new System.Drawing.Size(30, 23);
		this.TexturesBrowseButton.TabIndex = 11;
		this.TexturesBrowseButton.Text = "...";
		this.TexturesBrowseButton.UseVisualStyleBackColor = true;
		this.TexturesBrowseButton.Click += new System.EventHandler(this.TexturesBrowseButton_Click);
		this.TexturesPathTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.TexturesPathTextBox.Location = new System.Drawing.Point(40, 121);
		this.TexturesPathTextBox.Name = "TexturesPathTextBox";
		this.TexturesPathTextBox.Size = new System.Drawing.Size(400, 23);
		this.TexturesPathTextBox.TabIndex = 10;
		this.TexturesCheckBox.AutoSize = true;
		this.TexturesCheckBox.Checked = true;
		this.TexturesCheckBox.CheckState = System.Windows.Forms.CheckState.Checked;
		this.TexturesCheckBox.Location = new System.Drawing.Point(20, 97);
		this.TexturesCheckBox.Name = "TexturesCheckBox";
		this.TexturesCheckBox.Size = new System.Drawing.Size(215, 19);
		this.TexturesCheckBox.TabIndex = 9;
		this.TexturesCheckBox.Text = "Export required textures as .dds files";
		this.TexturesCheckBox.UseVisualStyleBackColor = true;
		this.TexturesCheckBox.CheckedChanged += new System.EventHandler(this.TexturesCheckBox_CheckedChanged);
		this.StatusLabel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.StatusLabel.Location = new System.Drawing.Point(12, 160);
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(484, 81);
		this.StatusLabel.TabIndex = 12;
		this.StatusLabel.Text = "Ready";
		this.TexturesXmlCheckBox.AutoSize = true;
		this.TexturesXmlCheckBox.Checked = true;
		this.TexturesXmlCheckBox.CheckState = System.Windows.Forms.CheckState.Checked;
		this.TexturesXmlCheckBox.Location = new System.Drawing.Point(261, 97);
		this.TexturesXmlCheckBox.Name = "TexturesXmlCheckBox";
		this.TexturesXmlCheckBox.Size = new System.Drawing.Size(131, 19);
		this.TexturesXmlCheckBox.TabIndex = 13;
		this.TexturesXmlCheckBox.Text = "XML and subfolders";
		this.TexturesXmlCheckBox.UseVisualStyleBackColor = true;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(508, 283);
		base.Controls.Add(this.TexturesXmlCheckBox);
		base.Controls.Add(this.StatusLabel);
		base.Controls.Add(this.TexturesBrowseButton);
		base.Controls.Add(this.TexturesPathTextBox);
		base.Controls.Add(this.TexturesCheckBox);
		base.Controls.Add(this.XmlBrowseButton);
		base.Controls.Add(this.XmlPathTextBox);
		base.Controls.Add(this.SelectionLabel);
		base.Controls.Add(this.XmlCheckBox);
		base.Controls.Add(this.ButtonExport);
		base.Controls.Add(this.ButtonCancel);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Name = "ExportForm";
		this.Text = "Export Selection - Vanta";
		base.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.ExportForm_FormClosing);
		base.Load += new System.EventHandler(this.ExportForm_Load);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
