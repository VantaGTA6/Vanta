using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Controls;

public class ToolStripSpringTextBox : ToolStripTextBox
{
	public override Size GetPreferredSize(Size constrainingSize)
	{
		if (IsOnOverflow || Owner.Orientation == Orientation.Vertical)
		{
			return DefaultSize;
		}
		int num = Owner.DisplayRectangle.Width;
		if (Owner.OverflowButton.Visible)
		{
			num = num - Owner.OverflowButton.Width - Owner.OverflowButton.Margin.Horizontal;
		}
		int num2 = 0;
		foreach (ToolStripItem item in Owner.Items)
		{
			if (!item.IsOnOverflow)
			{
				if (item is ToolStripSpringTextBox)
				{
					num2++;
					num -= item.Margin.Horizontal;
				}
				else
				{
					num = ((!(item is ToolStripSplitButton)) ? (num - item.Width - item.Margin.Horizontal) : (num - 32 - item.Margin.Horizontal));
				}
			}
		}
		if (num2 > 1)
		{
			num /= num2;
		}
		if (num < DefaultSize.Width)
		{
			num = DefaultSize.Width;
		}
		Size preferredSize = base.GetPreferredSize(constrainingSize);
		preferredSize.Width = num;
		return preferredSize;
	}
}
