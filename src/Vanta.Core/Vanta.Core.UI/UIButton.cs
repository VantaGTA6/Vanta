using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIButton : UIText
{
	public UIClickAnimColour ClickAnimColour;

	public UIClickAnimOffset ClickAnimOffset;

	public UIHoverAnimColour HoverAnimColour;

	public UIFocusAnimColour FocusAnimColour;

	public UIButton(string text, bool animate = true)
	{
		SetDesignSize(80f, 25f);
		DrawBacking = true;
		BackColour = new ColourF(0.5f, 0.5f, 0.5f, 0.75f);
		ForeColour = ColourF.White;
		TextAlign = UITextAlign.Center;
		TextAutoEllipsis = true;
		TextOffset = new Vector2(0f, 3f);
		Text = text;
		Font = UIFont.SmallFont;
		CanFocus = true;
		if (animate)
		{
			ClickAnimColour = new UIClickAnimColour(this);
			ClickAnimColour.OffColour = new ColourF(0.5f, 0.5f, 0.5f, 0.75f);
			ClickAnimColour.OnColour = new ColourF(0.5f, 0.5f, 0.5f, 1f);
			ClickAnimOffset = new UIClickAnimOffset(this);
			HoverAnimColour = new UIHoverAnimColour(this);
			HoverAnimColour.Additive = true;
			FocusAnimColour = new UIFocusAnimColour(this);
			FocusAnimColour.Additive = true;
			SetAnims(ClickAnimColour, ClickAnimOffset, HoverAnimColour, FocusAnimColour);
		}
	}

	public UIButton(Texture texture, UITextureMode textureMode)
		: this(null)
	{
		Texture = texture;
		TextureMode = textureMode;
		SetDesignSize((int)texture.Width, (int)texture.Height);
		ClickAnimColour.OffColour = new ColourF(1f, 1f, 1f, 0.5f);
		ClickAnimColour.OnColour = new ColourF(1f, 1f, 1f, 0.7f);
		HoverAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.3f);
		FocusAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.1f);
	}

	public void SetButtonColour(in ColourF colour)
	{
		if (ClickAnimColour != null)
		{
			ClickAnimColour.OffColour = colour;
			ClickAnimColour.OnColour = new ColourF(colour.ToVector3(), 1f);
		}
		else
		{
			BackColour = colour;
		}
	}
}
