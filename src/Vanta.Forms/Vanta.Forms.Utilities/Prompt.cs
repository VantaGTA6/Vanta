using System.Windows.Forms;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Utilities;

public static class Prompt
{
	public static string ShowDialog(IWin32Window owner, string text, string caption, string defaultvalue = "")
	{
		Form form = new Form
		{
			Text = caption,
			Width = 450,
			Height = 150,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			MaximizeBox = false,
			MinimizeBox = false
		};
		Label value = new Label
		{
			Left = 30,
			Top = 20,
			Width = 370,
			Height = 20,
			Text = text
		};
		TextBox textBox = new TextBox
		{
			Left = 30,
			Top = 40,
			Width = 370,
			Text = defaultvalue
		};
		Button value2 = new Button
		{
			Text = "Cancel",
			Left = 230,
			Width = 80,
			Top = 70,
			DialogResult = DialogResult.Cancel
		};
		Button button = new Button
		{
			Text = "Ok",
			Left = 320,
			Width = 80,
			Top = 70,
			DialogResult = DialogResult.OK
		};
		form.Controls.Add(textBox);
		form.Controls.Add(button);
		form.Controls.Add(value2);
		form.Controls.Add(value);
		form.AcceptButton = button;
		Theme.Apply(form);
		if (form.ShowDialog(owner) != DialogResult.OK)
		{
			return "";
		}
		return textBox.Text;
	}
}
