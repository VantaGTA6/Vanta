using System;
using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Panels;

public class InfoPanel : UserControl
{
	private IContainer components;

	private PropertyGrid InfoPropertyGrid;

	public InfoPanel()
	{
		InitializeComponent();
		Theme.Apply(this);
	}

	public void SetSelection(EditorSelectionItem[] items)
	{
		if (items == null || items.Length == 0)
		{
			InfoPropertyGrid.SelectedObject = null;
			return;
		}
		if (items.Length == 1)
		{
			InfoPropertyGrid.SelectedObject = items[0].GetDisplayObject();
			return;
		}
		object[] array = new object[items.Length];
		for (int i = 0; i < items.Length; i++)
		{
			array[i] = items[i].GetDisplayObject();
		}
		InfoPropertyGrid.SelectedObjects = array;
	}

	public void SetSelection(object obj)
	{
		if (obj is Array array)
		{
			if (array.Length == 1)
			{
				IEnumerator enumerator = array.GetEnumerator();
				try
				{
					if (enumerator.MoveNext())
					{
						object current = enumerator.Current;
						InfoPropertyGrid.SelectedObject = current;
					}
					return;
				}
				finally
				{
					IDisposable disposable = enumerator as IDisposable;
					if (disposable != null)
					{
						disposable.Dispose();
					}
				}
			}
			InfoPropertyGrid.SelectedObject = array;
		}
		else
		{
			InfoPropertyGrid.SelectedObject = obj;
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
		this.InfoPropertyGrid = new System.Windows.Forms.PropertyGrid();
		base.SuspendLayout();
		this.InfoPropertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
		this.InfoPropertyGrid.HelpVisible = false;
		this.InfoPropertyGrid.Location = new System.Drawing.Point(0, 0);
		this.InfoPropertyGrid.Name = "InfoPropertyGrid";
		this.InfoPropertyGrid.Size = new System.Drawing.Size(250, 650);
		this.InfoPropertyGrid.TabIndex = 0;
		this.InfoPropertyGrid.TabStop = false;
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.Controls.Add(this.InfoPropertyGrid);
		base.Name = "InfoPanel";
		base.Size = new System.Drawing.Size(250, 650);
		base.ResumeLayout(false);
	}
}
