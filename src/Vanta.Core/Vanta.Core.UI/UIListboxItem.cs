using System.Numerics;

namespace Vanta.Core.UI;

public class UIListboxItem : UIItem
{
	public object Value;

	public UIText Text;

	public UIListboxItem(object val)
	{
		Value = val;
		if (val is UIControl uIControl)
		{
			SetDesignSize(uIControl.DesignSize);
			Add(uIControl);
			return;
		}
		string text = val as string;
		if (text == null)
		{
			text = ((val != null) ? val.ToString() : "null");
		}
		Text = new UIText(text);
		Text.TextAutoEllipsis = true;
		Text.SetDesignPosition(2f, 0f);
		SetDesignSize(100f, 20f);
		Add(Text);
	}

	public override void AnchorChildren()
	{
		if (Text != null)
		{
			Text.SetDesignSize(Size - new Vector3(10f, 0f, 0f));
		}
		base.AnchorChildren();
	}
}
