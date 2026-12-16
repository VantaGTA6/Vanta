using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Engine;
using Vanta.Forms.Controls;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Panels;

public class ConsolePanel : ThemeControl
{
	private VantaCore Core;

	private bool Resizing;

	private int ResizeStartX;

	private int ResizeStartY;

	private int ResizeStartWidth;

	private int ResizeStartHeight;

	private List<string> History = new List<string>();

	private int HistoryIndex;

	private IContainer components;

	private TextBoxFix LogTextBox;

	private TextBox InputTextBox;

	private ThemePanel ResizePanel;

	public ConsolePanel()
	{
		InitializeComponent();
	}

	public override void SetTheme(Theme theme)
	{
		base.SetTheme(theme);
		BackColor = theme.ButtonBorder;
		LogTextBox.BackColor = theme.WindowBack;
		LogTextBox.ForeColor = theme.Fore;
		ResizePanel.BackColor = theme.ButtonBorder;
		InputTextBox.BackColor = theme.ButtonBorder;
		InputTextBox.ForeColor = theme.Fore;
	}

	public void Init(VantaCore core)
	{
		Core = core;
	}

	private void ConsolePanel_Load(object sender, EventArgs e)
	{
		if (Core != null)
		{
			LogTextBox.Text = Core.Console.GetAllMessagesStr();
			LogTextBox.SelectionStart = LogTextBox.Text.Length;
			LogTextBox.SelectionLength = 0;
			LogTextBox.ScrollToCaret();
			Core.Console.OnMessage += Console_OnMessage;
		}
	}

	private void Console_OnMessage(object sender, ConsoleMessage e)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				Console_OnMessage(sender, e);
			});
		}
		else
		{
			string text = e.ToString();
			LogTextBox.AppendText((LogTextBox.Text.Length > 0) ? ("\r\n" + text) : text);
			LogTextBox.ScrollToCaret();
		}
	}

	private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
	{
		if (Core == null)
		{
			return;
		}
		if (Core.InputMan != null && Core.InputMan.KeyBindingMatch((InputKeys)e.KeyCode, "ToggleConsole"))
		{
			(Core.Form as SceneForm)?.ToggleConsole();
		}
		if (e.KeyCode == Keys.Return)
		{
			e.Handled = true;
			e.SuppressKeyPress = true;
			string text = InputTextBox.Text;
			InputTextBox.Text = string.Empty;
			if (text.ToLowerInvariant() == "clear")
			{
				LogTextBox.Clear();
			}
			else
			{
				Core.Console.UserInput(Core, text);
			}
			if (History.Count == 0 || History[History.Count - 1] != text)
			{
				History.Add(text);
			}
			HistoryIndex = 0;
		}
		if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Oem3)
		{
			e.Handled = true;
			e.SuppressKeyPress = true;
		}
		if (e.KeyCode == Keys.Up)
		{
			e.Handled = true;
			HistoryIndex++;
			int count = History.Count;
			if (HistoryIndex > count)
			{
				HistoryIndex = 1;
			}
			if (HistoryIndex <= count)
			{
				InputTextBox.Text = History[count - HistoryIndex];
				InputTextBox.SelectionStart = InputTextBox.Text.Length;
				InputTextBox.SelectionLength = 0;
			}
		}
		if (e.KeyCode != Keys.Down)
		{
			return;
		}
		e.Handled = true;
		if (HistoryIndex > 0)
		{
			HistoryIndex--;
			int count2 = History.Count;
			if (HistoryIndex < 1)
			{
				HistoryIndex = count2;
			}
			if (HistoryIndex > 0)
			{
				InputTextBox.Text = History[count2 - HistoryIndex];
				InputTextBox.SelectionStart = InputTextBox.Text.Length;
				InputTextBox.SelectionLength = 0;
			}
		}
	}

	private void ResizePanel_MouseDown(object sender, MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			Resizing = true;
			ResizeStartX = e.X + Left + ResizePanel.Left;
			ResizeStartY = e.Y + Top + ResizePanel.Top;
			ResizeStartWidth = Width;
			ResizeStartHeight = Height;
		}
	}

	private void ResizePanel_MouseUp(object sender, MouseEventArgs e)
	{
		Resizing = false;
	}

	private void ResizePanel_MouseMove(object sender, MouseEventArgs e)
	{
		if (Resizing)
		{
			int num = e.X + Left + ResizePanel.Left;
			int num2 = e.Y + Top + ResizePanel.Top;
			_ = ResizeStartX;
			int num3 = num2 - ResizeStartY;
			Height = ResizeStartHeight + num3;
		}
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
		this.InputTextBox = new System.Windows.Forms.TextBox();
		this.ResizePanel = new Vanta.Forms.Themes.ThemePanel();
		this.LogTextBox = new Vanta.Forms.Controls.TextBoxFix();
		base.SuspendLayout();
		this.InputTextBox.AcceptsReturn = true;
		this.InputTextBox.AcceptsTab = true;
		this.InputTextBox.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.InputTextBox.BackColor = System.Drawing.SystemColors.ControlDark;
		this.InputTextBox.BorderStyle = System.Windows.Forms.BorderStyle.None;
		this.InputTextBox.Font = new System.Drawing.Font("Lucida Console", 9.75f, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
		this.InputTextBox.ForeColor = System.Drawing.SystemColors.HighlightText;
		this.InputTextBox.Location = new System.Drawing.Point(3, 103);
		this.InputTextBox.Name = "InputTextBox";
		this.InputTextBox.Size = new System.Drawing.Size(594, 13);
		this.InputTextBox.TabIndex = 0;
		this.InputTextBox.KeyDown += new System.Windows.Forms.KeyEventHandler(this.InputTextBox_KeyDown);
		this.ResizePanel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.ResizePanel.Cursor = System.Windows.Forms.Cursors.HSplit;
		this.ResizePanel.Location = new System.Drawing.Point(0, 116);
		this.ResizePanel.Name = "ResizePanel";
		this.ResizePanel.Size = new System.Drawing.Size(600, 5);
		this.ResizePanel.TabIndex = 2;
		this.ResizePanel.MouseDown += new System.Windows.Forms.MouseEventHandler(this.ResizePanel_MouseDown);
		this.ResizePanel.MouseMove += new System.Windows.Forms.MouseEventHandler(this.ResizePanel_MouseMove);
		this.ResizePanel.MouseUp += new System.Windows.Forms.MouseEventHandler(this.ResizePanel_MouseUp);
		this.LogTextBox.AcceptsReturn = true;
		this.LogTextBox.AcceptsTab = true;
		this.LogTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.LogTextBox.BackColor = System.Drawing.SystemColors.ControlDarkDark;
		this.LogTextBox.BorderStyle = System.Windows.Forms.BorderStyle.None;
		this.LogTextBox.Font = new System.Drawing.Font("Lucida Console", 9.75f, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
		this.LogTextBox.ForeColor = System.Drawing.SystemColors.HighlightText;
		this.LogTextBox.Location = new System.Drawing.Point(3, 3);
		this.LogTextBox.Multiline = true;
		this.LogTextBox.Name = "LogTextBox";
		this.LogTextBox.ReadOnly = true;
		this.LogTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
		this.LogTextBox.Size = new System.Drawing.Size(594, 96);
		this.LogTextBox.TabIndex = 1;
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.BackColor = System.Drawing.SystemColors.ControlDark;
		base.Controls.Add(this.ResizePanel);
		base.Controls.Add(this.InputTextBox);
		base.Controls.Add(this.LogTextBox);
		base.Name = "ConsolePanel";
		base.Size = new System.Drawing.Size(600, 120);
		base.Load += new System.EventHandler(this.ConsolePanel_Load);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
