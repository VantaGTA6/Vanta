using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms;

public class StatsForm : Form
{
	private StringBuilder StatsSB = new StringBuilder();

	private IContainer components;

	private Timer UpdateTimer;

	private Label StatsLabel;

	public StatsForm()
	{
		InitializeComponent();
		Theme.Apply(this);
	}

	private void UpdateTimer_Tick(object sender, EventArgs e)
	{
		StatsSB.Clear();
		foreach (KeyValuePair<string, Statistic> allStatistic in Statistics.AllStatistics)
		{
			StatsSB.AppendFormat("{0} : {1}\n", allStatistic.Value.Name, allStatistic.Value.ToString());
		}
		StatsLabel.Text = StatsSB.ToString();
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.StatsForm));
		this.UpdateTimer = new System.Windows.Forms.Timer(this.components);
		this.StatsLabel = new System.Windows.Forms.Label();
		base.SuspendLayout();
		this.UpdateTimer.Enabled = true;
		this.UpdateTimer.Interval = 250;
		this.UpdateTimer.Tick += new System.EventHandler(this.UpdateTimer_Tick);
		this.StatsLabel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.StatsLabel.Location = new System.Drawing.Point(12, 9);
		this.StatsLabel.Name = "StatsLabel";
		this.StatsLabel.Size = new System.Drawing.Size(360, 293);
		this.StatsLabel.TabIndex = 0;
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(384, 311);
		base.Controls.Add(this.StatsLabel);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Name = "StatsForm";
		this.Text = "Statistics - Vanta";
		base.ResumeLayout(false);
	}
}
