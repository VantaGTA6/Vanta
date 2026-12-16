using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITextLog : UIScrollbox
{
	public Colour DefaultFromColour = Colour.White;

	public Colour DefaultMessageColour = Colour.White;

	public bool AutoHideMode = true;

	public float AutoHideTime = 8f;

	public float AutoHideFadeTime = 2f;

	public void Log(string from, string message)
	{
		Log(from, message, DefaultFromColour, DefaultMessageColour);
	}

	public void Log(string from, string message, Colour fromColour)
	{
		Log(from, message, fromColour, DefaultMessageColour);
	}

	public void Log(string from, string message, Colour fromColour, Colour messageColour)
	{
	}
}
