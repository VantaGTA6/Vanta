using System;

namespace Vanta.Forms.Controls.FCTB;

public class TextChangingEventArgs : EventArgs
{
	public string InsertingText { get; set; }

	public bool Cancel { get; set; }
}
