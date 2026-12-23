using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

/// <summary>
/// The parts of a window that Windows draws by itself: title bar, scroll bars, list headers, combo boxes and tabs.
/// Every call fails quietly on Windows versions that do not have it, which leaves the light drawing in place.
/// </summary>
internal static class NativeTheme
{
	private const int DwmUseImmersiveDarkMode = 20;

	private const int DwmUseImmersiveDarkModeBefore20H1 = 19;

	private const int WmNcActivate = 0x86;

	private const int LvmGetHeader = 0x101F;

	private const uint FrameChanged = 0x0020 | 0x0001 | 0x0002 | 0x0004 | 0x0010;

	private static readonly ConditionalWeakTable<Control, Hook> Hooks = new();

	private static int appMode = -1;

	/// <summary>Native menus and the open/save dialogs follow this (0 default, 2 force dark, 3 force light).</summary>
	public static void SetAppMode(Theme theme)
	{
		int mode = theme.IsNative ? 0 : theme.IsDark ? 2 : 3;
		if (mode == appMode) return;
		appMode = mode;
		if (Environment.OSVersion.Version.Build < 18362) return;
		try
		{
			SetPreferredAppMode(mode);
			FlushMenuThemes();
		}
		catch (EntryPointNotFoundException) { }
	}

	/// <summary>Themes the control now and again each time Windows recreates its handle.</summary>
	public static void Attach(Control control, Theme theme)
	{
		if (!Hooks.TryGetValue(control, out Hook hook))
		{
			if (!Hook.Needed(control)) return;
			hook = new Hook(control);
			Hooks.Add(control, hook);
		}
		hook.Set(theme);
	}

	private sealed class Hook
	{
		private readonly Control control;

		private Theme theme;

		private Painter painter;

		public Hook(Control control)
		{
			this.control = control;
			control.HandleCreated += (_, _) => Update();
			if (control is GroupBox box) box.Paint += PaintGroup;
			if (control is Button button) button.Paint += PaintDisabled;
			if (control is CheckBox or RadioButton) control.Paint += PaintDisabledChoice;
			if (control is UpDownBase && control.Controls.Count > 0) control.Controls[0].Paint += PaintSpinner;
		}

		public static bool Needed(Control c) =>
			c is Form or ListView or TreeView or ListBox or TextBoxBase or ComboBox or TabControl or ScrollBar or ScrollableControl or GroupBox or ButtonBase;

		public void Set(Theme value)
		{
			theme = value;
			if (control.IsHandleCreated) Update();
		}

		/// <summary>Windows draws the frame of a group in a fixed light colour.</summary>
		private void PaintGroup(object sender, PaintEventArgs e)
		{
			if (theme == null || theme.IsNative) return;
			var box = (GroupBox)sender;
			var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
			Size text = string.IsNullOrEmpty(box.Text) ? Size.Empty : TextRenderer.MeasureText(e.Graphics, box.Text, box.Font, box.Size, flags);
			int top = box.Font.Height / 2;
			e.Graphics.Clear(box.BackColor);
			using var border = new Pen(theme.Border);
			e.Graphics.DrawRectangle(border, 0, top, box.Width - 1, box.Height - top - 1);
			if (text.Width == 0) return;
			var area = new Rectangle(8, 0, Math.Min(text.Width, box.Width - 16), text.Height);
			using var back = new SolidBrush(box.BackColor);
			e.Graphics.FillRectangle(back, area);
			TextRenderer.DrawText(e.Graphics, box.Text, box.Font, area, theme.Muted, flags);
		}

		/// <summary>The disabled text of a flat button is derived from its background, too faint on dark.</summary>
		private void PaintDisabled(object sender, PaintEventArgs e)
		{
			var button = (Button)sender;
			if (button.Enabled || button.Image != null || theme is not { IsDark: true }) return;
			var area = Rectangle.Inflate(button.ClientRectangle, -2, -2);
			using var back = new SolidBrush(theme.Back);
			e.Graphics.FillRectangle(back, area);
			TextRenderer.DrawText(e.Graphics, button.Text, button.Font, area, Color.FromArgb(128, 131, 141),
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
		}

		private void PaintDisabledChoice(object sender, PaintEventArgs e)
		{
			var button = (ButtonBase)sender;
			bool plain = button is CheckBox { Appearance: Appearance.Normal } or RadioButton { Appearance: Appearance.Normal };
			if (button.Enabled || !plain || theme is not { IsDark: true }) return;
			int left = button.Padding.Left + 16 * button.DeviceDpi / 96;
			var area = new Rectangle(left, 0, button.Width - left, button.Height);
			using var back = new SolidBrush(button.BackColor);
			e.Graphics.FillRectangle(back, area);
			TextRenderer.DrawText(e.Graphics, button.Text, button.Font, area, Color.FromArgb(128, 131, 141), TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
		}

		private void PaintSpinner(object sender, PaintEventArgs e)
		{
			if (theme is not { IsDark: true }) return;
			var spinner = (Control)sender;
			e.Graphics.Clear(theme.ButtonBack);
			using var arrow = new SolidBrush(spinner.Enabled ? theme.Fore : theme.Muted);
			float x = spinner.Width / 2f, up = spinner.Height * 0.25f, down = spinner.Height * 0.75f;
			e.Graphics.FillPolygon(arrow, new[] { new PointF(x - 3.5f, up + 2), new PointF(x + 3.5f, up + 2), new PointF(x, up - 2) });
			e.Graphics.FillPolygon(arrow, new[] { new PointF(x - 3.5f, down - 2), new PointF(x + 3.5f, down - 2), new PointF(x, down + 2) });
		}

		private void Update()
		{
			nint handle = control.Handle;
			switch (control)
			{
			case Form form:
				SetTitleBar(form);
				Style(handle, "Explorer");
				break;
			case ComboBox:
				Style(handle, "CFD");
				if (GetComboInfo(handle, out ComboInfo info)) Style(info.List, "Explorer");
				break;
			case TextBoxBase text when !text.Multiline:
				Style(handle, "CFD");
				break;
			case TextBoxBase or TreeView or ListBox:
				Style(handle, "Explorer");
				Paint(painter ??= new Painter(), handle);
				break;
			case ListView list:
				Style(handle, "Explorer");
				nint headerHandle = SendMessage(handle, LvmGetHeader, 0, 0);
				if (headerHandle != 0) Style(headerHandle, "ItemsView");
				Paint(painter ??= new HeaderPainter(list), handle);
				break;
			case TabControl tab:
				Paint(painter ??= new TabPainter(tab), handle);
				break;
			default:
				Style(handle, "Explorer");
				break;
			}
		}

		private void Paint(Painter value, nint handle)
		{
			value.Theme = theme;
			value.Follow(handle);
		}

		private void Style(nint handle, string name)
		{
			if (Environment.OSVersion.Version.Build < 17763) return;
			if (theme.IsNative) SetWindowTheme(handle, null, null);
			else if (theme.IsDark) SetWindowTheme(handle, "DarkMode_" + name, null);
			else SetWindowTheme(handle, name == "CFD" ? null : name, null);
		}

		private void SetTitleBar(Form form)
		{
			if (!form.TopLevel) return;
			int dark = theme.IsDark ? 1 : 0;
			if (DwmSetWindowAttribute(form.Handle, DwmUseImmersiveDarkMode, ref dark, 4) != 0)
				DwmSetWindowAttribute(form.Handle, DwmUseImmersiveDarkModeBefore20H1, ref dark, 4);
			if (!form.Visible) return;
			// Windows 10 only redraws an open title bar when its active state changes.
			int active = Form.ActiveForm == form ? 1 : 0;
			SendMessage(form.Handle, WmNcActivate, 1 - active, 0);
			SendMessage(form.Handle, WmNcActivate, active, 0);
			SetWindowPos(form.Handle, 0, 0, 0, 0, 0, FrameChanged);
		}
	}

	/// <summary>Draws the frame of a control in the theme's colour and follows the control across handle recreation.</summary>
	private class Painter : NativeWindow
	{
		private const int WmNcPaint = 0x85;

		private const int WsBorder = 0x00800000;

		private const int WsExClientEdge = 0x200;

		public Theme Theme;

		protected override void WndProc(ref Message m)
		{
			base.WndProc(ref m);
			if (m.Msg != WmNcPaint || Theme is not { IsNative: false }) return;
			int width = (GetWindowLong(m.HWnd, -20) & WsExClientEdge) != 0 ? 2 : (GetWindowLong(m.HWnd, -16) & WsBorder) != 0 ? 1 : 0;
			if (width == 0 || !GetWindowRect(m.HWnd, out NativeRect r)) return;
			nint hdc = GetWindowDC(m.HWnd);
			if (hdc == 0) return;
			try
			{
				using var g = Graphics.FromHdc(hdc);
				using var border = new Pen(Theme.Border);
				using var inner = new Pen(Theme.WindowBack);
				int w = r.Right - r.Left, h = r.Bottom - r.Top;
				g.DrawRectangle(border, 0, 0, w - 1, h - 1);
				if (width == 2) g.DrawRectangle(inner, 1, 1, w - 3, h - 3);
			}
			finally { ReleaseDC(m.HWnd, hdc); }
		}

		public void Follow(nint handle)
		{
			if (Handle == handle) return;
			if (Handle != 0) ReleaseHandle();
			AssignHandle(handle);
		}
	}

	/// <summary>List colours that the dark list theme leaves light or black: header text and rows selected without the focus.</summary>
	private sealed class HeaderPainter(ListView list) : Painter
	{
		private const int WmNotify = 0x4E;

		private const int NmCustomDraw = -12;

		private const int WmReflect = 0x2000;

		private const int LvmGetItemState = 0x102C;

		// Fields of NMLVCUSTOMDRAW after the ones in CustomDraw, in a 64-bit process.
		private const int ItemOffset = 56;

		private const int StateOffset = 64;

		private const int TextOffset = 80;

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == WmNotify && Theme is { IsNative: false } && !list.OwnerDraw)
			{
				var draw = Marshal.PtrToStructure<CustomDraw>(m.LParam);
				if (draw.Code == NmCustomDraw && draw.From == SendMessage(m.HWnd, LvmGetHeader, 0, 0))
				{
					if (draw.Stage == 1)
					{
						m.Result = 0x20;
						return;
					}
					if (draw.Stage == 0x10001)
					{
						SetTextColor(draw.Hdc, ColorTranslator.ToWin32(Theme.Fore));
						m.Result = 0;
						return;
					}
				}
			}
			base.WndProc(ref m);
			if (m.Msg == WmReflect + WmNotify && Theme is { IsDark: true } && !list.OwnerDraw && !list.Focused) DrawSelection(ref m);
		}

		/// <summary>Without the focus Windows fills selected rows with a light grey, whatever the theme.</summary>
		private void DrawSelection(ref Message m)
		{
			var draw = Marshal.PtrToStructure<CustomDraw>(m.LParam);
			if (draw.Code != NmCustomDraw || draw.Stage is not (0x10001 or 0x30001)) return;
			if (SendMessage(m.HWnd, LvmGetItemState, Marshal.ReadIntPtr(m.LParam, ItemOffset), 2) == 0) return;
			Marshal.WriteInt32(m.LParam, StateOffset, Marshal.ReadInt32(m.LParam, StateOffset) & ~1);
			Marshal.WriteInt32(m.LParam, TextOffset, ColorTranslator.ToWin32(Theme.SelectionFore));
			Marshal.WriteInt32(m.LParam, TextOffset + 4, ColorTranslator.ToWin32(Theme.SelectionBack));
			m.Result |= 2;
		}
	}

	/// <summary>Flat tabs: Windows has no dark tab control.</summary>
	private sealed class TabPainter(TabControl tabs) : Painter
	{
		private const int WmPaint = 0x0F;

		private const int WmEraseBackground = 0x14;

		protected override void WndProc(ref Message m)
		{
			if (Theme is { IsNative: false })
			{
				if (m.Msg == WmEraseBackground)
				{
					m.Result = 1;
					return;
				}
				if (m.Msg == WmPaint)
				{
					nint hdc = BeginPaint(m.HWnd, out PaintInfo info);
					try
					{
						if (tabs.Width > 0 && tabs.Height > 0) Paint(hdc);
					}
					finally
					{
						EndPaint(m.HWnd, ref info);
					}
					return;
				}
			}
			base.WndProc(ref m);
		}

		private void Paint(nint hdc)
		{
			using var buffer = BufferedGraphicsManager.Current.Allocate(hdc, tabs.ClientRectangle);
			Graphics g = buffer.Graphics;
			g.Clear(Theme.Back);
			using var border = new Pen(Theme.Border);
			using var accent = new SolidBrush(Theme.Accent);
			Rectangle page = tabs.DisplayRectangle;
			page.Inflate(1, 1);
			g.DrawRectangle(border, page.X - 1, page.Y - 1, page.Width + 1, page.Height + 1);
			for (int i = 0; i < tabs.TabCount; i++)
			{
				Rectangle r = tabs.GetTabRect(i);
				bool selected = i == tabs.SelectedIndex;
				if (selected)
				{
					using var fill = new SolidBrush(Theme.ButtonBack);
					g.FillRectangle(fill, r);
					g.FillRectangle(accent, r.X, r.Bottom - 2, r.Width, 2);
				}
				TextRenderer.DrawText(g, tabs.TabPages[i].Text, tabs.Font, r, selected ? Theme.Fore : Theme.Muted,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			}
			buffer.Render(hdc);
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct CustomDraw
	{
		public nint From;
		public nint Id;
		public int Code;
		private readonly int padding;
		public int Stage;
		public nint Hdc;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct NativeRect
	{
		public int Left, Top, Right, Bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct PaintInfo
	{
		public nint Hdc;
		public int Erase;
		public NativeRect Rect;
		public int Restore;
		public int Update;
		public long Reserved0, Reserved1, Reserved2, Reserved3;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct ComboInfo
	{
		public int Size;
		public NativeRect Item;
		public NativeRect Button;
		public int ButtonState;
		public nint Combo;
		public nint Edit;
		public nint List;
	}

	private static bool GetComboInfo(nint handle, out ComboInfo info)
	{
		info = new ComboInfo { Size = Marshal.SizeOf<ComboInfo>() };
		return GetComboBoxInfo(handle, ref info);
	}

	[DllImport("user32.dll")]
	private static extern bool GetComboBoxInfo(nint handle, ref ComboInfo info);

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint handle, int index);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint handle, out NativeRect rect);

	[DllImport("user32.dll")]
	private static extern nint GetWindowDC(nint handle);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint handle, nint hdc);

	[DllImport("user32.dll")]
	private static extern nint BeginPaint(nint handle, out PaintInfo info);

	[DllImport("user32.dll")]
	private static extern bool EndPaint(nint handle, ref PaintInfo info);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SendMessage(nint handle, int message, nint w, nint l);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);

	[DllImport("gdi32.dll")]
	private static extern int SetTextColor(nint hdc, int color);

	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	private static extern int SetWindowTheme(nint handle, string app, string ids);

	[DllImport("uxtheme.dll", EntryPoint = "#135")]
	private static extern int SetPreferredAppMode(int mode);

	[DllImport("uxtheme.dll", EntryPoint = "#136")]
	private static extern void FlushMenuThemes();

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint handle, int attribute, ref int value, int size);
}
