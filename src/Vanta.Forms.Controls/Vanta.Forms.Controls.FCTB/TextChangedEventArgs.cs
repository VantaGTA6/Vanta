using System;

namespace Vanta.Forms.Controls.FCTB;

public class TextChangedEventArgs : EventArgs
{
	public Range ChangedRange { get; set; }

	public TextChangedEventArgs(Range changedRange)
	{
		ChangedRange = changedRange;
	}
}
