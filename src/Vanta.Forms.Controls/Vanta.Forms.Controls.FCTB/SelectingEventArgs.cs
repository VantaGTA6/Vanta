using System;

namespace Vanta.Forms.Controls.FCTB;

public class SelectingEventArgs : EventArgs
{
	public AutocompleteItem Item { get; internal set; }

	public bool Cancel { get; set; }

	public int SelectedIndex { get; set; }

	public bool Handled { get; set; }
}
