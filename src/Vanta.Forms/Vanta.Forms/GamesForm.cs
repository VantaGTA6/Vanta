using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms;

public class GamesForm : Form
{
	private List<GamesFormPanel> GamesPanels = new List<GamesFormPanel>();

	private IContainer components;

	private Panel GamesPanel;

	private Button ButtonCancel;

	private Button ButtonOk;

	public PictureBox ErrorIconBox;

	public FolderBrowserDialog FolderBrowserDialog;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool GamesChanged { get; set; }

	public GamesForm()
	{
		InitializeComponent();
		LoadGames();
		Theme.Apply(this);
	}

	private void LoadGames()
	{
		List<Game> games = VantaCore.GetGames(enabledOnly: false);
		int num = 0;
		List<string> list = new List<string>();
		GamesPanels.Clear();
		foreach (Game item in games)
		{
			if (!item.RequiresGameFolder)
			{
				continue;
			}
			if (!item.GameFolderOk && item.AutoDetectGameFolder(out var source))
			{
				list.Add(item.Name + " folder auto-detected from " + source + ".");
				if (item.GameFolderOk)
				{
					item.Enabled = true;
				}
			}
			GamesFormPanel gamesFormPanel = new GamesFormPanel(this, item);
			gamesFormPanel.Top = num;
			gamesFormPanel.Width = GamesPanel.Width;
			gamesFormPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
			num += gamesFormPanel.Height + 2;
			GamesPanel.Controls.Add(gamesFormPanel);
			GamesPanels.Add(gamesFormPanel);
		}
		if (list.Count > 0)
		{
			Settings.Save();
			MessageBoxEx.Show(this, string.Join("\n", list), "Auto-detected game folder" + ((list.Count > 1) ? "s" : ""));
		}
	}

	public void LayoutGamesPanels()
	{
		int num = 0;
		if (GamesPanels.Count > 0)
		{
			num = GamesPanels[0].Top;
		}
		foreach (GamesFormPanel gamesPanel in GamesPanels)
		{
			gamesPanel.Top = num;
			num += gamesPanel.Height + 2;
		}
	}

	private void ButtonOk_Click(object sender, EventArgs e)
	{
		foreach (GamesFormPanel gamesPanel in GamesPanels)
		{
			gamesPanel.ApplySettings();
		}
		Settings.Save();
		GamesChanged = true;
		Close();
	}

	private void ButtonCancel_Click(object sender, EventArgs e)
	{
		GamesChanged = false;
		Close();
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.GamesForm));
		this.GamesPanel = new System.Windows.Forms.Panel();
		this.ButtonCancel = new System.Windows.Forms.Button();
		this.ButtonOk = new System.Windows.Forms.Button();
		this.ErrorIconBox = new System.Windows.Forms.PictureBox();
		this.FolderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
		((System.ComponentModel.ISupportInitialize)this.ErrorIconBox).BeginInit();
		base.SuspendLayout();
		this.GamesPanel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.GamesPanel.AutoScroll = true;
		this.GamesPanel.Location = new System.Drawing.Point(12, 20);
		this.GamesPanel.Name = "GamesPanel";
		this.GamesPanel.Size = new System.Drawing.Size(560, 441);
		this.GamesPanel.TabIndex = 0;
		this.ButtonCancel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
		this.ButtonCancel.Location = new System.Drawing.Point(497, 476);
		this.ButtonCancel.Name = "ButtonCancel";
		this.ButtonCancel.Size = new System.Drawing.Size(75, 23);
		this.ButtonCancel.TabIndex = 1;
		this.ButtonCancel.Text = "Cancel";
		this.ButtonCancel.UseVisualStyleBackColor = true;
		this.ButtonCancel.Click += new System.EventHandler(this.ButtonCancel_Click);
		this.ButtonOk.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
		this.ButtonOk.Location = new System.Drawing.Point(392, 476);
		this.ButtonOk.Name = "ButtonOk";
		this.ButtonOk.Size = new System.Drawing.Size(75, 23);
		this.ButtonOk.TabIndex = 2;
		this.ButtonOk.Text = "Ok";
		this.ButtonOk.UseVisualStyleBackColor = true;
		this.ButtonOk.Click += new System.EventHandler(this.ButtonOk_Click);
		this.ErrorIconBox.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
		this.ErrorIconBox.Image = (System.Drawing.Image)resources.GetObject("ErrorIconBox.Image");
		this.ErrorIconBox.Location = new System.Drawing.Point(42, 476);
		this.ErrorIconBox.Name = "ErrorIconBox";
		this.ErrorIconBox.Size = new System.Drawing.Size(24, 23);
		this.ErrorIconBox.TabIndex = 3;
		this.ErrorIconBox.TabStop = false;
		this.ErrorIconBox.Visible = false;
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(584, 511);
		base.Controls.Add(this.ErrorIconBox);
		base.Controls.Add(this.ButtonOk);
		base.Controls.Add(this.ButtonCancel);
		base.Controls.Add(this.GamesPanel);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.MaximizeBox = false;
		base.MinimizeBox = false;
		base.Name = "GamesForm";
		base.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "Games - Vanta";
		((System.ComponentModel.ISupportInitialize)this.ErrorIconBox).EndInit();
		base.ResumeLayout(false);
	}
}
