using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Controls.FCTB;

[Browsable(false)]
public class AutocompleteMenu : ToolStripDropDown, IDisposable
{
	private AutocompleteListView listView;

	public ToolStripControlHost host;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Range Fragment { get; internal set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string SearchPattern { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int MinFragmentLength { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool AllowTabKey
	{
		get
		{
			return listView.AllowTabKey;
		}
		set
		{
			listView.AllowTabKey = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int AppearInterval
	{
		get
		{
			return listView.AppearInterval;
		}
		set
		{
			listView.AppearInterval = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Size MaxTooltipSize
	{
		get
		{
			return listView.MaxToolTipSize;
		}
		set
		{
			listView.MaxToolTipSize = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool AlwaysShowTooltip
	{
		get
		{
			return listView.AlwaysShowTooltip;
		}
		set
		{
			listView.AlwaysShowTooltip = value;
		}
	}

	[DefaultValue(typeof(Color), "Orange")]
	public Color SelectedColor
	{
		get
		{
			return listView.SelectedColor;
		}
		set
		{
			listView.SelectedColor = value;
		}
	}

	[DefaultValue(typeof(Color), "Red")]
	public Color HoveredColor
	{
		get
		{
			return listView.HoveredColor;
		}
		set
		{
			listView.HoveredColor = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public new Font Font
	{
		get
		{
			return listView.Font;
		}
		set
		{
			listView.Font = value;
		}
	}

	public new AutocompleteListView Items => listView;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public new Size MinimumSize
	{
		get
		{
			return Items.MinimumSize;
		}
		set
		{
			Items.MinimumSize = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public new ImageList ImageList
	{
		get
		{
			return Items.ImageList;
		}
		set
		{
			Items.ImageList = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int ToolTipDuration
	{
		get
		{
			return Items.ToolTipDuration;
		}
		set
		{
			Items.ToolTipDuration = value;
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ToolTip ToolTip
	{
		get
		{
			return Items.toolTip;
		}
		set
		{
			Items.toolTip = value;
		}
	}

	public event EventHandler<SelectingEventArgs> Selecting;

	public event EventHandler<SelectedEventArgs> Selected;

	public new event EventHandler<CancelEventArgs> Opening;

	public AutocompleteMenu(FastColoredTextBox tb)
	{
		AutoClose = false;
		AutoSize = false;
		Margin = Padding.Empty;
		Padding = Padding.Empty;
		BackColor = Color.White;
		listView = new AutocompleteListView(tb);
		host = new ToolStripControlHost(listView);
		host.Margin = new Padding(2, 2, 2, 2);
		host.Padding = Padding.Empty;
		host.AutoSize = false;
		host.AutoToolTip = false;
		CalcSize();
		base.Items.Add(host);
		listView.Parent = this;
		SearchPattern = "[\\w\\.]";
		MinFragmentLength = 2;
	}

	internal new void OnOpening(CancelEventArgs args)
	{
		if (Opening != null)
		{
			Opening(this, args);
		}
	}

	public new void Close()
	{
		listView.toolTip.Hide(listView);
		base.Close();
	}

	internal void CalcSize()
	{
		host.Size = listView.Size;
		Size = new Size(listView.Size.Width + 4, listView.Size.Height + 4);
	}

	public virtual void OnSelecting()
	{
		listView.OnSelecting();
	}

	public void SelectNext(int shift)
	{
		listView.SelectNext(shift);
	}

	internal void OnSelecting(SelectingEventArgs args)
	{
		if (Selecting != null)
		{
			Selecting(this, args);
		}
	}

	public void OnSelected(SelectedEventArgs args)
	{
		if (Selected != null)
		{
			Selected(this, args);
		}
	}

	public void Show(bool forced)
	{
		Items.DoAutocomplete(forced);
	}

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (listView != null && !listView.IsDisposed)
		{
			listView.Dispose();
		}
	}
}
