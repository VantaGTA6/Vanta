using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Docking;

public class DockExtender
{
	internal DockOverlay Overlay = new DockOverlay();

	private Control DockHost { get; set; }

	private List<DockWindow> Windows { get; set; }

	public DockExtender(Control dockHost)
	{
		DockHost = dockHost;
		Windows = new List<DockWindow>();
	}

	public void Show(Control container)
	{
		FindDockWindow(container)?.Show();
	}

	public void Hide(Control container)
	{
		FindDockWindow(container)?.Hide();
	}

	public void Toggle(Control container)
	{
		FindDockWindow(container)?.Toggle();
	}

	public DockWindow Attach(DockPanel panel, Splitter splitter)
	{
		return Attach(panel, panel.GetTitleLabel(), panel.GetTitlePanel(), splitter);
	}

	public DockWindow Attach(ScrollableControl container)
	{
		return Attach(container, container, container, null);
	}

	public DockWindow Attach(ScrollableControl container, Control handle, Control titlebar)
	{
		return Attach(container, handle, titlebar, null);
	}

	public DockWindow Attach(ScrollableControl container, Control handle, Control titlebar, Splitter splitter)
	{
		if (container == null)
		{
			throw new ArgumentException("container cannot be null");
		}
		if (handle == null)
		{
			throw new ArgumentException("handle cannot be null");
		}
		DockState dockState = new DockState
		{
			Container = container,
			Handle = handle,
			TitleBar = titlebar,
			OrgDockHost = DockHost,
			Splitter = splitter
		};
		DockWindow dockWindow = new DockWindow(this);
		dockWindow.Attach(dockState);
		Windows.Add(dockWindow);
		return dockWindow;
	}

	private DockWindow FindDockWindow(Control container)
	{
		foreach (DockWindow window in Windows)
		{
			if (window.DockState.Container.Equals(container))
			{
				return window;
			}
		}
		return null;
	}

	internal Control FindDockHost(DockWindow window, Point pt)
	{
		Control result = null;
		if (FormIsHit(window.DockState.OrgDockHost, pt))
		{
			result = window.DockState.OrgDockHost;
		}
		if (window.DockOnHostOnly)
		{
			return result;
		}
		foreach (DockWindow window2 in Windows)
		{
			if (window2.DockState.Container.Visible && FormIsHit(window2.DockState.Container, pt))
			{
				result = window2.DockState.Container;
				break;
			}
		}
		return result;
	}

	internal bool FormIsHit(Control c, Point pt)
	{
		if (c == null)
		{
			return false;
		}
		Point location = c.PointToClient(pt);
		return c.ClientRectangle.IntersectsWith(new Rectangle(location, new Size(1, 1)));
	}
}
