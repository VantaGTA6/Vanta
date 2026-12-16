using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vanta.Forms.Docking;

public class DockWindow : Form
{
	private const int WM_NCLBUTTONDBLCLK = 163;

	private const int WM_LBUTTONUP = 514;

	private const int WM_SYSCOMMAND = 274;

	private const int SC_MOVE = 61456;

	private DockState _dockState;

	private bool _startFloating;

	private bool _isFloating;

	private DockExtender _dockExtender;

	public DockState DockState => _dockState;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool DockOnHostOnly { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool DockOnInside { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool DockVisible { get; set; }

	public event EventHandler Docking;

	public event EventHandler DockVisibleChanged;

	[DllImport("User32.dll")]
	private static extern int SendMessage(int hWnd, int Msg, int wParam, int lParam);

	public DockWindow(DockExtender DockExtender)
	{
		_dockExtender = DockExtender;
		SuspendLayout();
		ClientSize = new Size(250, 650);
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimizeBox = false;
		MaximizeBox = false;
		ControlBox = true;
		Name = "DockWindow";
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.Manual;
		ResumeLayout(performLayout: false);
		DockOnInside = true;
		DockOnHostOnly = true;
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 163)
		{
			DockThis();
		}
		base.WndProc(ref m);
	}

	protected override void OnResizeEnd(EventArgs e)
	{
		if (_dockExtender.Overlay.Visible && _dockExtender.Overlay.DockHostControl != null)
		{
			_dockState.OrgDockingParent = _dockExtender.Overlay.DockHostControl;
			_dockState.OrgBounds = _dockState.Container.RectangleToClient(_dockExtender.Overlay.Bounds);
			_dockState.OrgDockStyle = _dockExtender.Overlay.Dock;
			_dockExtender.Overlay.Hide();
			DockThis();
		}
		_dockExtender.Overlay.DockHostControl = null;
		_dockExtender.Overlay.Hide();
		base.OnResizeEnd(e);
	}

	protected override void OnMove(EventArgs e)
	{
		if (IsDisposed)
		{
			return;
		}
		Point position = System.Windows.Forms.Cursor.Position;
		Point point = PointToClient(position);
		if (point.Y >= -21 && point.Y <= 0 && point.X >= -1 && point.X <= Width)
		{
			Control control = _dockExtender.FindDockHost(this, position);
			if (control == null)
			{
				_dockExtender.Overlay.Hide();
			}
			else
			{
				SetOverlay(control, position);
			}
			base.OnMove(e);
		}
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		e.Cancel = true;
		Hide();
		base.OnFormClosing(e);
	}

	public new void Show()
	{
		if (!Visible && _isFloating)
		{
			base.Show((IWin32Window?)_dockState.OrgDockHost);
		}
		_dockState.Container.Show();
		SetDockVisible(visible: true);
	}

	public new void Hide()
	{
		if (Visible)
		{
			base.Hide();
		}
		_dockState.Container.Hide();
		SetDockVisible(visible: false);
	}

	public new void Show(IWin32Window win)
	{
		Show();
	}

	public void Toggle()
	{
		if (_isFloating)
		{
			if (Visible)
			{
				Hide();
			}
			else
			{
				Show();
			}
			return;
		}
		if (_dockState.Splitter != null)
		{
			_dockState.Splitter.Visible = !_dockState.Container.Visible;
		}
		_dockState.Container.Visible = !_dockState.Container.Visible;
		SetDockVisible(_dockState.Container.Visible);
	}

	public void SetVisible(bool visible)
	{
		if (_isFloating)
		{
			if (visible)
			{
				Show();
			}
			else
			{
				Hide();
			}
			return;
		}
		if (_dockState.Splitter != null)
		{
			_dockState.Splitter.Visible = visible;
		}
		_dockState.Container.Visible = visible;
		SetDockVisible(visible);
	}

	private void SetDockVisible(bool visible)
	{
		DockVisible = visible;
		if (DockVisibleChanged != null)
		{
			DockVisibleChanged(this, new EventArgs());
		}
	}

	private Rectangle GetDockingArea(Control c)
	{
		Rectangle r = c.Bounds;
		if (c.Parent != null)
		{
			r = c.Parent.RectangleToScreen(r);
		}
		Rectangle clientRectangle = c.ClientRectangle;
		int num = (r.Width - clientRectangle.Width) / 2;
		r.X += num;
		r.Y += r.Height - clientRectangle.Height - num;
		if (!DockOnInside)
		{
			clientRectangle.X += r.X;
			clientRectangle.Y += r.Y;
			return clientRectangle;
		}
		foreach (Control control in c.Controls)
		{
			if (control.Visible)
			{
				switch (control.Dock)
				{
				case DockStyle.Left:
					clientRectangle.X += control.Width;
					clientRectangle.Width -= control.Width;
					break;
				case DockStyle.Right:
					clientRectangle.Width -= control.Width;
					break;
				case DockStyle.Top:
					clientRectangle.Y += control.Height;
					clientRectangle.Height -= control.Height;
					break;
				case DockStyle.Bottom:
					clientRectangle.Height -= control.Height;
					break;
				}
			}
		}
		clientRectangle.X += r.X;
		clientRectangle.Y += r.Y;
		return clientRectangle;
	}

	private void SetOverlay(Control c, Point pc)
	{
		Rectangle dockingArea = GetDockingArea(c);
		Rectangle rectangle = dockingArea;
		float num = (float)(pc.X - dockingArea.Left) / (float)dockingArea.Width;
		float num2 = (float)(pc.Y - dockingArea.Top) / (float)dockingArea.Height;
		_dockExtender.Overlay.Dock = DockStyle.None;
		if (num > 0f && num < num2 && (double)num < 0.25 && (double)num2 < 0.75 && (double)num2 > 0.25)
		{
			dockingArea.Width /= 2;
			if (dockingArea.Width > Width)
			{
				dockingArea.Width = Width;
			}
			_dockExtender.Overlay.Dock = DockStyle.Left;
		}
		if (num < 1f && num > num2 && (double)num > 0.75 && (double)num2 < 0.75 && (double)num2 > 0.25)
		{
			dockingArea.Width /= 2;
			if (dockingArea.Width > Width)
			{
				dockingArea.Width = Width;
			}
			dockingArea.X = rectangle.X + rectangle.Width - dockingArea.Width;
			_dockExtender.Overlay.Dock = DockStyle.Right;
		}
		if (num2 > 0f && num2 < num && (double)num2 < 0.25 && (double)num < 0.75 && (double)num > 0.25)
		{
			dockingArea.Height /= 2;
			if (dockingArea.Height > Height)
			{
				dockingArea.Height = Height;
			}
			_dockExtender.Overlay.Dock = DockStyle.Top;
		}
		if (num2 < 1f && num2 > num && (double)num2 > 0.75 && (double)num < 0.75 && (double)num > 0.25)
		{
			dockingArea.Height /= 2;
			if (dockingArea.Height > Height)
			{
				dockingArea.Height = Height;
			}
			dockingArea.Y = rectangle.Y + rectangle.Height - dockingArea.Height;
			_dockExtender.Overlay.Dock = DockStyle.Bottom;
		}
		if (_dockExtender.Overlay.Dock != DockStyle.None)
		{
			_dockExtender.Overlay.Bounds = dockingArea;
		}
		else
		{
			_dockExtender.Overlay.Hide();
		}
		if (!_dockExtender.Overlay.Visible && _dockExtender.Overlay.Dock != DockStyle.None)
		{
			_dockExtender.Overlay.DockHostControl = c;
			_dockExtender.Overlay.Show(_dockState.OrgDockHost);
			BringToFront();
		}
	}

	internal void Attach(DockState dockState)
	{
		_dockState = dockState;
		Text = _dockState.Handle.Text;
		_dockState.Handle.MouseMove += Handle_MouseMove;
		_dockState.Handle.MouseHover += Handle_MouseHover;
		_dockState.Handle.MouseLeave += Handle_MouseLeave;
	}

	private void MakeFloatable(DockState dockState, int offsetx, int offsety)
	{
		Point position = System.Windows.Forms.Cursor.Position;
		_dockState = dockState;
		Text = _dockState.Handle.Text;
		Size size = _dockState.Container.Size;
		if (_dockState.Container.Equals(_dockState.Handle))
		{
			size.Width += 18;
			size.Height += 38;
		}
		if (size.Width > 600)
		{
			size.Width = 600;
		}
		if (size.Height > 600)
		{
			size.Height = 600;
		}
		_dockState.OrgDockingParent = _dockState.Container.Parent;
		_dockState.OrgBounds = _dockState.Container.Bounds;
		_dockState.OrgDockStyle = _dockState.Container.Dock;
		_dockState.TitleBar.Hide();
		_dockState.Container.Parent = this;
		if (_dockState.Container is ToolStrip && size.Width < size.Height)
		{
			_dockState.Container.Dock = DockStyle.Left;
		}
		else
		{
			_dockState.Container.Dock = DockStyle.Fill;
		}
		if (_dockState.Splitter != null)
		{
			_dockState.Splitter.Visible = false;
			_dockState.Splitter.Parent = this;
		}
		SendMessage(((IntPtr)_dockState.Handle.Handle).ToInt32(), 514, 0, 0);
		position.X -= offsetx;
		position.Y -= offsety;
		Bounds = new Rectangle(position, size);
		_isFloating = true;
		Show();
		SendMessage(((IntPtr)Handle).ToInt32(), 274, 61458, 0);
	}

	private void DockThis()
	{
		_dockState.OrgDockHost.TopLevelControl.BringToFront();
		Hide();
		_dockState.Container.Visible = false;
		_dockState.Container.Parent = _dockState.OrgDockingParent;
		_dockState.Container.Dock = _dockState.OrgDockStyle;
		_dockState.Container.Bounds = _dockState.OrgBounds;
		_dockState.TitleBar.Visible = true;
		_dockState.Container.Visible = true;
		if (DockOnInside)
		{
			_dockState.Container.BringToFront();
		}
		if (_dockState.Splitter != null && _dockState.OrgDockStyle != DockStyle.Fill && _dockState.OrgDockStyle != DockStyle.None)
		{
			_dockState.Splitter.Parent = _dockState.OrgDockingParent;
			_dockState.Splitter.Dock = _dockState.OrgDockStyle;
			_dockState.Splitter.Visible = true;
			if (DockOnInside)
			{
				_dockState.Splitter.BringToFront();
			}
			else
			{
				_dockState.Splitter.SendToBack();
			}
		}
		if (!DockOnInside)
		{
			_dockState.Container.SendToBack();
		}
		_isFloating = false;
		if (Docking != null)
		{
			Docking(this, new EventArgs());
		}
		SetDockVisible(visible: true);
	}

	private void DetachHandle()
	{
		_dockState.Handle.MouseMove -= Handle_MouseMove;
		_dockState.Handle.MouseHover -= Handle_MouseHover;
		_dockState.Handle.MouseLeave -= Handle_MouseLeave;
		_dockState.Container = null;
		_dockState.Handle = null;
	}

	private void Handle_MouseHover(object sender, EventArgs e)
	{
		_startFloating = true;
	}

	private void Handle_MouseLeave(object sender, EventArgs e)
	{
		_startFloating = false;
	}

	private void Handle_MouseMove(object sender, MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left && _startFloating)
		{
			MakeFloatable(_dockState, e.X, e.Y);
		}
	}
}
