using System;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIPopupMenuItem : UIControl
{
	public UIPopupMenu Owner;

	public UIControl Icon;

	public UIText TextL;

	public UIText TextR;

	public Action Action;

	public bool Selected;

	public UIPopupMenuItem(UIPopupMenu owner, string text, Action action, string hotkeys = null, Texture icon = null, UITextureMode iconMode = UITextureMode.DistanceField)
	{
		Owner = owner;
		Action = action;
		SetDesignSize(200f, 25f);
		SetNeedsRenderSync(needsRenderSync: true);
		CanFocus = true;
		if (icon != null)
		{
			Icon = new UIControl();
			Icon.Texture = icon;
			Icon.TextureMode = iconMode;
			Icon.DrawBacking = true;
			Icon.BackColour = new ColourF(0.75f, 0.75f, 0.75f, 0.75f);
			Icon.ForeColour = ColourF.White;
			Icon.SetDesignSize((int)icon.Width, (int)icon.Height);
			Icon.SetDesignPosition(6f, 6f);
			Add(Icon);
		}
		if (!string.IsNullOrEmpty(hotkeys))
		{
			TextR = new UIText(hotkeys, autosize: true);
			TextR.Anchor = UIAnchor.Right;
			TextR.SetDesignPosition(190f - TextR.Size.X, 3f);
			Add(TextR);
		}
		TextL = new UIText(text);
		TextL.Anchor = UIAnchor.Left | UIAnchor.Right;
		TextL.SetDesignSize(170f - (TextR?.Size.X ?? 0f), 20f);
		TextL.SetDesignPosition(28f, 3f);
		Add(TextL);
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		bool flag = Selected || Pressed;
		ColourF backColour;
		if (flag)
		{
			backColour = UIPopupMenu.SelectionColour;
		}
		else
		{
			backColour = (Hovered ? UIPopupMenu.HoverColour : new ColourF(0));
		}
		DrawBacking = flag || Hovered;
		BackColour = backColour;
	}

	public override void Click(int button)
	{
		base.Click(button);
		if (Action != null)
		{
			Action();
		}
		Owner.ItemClicked(this);
	}
}
