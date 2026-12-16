using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIDialog : UIControl
{
	public UIDialogResult Result = UIDialogResult.Cancel;

	protected UIControl MainBacking;

	protected UIControl ContentBacking;

	protected UIText TitleText;

	protected UIText MessageText;

	protected UIButton OkButton;

	protected UIButton CancelButton;

	protected UIButton YesButton;

	protected UIButton NoButton;

	protected Action<UIDialog> Callback;

	protected Func<bool> Validate;

	protected float BorderWidth = 3f;

	protected float TitleHeight = 20f;

	protected float ButtonWidth = 100f;

	protected float ButtonHeight = 25f;

	protected float ButtonSpace = 10f;

	protected float MinWidth = 300f;

	protected float MinHeight = 150f;

	protected UIDialog(Action<UIDialog> callback)
	{
		Callback = callback;
		Anchor = UIAnchor.All;
		CanFocus = true;
		CanScroll = true;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.8f);
		SortOrder = 100000000;
		SetDesignSize(1920f, 1080f);
		SetDesignPosition(0f, 0f);
	}

	protected UIDialog(UICanvas canvas, string title, string message, UIDialogButtons buttons, Action<UIDialog> callback)
		: this(callback)
	{
		if (buttons == UIDialogButtons.YesNoCancel)
		{
			MinWidth = 350f;
		}
		float num = BorderWidth * 2f;
		Vector3 size = canvas.Control.Size;
		Vector2 maxsize = new Vector2(size.X * 0.5f, size.Y * 0.75f);
		Vector2 textSize = UIFont.SmallFont.MeasureText(message, UITextAlign.Left, maxsize, usewrapping: true, canoverflow: true, autoellipsis: true);
		Vector2 vector = textSize + new Vector2(num + ButtonSpace, num + TitleHeight + ButtonHeight + 20f);
		float width = Math.Max(MinWidth, vector.X);
		float height = Math.Max(MinHeight, vector.Y);
		float x = 5f + Math.Max(0f, (MinWidth - vector.X) * 0.5f);
		float y = 5f + Math.Max(0f, (MinHeight - vector.Y) * 0.5f);
		Vector2 textPos = new Vector2(x, y);
		InitTitleHeight(title);
		InitBacking(width, height);
		InitTitle(title);
		InitMessage(message, in textPos, in textSize);
		InitButtons(buttons);
	}

	protected UIDialog(string title, UIControl control, UIDialogButtons buttons, Action<UIDialog> callback, Func<bool> validate)
		: this(callback)
	{
		Validate = validate;
		InitTitleHeight(title);
		Vector2 vector = control.DesignSize.XY();
		float num = BorderWidth * 2f;
		float width = vector.X + num;
		float height = vector.Y + num + TitleHeight + ButtonHeight + ButtonSpace;
		InitBacking(width, height);
		InitTitle(title);
		InitButtons(buttons);
		ContentBacking.Add(control);
	}

	public override void AnchorChildren()
	{
		if (MainBacking != null)
		{
			Vector2 vector = Size.XY();
			Vector2 vector2 = MainBacking.DesignSize.XY();
			Vector3 position = new Vector3(vector * 0.5f - vector2 * 0.5f, MainBacking.Position.Z);
			MainBacking.SetPosition(position);
		}
	}

	protected void InitBacking(float width, float height)
	{
		float num = BorderWidth * 2f;
		float x = 960f - width * 0.5f;
		float y = 540f - height * 0.5f;
		MainBacking = new UIControl();
		MainBacking.DrawBacking = true;
		MainBacking.BackColour = new ColourF(UIWindow.WindowColourSetting.GetVector4());
		MainBacking.SetDesignSize(width, height);
		MainBacking.SetDesignPosition(x, y);
		Add(MainBacking);
		ContentBacking = new UIControl();
		ContentBacking.DrawBacking = true;
		ContentBacking.BackColour = new ColourF(0f, 0f, 0f, 0.75f);
		ContentBacking.SetDesignSize(width - num, height - num - TitleHeight);
		ContentBacking.SetDesignPosition(BorderWidth, BorderWidth + TitleHeight);
		MainBacking.Add(ContentBacking);
	}

	protected void InitTitleHeight(string title)
	{
		if (string.IsNullOrEmpty(title))
		{
			TitleHeight = 0f;
		}
	}

	protected void InitTitle(string title)
	{
		if (!string.IsNullOrEmpty(title))
		{
			float num = BorderWidth * 2f;
			float x = MainBacking.DesignSize.X;
			TitleText = new UIText(title);
			TitleText.SetDesignPosition(BorderWidth, 2f);
			TitleText.SetDesignSize(x - num, TitleHeight);
			TitleText.ForeColour = ColourF.Black;
			TitleText.ClipChildren = true;
			TitleText.TextAlign = UITextAlign.Left;
			TitleText.TextThresholds = new Vector2(0.3f, 0.7f);
			TitleText.Text = title;
			TitleText.Font = UIFont.SmallFont;
			TitleText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
			MainBacking.Add(TitleText);
		}
	}

	protected void InitMessage(string message, in Vector2 textPos, in Vector2 textSize)
	{
		if (!string.IsNullOrEmpty(message))
		{
			MessageText = new UIText(message);
			MessageText.TextWrap = true;
			MessageText.TextAutoEllipsis = true;
			MessageText.SetText(message);
			MessageText.SetDesignPosition(textPos.X, textPos.Y);
			MessageText.SetDesignSize(textSize.X, textSize.Y);
			ContentBacking.Add(MessageText);
		}
	}

	protected void InitButtons(UIDialogButtons buttons)
	{
		float x = MainBacking.DesignSize.X;
		float y = MainBacking.DesignSize.Y;
		float num = x - ButtonWidth - ButtonSpace - BorderWidth;
		float y2 = y - ButtonHeight - ButtonSpace - TitleHeight - BorderWidth;
		if (buttons == UIDialogButtons.OkCancel || buttons == UIDialogButtons.YesNoCancel)
		{
			CancelButton = new UIButton("Cancel");
			CancelButton.SetDesignSize(ButtonWidth, ButtonHeight);
			CancelButton.SetDesignPosition(num, y2);
			CancelButton.OnClick += CancelButton_OnClick;
			ContentBacking.Add(CancelButton);
			num -= ButtonWidth + ButtonSpace;
		}
		if (buttons == UIDialogButtons.Ok || buttons == UIDialogButtons.OkCancel)
		{
			OkButton = new UIButton("OK");
			OkButton.SetDesignSize(ButtonWidth, ButtonHeight);
			OkButton.SetDesignPosition(num, y2);
			OkButton.OnClick += OkButton_OnClick;
			ContentBacking.Add(OkButton);
			num -= ButtonWidth + ButtonSpace;
		}
		if (buttons == UIDialogButtons.YesNo || buttons == UIDialogButtons.YesNoCancel)
		{
			NoButton = new UIButton("No");
			NoButton.SetDesignSize(ButtonWidth, ButtonHeight);
			NoButton.SetDesignPosition(num, y2);
			NoButton.OnClick += NoButton_OnClick;
			ContentBacking.Add(NoButton);
			num -= ButtonWidth + ButtonSpace;
			YesButton = new UIButton("Yes");
			YesButton.SetDesignSize(ButtonWidth, ButtonHeight);
			YesButton.SetDesignPosition(num, y2);
			YesButton.OnClick += YesButton_OnClick;
			ContentBacking.Add(YesButton);
			num -= ButtonWidth + ButtonSpace;
		}
	}

	protected void CloseDialog(UIDialogResult result)
	{
		Result = result;
		Canvas?.RemoveLater(this);
		if (Callback != null)
		{
			Callback(this);
		}
	}

	private void CancelButton_OnClick(UIControl control, int button)
	{
		CloseDialog(UIDialogResult.Cancel);
	}

	private void OkButton_OnClick(UIControl control, int button)
	{
		if (Validate == null || Validate())
		{
			CloseDialog(UIDialogResult.Ok);
		}
	}

	private void NoButton_OnClick(UIControl control, int button)
	{
		CloseDialog(UIDialogResult.No);
	}

	private void YesButton_OnClick(UIControl control, int button)
	{
		if (Validate == null || Validate())
		{
			CloseDialog(UIDialogResult.Yes);
		}
	}

	protected void FocusDefaultButton()
	{
		(CancelButton ?? NoButton ?? OkButton)?.Focus();
	}

	public static void Show(UICanvas canvas, string title, string message, UIDialogButtons buttons, Action<UIDialog> callback)
	{
		UIDialog uIDialog = new UIDialog(canvas, title, message, buttons, callback);
		canvas.Control.Add(uIDialog);
		uIDialog.FocusDefaultButton();
	}

	public static void Show(UICanvas canvas, string title, UIControl control, UIDialogButtons buttons, Action<UIDialog> callback, Func<bool> validate = null)
	{
		UIDialog uIDialog = new UIDialog(title, control, buttons, callback, validate);
		canvas.Control.Add(uIDialog);
		uIDialog.FocusDefaultButton();
	}
}
