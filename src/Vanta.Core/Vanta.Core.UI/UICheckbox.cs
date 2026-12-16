using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UICheckbox : UIButton
{
	public class CheckBackgroundAnim : UIAnim
	{
		public UICheckbox Checkbox;

		public ColourF OffColour = new ColourF(1f, 1f, 1f, 0.5f);

		public ColourF OnColour = new ColourF(1f, 1f, 1f, 1f);

		public CheckBackgroundAnim(UICheckbox cb, UIControl bg, float speed = 10f)
			: base(bg, speed)
		{
			Checkbox = cb;
		}

		public override void Update()
		{
			UpdateValue(Checkbox.Checked);
			Control.BackColour = ColourF.Lerp(OffColour, OnColour, Value);
		}
	}

	public class CheckMarkAnim : UIAnim
	{
		public UICheckbox Checkbox;

		public CheckMarkAnim(UICheckbox cb, UIControl bg, float speed = 10f)
			: base(bg, speed)
		{
			Checkbox = cb;
		}

		public override void Update()
		{
			UpdateValue(Checkbox.Checked);
			Control.Size.X = Value * Control.DesignSize.X;
			Control.TextureUVOffsetScale.Z = Value;
		}
	}

	public bool Checked;

	public UIControl CheckBackground;

	public UIControl CheckMark;

	public UICheckbox(string text)
		: base(text)
	{
		TextOffset = new Vector2(20f, 0f);
		TextAlign = UITextAlign.Left;
		TextOverflow = true;
		TextWrap = false;
		TextAutoSize = true;
		TextAutoSizePadding = new Vector2(5f, 0f);
		AutoSizeForText();
		SetDesignSize(DesignSize.X, 20f);
		CheckBackground = new UIControl();
		CheckBackground.DrawBacking = true;
		CheckBackground.SetDesignSize(14f, 14f);
		CheckBackground.SetDesignPosition(3f, 3f);
		CheckBackground.SetAnims(new CheckBackgroundAnim(this, CheckBackground));
		Add(CheckBackground);
		CheckMark = new UIControl();
		CheckMark.DrawBacking = true;
		CheckMark.Texture = UIIcons.CheckMark.Default;
		CheckMark.TextureMode = UITextureMode.DistanceField;
		CheckMark.BackColour = new ColourF(0f, 0f, 0f, 1f);
		CheckMark.SetDesignSize(14f, 14f);
		CheckMark.SetDesignPosition(3f, 3f);
		CheckMark.SetAnims(new CheckMarkAnim(this, CheckMark));
		Add(CheckMark);
		ClickAnimColour.OffColour = new ColourF(0.5f, 0.5f, 0.5f, 0.25f);
		ClickAnimColour.OnColour = new ColourF(0.5f, 0.5f, 0.5f, 0.5f);
	}

	public override void Click(int button)
	{
		Checked = !Checked;
		base.Click(button);
	}
}
