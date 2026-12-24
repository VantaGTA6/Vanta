using System;
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Controls;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

public class HexForm : Form
{
	private byte[] data;

	private string fileName;

	private IContainer components;

	private Label label1;

	private ComboBox LineSizeDropDown;

	private TextBoxFix HexTextBox;

	private TabControl MainTabControl;

	private TabPage HexTabPage;

	private TabPage DetailsTabPage;

	private PropertyGrid DetailsPropertyGrid;

	private StatusStrip MainStatusStrip;

	private ToolStripStatusLabel StatusLabel;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public byte[] Data
	{
		get
		{
			return data;
		}
		set
		{
			data = value;
			UpdateTextBoxFromData();
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string FileName
	{
		get
		{
			return fileName;
		}
		set
		{
			fileName = value;
			UpdateFormTitle();
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string FilePath { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public GameArchiveFileInfo FileEntry { get; set; }

	public HexForm()
	{
		InitializeComponent();
		LineSizeDropDown.Text = "16";
		Theme.Apply(this);
	}

	public void LoadData(string filename, string filepath, byte[] data, GameArchiveFileInfo fileInfo)
	{
		FileName = filename;
		FilePath = filepath;
		FileEntry = fileInfo;
		Data = data;
		DetailsPropertyGrid.SelectedObject = fileInfo;
	}

	private void UpdateFormTitle()
	{
		Text = fileName + " - Hex Viewer - Vanta";
	}

	private void UpdateTextBoxFromData()
	{
		if (data == null)
		{
			HexTextBox.Text = "";
			return;
		}
		if (data.Length > 5242880)
		{
			HexTextBox.Text = "[File size > 5MB - Not shown due to performance limitations - Please use an external viewer for this file.]";
			return;
		}
		Cursor = Cursors.WaitCursor;
		if (Lang.Source(LineSizeDropDown) != "Text")
		{
			int num = int.Parse(Lang.Source(LineSizeDropDown));
			int num2 = data.Length / num + ((data.Length % num > 0) ? 1 : 0);
			StringBuilder stringBuilder = new StringBuilder();
			StringBuilder stringBuilder2 = new StringBuilder();
			StringBuilder stringBuilder3 = new StringBuilder();
			for (int i = 0; i < num2; i++)
			{
				int num3 = i * num;
				int num4 = num3 + num;
				stringBuilder.Clear();
				stringBuilder2.Clear();
				stringBuilder.AppendFormat("{0:X4}: ", num3);
				for (int j = num3; j < num4; j++)
				{
					if (j < data.Length)
					{
						byte b = data[j];
						stringBuilder.AppendFormat("{0:X2} ", b);
						if (char.IsControl((char)b))
						{
							stringBuilder2.Append(".");
						}
						else
						{
							stringBuilder2.Append(Encoding.ASCII.GetString(data, j, 1));
						}
					}
					else
					{
						stringBuilder.Append("   ");
						stringBuilder2.Append(" ");
					}
				}
				stringBuilder3.AppendLine(stringBuilder.ToString() + "| " + stringBuilder2.ToString());
			}
			HexTextBox.Text = stringBuilder3.ToString();
		}
		else
		{
			string uTF8Text = TextUtil.GetUTF8Text(data);
			HexTextBox.Text = uTF8Text;
		}
		Cursor = Cursors.Default;
	}

	private void LineSizeDropDown_SelectedIndexChanged(object sender, EventArgs e)
	{
		UpdateTextBoxFromData();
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.HexForm));
		this.label1 = new System.Windows.Forms.Label();
		this.LineSizeDropDown = new System.Windows.Forms.ComboBox();
		this.HexTextBox = new Vanta.Forms.Controls.TextBoxFix();
		this.MainTabControl = new System.Windows.Forms.TabControl();
		this.HexTabPage = new System.Windows.Forms.TabPage();
		this.DetailsTabPage = new System.Windows.Forms.TabPage();
		this.DetailsPropertyGrid = new System.Windows.Forms.PropertyGrid();
		this.MainStatusStrip = new System.Windows.Forms.StatusStrip();
		this.StatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.MainTabControl.SuspendLayout();
		this.HexTabPage.SuspendLayout();
		this.DetailsTabPage.SuspendLayout();
		this.MainStatusStrip.SuspendLayout();
		base.SuspendLayout();
		this.label1.AutoSize = true;
		this.label1.Location = new System.Drawing.Point(9, 6);
		this.label1.Name = "label1";
		this.label1.Size = new System.Drawing.Size(51, 13);
		this.label1.TabIndex = 105;
		this.label1.Text = "Line size:";
		this.LineSizeDropDown.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.LineSizeDropDown.FormattingEnabled = true;
		this.LineSizeDropDown.Items.AddRange("8", "16", "32", "Text");
		this.LineSizeDropDown.Location = new System.Drawing.Point(66, 3);
		this.LineSizeDropDown.Name = "LineSizeDropDown";
		this.LineSizeDropDown.Size = new System.Drawing.Size(49, 21);
		this.LineSizeDropDown.TabIndex = 104;
		this.LineSizeDropDown.SelectedIndexChanged += new System.EventHandler(this.LineSizeDropDown_SelectedIndexChanged);
		this.HexTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.HexTextBox.Font = new System.Drawing.Font("Courier New", 8.25f);
		this.HexTextBox.HideSelection = false;
		this.HexTextBox.Location = new System.Drawing.Point(0, 26);
		this.HexTextBox.Multiline = true;
		this.HexTextBox.Name = "HexTextBox";
		this.HexTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Both;
		this.HexTextBox.Size = new System.Drawing.Size(807, 486);
		this.HexTextBox.TabIndex = 106;
		this.HexTextBox.WordWrap = false;
		this.MainTabControl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MainTabControl.Controls.Add(this.HexTabPage);
		this.MainTabControl.Controls.Add(this.DetailsTabPage);
		this.MainTabControl.Location = new System.Drawing.Point(3, 1);
		this.MainTabControl.Name = "MainTabControl";
		this.MainTabControl.SelectedIndex = 0;
		this.MainTabControl.Size = new System.Drawing.Size(815, 538);
		this.MainTabControl.TabIndex = 107;
		this.HexTabPage.Controls.Add(this.label1);
		this.HexTabPage.Controls.Add(this.LineSizeDropDown);
		this.HexTabPage.Controls.Add(this.HexTextBox);
		this.HexTabPage.Location = new System.Drawing.Point(4, 22);
		this.HexTabPage.Margin = new System.Windows.Forms.Padding(0);
		this.HexTabPage.Name = "HexTabPage";
		this.HexTabPage.Size = new System.Drawing.Size(807, 512);
		this.HexTabPage.TabIndex = 0;
		this.HexTabPage.Text = "Hex";
		this.HexTabPage.UseVisualStyleBackColor = true;
		this.DetailsTabPage.Controls.Add(this.DetailsPropertyGrid);
		this.DetailsTabPage.Location = new System.Drawing.Point(4, 22);
		this.DetailsTabPage.Margin = new System.Windows.Forms.Padding(0);
		this.DetailsTabPage.Name = "DetailsTabPage";
		this.DetailsTabPage.Size = new System.Drawing.Size(776, 535);
		this.DetailsTabPage.TabIndex = 1;
		this.DetailsTabPage.Text = "Details";
		this.DetailsTabPage.UseVisualStyleBackColor = true;
		this.DetailsPropertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
		this.DetailsPropertyGrid.HelpVisible = false;
		this.DetailsPropertyGrid.Location = new System.Drawing.Point(0, 0);
		this.DetailsPropertyGrid.Name = "DetailsPropertyGrid";
		this.DetailsPropertyGrid.Size = new System.Drawing.Size(776, 535);
		this.DetailsPropertyGrid.TabIndex = 0;
		this.MainStatusStrip.Items.AddRange(this.StatusLabel);
		this.MainStatusStrip.Location = new System.Drawing.Point(0, 539);
		this.MainStatusStrip.Name = "MainStatusStrip";
		this.MainStatusStrip.Size = new System.Drawing.Size(819, 22);
		this.MainStatusStrip.TabIndex = 108;
		this.MainStatusStrip.Text = "Main Status Strip";
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(804, 17);
		this.StatusLabel.Spring = true;
		this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(819, 561);
		base.Controls.Add(this.MainStatusStrip);
		base.Controls.Add(this.MainTabControl);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Name = "HexForm";
		base.SizeGripStyle = System.Windows.Forms.SizeGripStyle.Show;
		this.Text = "HexForm";
		this.MainTabControl.ResumeLayout(false);
		this.HexTabPage.ResumeLayout(false);
		this.HexTabPage.PerformLayout();
		this.DetailsTabPage.ResumeLayout(false);
		this.MainStatusStrip.ResumeLayout(false);
		this.MainStatusStrip.PerformLayout();
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
