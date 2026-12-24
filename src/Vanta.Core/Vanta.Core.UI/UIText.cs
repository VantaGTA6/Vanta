using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIText : UIControl
{
	/// <summary>Gives the fixed texts in the language of the interface; set by the window that has the scene.</summary>
	public static Func<string, string> Translate;

	/// <summary>Goes up when the language changes, so that the texts already drawn are laid out again.</summary>
	public static int LanguageVersion;

	public string Text;

	/// <summary>True for what the user typed, which is shown as it is in every language.</summary>
	public bool Literal;

	private int ShownVersion = LanguageVersion;

	/// <summary>The text as drawn, in the language of the interface.</summary>
	public string ShownText => Literal || string.IsNullOrEmpty(Text) ? Text : Translate?.Invoke(Text) ?? Text;

	public bool TextAutoEllipsis;

	public bool TextAutoEllipsisActive;

	public bool TextAutoSize;

	public bool TextUpdate;

	public bool TextWrap;

	public bool TextOverflow;

	public bool TextShadow;

	public float TextShadowBlur = 0.4f;

	public float TextShadowWidth = 0.1f;

	public UITextAlign TextAlign;

	public Vector2 TextOffset = Vector2.Zero;

	public Vector2 TextShadowOffset = Vector2.One;

	public Vector2 TextThresholds = new Vector2(0.4f, 0.6f);

	public Vector2 TextAutoSizePadding = Vector2.Zero;

	public Vector2 TextRightPadding = Vector2.Zero;

	public ColourF TextShadowColour = new ColourF(0f, 0f, 0f, 1f);

	public UIFont Font = UIFont.SmallFont;

	public string ToolTipText;

	private Vector2 TextMaxSize => Size.XY() - TextOffset - TextRightPadding;

	public UIText()
	{
		ForeColour = ColourF.White;
	}

	public UIText(string text, bool autosize = false)
	{
		ForeColour = ColourF.White;
		Text = text;
		TextAutoSize = autosize;
		AutoSizeForText();
	}

	public virtual void SetText(string text)
	{
		if (!(Text == text))
		{
			Text = text;
			TextUpdate = true;
			AutoSizeForText();
		}
	}

	public virtual void SetFont(UIFont font)
	{
		if (Font != font)
		{
			Font = font;
			TextUpdate = true;
			AutoSizeForText();
		}
	}

	public void AutoSizeForText()
	{
		if (TextAutoSize && Font != null)
		{
			Vector2 maxsize = DesignSize.XY() - TextOffset;
			bool canoverflow = TextOverflow || maxsize.Y <= 0f;
			Vector2 value = Font.MeasureText(ShownText, TextAlign, maxsize, TextWrap, canoverflow, TextAutoEllipsis) + TextOffset + TextAutoSizePadding;
			SetDesignSize(new Vector3(value, 0f));
		}
	}

	public override void AnchorChildren()
	{
		TextUpdate = true;
		base.AnchorChildren();
	}

	/// <summary>True once after the language changed.</summary>
	public bool LanguageChanged()
	{
		if (ShownVersion == LanguageVersion)
			return false;
		ShownVersion = LanguageVersion;
		AutoSizeForText();
		return true;
	}

	public int LayoutChars(UIChar[] output)
	{
		string text = ShownText;
		UIFont.TextLayoutResult textLayoutResult = Font.LayoutChars(text, output, TextAlign, TextMaxSize, TextWrap, TextOverflow, TextAutoEllipsis);
		if (TextAutoEllipsis)
		{
			TextAutoEllipsisActive = textLayoutResult.AutoEllipsisActive;
			ToolTipText = (TextAutoEllipsisActive ? text : null);
		}
		return textLayoutResult.CharCount;
	}
}
