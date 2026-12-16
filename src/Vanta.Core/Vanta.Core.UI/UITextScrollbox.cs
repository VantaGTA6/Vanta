using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITextScrollbox : UIScrollbox
{
	public UITextFlowbox Flow = new UITextFlowbox();

	public float ScrollbarPadding = 5f;

	public float EmptyHeight = 20f;

	public UIFont Font
	{
		get
		{
			return Flow.Font;
		}
		set
		{
			Flow.Font = value;
		}
	}

	public UITextAlign TextAlign
	{
		get
		{
			return Flow.TextAlign;
		}
		set
		{
			Flow.TextAlign = value;
		}
	}

	public ColourF TextColour
	{
		get
		{
			return Flow.TextColour;
		}
		set
		{
			Flow.TextColour = value;
		}
	}

	public bool TextShadow
	{
		get
		{
			return Flow.TextShadow;
		}
		set
		{
			Flow.TextShadow = value;
		}
	}

	public UITextScrollbox(float width, float height)
	{
		SetScrollIncrements(60f);
		SetDesignSize(width, height);
		Anchor = UIAnchor.All;
		Flow.SetDesignSize(width - ScrollbarPadding, EmptyHeight);
		AddContent(Flow);
	}

	public override void AnchorChildren()
	{
		base.AnchorChildren();
		Flow.SetDesignSize(Size.X - ScrollbarPadding, EmptyHeight);
	}

	public UIText AddText(string text)
	{
		return Flow.AddText(text);
	}
}
