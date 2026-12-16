using System;

namespace Vanta.Forms.Controls.FCTB;

public class SelectedEventArgs : EventArgs
{
	public AutocompleteItem Item { get; internal set; }

	public FastColoredTextBox Tb { get; set; }
}
