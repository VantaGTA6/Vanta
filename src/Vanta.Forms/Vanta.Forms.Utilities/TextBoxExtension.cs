using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vanta.Forms.Utilities;

public static class TextBoxExtension
{
	private const int EM_SETTABSTOPS = 203;

	[DllImport("User32.dll", CharSet = CharSet.Auto)]
	private static extern nint SendMessage(nint h, int msg, int wParam, int[] lParam);

	public static Point GetCaretPosition(this TextBox textBox)
	{
		Point result = new Point(0, 0);
		if (textBox.Focused)
		{
			result.X = textBox.SelectionStart - textBox.GetFirstCharIndexOfCurrentLine() + 1;
			result.Y = textBox.GetLineFromCharIndex(textBox.SelectionStart) + 1;
		}
		return result;
	}

	public static void SetTabStopWidth(this TextBox textbox, int width)
	{
		SendMessage(textbox.Handle, 203, 1, new int[1] { width * 4 });
	}
}
