using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Docking;

public class DockPanel : ThemeControl
{
	public DockWindow DockWindow;

	private IContainer components;

	private Panel ContentPanel;

	private Button CloseButton;

	private Label TitleLabel;

	private Panel TitlePanel;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string TitleText
	{
		get
		{
			return TitleLabel.Text;
		}
		set
		{
			TitleLabel.Text = value;
		}
	}

	public Panel GetTitlePanel()
	{
		return TitlePanel;
	}

	public Label GetTitleLabel()
	{
		return TitleLabel;
	}

	public DockPanel()
	{
		InitializeComponent();
		Theme.Apply(this);
	}

	public override void SetTheme(Theme theme)
	{
		BackColor = theme.WindowBack;
		ForeColor = theme.Fore;
		TitlePanel.BackColor = theme.ButtonBack;
		TitleLabel.BackColor = theme.ButtonBack;
		TitleLabel.ForeColor = theme.Fore;
		ContentPanel.BackColor = theme.WindowBack;
		ContentPanel.ForeColor = theme.Fore;
	}

	public void AddContent(Control c)
	{
		ContentPanel.Controls.Add(c);
	}

	public void RemoveContent(Control c)
	{
		ContentPanel.Controls.Remove(c);
	}

	private void CloseButton_Click(object sender, EventArgs e)
	{
		DockWindow?.SetVisible(visible: false);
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Docking.DockPanel));
		this.TitleLabel = new System.Windows.Forms.Label();
		this.ContentPanel = new System.Windows.Forms.Panel();
		this.CloseButton = new System.Windows.Forms.Button();
		this.TitlePanel = new System.Windows.Forms.Panel();
		this.TitlePanel.SuspendLayout();
		base.SuspendLayout();
		this.TitleLabel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.TitleLabel.AutoEllipsis = true;
		this.TitleLabel.Font = new System.Drawing.Font("Segoe UI", 9.5f);
		this.TitleLabel.Location = new System.Drawing.Point(0, 0);
		this.TitleLabel.Name = "TitleLabel";
		this.TitleLabel.Size = new System.Drawing.Size(224, 20);
		this.TitleLabel.TabIndex = 0;
		this.TitleLabel.Text = "DockPanel";
		this.ContentPanel.Dock = System.Windows.Forms.DockStyle.Fill;
		this.ContentPanel.Location = new System.Drawing.Point(0, 20);
		this.ContentPanel.Name = "ContentPanel";
		this.ContentPanel.Size = new System.Drawing.Size(250, 230);
		this.ContentPanel.TabIndex = 1;
		this.CloseButton.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
		this.CloseButton.FlatAppearance.BorderSize = 0;
		this.CloseButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
		this.CloseButton.Image = (System.Drawing.Image)resources.GetObject("CloseButton.Image");
		this.CloseButton.Location = new System.Drawing.Point(231, 1);
		this.CloseButton.Name = "CloseButton";
		this.CloseButton.Size = new System.Drawing.Size(18, 18);
		this.CloseButton.TabIndex = 0;
		this.CloseButton.TabStop = false;
		this.CloseButton.UseVisualStyleBackColor = true;
		this.CloseButton.Click += new System.EventHandler(this.CloseButton_Click);
		this.TitlePanel.Controls.Add(this.CloseButton);
		this.TitlePanel.Controls.Add(this.TitleLabel);
		this.TitlePanel.Dock = System.Windows.Forms.DockStyle.Top;
		this.TitlePanel.Location = new System.Drawing.Point(0, 0);
		this.TitlePanel.Name = "TitlePanel";
		this.TitlePanel.Size = new System.Drawing.Size(250, 20);
		this.TitlePanel.TabIndex = 2;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.Controls.Add(this.ContentPanel);
		base.Controls.Add(this.TitlePanel);
		base.Name = "DockPanel";
		base.Size = new System.Drawing.Size(250, 250);
		this.TitlePanel.ResumeLayout(false);
		base.ResumeLayout(false);
	}
}
