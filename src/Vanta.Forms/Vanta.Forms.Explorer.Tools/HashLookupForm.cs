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

public class HashLookupForm : Form
{
	private int StartingHeight;

	private string[] HashAlgs = new string[3] { "Jenkins", "FowlerNollVo", "Bethesda" };

	private IContainer components;

	private TabControl MainTabControl;

	private TabPage SingleTabPage;

	private TextBox InputTextBox;

	private Label label1;

	private TextBox OutputTextBox;

	private Label label2;

	private TabPage MultiTabPage;

	private SplitContainer splitContainer1;

	private ComboBox MultiInputTypeCombo;

	private Label label3;

	private TextBoxFix MultiInputTextBox;

	private Label label4;

	private TextBoxFix MultiOutputTextBox;

	private ComboBox InputTypeCombo;

	private ComboBox SingleAlgCombo;

	private ComboBox MultiAlgCombo;

	private CheckBox LowercaseCollisionsCheckBox;

	public HashLookupForm(ExploreForm exploreForm)
	{
		InitializeComponent();
		Theme.Apply(this);
		StartingHeight = Height;
		InputTypeCombo.SelectedIndex = 0;
		MultiInputTypeCombo.SelectedIndex = 0;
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
		LowercaseCollisionsCheckBox.Checked = JenkIndex.LowerCaseCollisionsSetting.GetBool();
	}

	private void LookupHash()
	{
		OutputTextBox.Text = LookupHash(InputTextBox.Text, InputTypeCombo.Text, SingleAlgCombo.Text);
	}

	private void LookupHashes()
	{
		string text = Lang.Source(MultiAlgCombo);
		string text2 = Lang.Source(MultiInputTypeCombo);
		string[] array = MultiInputTextBox.Text.Split('\n');
		StringBuilder stringBuilder = new StringBuilder();
		string[] array2 = array;
		foreach (string text3 in array2)
		{
			stringBuilder.AppendLine(LookupHash(text3.Trim(), text2, text));
		}
		MultiOutputTextBox.Text = stringBuilder.ToString();
	}

	private string LookupHash(string input, string type, string alg)
	{
		uint num = 0u;
		ulong hash = 0uL;
		bool flag = false;
		if (alg == "FowlerNollVo" || alg == "Bethesda")
		{
			flag = true;
		}
		switch (type)
		{
		case "Hex":
			try
			{
				if (input.StartsWith("0x"))
				{
					input = input.Substring(2);
				}
				if (flag)
				{
					hash = Convert.ToUInt64(input, 16);
				}
				else
				{
					num = Convert.ToUInt32(input, 16);
				}
			}
			catch
			{
				return "[Invalid " + (flag ? "64" : "32") + "-bit hex value!]";
			}
			break;
		case "Signed":
			if (flag)
			{
				if (!long.TryParse(input, out var result3))
				{
					return "[Invalid signed int64 value!]";
				}
				hash = (ulong)result3;
			}
			else
			{
				if (!int.TryParse(input, out var result4))
				{
					return "[Invalid signed int value!]";
				}
				num = (uint)result4;
			}
			break;
		case "Unsigned":
			if (flag)
			{
				if (!ulong.TryParse(input, out var result))
				{
					return "[Invalid unsigned int64 value!]";
				}
				hash = result;
			}
			else
			{
				if (!uint.TryParse(input, out var result2))
				{
					return "[Invalid unsigned int value!]";
				}
				num = result2;
			}
			break;
		}
		string text = "";
		switch (alg)
		{
		case "Jenkins":
			text = JenkIndex.TryGetStringNoCollision(num);
			if (string.IsNullOrEmpty(text))
			{
				text = JenkIndex.GenerateCollision(num);
			}
			break;
		case "FowlerNollVo":
			text = FnvIndex.TryGetString(hash);
			if (string.IsNullOrEmpty(text))
			{
				text = "[No match found]";
			}
			break;
		case "Bethesda":
			text = "[Bethesda Hash Lookup TODO!]";
			break;
		}
		return text;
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

	private void InputTextBox_TextChanged(object sender, EventArgs e)
	{
		LookupHash();
	}

	private void InputTypeCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		LookupHash();
	}

	private void SingleAlgCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		LowercaseCollisionsCheckBox.Visible = Lang.Source(SingleAlgCombo) == "Jenkins";
		LookupHash();
	}

	private void MultiAlgCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		LowercaseCollisionsCheckBox.Visible = Lang.Source(MultiAlgCombo) == "Jenkins";
		LookupHashes();
	}

	private void MultiInputTextBox_TextChanged(object sender, EventArgs e)
	{
		LookupHashes();
	}

	private void MultiInputTypeCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		LookupHashes();
	}

	private void LowercaseCollisionsCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		JenkIndex.LowerCaseCollisionsSetting.Set(LowercaseCollisionsCheckBox.Checked);
		LookupHash();
		LookupHashes();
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.Tools.HashLookupForm));
		this.MainTabControl = new System.Windows.Forms.TabControl();
		this.SingleTabPage = new System.Windows.Forms.TabPage();
		this.SingleAlgCombo = new System.Windows.Forms.ComboBox();
		this.InputTypeCombo = new System.Windows.Forms.ComboBox();
		this.InputTextBox = new System.Windows.Forms.TextBox();
		this.label1 = new System.Windows.Forms.Label();
		this.OutputTextBox = new System.Windows.Forms.TextBox();
		this.label2 = new System.Windows.Forms.Label();
		this.MultiTabPage = new System.Windows.Forms.TabPage();
		this.splitContainer1 = new System.Windows.Forms.SplitContainer();
		this.MultiInputTypeCombo = new System.Windows.Forms.ComboBox();
		this.label3 = new System.Windows.Forms.Label();
		this.MultiInputTextBox = new Vanta.Forms.Controls.TextBoxFix();
		this.MultiAlgCombo = new System.Windows.Forms.ComboBox();
		this.label4 = new System.Windows.Forms.Label();
		this.MultiOutputTextBox = new Vanta.Forms.Controls.TextBoxFix();
		this.LowercaseCollisionsCheckBox = new System.Windows.Forms.CheckBox();
		this.MainTabControl.SuspendLayout();
		this.SingleTabPage.SuspendLayout();
		this.MultiTabPage.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.splitContainer1).BeginInit();
		this.splitContainer1.Panel1.SuspendLayout();
		this.splitContainer1.Panel2.SuspendLayout();
		this.splitContainer1.SuspendLayout();
		base.SuspendLayout();
		this.MainTabControl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MainTabControl.Controls.Add(this.SingleTabPage);
		this.MainTabControl.Controls.Add(this.MultiTabPage);
		this.MainTabControl.Location = new System.Drawing.Point(0, 1);
		this.MainTabControl.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainTabControl.Name = "MainTabControl";
		this.MainTabControl.SelectedIndex = 0;
		this.MainTabControl.Size = new System.Drawing.Size(507, 99);
		this.MainTabControl.TabIndex = 1;
		this.MainTabControl.SelectedIndexChanged += new System.EventHandler(this.MainTabControl_SelectedIndexChanged);
		this.SingleTabPage.Controls.Add(this.SingleAlgCombo);
		this.SingleTabPage.Controls.Add(this.InputTypeCombo);
		this.SingleTabPage.Controls.Add(this.InputTextBox);
		this.SingleTabPage.Controls.Add(this.label1);
		this.SingleTabPage.Controls.Add(this.OutputTextBox);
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
		this.SingleAlgCombo.Location = new System.Drawing.Point(381, 7);
		this.SingleAlgCombo.Name = "SingleAlgCombo";
		this.SingleAlgCombo.Size = new System.Drawing.Size(109, 23);
		this.SingleAlgCombo.TabIndex = 8;
		this.SingleAlgCombo.SelectedIndexChanged += new System.EventHandler(this.SingleAlgCombo_SelectedIndexChanged);
		this.InputTypeCombo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.InputTypeCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.InputTypeCombo.FormattingEnabled = true;
		this.InputTypeCombo.Items.AddRange("Hex", "Signed", "Unsigned");
		this.InputTypeCombo.Location = new System.Drawing.Point(265, 7);
		this.InputTypeCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.InputTypeCombo.Name = "InputTypeCombo";
		this.InputTypeCombo.Size = new System.Drawing.Size(109, 23);
		this.InputTypeCombo.TabIndex = 6;
		this.InputTypeCombo.SelectedIndexChanged += new System.EventHandler(this.InputTypeCombo_SelectedIndexChanged);
		this.InputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.InputTextBox.Location = new System.Drawing.Point(59, 7);
		this.InputTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.InputTextBox.Name = "InputTextBox";
		this.InputTextBox.Size = new System.Drawing.Size(198, 23);
		this.InputTextBox.TabIndex = 1;
		this.InputTextBox.TextChanged += new System.EventHandler(this.InputTextBox_TextChanged);
		this.label1.AutoSize = true;
		this.label1.Location = new System.Drawing.Point(12, 10);
		this.label1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label1.Name = "label1";
		this.label1.Size = new System.Drawing.Size(37, 15);
		this.label1.TabIndex = 0;
		this.label1.Text = "Hash:";
		this.OutputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.OutputTextBox.Location = new System.Drawing.Point(59, 37);
		this.OutputTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.OutputTextBox.Name = "OutputTextBox";
		this.OutputTextBox.Size = new System.Drawing.Size(431, 23);
		this.OutputTextBox.TabIndex = 3;
		this.label2.AutoSize = true;
		this.label2.Location = new System.Drawing.Point(12, 40);
		this.label2.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label2.Name = "label2";
		this.label2.Size = new System.Drawing.Size(31, 15);
		this.label2.TabIndex = 2;
		this.label2.Text = "Text:";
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
		this.splitContainer1.FixedPanel = System.Windows.Forms.FixedPanel.Panel1;
		this.splitContainer1.Location = new System.Drawing.Point(4, 3);
		this.splitContainer1.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.splitContainer1.Name = "splitContainer1";
		this.splitContainer1.Panel1.Controls.Add(this.MultiInputTypeCombo);
		this.splitContainer1.Panel1.Controls.Add(this.label3);
		this.splitContainer1.Panel1.Controls.Add(this.MultiInputTextBox);
		this.splitContainer1.Panel2.Controls.Add(this.MultiAlgCombo);
		this.splitContainer1.Panel2.Controls.Add(this.label4);
		this.splitContainer1.Panel2.Controls.Add(this.MultiOutputTextBox);
		this.splitContainer1.Size = new System.Drawing.Size(491, 65);
		this.splitContainer1.SplitterDistance = 172;
		this.splitContainer1.SplitterWidth = 5;
		this.splitContainer1.TabIndex = 0;
		this.MultiInputTypeCombo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.MultiInputTypeCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.MultiInputTypeCombo.FormattingEnabled = true;
		this.MultiInputTypeCombo.Items.AddRange("Hex", "Signed", "Unsigned");
		this.MultiInputTypeCombo.Location = new System.Drawing.Point(59, 2);
		this.MultiInputTypeCombo.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiInputTypeCombo.Name = "MultiInputTypeCombo";
		this.MultiInputTypeCombo.Size = new System.Drawing.Size(109, 23);
		this.MultiInputTypeCombo.TabIndex = 4;
		this.MultiInputTypeCombo.SelectedIndexChanged += new System.EventHandler(this.MultiInputTypeCombo_SelectedIndexChanged);
		this.label3.AutoSize = true;
		this.label3.Location = new System.Drawing.Point(4, 5);
		this.label3.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label3.Name = "label3";
		this.label3.Size = new System.Drawing.Size(38, 15);
		this.label3.TabIndex = 1;
		this.label3.Text = "Input:";
		this.MultiInputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MultiInputTextBox.Location = new System.Drawing.Point(0, 29);
		this.MultiInputTextBox.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MultiInputTextBox.Multiline = true;
		this.MultiInputTextBox.Name = "MultiInputTextBox";
		this.MultiInputTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Both;
		this.MultiInputTextBox.Size = new System.Drawing.Size(167, 36);
		this.MultiInputTextBox.TabIndex = 2;
		this.MultiInputTextBox.TextChanged += new System.EventHandler(this.MultiInputTextBox_TextChanged);
		this.MultiAlgCombo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.MultiAlgCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.MultiAlgCombo.FormattingEnabled = true;
		this.MultiAlgCombo.Location = new System.Drawing.Point(203, 2);
		this.MultiAlgCombo.Name = "MultiAlgCombo";
		this.MultiAlgCombo.Size = new System.Drawing.Size(109, 23);
		this.MultiAlgCombo.TabIndex = 9;
		this.MultiAlgCombo.SelectedIndexChanged += new System.EventHandler(this.MultiAlgCombo_SelectedIndexChanged);
		this.label4.AutoSize = true;
		this.label4.Location = new System.Drawing.Point(4, 5);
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
		this.MultiOutputTextBox.Size = new System.Drawing.Size(308, 36);
		this.MultiOutputTextBox.TabIndex = 5;
		this.MultiOutputTextBox.WordWrap = false;
		this.LowercaseCollisionsCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.LowercaseCollisionsCheckBox.AutoSize = true;
		this.LowercaseCollisionsCheckBox.Location = new System.Drawing.Point(282, 4);
		this.LowercaseCollisionsCheckBox.Name = "LowercaseCollisionsCheckBox";
		this.LowercaseCollisionsCheckBox.Size = new System.Drawing.Size(218, 19);
		this.LowercaseCollisionsCheckBox.TabIndex = 2;
		this.LowercaseCollisionsCheckBox.Text = "Lowercase Collisions (global setting)";
		this.LowercaseCollisionsCheckBox.UseVisualStyleBackColor = true;
		this.LowercaseCollisionsCheckBox.CheckedChanged += new System.EventHandler(this.LowercaseCollisionsCheckBox_CheckedChanged);
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(506, 99);
		base.Controls.Add(this.LowercaseCollisionsCheckBox);
		base.Controls.Add(this.MainTabControl);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		base.Name = "HashLookupForm";
		this.Text = "Hash Lookup - Vanta";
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
		base.PerformLayout();
	}
}
