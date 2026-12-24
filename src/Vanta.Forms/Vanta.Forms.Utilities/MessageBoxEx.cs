using System;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Utilities;

public static class MessageBoxEx
{
	private static DialogResult ShowCore(Form owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options)
	{
		if (owner == null)
		{
			return MessageBox.Show(Lang.T(text), Lang.T(caption), buttons, icon, defaultButton, options);
		}
		Form form = new Form
		{
			Text = caption,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false
		};
		Label label = new Label();
		Font font = label.Font;
		Button[] array = new Button[3];
		switch (buttons)
		{
		case MessageBoxButtons.OK:
			array[0] = new Button
			{
				Text = "OK",
				DialogResult = DialogResult.OK
			};
			break;
		case MessageBoxButtons.OKCancel:
			array[0] = new Button
			{
				Text = "OK",
				DialogResult = DialogResult.OK
			};
			array[1] = new Button
			{
				Text = "Cancel",
				DialogResult = DialogResult.Cancel
			};
			break;
		case MessageBoxButtons.AbortRetryIgnore:
			array[0] = new Button
			{
				Text = "Abort",
				DialogResult = DialogResult.Abort
			};
			array[1] = new Button
			{
				Text = "Retry",
				DialogResult = DialogResult.Retry
			};
			array[2] = new Button
			{
				Text = "Ignore",
				DialogResult = DialogResult.Ignore
			};
			form.ControlBox = false;
			break;
		case MessageBoxButtons.YesNoCancel:
			array[0] = new Button
			{
				Text = "Yes",
				DialogResult = DialogResult.Yes
			};
			array[1] = new Button
			{
				Text = "No",
				DialogResult = DialogResult.No
			};
			array[2] = new Button
			{
				Text = "Cancel",
				DialogResult = DialogResult.Cancel
			};
			break;
		case MessageBoxButtons.YesNo:
			array[0] = new Button
			{
				Text = "Yes",
				DialogResult = DialogResult.Yes
			};
			array[1] = new Button
			{
				Text = "No",
				DialogResult = DialogResult.No
			};
			form.ControlBox = false;
			break;
		case MessageBoxButtons.RetryCancel:
			array[0] = new Button
			{
				Text = "Retry",
				DialogResult = DialogResult.Retry
			};
			array[1] = new Button
			{
				Text = "Cancel",
				DialogResult = DialogResult.Cancel
			};
			break;
		case MessageBoxButtons.CancelTryContinue:
			array[0] = new Button
			{
				Text = "Cancel",
				DialogResult = DialogResult.Cancel
			};
			array[1] = new Button
			{
				Text = "Try Again",
				DialogResult = DialogResult.TryAgain
			};
			array[2] = new Button
			{
				Text = "Continue",
				DialogResult = DialogResult.Continue
			};
			break;
		}
		int num = 25;
		int num2 = 15;
		int num3 = 10;
		int num4 = 15;
		int num5 = 45;
		int num6 = 75;
		int num7 = 10;
		int val = 120;
		int num8 = 25;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] != null)
			{
				num8 += num6 + num7;
			}
		}
		val = Math.Max(val, num8);
		int num9 = Math.Min(Math.Max(150, owner.Width * 5 / 8), label.LogicalToDeviceUnits(400));
		Size proposedSize = TextRenderer.MeasureText(text, font);
		if (proposedSize.Width > num9)
		{
			proposedSize.Width = num9;
			proposedSize = TextRenderer.MeasureText(text, font, proposedSize, TextFormatFlags.WordBreak);
		}
		int val2 = Math.Max(250, owner.Height * 7 / 8);
		int num10 = num2 + num + num5;
		int val3 = proposedSize.Height + num10;
		int num11 = Math.Max(val, proposedSize.Width + num3 + num4);
		int num12 = Math.Min(val2, val3);
		int width = proposedSize.Width;
		int height = num12 - num10;
		form.ClientSize = new Size(num11, num12);
		label.Location = new Point(num3, num);
		label.Size = new Size(width, height);
		label.AutoEllipsis = true;
		label.Text = text;
		form.Controls.Add(label);
		Control control = new Control();
		control.Size = new Size(num11, num5);
		control.Location = new Point(0, num12 - num5);
		form.Controls.Add(control);
		int num13 = num11 - num4 - num6;
		int y = num7;
		for (int num14 = array.Length - 1; num14 >= 0; num14--)
		{
			Button button = array[num14];
			if (button != null)
			{
				button.Width = num6;
				button.Location = new Point(num13, y);
				control.Controls.Add(button);
				num13 -= num6 + num7;
			}
		}
		Button activeControl = array[0];
		switch (defaultButton)
		{
		case MessageBoxDefaultButton.Button1:
			activeControl = array[0];
			break;
		case MessageBoxDefaultButton.Button2:
			activeControl = array[1];
			break;
		case MessageBoxDefaultButton.Button3:
			activeControl = array[3];
			break;
		}
		form.ActiveControl = activeControl;
		Theme.Apply(form);
		Theme theme = Theme.GetTheme();
		control.BackColor = theme.WindowBack;
		return form.ShowDialog(owner);
	}

	public static DialogResult Show(Form owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options)
	{
		return ShowCore(owner, text, caption, buttons, icon, defaultButton, options);
	}

	public static DialogResult Show(Form owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
	{
		return ShowCore(owner, text, caption, buttons, icon, defaultButton, (MessageBoxOptions)0);
	}

	public static DialogResult Show(Form owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
	{
		return ShowCore(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1, (MessageBoxOptions)0);
	}

	public static DialogResult Show(Form owner, string text, string caption, MessageBoxButtons buttons)
	{
		return ShowCore(owner, text, caption, buttons, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, (MessageBoxOptions)0);
	}

	public static DialogResult Show(Form owner, string text, string caption)
	{
		return ShowCore(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, (MessageBoxOptions)0);
	}

	public static DialogResult Show(Form owner, string text)
	{
		return ShowCore(owner, text, string.Empty, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, (MessageBoxOptions)0);
	}
}
