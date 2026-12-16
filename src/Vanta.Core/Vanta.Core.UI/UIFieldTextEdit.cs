using System;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UIFieldTextEdit : UIField
{
	public UITextEdit TextEdit;

	public Action<string> TextChanged;

	public Action<string> TextChangedDelayed;

	private bool MultilineAutoExpand;

	private UIButton CopyButton;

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

	public UIFieldTextEdit(string name, string defaultVal, bool multiline = false)
		: base(name)
	{
		TextEdit = AddTextEdit(defaultVal, multiline);
		TextEdit.SetTextChangedDelay(0.5f);
		TextEdit.OnTextChanged += TextEdit_OnTextChanged;
		TextEdit.OnTextChangedDelayed += TextEdit_OnTextChangedDelayed;
	}

	public void SetRightButtonsSpace(int buttonsWidth)
	{
		TextEdit.SetDesignSize(ControlWidth - buttonsWidth, TextEdit.DesignSize.Y);
	}

	public void SetMultilineHeight(int pixelHeight)
	{
		TextEdit.SetDesignSize(ControlWidth, pixelHeight);
		SetOuterHeight(pixelHeight);
	}

	public void SetMultilineAutoExpand()
	{
		MultilineAutoExpand = true;
		TextEdit.SetTextWrap(wrap: false);
		TextEdit.CanScroll = false;
		TextEdit.ScrollBox.CanScroll = false;
		DoMultilineAutoExpand();
	}

	public void SetValue(string val, bool raiseEvent = true)
	{
		TextEdit.SetText(val, setsel: true, canundo: false, raiseEvent);
		if (!raiseEvent)
		{
			DoMultilineAutoExpand();
		}
	}

	private void TextEdit_OnTextChanged(UIControl control)
	{
		if (TextChanged != null)
		{
			TextChanged(TextEdit.Text);
		}
		DoMultilineAutoExpand();
	}

	private void TextEdit_OnTextChangedDelayed(UIControl control)
	{
		if (TextChangedDelayed != null)
		{
			TextChangedDelayed(TextEdit.Text);
		}
	}

	private void DoMultilineAutoExpand()
	{
		if (MultilineAutoExpand)
		{
			SetMultilineHeight((int)TextEdit.TextControl.Size.Y);
		}
	}

	public void AddCopyButton()
	{
		SetRightButtonsSpace(25);
		CopyButton = AddIconButton(UIIcons.CopyButton.Default, OuterWidth - 25, 4f, "Copy");
		CopyButton.OnClick += CopyButton_OnClick;
	}

	private void CopyButton_OnClick(UIControl control, int button)
	{
		Clipboard.SetText(Text);
	}
}
