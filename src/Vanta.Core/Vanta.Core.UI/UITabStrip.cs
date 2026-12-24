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

	private int ShownVersion = UIText.LanguageVersion;

	public event UIControlEventHandler OnTabSelected;

	public UITabStrip()
	{
		NeedsUpdate = true;
	}

	public override void Update()
	{
		if (ShownVersion != UIText.LanguageVersion)
		{
			ShownVersion = UIText.LanguageVersion;
			LastButtonPos = 0f;
			foreach (UITabButton tabButton in TabButtons)
			{
				tabButton.Layout();
				Place(tabButton);
			}
		}
		base.Update();
	}

	/// <summary>Puts a button after the ones before it.</summary>
	private void Place(UITabButton button)
	{
		float x = IsVertical ? 0f : LastButtonPos;
		float y = IsVertical ? LastButtonPos : 0f;
		button.SetDesignPosition(x + TabButtonOffset.X, y + TabButtonOffset.Y);
		LastButtonPos += (IsVertical ? button.Size.Y : button.Size.X) + TabButtonSpacing;
		if (AutoSizeForButtons)
		{
			Vector3 end = button.Position + button.Size;
			SetDesignSize(end.X, end.Y);
		}
	}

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
		uITabButton.OnClick += TabButton_OnClick;
		TabButtons.Add(uITabButton);
		Add(uITabButton);
		if (flag)
		{
			CurrentTabButton = uITabButton;
		}
		Place(uITabButton);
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
