using System;
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Controls;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer.Tools;

public class HashGenForm : Form
{
	private int StartingHeight;

	private string[] HashAlgs = new string[3] { "Jenkins", "FowlerNollVo", "Bethesda" };

	private IContainer components;

	private TextBox HashHexTextBox;

	private TextBox HashUnsignedTextBox;

	private Label label2;

	private TextBox HashSignedTextBox;

	private Label label1;

	private TextBox InputTextBox;

	private TabControl MainTabControl;

	private TabPage SingleTabPage;

	private TabPage MultiTabPage;

	private SplitContainer splitContainer1;

	private Label label3;

	private TextBoxFix MultiInputTextBox;

	private ComboBox MultiOutputTypeCombo;

	private Label label4;

	private TextBoxFix MultiOutputTextBox;

	private ComboBox SingleAlgCombo;

	private ComboBox MultiAlgCombo;

	public HashGenForm(ExploreForm exploreForm)
	{
		InitializeComponent();
		Theme.Apply(this);
		StartingHeight = Height;
		MultiOutputTypeCombo.SelectedIndex = 0;
		SingleAlgCombo.Items.Clear();
		MultiAlgCombo.Items.Clear();
		string[] hashAlgs = HashAlgs;
		foreach (string item in hashAlgs)
		{
			SingleAlgCombo.Items.Add(item);
			MultiAlgCombo.Items.Add(item);
		}
		string text = "Jenkins";
		Game game = exploreForm?.GetCurrentGame();
		if (game != null)
		{
			text = game.HashAlgorithm;
		}
		SingleAlgCombo.Text = text;
		MultiAlgCombo.Text = text;
	}

	private void InputTextBox_TextChanged(object sender, EventArgs e)
	{
		GenerateHash();
	}

	private void GenHash(string alg, string input, out string hex, out string signed, out string unsigned)
	{
		switch (alg)
		{
		case "Jenkins":
		{
			JenkHash jenkHash = new JenkHash(input);
			hex = "0x" + jenkHash.Hex;
			int hash2 = (int)jenkHash.Hash;
			signed = hash2.ToString();
			unsigned = jenkHash.Hash.ToString();
			JenkIndex.Ensure(input, "HashGenerator");
			break;
		}
		case "FowlerNollVo":
		{
			FnvHash fnvHash = new FnvHash(input);
			hex = "0x" + fnvHash.Hex;
			long hash = (long)fnvHash.Hash;
			signed = hash.ToString();
			unsigned = fnvHash.Hash.ToString();
			FnvIndex.Ensure(input, "HashGenerator");
			break;
		}
		case "Bethesda":
		{
			BsaHash bsaHash = new BsaHash(input);
			hex = "0x" + bsaHash.Hex;
			long hash = (long)bsaHash.Hash;
			signed = hash.ToString();
			unsigned = bsaHash.Hash.ToString();
			break;
		}
		default:
			hex = "";
			signed = "";
			unsigned = "";
			break;
		}
	}

	private void GenerateHash()
	{
		GenHash(SingleAlgCombo.Text, InputTextBox.Text, out var hex, out var signed, out var unsigned);
		HashHexTextBox.Text = hex;
		HashSignedTextBox.Text = signed;
		HashUnsignedTextBox.Text = unsigned;
	}

	private void GenerateHashes()
	{
		string text = Lang.Source(MultiAlgCombo);
		string text2 = Lang.Source(MultiOutputTypeCombo);
		string[] array = MultiInputTextBox.Text.Split('\n');
		StringBuilder stringBuilder = new StringBuilder();
		string[] array2 = array;
		foreach (string text3 in array2)
		{
			GenHash(text, text3.Trim(), out var hex, out var signed, out var unsigned);
			switch (text2)
			{
			case "Hex":
				stringBuilder.AppendLine(hex);
				break;
			case "Signed":
				stringBuilder.AppendLine(signed);
				break;
			case "Unsigned":
				stringBuilder.AppendLine(unsigned);
				break;
			}
		}
		MultiOutputTextBox.Text = stringBuilder.ToString();
	}

	private void MainTabControl_SelectedIndexChanged(object sender, EventArgs e)
	{
		int num = 500;
		if (MainTabControl.SelectedTab == SingleTabPage)
		{
			if (Height == num)
			{
				Height = StartingHeight;
			}
		}
		else if (Height == StartingHeight)
		{
			Height = num;
		}
	}

	private void SingleAlgCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		GenerateHash();
	}

	private void MultiAlgCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		GenerateHashes();
	}

	private void MultiInputTextBox_TextChanged(object sender, EventArgs e)
	{
		GenerateHashes();
	}

	private void MultiOutputTypeCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		GenerateHashes();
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.Tools.HashGenForm));
		this.HashHexTextBox = new System.Windows.Forms.TextBox();
		this.HashUnsignedTextBox = new System.Windows.Forms.TextBox();
		this.label2 = new System.Windows.Forms.Label();
		this.HashSignedTextBox = new System.Windows.Forms.TextBox();
		this.label1 = new System.Windows.Forms.Label();
		this.InputTextBox = new System.Windows.Forms.TextBox();
		this.MainTabControl = new System.Windows.Forms.TabControl();
		this.SingleTabPage = new System.Windows.Forms.TabPage();
		this.SingleAlgCombo = new System.Windows.Forms.ComboBox();
		this.MultiTabPage = new System.Windows.Forms.TabPage();
		this.splitContainer1 = new System.Windows.Forms.SplitContainer();
		this.MultiAlgCombo = new System.Windows.Forms.ComboBox();
		this.label3 = new System.Windows.Forms.Label();
		this.MultiInputTextBox = new Vanta.Forms.Controls.TextBoxFix();
		this.MultiOutputTypeCombo = new System.Windows.Forms.ComboBox();
		this.label4 = new System.Windows.Forms.Label();
		this.MultiOutputTextBox = new Vanta.Forms.Controls.TextBoxFix();
		this.MainTabControl.SuspendLayout();
		this.SingleTabPage.SuspendLayout();
		this.MultiTabPage.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.splitContainer1).BeginInit();
		this.splitContainer1.Panel1.SuspendLayout();
		this.splitContainer1.Panel2.SuspendLayout();
		this.splitContainer1.SuspendLayout();
		base.SuspendLayout();
		this.HashHexTextBox.Location = new System.Drawing.Point(351, 37);
		this.HashHexTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.HashHexTextBox.Name = "HashHexTextBox";
		this.HashHexTextBox.Size = new System.Drawing.Size(138, 23);
		this.HashHexTextBox.TabIndex = 5;
		this.HashUnsignedTextBox.Location = new System.Drawing.Point(205, 37);
		this.HashUnsignedTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.HashUnsignedTextBox.Name = "HashUnsignedTextBox";
		this.HashUnsignedTextBox.Size = new System.Drawing.Size(138, 23);
		this.HashUnsignedTextBox.TabIndex = 4;
		this.label2.AutoSize = true;
		this.label2.Location = new System.Drawing.Point(12, 40);
		this.label2.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label2.Name = "label2";
		this.label2.Size = new System.Drawing.Size(37, 15);
		this.label2.TabIndex = 2;
		this.label2.Text = "Hash:";
		this.HashSignedTextBox.Location = new System.Drawing.Point(59, 37);
		this.HashSignedTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.HashSignedTextBox.Name = "HashSignedTextBox";
		this.HashSignedTextBox.Size = new System.Drawing.Size(138, 23);
		this.HashSignedTextBox.TabIndex = 3;
		this.label1.AutoSize = true;
		this.label1.Location = new System.Drawing.Point(12, 10);
		this.label1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label1.Name = "label1";
		this.label1.Size = new System.Drawing.Size(38, 15);
		this.label1.TabIndex = 0;
		this.label1.Text = "Input:";
		this.InputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.InputTextBox.Location = new System.Drawing.Point(59, 7);
		this.InputTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.InputTextBox.Name = "InputTextBox";
		this.InputTextBox.Size = new System.Drawing.Size(284, 23);
		this.InputTextBox.TabIndex = 1;
		this.InputTextBox.TextChanged += new System.EventHandler(this.InputTextBox_TextChanged);
		this.MainTabControl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MainTabControl.Controls.Add(this.SingleTabPage);
		this.MainTabControl.Controls.Add(this.MultiTabPage);
		this.MainTabControl.Location = new System.Drawing.Point(0, 1);
		this.MainTabControl.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainTabControl.Name = "MainTabControl";
		this.MainTabControl.SelectedIndex = 0;
		this.MainTabControl.Size = new System.Drawing.Size(507, 99);
		this.MainTabControl.TabIndex = 0;
		this.MainTabControl.SelectedIndexChanged += new System.EventHandler(this.MainTabControl_SelectedIndexChanged);
		this.SingleTabPage.Controls.Add(this.SingleAlgCombo);
		this.SingleTabPage.Controls.Add(this.InputTextBox);
		this.SingleTabPage.Controls.Add(this.HashHexTextBox);
		this.SingleTabPage.Controls.Add(this.label1);
		this.SingleTabPage.Controls.Add(this.HashUnsignedTextBox);
		this.SingleTabPage.Controls.Add(this.HashSignedTextBox);
		this.SingleTabPage.Controls.Add(this.label2);
		this.SingleTabPage.Location = new System.Drawing.Point(4, 24);
		this.SingleTabPage.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SingleTabPage.Name = "SingleTabPage";
		this.SingleTabPage.Padding = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.SingleTabPage.Size = new System.Drawing.Size(499, 71);
		this.SingleTabPage.TabIndex = 0;
		this.SingleTabPage.Text = "Single";
		this.SingleTabPage.UseVisualStyleBackColor = true;
		this.SingleAlgCombo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.SingleAlgCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.SingleAlgCombo.FormattingEnabled = true;
		this.SingleAlgCombo.Location = new System.Drawing.Point(351, 7);
		this.SingleAlgCombo.Name = "SingleAlgCombo";
		this.SingleAlgCombo.Size = new System.Drawing.Size(138, 23);
		this.SingleAlgCombo.TabIndex = 6;
		this.SingleAlgCombo.SelectedIndexChanged += new System.EventHandler(this.SingleAlgCombo_SelectedIndexChanged);
		this.MultiTabPage.Controls.Add(this.splitContainer1);
		this.MultiTabPage.Location = new System.Drawing.Point(4, 24);
		this.MultiTabPage.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiTabPage.Name = "MultiTabPage";
		this.MultiTabPage.Padding = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiTabPage.Size = new System.Drawing.Size(499, 71);
		this.MultiTabPage.TabIndex = 1;
		this.MultiTabPage.Text = "Multi";
		this.MultiTabPage.UseVisualStyleBackColor = true;
		this.splitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
		this.splitContainer1.FixedPanel = System.Windows.Forms.FixedPanel.Panel2;
		this.splitContainer1.Location = new System.Drawing.Point(4, 3);
		this.splitContainer1.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.splitContainer1.Name = "splitContainer1";
		this.splitContainer1.Panel1.Controls.Add(this.MultiAlgCombo);
		this.splitContainer1.Panel1.Controls.Add(this.label3);
		this.splitContainer1.Panel1.Controls.Add(this.MultiInputTextBox);
		this.splitContainer1.Panel2.Controls.Add(this.MultiOutputTypeCombo);
		this.splitContainer1.Panel2.Controls.Add(this.label4);
		this.splitContainer1.Panel2.Controls.Add(this.MultiOutputTextBox);
		this.splitContainer1.Size = new System.Drawing.Size(491, 65);
		this.splitContainer1.SplitterDistance = 314;
		this.splitContainer1.SplitterWidth = 5;
		this.splitContainer1.TabIndex = 0;
		this.MultiAlgCombo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.MultiAlgCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.MultiAlgCombo.FormattingEnabled = true;
		this.MultiAlgCombo.Location = new System.Drawing.Point(172, 3);
		this.MultiAlgCombo.Name = "MultiAlgCombo";
		this.MultiAlgCombo.Size = new System.Drawing.Size(138, 23);
		this.MultiAlgCombo.TabIndex = 7;
		this.MultiAlgCombo.SelectedIndexChanged += new System.EventHandler(this.MultiAlgCombo_SelectedIndexChanged);
		this.label3.AutoSize = true;
		this.label3.Location = new System.Drawing.Point(4, 6);
		this.label3.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label3.Name = "label3";
		this.label3.Size = new System.Drawing.Size(141, 15);
		this.label3.TabIndex = 1;
		this.label3.Text = "Input: (one entry per line)";
		this.MultiInputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MultiInputTextBox.Location = new System.Drawing.Point(0, 29);
		this.MultiInputTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiInputTextBox.Multiline = true;
		this.MultiInputTextBox.Name = "MultiInputTextBox";
		this.MultiInputTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Both;
		this.MultiInputTextBox.Size = new System.Drawing.Size(310, 36);
		this.MultiInputTextBox.TabIndex = 2;
		this.MultiInputTextBox.WordWrap = false;
		this.MultiInputTextBox.TextChanged += new System.EventHandler(this.MultiInputTextBox_TextChanged);
		this.MultiOutputTypeCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.MultiOutputTypeCombo.FormattingEnabled = true;
		this.MultiOutputTypeCombo.Items.AddRange("Hex", "Signed", "Unsigned");
		this.MultiOutputTypeCombo.Location = new System.Drawing.Point(59, 3);
		this.MultiOutputTypeCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiOutputTypeCombo.Name = "MultiOutputTypeCombo";
		this.MultiOutputTypeCombo.Size = new System.Drawing.Size(109, 23);
		this.MultiOutputTypeCombo.TabIndex = 4;
		this.MultiOutputTypeCombo.SelectedIndexChanged += new System.EventHandler(this.MultiOutputTypeCombo_SelectedIndexChanged);
		this.label4.AutoSize = true;
		this.label4.Location = new System.Drawing.Point(4, 6);
		this.label4.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label4.Name = "label4";
		this.label4.Size = new System.Drawing.Size(48, 15);
		this.label4.TabIndex = 3;
		this.label4.Text = "Output:";
		this.MultiOutputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MultiOutputTextBox.Location = new System.Drawing.Point(4, 29);
		this.MultiOutputTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiOutputTextBox.Multiline = true;
		this.MultiOutputTextBox.Name = "MultiOutputTextBox";
		this.MultiOutputTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Both;
		this.MultiOutputTextBox.Size = new System.Drawing.Size(164, 36);
		this.MultiOutputTextBox.TabIndex = 5;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(506, 99);
		base.Controls.Add(this.MainTabControl);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		base.Name = "HashGenForm";
		this.Text = "Hash Generator - Vanta";
		this.MainTabControl.ResumeLayout(false);
		this.SingleTabPage.ResumeLayout(false);
		this.SingleTabPage.PerformLayout();
		this.MultiTabPage.ResumeLayout(false);
		this.splitContainer1.Panel1.ResumeLayout(false);
		this.splitContainer1.Panel1.PerformLayout();
		this.splitContainer1.Panel2.ResumeLayout(false);
		this.splitContainer1.Panel2.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.splitContainer1).EndInit();
		this.splitContainer1.ResumeLayout(false);
		base.ResumeLayout(false);
	}
}
