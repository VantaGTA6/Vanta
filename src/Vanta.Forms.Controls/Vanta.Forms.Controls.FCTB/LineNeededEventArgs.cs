using System;

namespace Vanta.Forms.Controls.FCTB;

public class LineNeededEventArgs : EventArgs
{
	public string SourceLineText { get; private set; }

	public int DisplayedLineIndex { get; private set; }

	public string DisplayedLineText { get; set; }

	public LineNeededEventArgs(string sourceLineText, int displayedLineIndex)
	{
		SourceLineText = sourceLineText;
		DisplayedLineIndex = displayedLineIndex;
		DisplayedLineText = sourceLineText;
	}
}
