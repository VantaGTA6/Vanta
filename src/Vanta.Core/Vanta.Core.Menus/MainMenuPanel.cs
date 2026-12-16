using System;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuPanel : UIControl
{
	public MainMenu MainMenu;

	public UIText TitleLabel;

	public UIButton BackButton;

	public UIButton OkButton;

	public MainMenuPanel(string title)
	{
		SetDesignSize(1630f, 1040f);
		SetDesignPosition(270f, 20f);
		Anchor = UIAnchor.All;
		DrawBacking = true;
		CanFocus = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.8f);
		GradColourX = new ColourF(0f, 0f, 0f, -0.2f);
		GradColourY = new ColourF(0f, 0f, 0f, -0.2f);
		Visible = false;
		if (!string.IsNullOrEmpty(title))
		{
			CreateTitleLabel(title);
		}
	}

	protected virtual void CreateTitleLabel(string title)
	{
		TitleLabel = new UIText();
		TitleLabel.SetDesignSize(200f, 50f);
		TitleLabel.SetDesignPosition(10f, 10f);
		TitleLabel.Anchor = UIAnchor.Left | UIAnchor.Top;
		TitleLabel.ForeColour = new ColourF(1f);
		TitleLabel.Font = UIFont.MediumFont;
		TitleLabel.Text = title;
		TitleLabel.TextShadow = true;
		TitleLabel.TextOverflow = true;
		Add(TitleLabel);
	}

	protected virtual void CreateBackButton(string text = "Back", Action<UIControl, int> click = null)
	{
		BackButton = new MainMenuButton(text);
		BackButton.SetDesignPosition(100f, 900f);
		BackButton.Anchor = UIAnchor.LeftFrac | UIAnchor.BottomFrac;
		BackButton.OnClick += ((click != null) ? click : ((Action<UIControl, int>)((UIControl c, int b) =>
		{
			ShowMenu(show: false);
		}))).Invoke;
		Add(BackButton);
	}

	protected virtual void CreateOkButton(string text = "Ok", Action<UIControl, int> click = null)
	{
		OkButton = new MainMenuButton(text);
		OkButton.SetDesignPosition(800f, 900f);
		OkButton.Anchor = UIAnchor.LeftFrac | UIAnchor.BottomFrac;
		OkButton.OnClick += ((click != null) ? click : ((Action<UIControl, int>)((UIControl c, int b) =>
		{
			ShowMenu(show: false);
		}))).Invoke;
		Add(OkButton);
	}

	public virtual void ShowMenu(bool show)
	{
		Visible = show;
	}
}
