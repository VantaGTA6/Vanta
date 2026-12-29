using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms;

namespace Vanta;

public partial class MainForm : SceneForm
{
	private Console EngineConsole = new Console();

	private IContainer components;

	/// <param name="projectAtStart">A project to open once the map is ready.</param>
	/// <param name="offerLostWork">Whether to offer the work an earlier run left unsaved. Off for runs nobody watches.</param>
	public MainForm(string projectAtStart = null, bool offerLostWork = false)
	{
		this.projectAtStart = projectAtStart;
		this.offerLostWork = offerLostWork;
		InitializeComponent();
		InitializeMapProjectMenu();
		EngineConsole.OnMessage += Console_OnMessage;
	}

	private void Console_OnMessage(object sender, ConsoleMessage e)
	{
		UpdateStatus(e.Message);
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
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.MainForm));
		base.SuspendLayout();
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.BackColor = System.Drawing.SystemColors.AppWorkspace;
		base.ClientSize = new System.Drawing.Size(1008, 729);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Name = "MainForm";
		this.Text = AppVersion.Title("Vanta World Editor");
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
