using System;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms;

public class GamesFormPanel : ThemePanel
{
	public GamesForm Form;

	public Game Game;

	public Panel InnerPanel;

	public CheckBox EnableCheckBox;

	public PictureBox ErrorBox;

	public TextBox PathTextBox;

	public Button BrowseButton;

	public GamesFormPanel(GamesForm form, Game game)
	{
		Form = form;
		Game = game;
		Width = 400;
		Height = (game.Enabled ? 60 : 28);
		InnerPanel = new Panel();
		InnerPanel.Top = 1;
		InnerPanel.Left = 1;
		InnerPanel.Width = Width - 2;
		InnerPanel.Height = Height - 2;
		InnerPanel.BorderStyle = BorderStyle.FixedSingle;
		InnerPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		Controls.Add(InnerPanel);
		EnableCheckBox = new CheckBox();
		EnableCheckBox.AutoSize = true;
		EnableCheckBox.Top = 4;
		EnableCheckBox.Left = 8;
		EnableCheckBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		EnableCheckBox.Text = game.Name;
		EnableCheckBox.Checked = game.Enabled;
		EnableCheckBox.CheckedChanged += EnableCheckBox_CheckedChanged;
		InnerPanel.Controls.Add(EnableCheckBox);
		ErrorBox = new PictureBox();
		ErrorBox.Top = 3;
		ErrorBox.Left = 10;
		ErrorBox.Width = 16;
		ErrorBox.Height = 16;
		ErrorBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		ErrorBox.Image = form.ErrorIconBox.Image;
		ErrorBox.Visible = game.Enabled && !game.CheckGameFolder(game.GameFolder);
		InnerPanel.Controls.Add(ErrorBox);
		PathTextBox = new TextBox();
		PathTextBox.Top = 28;
		PathTextBox.Left = 30;
		PathTextBox.Width = Width - 80;
		PathTextBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		PathTextBox.Text = game.GameFolder;
		PathTextBox.Visible = game.Enabled;
		PathTextBox.ReadOnly = !game.Enabled;
		PathTextBox.TextChanged += PathTextBox_TextChanged;
		InnerPanel.Controls.Add(PathTextBox);
		BrowseButton = new Button();
		BrowseButton.Top = 28;
		BrowseButton.Left = Width - 40;
		BrowseButton.Width = 30;
		BrowseButton.Height = 22;
		BrowseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		BrowseButton.Text = "...";
		BrowseButton.TextAlign = ContentAlignment.MiddleCenter;
		BrowseButton.Visible = game.Enabled;
		BrowseButton.Enabled = game.Enabled;
		BrowseButton.Click += BrowseButton_Click;
		InnerPanel.Controls.Add(BrowseButton);
	}

	public void ApplySettings()
	{
		Game.Enabled = EnableCheckBox.Checked;
		Game.GameFolder = PathTextBox.Text.Trim().TrimEnd(new char[3] { '/', '\\', ' ' });
	}

	private void EnableCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		PathTextBox.Visible = EnableCheckBox.Checked;
		PathTextBox.ReadOnly = !EnableCheckBox.Checked;
		BrowseButton.Visible = EnableCheckBox.Checked;
		BrowseButton.Enabled = EnableCheckBox.Checked;
		Height = (EnableCheckBox.Checked ? 60 : 28);
		InnerPanel.Height = Height - 2;
		PathTextBox_TextChanged(this, null);
		Theme.Apply(InnerPanel);
		Form.LayoutGamesPanels();
	}

	private void PathTextBox_TextChanged(object sender, EventArgs e)
	{
		bool flag = Game.CheckGameFolder(PathTextBox.Text);
		ErrorBox.Visible = EnableCheckBox.Checked && !flag;
	}

	private void BrowseButton_Click(object sender, EventArgs e)
	{
		string text = PathTextBox.Text;
		if (!string.IsNullOrEmpty(text))
		{
			Form.FolderBrowserDialog.SelectedPath = text;
		}
		if (Form.FolderBrowserDialog.ShowDialog() == DialogResult.OK)
		{
			text = Form.FolderBrowserDialog.SelectedPath;
			PathTextBox.Text = text;
		}
	}

	public override void SetTheme(Theme theme)
	{
		BackColor = theme.ButtonBorder;
	}
}
