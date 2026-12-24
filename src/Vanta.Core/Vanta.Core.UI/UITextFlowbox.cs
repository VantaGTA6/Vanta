using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITextFlowbox : UIFlowbox
{
	public UIFont Font = UIFont.SmallFont;

	public UITextAlign TextAlign;

	public ColourF TextColour = Colour.White;

	public bool TextShadow;

	public UITextFlowbox()
	{
		FlowSpacing = new Vector2(0f, 10f);
	}

	public UIText AddText(string text)
	{
		UIText uIText = new UIText
		{
			Font = Font,
			ForeColour = TextColour,
			TextShadow = TextShadow,
			TextAlign = TextAlign,
			Text = text,
			TextAutoSize = true,
			TextWrap = true,
			TextOverflow = true
		};
		AddFlow(uIText);
		return uIText;
	}

	protected override Vector2 GetFlowSize(UIControl child, Vector2 fillSize)
	{
		if (child is UIText uIText)
		{
			Vector2 maxsize = new Vector2(fillSize.X - uIText.TextOffset.X, 0f);
			return uIText.Font.MeasureText(uIText.ShownText, uIText.TextAlign, maxsize, uIText.TextWrap, canoverflow: true, autoellipsis: false) + uIText.TextOffset + uIText.TextAutoSizePadding;
		}
		return base.GetFlowSize(child, fillSize);
	}
}
