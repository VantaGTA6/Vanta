using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Numerics;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Menus;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Utilities;
using Vanta.Forms.Colours;
using Vanta.Forms.Docking;
using Vanta.Forms.Panels;
using Vanta.Forms.Themes;
using Vanta.Forms.Toolbars;
using Vanta.Forms.Utilities;

namespace Vanta.Forms;

public class SceneForm : Form, DXForm
{
	public VantaCore Core;

	public InputManager Input;

	public bool HideCursor;

	public bool HideCursorResized;

	public Point HideCursorPos;

	public MainToolbar MainToolbar;

	public DockExtender DockExtender;

	public DockWindow InfoDockWindow;

	public InfoPanel InfoPanel;

	public DockWindow ProjectDockWindow;

	public ProjectPanel ProjectPanel;

	public ExportForm ExportWindow;

	public EditorScene Editor;

	public static Setting ToolbarVisibleSetting = Settings.Register("SceneForm.ToolbarVisible", SettingType.Bool, true);

	public static Setting ProjectVisibleSetting = Settings.Register("SceneForm.ProjectVisible", SettingType.Bool, false);

	public static Setting StatusVisibleSetting = Settings.Register("SceneForm.StatusVisible", SettingType.Bool, true);

	public static Setting InfoVisibleSetting = Settings.Register("SceneForm.InfoVisible", SettingType.Bool, false);

	public static Setting ClientSizeSetting = Settings.Register("SceneForm.ClientSize", SettingType.Vector2, new Vector2(1008f, 729f));

	public static Setting LocationSetting = Settings.Register("SceneForm.Location", SettingType.Vector2, new Vector2(0f, 0f));

	public static Setting MaximisedSetting = Settings.Register("SceneForm.Maximised", SettingType.Bool, false);

	public static Setting FormBorderSetting = Settings.Register("SceneForm.FormBorder", SettingType.String, "Sizable");

	private IContainer components;

	private StatusStrip StatusStrip;

	private ToolStripStatusLabel StatusLabel;

	private ToolStripLabel ToolbarMessage;

	private Timer ToolbarMessageTimer;

	private ToolStripStatusLabel MousedLabel;

	private ToolStripStatusLabel StatsLabel;

	private Timer StatsUpdateTimer;

	private ConsolePanel ConsolePanel;

	public Panel ScenePanel;

	private ToolStripContainer MainContainer;

	public virtual bool UseFormBorderSetting => true;

	public virtual bool UseMaximisedSetting => true;

	public virtual bool UseLocationSetting => true;

	public virtual bool UseSizeSetting => true;

	public virtual bool UseMainMenu => true;

	public virtual bool UseLoadingScene => true;

	public virtual bool UseProjectPanel => true;

	protected virtual bool UsePreviewCommandScope => false;
	private Commands.RegistrationScope previewCommandScope;

	public nint OutputHandle => ScenePanel.Handle;

	public Size OutputSize => ScenePanel.Size;

	public bool IsMinimized => embedded ? !embeddedVisible : WindowState == FormWindowState.Minimized;

	public bool IsMaximized => WindowState == FormWindowState.Maximized;

	public bool IsActive => embedded ? embeddedHover : Form.ActiveForm == this;

	private bool embedded;

	/// <summary>True when the window lives inside another one, with its own toolbars hidden.</summary>
	protected bool IsEmbedded => embedded;

	// Read by the render thread, which must not ask the control itself.
	private volatile bool embeddedVisible, embeddedHover;

	/// <summary>Shows the scene inside another window, without its own bars. It only renders at full speed under the mouse.</summary>
	public void Embed(Control host)
	{
		embedded = true;
		TopLevel = false;
		FormBorderStyle = FormBorderStyle.None;
		MinimumSize = Size.Empty;
		Dock = DockStyle.Fill;
		ScenePanel.MouseEnter += (_, _) => embeddedHover = true;
		ScenePanel.MouseLeave += (_, _) => embeddedHover = false;
		VisibleChanged += (_, _) => embeddedVisible = Visible;
		host.Controls.Add(this);
		Show();
	}

	public event EventHandler DXFormLoaded;

	public event EventHandler DXFormClosing;

	public event EventHandler DXFormResized;

	public event EventHandler DXFormResizeBegin;

	public event EventHandler DXFormResizeEnd;

	public SceneForm()
	{
		InitializeComponent();
		Theme.Apply(this);
		if (!DesignMode)
		{
			if(UsePreviewCommandScope)previewCommandScope=Commands.BeginPreviewRegistrationScope();
			try
			{
			Vanta.Core.UI.UIText.Translate ??= Lang.Exact;
			Core = new VantaCore(this);
			ConsolePanel.Init(Core);
			Editor = Core.SceneMan.EditorScene as EditorScene;
			Editor.Notify += Editor_Notify;
			Input = Core.InputMan;
			Input.OnButtonPressed += Input_OnButtonPressed;
			Input.RegisterKeyShortcut("ToggleMainMenu", ToggleMainMenu, InputKeys.Escape, InputKeys.None, alwaysActive: true);
			Input.RegisterKeyShortcut("ToggleFullscreen", ToggleFullScreen, InputKeys.F11, InputKeys.None);
			Input.RegisterKeyShortcut("ToggleFormBorder", ToggleFormBorder, InputKeys.F11, InputKeys.Shift);
			Input.RegisterKeyShortcut("ToggleFormMaximised", ToggleFormMaximised, InputKeys.F11, InputKeys.Control);
			InitCommands();
			SuspendLayout();
			MainContainer.TopToolStripPanel.RowMargin = new Padding(0);
			MainContainer.BottomToolStripPanel.RowMargin = new Padding(0);
			MainContainer.RightToolStripPanel.RowMargin = new Padding(0);
			MainContainer.LeftToolStripPanel.RowMargin = new Padding(0);
			MainToolbar = new MainToolbar(this);
			if (UseMainMenu)
			{
				var themes = new ThemeButton();
				themes.DropDownItems.Add(new ToolStripSeparator());
				themes.DropDownItems.Add(Lang.Menu());
				MainToolbar.GetToolStrip().Items.Add(themes);
			}
			// Right items go from the edge inwards: the first one ends up after the theme button, so no button moves.
			ToolbarMessage = new ToolStripLabel { Name = "ToolbarMessage", Visible = false, Alignment = ToolStripItemAlignment.Right, Margin = new Padding(12, 1, 0, 2) };
			ToolbarMessageTimer = new Timer { Interval = 8000 };
			ToolbarMessageTimer.Tick += (_, _) => { ToolbarMessageTimer.Stop(); ToolbarMessage.Visible = false; };
			Disposed += (_, _) => ToolbarMessageTimer.Dispose();
			MainToolbar.GetToolStrip().Items.Insert(0, ToolbarMessage);
			MainContainer.TopToolStripPanel.Controls.Clear();
			MainContainer.TopToolStripPanel.Controls.Add(MainToolbar.GetToolStrip());
			DockExtender = new DockExtender(MainContainer.ContentPanel);
			InfoPanel = new InfoPanel();
			InfoDockWindow = CreateDockWindow("Info", "Information", DockStyle.Right, InfoPanel);
			InfoDockWindow.DockVisibleChanged += InfoPanelDockWindow_DockVisibleChanged;
			if (UseProjectPanel)
			{
				ProjectPanel = new ProjectPanel(this);
				ProjectDockWindow = CreateDockWindow("Project", "Project Explorer", DockStyle.Left, ProjectPanel);
				ProjectDockWindow.DockVisibleChanged += ProjectDockWindow_DockVisibleChanged;
			}
			ResumeLayout();
			}
			catch
			{
				previewCommandScope?.Dispose();
				previewCommandScope=null;
				throw;
			}
			finally{previewCommandScope?.EndRegistration();}
		}
	}

	private DockWindow CreateDockWindow(string name, string title, DockStyle dock, Control content)
	{
		DockPanel dockPanel = new DockPanel();
		dockPanel.Dock = dock;
		dockPanel.Location = new Point(0, 0);
		dockPanel.Margin = new Padding(4, 3, 4, 3);
		dockPanel.Name = name + "DockPanel";
		dockPanel.Size = new Size(250, 682);
		dockPanel.TitleText = title;
		dockPanel.TabIndex = 1000;
		dockPanel.TabStop = false;
		dockPanel.Visible = false;
		Splitter dockSplitter = new Splitter();
		dockSplitter.Dock = dock;
		dockSplitter.Location = new Point(0, 0);
		dockSplitter.Name = name + "DockSplitter";
		dockSplitter.Size = new Size(3, 682);
		dockSplitter.TabIndex = 1001;
		dockSplitter.TabStop = false;
		dockSplitter.Visible = false;
		MainContainer.ContentPanel.Controls.Add(dockSplitter);
		MainContainer.ContentPanel.Controls.Add(dockPanel);
		DockWindow dockWindow = DockExtender.Attach(dockPanel, dockSplitter);
		dockWindow.Docking += (object? s, EventArgs e) =>
		{
			StatusStrip.SendToBack();
			dockPanel.BringToFront();
			dockSplitter.BringToFront();
			ScenePanel.BringToFront();
		};
		dockPanel.DockWindow = dockWindow;
		if (content != null)
		{
			content.Dock = DockStyle.Fill;
			dockPanel.AddContent(content);
		}
		return dockWindow;
	}

	private void InitCommands()
	{
		string info = "arg0: Form title, arg1: Default colour (hex), returns: New colour (hex) or empty string.";
		Commands.Register("PickColour", info, (string[] a) => InvokeCommand(a, (string[] args) =>
		{
			ColourPickerForm colourPickerForm = new ColourPickerForm
			{
				Text = ((args.Length != 0 && !string.IsNullOrEmpty(args[0])) ? args[0] : "Choose Colour"),
				SelectedColour = Colour.FromHexString((args.Length > 1) ? args[1] : "000000FF")
			};
			return (colourPickerForm.ShowDialog() == DialogResult.OK) ? colourPickerForm.SelectedColour.ToHexString() : "";
		}));
		Commands.Register("OpenFile", "arg0: Form title, arg1: Filter, arg2: Selected file", (string[] a) => InvokeCommand(a, (string[] args) =>
		{
			OpenFileDialog openFileDialog = new OpenFileDialog();
			initFileDialog(openFileDialog, args);
			return (openFileDialog.ShowDialog() == DialogResult.OK) ? openFileDialog.FileName : "";
		}));
		Commands.Register("OpenFiles", "arg0: Form title, arg1: Filter, arg2: Selected file", (string[] a) => InvokeCommand(a, (string[] args) =>
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Multiselect = true
			};
			initFileDialog(openFileDialog, args);
			return (openFileDialog.ShowDialog() == DialogResult.OK) ? string.Join(';', openFileDialog.FileNames) : "";
		}));
		Commands.Register("SaveFile", "arg0: Form title, arg1: Filter, arg2: Selected file", (string[] a) => InvokeCommand(a, (string[] args) =>
		{
			SaveFileDialog saveFileDialog = new SaveFileDialog();
			initFileDialog(saveFileDialog, args);
			return (saveFileDialog.ShowDialog() == DialogResult.OK) ? saveFileDialog.FileName : "";
		}));
		Commands.Register("ChooseFolder", "arg0: Description, arg1: Selected folder", (string[] a) => InvokeCommand(a, (string[] args) =>
		{
			FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
			if (args.Length != 0 && !string.IsNullOrEmpty(args[0]))
			{
				folderBrowserDialog.Description = args[0];
			}
			if (args.Length > 1 && !string.IsNullOrEmpty(args[1]))
			{
				folderBrowserDialog.SelectedPath = args[1];
			}
			return (folderBrowserDialog.ShowDialog() == DialogResult.OK) ? folderBrowserDialog.SelectedPath : "";
		}));
		Commands.Register("ChooseFolders", "arg0: Description, arg1: Selected folder", (string[] a) => InvokeCommand(a, (string[] args) =>
		{
			FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
			{
				Multiselect = true
			};
			if (args.Length != 0 && !string.IsNullOrEmpty(args[0]))
			{
				folderBrowserDialog.Description = args[0];
			}
			if (args.Length > 1 && !string.IsNullOrEmpty(args[1]))
			{
				folderBrowserDialog.SelectedPath = args[1];
			}
			return (folderBrowserDialog.ShowDialog() == DialogResult.OK) ? string.Join(';', folderBrowserDialog.SelectedPaths) : "";
		}));
		static void initFileDialog(FileDialog fd, string[] args)
		{
			if (args.Length != 0 && !string.IsNullOrEmpty(args[0]))
			{
				fd.Title = args[0];
			}
			if (args.Length > 1 && !string.IsNullOrEmpty(args[1]))
			{
				fd.Filter = args[1];
			}
			if (args.Length > 2 && !string.IsNullOrEmpty(args[2]))
			{
				if (args[2].Contains('\\'))
				{
					fd.InitialDirectory = Path.GetDirectoryName(args[2]) ?? "";
					fd.FileName = Path.GetFileName(args[2]);
				}
				else
				{
					fd.FileName = args[2];
				}
			}
		}
	}

	private string InvokeCommand(string[] args, Func<string[], string> cmd)
	{
		if (InvokeRequired)
		{
			string result = "";
			Invoke(() =>
			{
				result = cmd(args);
			});
			return result;
		}
		return cmd(args);
	}

	private bool ActiveControlIsTypable()
	{
		Control activeControl = GetActiveControl();
		if (activeControl is TextBox { ReadOnly: false })
		{
			return true;
		}
		if (activeControl is ComboBox { DropDownStyle: not ComboBoxStyle.DropDownList })
		{
			return true;
		}
		if (activeControl is PropertyGrid)
		{
			return true;
		}
		return false;
	}

	private Control GetActiveControl()
	{
		Control activeControl = ActiveControl;
		for (ContainerControl containerControl = ActiveControl as ContainerControl; containerControl != null; containerControl = activeControl as ContainerControl)
		{
			activeControl = containerControl.ActiveControl;
		}
		return activeControl;
	}

	protected virtual void SetExportSelection(EditorSelectionItem[] items)
	{
		ExportWindow?.SetSelection(items);
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		if (type == EditorNotifyType.SelectionChanged)
		{
			Editor_SelectionChanged();
		}
	}

	private void Editor_SelectionChanged()
	{
		if (Editor != null)
		{
			BeginInvoke(() =>
			{
				EditorSelectionItem[] items = Editor.CurrentSelection.Items;
				InfoPanel.SetSelection(items);
				SetExportSelection(items);
			});
		}
	}

	private void Input_OnButtonPressed(string id, bool pressed)
	{
		switch (id)
		{
		case "ToggleToolbar":
			BeginInvoke(ToggleToolbars);
			break;
		case "ToggleConsole":
			BeginInvoke(ToggleConsole);
			break;
		case "ToggleStatus":
			BeginInvoke(ToggleStatus);
			break;
		case "ToggleInfo":
			BeginInvoke(ToggleInfo);
			break;
		}
	}

	public void SetToolbarsVisible(bool visible)
	{
		MainContainer.SuspendLayout();
		MainContainer.TopToolStripPanelVisible = visible;
		MainContainer.BottomToolStripPanelVisible = visible;
		MainContainer.RightToolStripPanelVisible = visible;
		MainContainer.LeftToolStripPanelVisible = visible;
		MainContainer.ResumeLayout();
	}

	public void ToggleToolbars()
	{
		bool flag = !MainContainer.TopToolStripPanelVisible;
		SetToolbarsVisible(flag);
		ToolbarVisibleSetting.Set(flag);
	}

	public void ToggleInfo()
	{
		InfoDockWindow.Toggle();
	}

	public void ToggleStatus()
	{
		StatusStrip.Visible = !StatusStrip.Visible;
		StatusVisibleSetting.Set(StatusStrip.Visible);
	}

	public void ToggleExport()
	{
		if (ExportWindow == null)
		{
			ExportWindow = new ExportForm();
			ExportWindow.FormClosed += ExportWindow_FormClosed;
			ExportWindow.Show(this);
			SetExportSelection(Editor?.CurrentSelection.Items);
			MainToolbar.SetExportWindowButtonSelected(selected: true);
		}
		else
		{
			ExportWindow.Close();
		}
	}

	public void ToggleProject()
	{
		ProjectDockWindow.Toggle();
	}

	public void ToggleConsole()
	{
		bool flag = !ConsolePanel.Visible;
		ConsolePanel.Visible = flag;
		ActiveControl = (flag ? ConsolePanel : null);
		if (flag)
		{
			ConsolePanel.Focus();
		}
	}

	public void ToggleFormBorder()
	{
		FormBorderStyle = ((FormBorderStyle == FormBorderStyle.None) ? FormBorderStyle.Sizable : FormBorderStyle.None);
	}

	public void ToggleFormMaximised()
	{
		WindowState = ((WindowState == FormWindowState.Normal) ? FormWindowState.Maximized : FormWindowState.Normal);
	}

	public void ToggleFullScreen()
	{
		if (FormBorderStyle == FormBorderStyle.Sizable)
		{
			FormBorderStyle = FormBorderStyle.None;
			WindowState = FormWindowState.Maximized;
			StatusStrip.Visible = false;
		}
		else
		{
			WindowState = FormWindowState.Normal;
			FormBorderStyle = FormBorderStyle.Sizable;
			StatusStrip.Visible = StatusVisibleSetting.GetBool();
		}
	}

	public void ToggleMainMenu()
	{
		Vanta.Core.Menus.MainMenu mainMenu = Core?.SceneMan?.MainMenu;
		if (mainMenu != null)
		{
			mainMenu.ToggleMenu();
		}
		else
		{
			Input.SetMouseCursorVisible(visible: true);
		}
		Input.KeyboardStop();
	}

	public void UpdateWindowSettings()
	{
		if (embedded) return;
		bool flag = WindowState == FormWindowState.Minimized;
		bool flag2 = WindowState == FormWindowState.Maximized;
		if (!flag && !flag2)
		{
			if (UseLocationSetting)
			{
				Point location = Location;
				LocationSetting.Set(new Vector2(location.X, location.Y));
			}
			if (UseSizeSetting)
			{
				Size clientSize = ClientSize;
				ClientSizeSetting.Set(new Vector2(clientSize.Width, clientSize.Height));
			}
		}
		if (UseMaximisedSetting)
		{
			MaximisedSetting.Set(flag2);
		}
		if (UseFormBorderSetting)
		{
			FormBorderSetting.Set(FormBorderStyle.ToString());
		}
		ToolbarVisibleSetting.Set(MainContainer.TopToolStripPanelVisible);
		if (InfoDockWindow != null)
		{
			InfoVisibleSetting.Set(InfoDockWindow.DockVisible);
		}
		if (ProjectDockWindow != null)
		{
			ProjectVisibleSetting.Set(ProjectDockWindow.DockVisible);
		}
	}

	public void LoadWindowSettings()
	{
		if (embedded)
		{
			SetToolbarsVisible(false);
			StatusStrip.Visible = false;
			return;
		}
		SuspendLayout();
		if (UseLocationSetting)
		{
			Vector2 vector = Vector2.Max(Vector2.Zero, LocationSetting.GetVector2());
			if (vector != Vector2.Zero)
			{
				Location = new Point((int)vector.X, (int)vector.Y);
			}
		}
		if (UseSizeSetting)
		{
			Vector2 vector2 = ClientSizeSetting.GetVector2();
			ClientSize = new Size((int)vector2.X, (int)vector2.Y);
		}
		if (UseFormBorderSetting && Enum.TryParse<FormBorderStyle>(FormBorderSetting.GetString(), out var result))
		{
			FormBorderStyle = result;
		}
		if (UseMaximisedSetting)
		{
			WindowState = (MaximisedSetting.GetBool() ? FormWindowState.Maximized : FormWindowState.Normal);
		}
		SetToolbarsVisible(ToolbarVisibleSetting.GetBool());
		if (FormBorderStyle != FormBorderStyle.None && WindowState != FormWindowState.Maximized)
		{
			StatusStrip.Visible = StatusVisibleSetting.GetBool();
		}
		else
		{
			StatusStrip.Visible = false;
		}
		InfoDockWindow?.SetVisible(InfoVisibleSetting.GetBool());
		ProjectDockWindow?.SetVisible(ProjectVisibleSetting.GetBool());
		ResumeLayout();
	}

	public bool ConfirmQuit()
	{
		if (ProjectPanel != null && ProjectPanel.IsConfirmQuitRequired && MessageBoxEx.Show(this, "Are you sure you want to quit Vanta?\nAll unsaved changes will be lost.", "Confirm quit", MessageBoxButtons.YesNo) != DialogResult.Yes)
		{
			return false;
		}
		return true;
	}

	public void Quit()
	{
		if (InvokeRequired)
		{
			BeginInvoke(Quit);
		}
		else
		{
			Close();
		}
	}

	/// <summary>The status bar is hidden in a maximised window (and by F1): the message shows at the end of the toolbar for a while.</summary>
	private void ShowToolbarMessage(string message)
	{
		if (ToolbarMessage?.Owner is not { } strip)
			return;
		string text = StatusStrip.Visible || string.IsNullOrWhiteSpace(message) ? "" : Lang.T(message);
		int room = (strip.Parent?.ClientSize.Width ?? strip.Width) - 40;
		foreach (ToolStripItem item in strip.Items)
			if (item != ToolbarMessage && item.Available)
				room -= item.Width + item.Margin.Horizontal;
		ToolbarMessage.ToolTipText = text;
		string shown = text;
		while (shown.Length > 0 && TextRenderer.MeasureText(shown, ToolbarMessage.Font).Width > room)
			shown = shown.Length > 12 ? shown[..^2].TrimEnd('…', ' ') + "…" : "";
		ToolbarMessage.Text = shown;
		ToolbarMessage.Visible = shown.Length > 0;
		ToolbarMessageTimer.Stop();
		if (shown.Length > 0)
			ToolbarMessageTimer.Start();
	}

	public void UpdateStatus(string message)
	{
		try
		{
			if (InvokeRequired)
			{
				BeginInvoke(() =>
				{
					UpdateStatus(message);
				});
			}
			else
			{
				StatusLabel.Text = message;
				ShowToolbarMessage(message);
			}
		}
		catch
		{
		}
	}

	public void ShowErrorMessage(string message, Exception ex)
	{
		string text = message;
		if (ex != null)
		{
			text = message + "\n" + ex.Message;
		}
		MessageBoxEx.Show(this, text, "Vanta - Error!");
	}

	public void ShowGamesConfig(Action onChanged)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				ShowGamesConfig(onChanged);
			});
			return;
		}
		GamesForm gamesForm = new GamesForm();
		gamesForm.ShowDialog(this);
		if (gamesForm.GamesChanged && onChanged != null)
		{
			onChanged();
		}
	}

	public void SetCursorHidden(bool hidden)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				SetCursorHidden(hidden);
			});
		}
		else
		{
			if (HideCursor == hidden)
			{
				return;
			}
			HideCursor = hidden;
			if (hidden)
			{
				Point point = ScenePanel.PointToClient(System.Windows.Forms.Cursor.Position);
				int num = 10;
				if (point.X < num || point.Y < num || point.X > ScenePanel.Width - num || point.Y > ScenePanel.Height - num)
				{
					Point p = new Point(ScenePanel.Width / 2, ScenePanel.Height / 2);
					System.Windows.Forms.Cursor.Position = ScenePanel.PointToScreen(p);
					Input.MouseReset(p.X, p.Y);
				}
				HideCursorPos = System.Windows.Forms.Cursor.Position;
				System.Windows.Forms.Cursor.Hide();
			}
			else
			{
				System.Windows.Forms.Cursor.Position = HideCursorPos;
				System.Windows.Forms.Cursor.Show();
			}
			Point point2 = ScenePanel.PointToClient(HideCursorPos);
			Input.SetMouseCursorVisibleCallback(!hidden, point2.X, point2.Y);
		}
	}

	public void SetCursorType(InputMouseCursor type)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				SetCursorType(type);
			});
			return;
		}
		Cursor cursor = Cursors.Default;
		switch (type)
		{
		case InputMouseCursor.Default:
			cursor = Cursors.Default;
			break;
		case InputMouseCursor.Hand:
			cursor = Cursors.Hand;
			break;
		case InputMouseCursor.IBeam:
			cursor = Cursors.IBeam;
			break;
		case InputMouseCursor.Cross:
			cursor = Cursors.Cross;
			break;
		case InputMouseCursor.SizeAll:
			cursor = Cursors.SizeAll;
			break;
		case InputMouseCursor.SizeNS:
			cursor = Cursors.SizeNS;
			break;
		case InputMouseCursor.SizeWE:
			cursor = Cursors.SizeWE;
			break;
		case InputMouseCursor.SizeNESW:
			cursor = Cursors.SizeNESW;
			break;
		case InputMouseCursor.SizeNWSE:
			cursor = Cursors.SizeNWSE;
			break;
		}
		ScenePanel.Cursor = cursor;
	}

	public void SetWindowState(bool maximised, bool formborder)
	{
		MaximisedSetting.Set(maximised);
		FormBorderSetting.Set(formborder ? "Sizable" : "None");
		if (InvokeRequired)
		{
			BeginInvoke(LoadWindowSettings);
		}
		else
		{
			LoadWindowSettings();
		}
	}

	private void SceneForm_Load(object sender, EventArgs e)
	{
		if (!DesignMode)
		{
			ScenePanel.MouseWheel += ScenePanel_MouseWheel;
			LoadWindowSettings();
			if (!Core.Start(UseMainMenu))
			{
				Close();
			}
			else if (DXFormLoaded != null)
			{
				DXFormLoaded(this, EventArgs.Empty);
			}
		}
	}

	private void SceneForm_FormClosing(object sender, FormClosingEventArgs e)
	{
		if (DesignMode)
		{
			return;
		}
		if (!e.Cancel && !ConfirmQuit())
		{
			e.Cancel = true;
		}
		if (!e.Cancel)
		{
			UpdateWindowSettings();
			if (DXFormClosing != null)
			{
				DXFormClosing(this, EventArgs.Empty);
			}
			SetCursorHidden(hidden: false);
		}
	}

	private void SceneForm_ResizeBegin(object sender, EventArgs e)
	{
		if (DXFormResizeBegin != null)
		{
			DXFormResizeBegin(this, EventArgs.Empty);
		}
	}

	private void SceneForm_ResizeEnd(object sender, EventArgs e)
	{
		if (DXFormResizeEnd != null)
		{
			DXFormResizeEnd(this, EventArgs.Empty);
		}
		UpdateWindowSettings();
	}

	private void SceneForm_Deactivate(object sender, EventArgs e)
	{
		if (!DesignMode)
		{
			Input.KeyboardStop();
		}
	}

	private void SceneForm_KeyPress(object sender, KeyPressEventArgs e)
	{
		if (!DesignMode && !ActiveControlIsTypable())
		{
			Input.KeyPress(e.KeyChar);
		}
	}

	private void SceneForm_KeyDown(object sender, KeyEventArgs e)
	{
		if (!DesignMode && !ActiveControlIsTypable())
		{
			Input.KeyDown((InputKeys)e.KeyCode, (InputKeys)e.Modifiers);
		}
	}

	private void SceneForm_KeyUp(object sender, KeyEventArgs e)
	{
		if (!DesignMode && !ActiveControlIsTypable())
		{
			Input.KeyUp((InputKeys)e.KeyCode, (InputKeys)e.Modifiers);
			e.SuppressKeyPress = true;
		}
	}

	protected override bool ProcessDialogKey(Keys keyData)
	{
		return false;
	}

	private void ScenePanel_ClientSizeChanged(object sender, EventArgs e)
	{
		HideCursorResized = true;
		if (DXFormResized != null && WindowState != FormWindowState.Minimized)
		{
			DXFormResized(this, EventArgs.Empty);
		}
	}

	private void ScenePanel_MouseDown(object sender, MouseEventArgs e)
	{
		if (!DesignMode)
		{
			Input.MouseDown(e.X, e.Y, (InputMouseButtons)e.Button, (InputKeys)Control.ModifierKeys);
			ScenePanel.Focus();
		}
	}

	private void ScenePanel_MouseUp(object sender, MouseEventArgs e)
	{
		if (!DesignMode)
		{
			Input.MouseUp(e.X, e.Y, (InputMouseButtons)e.Button, (InputKeys)Control.ModifierKeys);
		}
	}

	private void ScenePanel_MouseWheel(object sender, MouseEventArgs e)
	{
		if (!DesignMode)
		{
			Input.MouseWheel(e.Delta);
		}
	}

	private void ScenePanel_MouseMove(object sender, MouseEventArgs e)
	{
		if (DesignMode)
		{
			return;
		}
		if (HideCursorResized)
		{
			Input.MouseReset(e.X, e.Y);
			HideCursorResized = false;
		}
		if (HideCursor && ScenePanel.PointToScreen(new Point(e.X, e.Y)) == HideCursorPos)
		{
			return;
		}
		Input.MouseMove(e.X, e.Y, (InputMouseButtons)e.Button, (InputKeys)Control.ModifierKeys);
		if (HideCursor)
		{
			System.Windows.Forms.Cursor.Position = HideCursorPos;
		}
		else if (Input.MouseWrapWhenDragging && (Input.MouseLButtonDown || Input.MouseRButtonDown))
		{
			Size clientSize = ScenePanel.ClientSize;
			Point point = new Point(e.X, e.Y);
			Point point2 = point;
			if (e.X < 0)
			{
				point.X += clientSize.Width;
			}
			if (e.X > clientSize.Width)
			{
				point.X -= clientSize.Width;
			}
			if (e.Y < 0)
			{
				point.Y += clientSize.Height;
			}
			if (e.Y > clientSize.Height)
			{
				point.Y -= clientSize.Height;
			}
			if (point != point2)
			{
				Input.MouseReset(point.X, point.Y);
				System.Windows.Forms.Cursor.Position = ScenePanel.PointToScreen(point);
			}
		}
	}

	private void StatsUpdateTimer_Tick(object sender, EventArgs e)
	{
		if (!DesignMode)
		{
			Vector3 vector = Core.SceneMan.Camera?.Position ?? Vector3.Zero;
			string value = vector.X.ToString("0.0");
			string value2 = vector.Y.ToString("0.0");
			string value3 = vector.Z.ToString("0.0");
			Renderer renderer = Core.Renderer;
			RenderableCache renderableCache = renderer.RenderableCache;
			int counterValue = renderer.FpsStat.CounterValue;
			int counterValue2 = renderer.RenderedMeshesStat.CounterValue;
			int counterValue3 = renderableCache.PieceCountStat.CounterValue;
			int counterValue4 = renderableCache.TextureCountStat.CounterValue;
			string bytesReadable = TextUtil.GetBytesReadable(renderer.GraphicsMemoryUseStat.TotalBytes);
			StatsLabel.Text = $"{value}, {value2}, {value3}   Drawn: {counterValue2}, Loaded: {counterValue3} pc, {counterValue4} tx, Vram: {bytesReadable}, Fps: {counterValue}";
		}
	}

	private void StatsLabel_DoubleClick(object sender, EventArgs e)
	{
		StatsForm statsForm = new StatsForm();
		statsForm.StartPosition = FormStartPosition.Manual;
		statsForm.Location = new Point(Location.X + Width - 15, Location.Y);
		statsForm.Height = Height;
		statsForm.Show(this);
	}

	private void InfoPanelDockWindow_DockVisibleChanged(object sender, EventArgs e)
	{
		MainToolbar.SetSelectionInfoButtonSelected(InfoDockWindow.DockVisible);
		InfoVisibleSetting.Set(InfoDockWindow.DockVisible);
	}

	private void ProjectDockWindow_DockVisibleChanged(object sender, EventArgs e)
	{
		MainToolbar.SetProjectExplorerButtonSelected(ProjectDockWindow.DockVisible);
		ProjectVisibleSetting.Set(ProjectDockWindow.DockVisible);
	}

	private void ExportWindow_FormClosed(object sender, FormClosedEventArgs e)
	{
		ExportWindow = null;
		MainToolbar.SetExportWindowButtonSelected(selected: false);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		try{base.Dispose(disposing);}
		finally
		{
			if(disposing){previewCommandScope?.Dispose();previewCommandScope=null;}
		}
	}

	private void InitializeComponent()
	{
		this.components = new System.ComponentModel.Container();
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.SceneForm));
		this.ScenePanel = new System.Windows.Forms.Panel();
		this.ConsolePanel = new Vanta.Forms.Panels.ConsolePanel();
		this.StatusStrip = new System.Windows.Forms.StatusStrip();
		this.StatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.MousedLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.StatsLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.StatsUpdateTimer = new System.Windows.Forms.Timer(this.components);
		this.MainContainer = new System.Windows.Forms.ToolStripContainer();
		this.ScenePanel.SuspendLayout();
		this.StatusStrip.SuspendLayout();
		this.MainContainer.ContentPanel.SuspendLayout();
		this.MainContainer.SuspendLayout();
		base.SuspendLayout();
		this.ScenePanel.BackColor = System.Drawing.SystemColors.AppWorkspace;
		this.ScenePanel.Controls.Add(this.ConsolePanel);
		this.ScenePanel.Dock = System.Windows.Forms.DockStyle.Fill;
		this.ScenePanel.Location = new System.Drawing.Point(0, 0);
		this.ScenePanel.Name = "ScenePanel";
		this.ScenePanel.Size = new System.Drawing.Size(1008, 682);
		this.ScenePanel.TabIndex = 0;
		this.ScenePanel.ClientSizeChanged += new System.EventHandler(this.ScenePanel_ClientSizeChanged);
		this.ScenePanel.MouseDown += new System.Windows.Forms.MouseEventHandler(this.ScenePanel_MouseDown);
		this.ScenePanel.MouseMove += new System.Windows.Forms.MouseEventHandler(this.ScenePanel_MouseMove);
		this.ScenePanel.MouseUp += new System.Windows.Forms.MouseEventHandler(this.ScenePanel_MouseUp);
		this.ConsolePanel.BackColor = System.Drawing.SystemColors.ControlDark;
		this.ConsolePanel.Dock = System.Windows.Forms.DockStyle.Top;
		this.ConsolePanel.Location = new System.Drawing.Point(0, 0);
		this.ConsolePanel.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.ConsolePanel.Name = "ConsolePanel";
		this.ConsolePanel.Size = new System.Drawing.Size(1008, 208);
		this.ConsolePanel.TabIndex = 100;
		this.ConsolePanel.Visible = false;
		this.StatusStrip.Items.AddRange(this.StatusLabel, this.MousedLabel, this.StatsLabel);
		this.StatusStrip.Location = new System.Drawing.Point(0, 707);
		this.StatusStrip.Name = "StatusStrip";
		this.StatusStrip.Size = new System.Drawing.Size(1008, 22);
		this.StatusStrip.TabIndex = 1;
		this.StatusStrip.Text = "StatusStrip";
		this.StatusLabel.AutoSize = false;
		this.StatusLabel.BackColor = System.Drawing.SystemColors.Control;
		this.StatusLabel.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(909, 17);
		this.StatusLabel.Spring = true;
		this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.MousedLabel.BackColor = System.Drawing.SystemColors.Control;
		this.MousedLabel.Name = "MousedLabel";
		this.MousedLabel.Size = new System.Drawing.Size(16, 17);
		this.MousedLabel.Text = "   ";
		this.StatsLabel.BackColor = System.Drawing.SystemColors.Control;
		this.StatsLabel.DoubleClickEnabled = true;
		this.StatsLabel.Name = "StatsLabel";
		this.StatsLabel.Size = new System.Drawing.Size(37, 17);
		this.StatsLabel.Text = "Fps: 0";
		this.StatsLabel.DoubleClick += new System.EventHandler(this.StatsLabel_DoubleClick);
		this.StatsUpdateTimer.Enabled = true;
		this.StatsUpdateTimer.Interval = 500;
		this.StatsUpdateTimer.Tick += new System.EventHandler(this.StatsUpdateTimer_Tick);
		this.MainContainer.ContentPanel.Controls.Add(this.ScenePanel);
		this.MainContainer.ContentPanel.Size = new System.Drawing.Size(1008, 682);
		this.MainContainer.Dock = System.Windows.Forms.DockStyle.Fill;
		this.MainContainer.Location = new System.Drawing.Point(0, 0);
		this.MainContainer.Margin = new System.Windows.Forms.Padding(0);
		this.MainContainer.Name = "MainContainer";
		this.MainContainer.Size = new System.Drawing.Size(1008, 707);
		this.MainContainer.TabIndex = 4;
		this.MainContainer.Text = "MainToolStripContainer";
		base.AutoScaleDimensions = new System.Drawing.SizeF(96f, 96f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
		this.BackColor = System.Drawing.SystemColors.AppWorkspace;
		base.ClientSize = new System.Drawing.Size(1008, 729);
		base.Controls.Add(this.MainContainer);
		base.Controls.Add(this.StatusStrip);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.KeyPreview = true;
		this.MinimumSize = new System.Drawing.Size(800, 600);
		base.Name = "SceneForm";
		this.Text = "SceneForm";
		base.Deactivate += new System.EventHandler(this.SceneForm_Deactivate);
		base.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.SceneForm_FormClosing);
		base.Load += new System.EventHandler(this.SceneForm_Load);
		base.ResizeBegin += new System.EventHandler(this.SceneForm_ResizeBegin);
		base.ResizeEnd += new System.EventHandler(this.SceneForm_ResizeEnd);
		base.KeyDown += new System.Windows.Forms.KeyEventHandler(this.SceneForm_KeyDown);
		base.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.SceneForm_KeyPress);
		base.KeyUp += new System.Windows.Forms.KeyEventHandler(this.SceneForm_KeyUp);
		this.ScenePanel.ResumeLayout(false);
		this.StatusStrip.ResumeLayout(false);
		this.StatusStrip.PerformLayout();
		this.MainContainer.ContentPanel.ResumeLayout(false);
		this.MainContainer.ResumeLayout(false);
		this.MainContainer.PerformLayout();
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
