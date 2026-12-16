namespace Vanta.Core.UI;

public class UIFieldArrayText : UIField
{
	public UITextEdit TextEdit;

	public string Text
	{
		get
		{
			return TextEdit.Text;
		}
		set
		{
			TextEdit.SetText(value);
		}
	}

	public UIFieldArrayText(string val)
	{
		HideNameText();
		TextEdit = AddTextEdit(val);
		TextEdit.Anchor = UIAnchor.Left | UIAnchor.Right;
		TextEdit.OnTextChanged += TextEdit_OnTextChanged;
	}

	private void TextEdit_OnTextChanged(UIControl control)
	{
		(Parent as UIFieldArray)?.ItemEdited(this);
	}
}
