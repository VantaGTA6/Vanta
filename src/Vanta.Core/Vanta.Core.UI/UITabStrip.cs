using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITabStrip : UIControl
{
	public List<UITabButton> TabButtons = new List<UITabButton>();

	public ColourF TabOffColour = new ColourF(0.5f, 0.5f, 0.5f, 0.75f);

	public ColourF TabOffTextColour = ColourF.White;

	public ColourF TabOnColour = new ColourF(1f, 1f, 1f, 0.75f);

	public ColourF TabOnTextColour = ColourF.Black;

	public bool TabButtonAutoSize;

	public Vector2 TabButtonSize = new Vector2(90f, 25f);

	public Vector2 TabButtonOffset;

	public Vector2 TabButtonTextAutoOffset = new Vector2(10f, 5f);

	public Vector2 TabButtonTextAutoPadding = new Vector2(10f, 7f);

	public bool TabButtonTextShadow;

	public float TabButtonSpacing = 10f;

	public bool CanDeselect;

	public UITabButton CurrentTabButton;

	public bool IsVertical;

	public bool VerticalRotateRight;

	public bool AutoSizeForButtons;

	private float LastButtonPos;

	public event UIControlEventHandler OnTabSelected;

	public virtual void ClearButtons()
	{
		ClearChildren();
		TabButtons.Clear();
		CurrentTabButton = null;
		LastButtonPos = 0f;
	}

	public virtual UITabButton AddButton(string text, bool autoSelectFirst = true)
	{
		bool flag = (TabButtons.Count == 0) & autoSelectFirst;
		UITabButton uITabButton = new UITabButton(this, text, flag);
		float num = (IsVertical ? 0f : LastButtonPos);
		float num2 = (IsVertical ? LastButtonPos : 0f);
		float num3 = (IsVertical ? uITabButton.Size.Y : uITabButton.Size.X);
		uITabButton.OnClick += TabButton_OnClick;
		uITabButton.SetDesignPosition(num + TabButtonOffset.X, num2 + TabButtonOffset.Y);
		LastButtonPos += num3 + TabButtonSpacing;
		TabButtons.Add(uITabButton);
		Add(uITabButton);
		if (flag)
		{
			CurrentTabButton = uITabButton;
		}
		if (AutoSizeForButtons)
		{
			Vector3 vector = uITabButton.Position + uITabButton.Size;
			SetDesignSize(vector.X, vector.Y);
		}
		return uITabButton;
	}

	protected virtual void TabButton_OnClick(UIControl control, int button)
	{
		UIControl control2 = control;
		if (CanDeselect && CurrentTabButton == control)
		{
			control = null;
		}
		foreach (UITabButton tabButton in TabButtons)
		{
			if (tabButton != null)
			{
				bool selectedColours = tabButton == control;
				tabButton.SetSelectedColours(selectedColours);
			}
		}
		if (CurrentTabButton != control)
		{
			CurrentTabButton = control as UITabButton;
			if (OnTabSelected != null)
			{
				OnTabSelected(control2);
			}
		}
	}

	public void SetTabSelected(UITabButton tab, bool selected)
	{
		tab.SetSelectedColours(selected);
		CurrentTabButton = (selected ? tab : null);
	}

	public void SelectTab(UITabButton tab, bool raiseEvent = true)
	{
		foreach (UITabButton tabButton in TabButtons)
		{
			if (tabButton != null)
			{
				bool selectedColours = tabButton == tab;
				tabButton.SetSelectedColours(selectedColours);
			}
		}
		if (CurrentTabButton != tab)
		{
			CurrentTabButton = tab;
			if (raiseEvent && OnTabSelected != null)
			{
				OnTabSelected(tab);
			}
		}
	}
}
