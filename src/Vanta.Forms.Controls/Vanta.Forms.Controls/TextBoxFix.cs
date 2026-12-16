using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Vanta.Forms.Controls;

public class TextBoxFix : TextBox
{
	private bool ignoreChange = true;

	private List<string> storageUndo;

	private List<string> storageRedo;

	protected override void OnPaint(PaintEventArgs pe)
	{
		base.OnPaint(pe);
	}

	protected override void OnCreateControl()
	{
		base.OnCreateControl();
		storageRedo = new List<string>();
		storageUndo = new List<string> { Text };
		ignoreChange = false;
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		Keys keys = (Keys)(((IntPtr)msg.WParam).ToInt32() & Convert.ToInt32(Keys.KeyCode));
		if (msg.Msg == 256 && Control.ModifierKeys == Keys.Control && Focused)
		{
			switch (keys)
			{
			case Keys.A:
				SelectAll();
				return true;
			case Keys.Z:
				Undo();
				return true;
			case Keys.Y:
				Redo();
				return true;
			}
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}

	protected override void OnTextChanged(EventArgs e)
	{
		base.OnTextChanged(e);
		if (!ignoreChange)
		{
			ClearUndo();
			if (storageUndo.Count > 2048)
			{
				storageUndo.RemoveAt(0);
			}
			if (storageRedo.Count > 2048)
			{
				storageRedo.RemoveAt(0);
			}
			storageUndo.Add(Text);
		}
	}

	public void Redo()
	{
		if (storageRedo.Count > 0)
		{
			ignoreChange = true;
			Text = storageRedo[storageRedo.Count - 1];
			storageUndo.Add(Text);
			storageRedo.RemoveAt(storageRedo.Count - 1);
			ignoreChange = false;
		}
	}

	public new void Undo()
	{
		if (storageUndo.Count > 1)
		{
			ignoreChange = true;
			Text = storageUndo[storageUndo.Count - 2];
			storageRedo.Add(storageUndo[storageUndo.Count - 1]);
			storageUndo.RemoveAt(storageUndo.Count - 1);
			ignoreChange = false;
		}
	}
}
