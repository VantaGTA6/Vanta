using System;
using System.ComponentModel;
using System.Drawing;
using System.Numerics;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Colours;

public class ColourPickerForm : Form
{
	public static Setting LocationSetting = Settings.Register("ColourPickerForm.Location", SettingType.Vector2, new Vector2(0f, 0f));

	private IContainer components;

	private ColourPicker Picker;

	private Button ButtonOk;

	private Button ButtonCancel;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
	public Colour SelectedColour
	{
		get
		{
			return Picker.SelectedColour;
		}
		set
		{
			Picker.SelectedColour = value;
		}
	}

	public ColourPickerForm()
	{
		InitializeComponent();
		Theme.Apply(this);
	}

	private void ColourPickerForm_Load(object sender, EventArgs e)
	{
		Vector2 vector = Vector2.Max(Vector2.Zero, LocationSetting.GetVector2());
		if (vector != Vector2.Zero)
		{
			Location = new Point((int)vector.X, (int)vector.Y);
		}
	}

	private void ColourPickerForm_FormClosing(object sender, FormClosingEventArgs e)
	{
		Point location = Location;
		LocationSetting.Set(new Vector2(location.X, location.Y));
	}

	private void ButtonOk_Click(object sender, EventArgs e)
	{
		Picker.SaveRecentColour();
		DialogResult = DialogResult.OK;
		Close();
	}

	private void ButtonCancel_Click(object sender, EventArgs e)
	{
		DialogResult = DialogResult.Cancel;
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Colours.ColourPickerForm));
		this.Picker = new Vanta.Forms.Colours.ColourPicker();
		this.ButtonOk = new System.Windows.Forms.Button();
		this.ButtonCancel = new System.Windows.Forms.Button();
		base.SuspendLayout();
		this.Picker.Location = new System.Drawing.Point(0, 0);
		this.Picker.Name = "Picker";
		this.Picker.Size = new System.Drawing.Size(450, 360);
		this.Picker.TabIndex = 0;
		this.ButtonOk.Location = new System.Drawing.Point(229, 362);
		this.ButtonOk.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.ButtonOk.Name = "ButtonOk";
		this.ButtonOk.Size = new System.Drawing.Size(88, 27);
		this.ButtonOk.TabIndex = 4;
		this.ButtonOk.Text = "Ok";
		this.ButtonOk.UseVisualStyleBackColor = true;
		this.ButtonOk.Click += new System.EventHandler(this.ButtonOk_Click);
		this.ButtonCancel.Location = new System.Drawing.Point(352, 362);
		this.ButtonCancel.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.ButtonCancel.Name = "ButtonCancel";
		this.ButtonCancel.Size = new System.Drawing.Size(88, 27);
		this.ButtonCancel.TabIndex = 3;
		this.ButtonCancel.Text = "Cancel";
		this.ButtonCancel.UseVisualStyleBackColor = true;
		this.ButtonCancel.Click += new System.EventHandler(this.ButtonCancel_Click);
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(454, 398);
		base.Controls.Add(this.ButtonOk);
		base.Controls.Add(this.ButtonCancel);
		base.Controls.Add(this.Picker);
		this.DoubleBuffered = true;
		base.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.MaximizeBox = false;
		base.MinimizeBox = false;
		base.Name = "ColourPickerForm";
		this.Text = "Colour Picker";
		base.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.ColourPickerForm_FormClosing);
		base.Load += new System.EventHandler(this.ColourPickerForm_Load);
		base.ResumeLayout(false);
	}
}
