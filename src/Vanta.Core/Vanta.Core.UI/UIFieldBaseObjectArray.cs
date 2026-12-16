using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldBaseObjectArray : UIFlowbox
{
	public class Item : UIExpander
	{
		private BaseObject Object;

		private UICheckbox Checkbox;

		public Item(BaseObject obj)
			: base(obj?.Name, null, 300f)
		{
			Object = obj;
			TitleHeight = 20f;
			FlowSpacing = Vector2.Zero;
			BackColour = new ColourF(0f, 0f, 0f, 0.4f);
			TitleBar.DrawBacking = false;
			if (obj != null)
			{
				Checkbox = new UICheckbox(obj.Name ?? "");
				Checkbox.Checked = obj.Enabled;
				Checkbox.OnClick += Checkbox_OnClick;
				TitleBar.Add(Checkbox);
				TitleBar.SetAnims((UIAnim[])null);
				ExpandArrow.SetDesignPosition(TitleBar.DesignSize.X - 20f, 1f);
				ExpandArrow.Anchor = UIAnchor.Right | UIAnchor.Top;
				BaseAction[] actions = obj.GetActions();
				BaseField[] fields = obj.GetFields();
				if (actions != null || fields != null)
				{
					UIFieldBaseObject child = new UIFieldBaseObject(obj, showHeader: false);
					Add(child);
				}
				else
				{
					ExpandArrow.Visible = false;
				}
				DoFlowLayout();
			}
		}

		private void Checkbox_OnClick(UIControl control, int button)
		{
			Object?.SetEnabled(Checkbox.Checked);
		}
	}

	public UIFieldBaseObjectArray(string name, BaseObject[] arr)
	{
		FlowSpacing = new Vector2(0f, 5f);
		BackColour = new ColourF(0f, 0f, 0f, 0.4f);
		DrawBacking = true;
		UIText uIText = new UIText(name);
		uIText.SetDesignSize(300f, 20f);
		uIText.SetDesignPosition(5f, 0f);
		uIText.TextAutoEllipsis = true;
		AddFlowBlocker(uIText);
		if (arr != null)
		{
			for (int i = 0; i < arr.Length; i++)
			{
				Item child = new Item(arr[i]);
				Add(child);
			}
		}
		DoFlowLayout();
	}
}
