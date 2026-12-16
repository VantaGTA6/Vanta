using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

public class InfoForm : Form
{
	private IContainer components;

	private PropertyGrid InfoPropertyGrid;

	public InfoForm()
	{
		InitializeComponent();
		Theme.Apply(this);
	}

	public void LoadInfo(string fileName, object info, string type = "Information")
	{
		Text = fileName + " - " + type + " - Vanta";
		InfoPropertyGrid.SelectedObject = info;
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.InfoForm));
		this.InfoPropertyGrid = new System.Windows.Forms.PropertyGrid();
		base.SuspendLayout();
		this.InfoPropertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
		this.InfoPropertyGrid.HelpVisible = false;
		this.InfoPropertyGrid.Location = new System.Drawing.Point(0, 0);
		this.InfoPropertyGrid.Name = "InfoPropertyGrid";
		this.InfoPropertyGrid.Size = new System.Drawing.Size(955, 647);
		this.InfoPropertyGrid.TabIndex = 0;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(955, 647);
		base.Controls.Add(this.InfoPropertyGrid);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Name = "InfoForm";
		this.Text = "InfoForm";
		base.ResumeLayout(false);
	}
}
