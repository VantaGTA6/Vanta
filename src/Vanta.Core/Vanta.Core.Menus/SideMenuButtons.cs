using System.Collections.Generic;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class SideMenuButtons : UIScrollbox
{
	public delegate void SideMenuClickEventHandler(UIControl control, object option);

	public Stack<object[]> OptionsStack = new Stack<object[]>();

	public event SideMenuClickEventHandler OnSideMenuClick;

	public SideMenuButtons()
	{
		CanFocus = false;
	}

	public void ShowMenu(object[] options, bool submenu, bool usestack = true)
	{
		ClearContent();
		if (submenu)
		{
			AddButton("Back", null);
		}
		else if (usestack)
		{
			OptionsStack.Clear();
		}
		if (options != null)
		{
			foreach (object obj in options)
			{
				AddButton(obj?.ToString(), obj);
			}
		}
		if (usestack)
		{
			OptionsStack.Push(options);
		}
		AnchorChildren();
	}

	public void GoBack()
	{
		if (OptionsStack.Count == 0)
		{
			ShowMenu(null, submenu: false, usestack: false);
			return;
		}
		OptionsStack.Pop();
		if (OptionsStack.Count == 0)
		{
			ShowMenu(null, submenu: false, usestack: false);
			return;
		}
		object[] options = OptionsStack.Peek();
		bool submenu = OptionsStack.Count > 1;
		ShowMenu(options, submenu, usestack: false);
	}

	private void AddButton(string text, object option)
	{
		float offset = (float)(ContentArea.Children?.Count ?? 0) * 32f;
		SideMenuButton sideMenuButton = new SideMenuButton(text, offset, option);
		sideMenuButton.OnClick += (UIControl ctrl, int mb) =>
		{
			Button_OnClick(ctrl, option);
		};
		AddContent(sideMenuButton);
	}

	private void Button_OnClick(UIControl control, object option)
	{
		if (option == null)
		{
			GoBack();
		}
		if (OnSideMenuClick != null)
		{
			OnSideMenuClick(control, option);
		}
	}
}
