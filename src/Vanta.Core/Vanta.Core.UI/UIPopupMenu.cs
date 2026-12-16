using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIPopupMenu : UIControl
{
	public Vector2 PopupPosition;

	public UIControl Popup;

	public UIFlowbox ItemContainer;

	public UIPopupShowHideAnim PopupAnim;

	public static ColourF SelectionColour = new ColourF(UITextEdit.SelectionColourSetting.GetVector4());

	public static ColourF HoverColour = new ColourF(0.5f);

	public UIControl CustomPopupFocus;

	private bool PrePopupFocus;

	public bool MenuVisible => Popup?.Parent != null;

	public UIPopupMenu()
	{
		SetDesignSize(0f, 0f);
		ItemContainer = new UIFlowbox();
		ItemContainer.FlowSpacing = new Vector2(1f, 1f);
		ItemContainer.SetDesignSize(200f, 0f);
		Popup = new UIControl();
		Popup.SortOrder = 1000000000;
		Popup.ClipChildren = true;
		Popup.DrawBacking = true;
		Popup.CanFocus = true;
		Popup.BackColour = new ColourF(0.1f, 0.1f, 0.1f, 1f);
		Popup.GradColourX = new ColourF(0.1f, 0.1f, 0.1f, 0f);
		Popup.Add(ItemContainer);
		PopupAnim = new UIPopupShowHideAnim(this, Popup);
		PopupAnim.PinChildrenToTop = false;
		SetAnims(PopupAnim);
	}

	public override void Unload()
	{
		if (Popup?.Canvas != null)
		{
			Canvas?.RemoveLater(Popup);
		}
		base.Unload();
	}

	public UIPopupMenuSeparator AddSeparator()
	{
		UIPopupMenuSeparator uIPopupMenuSeparator = new UIPopupMenuSeparator();
		ItemContainer.AddFlow(uIPopupMenuSeparator);
		return uIPopupMenuSeparator;
	}

	public UIPopupMenuItem AddItem(string text, Action action, string hotkeys = null, Texture icon = null, UITextureMode iconMode = UITextureMode.DistanceField)
	{
		UIPopupMenuItem uIPopupMenuItem = new UIPopupMenuItem(this, text, action, hotkeys, icon, iconMode);
		ItemContainer.AddFlow(uIPopupMenuItem);
		return uIPopupMenuItem;
	}

	public void AddItem(UIControl item)
	{
		ItemContainer.AddFlow(item);
	}

	public void RemoveItem(UIControl item)
	{
		ItemContainer.RemoveFlow(item);
	}

	private void BuildPopup()
	{
		Vector3 size = ItemContainer.Size;
		Popup.SetDesignSize(size.X, size.Y);
	}

	public void ShowPopupUnderMouse()
	{
		if (Canvas != null)
		{
			PopupPosition = Canvas.MousePosition;
			ShowPopup();
		}
	}

	public void ShowPopup()
	{
		if (Canvas != null && Popup.Parent == null)
		{
			BuildPopup();
			Vector2 popupPosition = PopupPosition;
			Vector3 size = Popup.Size;
			Vector3 size2 = Canvas.Control.Size;
			popupPosition = Vector2.Max(popupPosition, Vector2.Zero);
			popupPosition = Vector2.Min(popupPosition, size2.XY() - size.XY());
			Vector3 p = new Vector3(popupPosition, 0f);
			Vector3 designPosition = Parent.CanvasToClient(in p);
			SetDesignPosition(designPosition);
			Popup.SetDesignPosition(p);
			PrePopupFocus = Parent?.Focused ?? false;
			PopupAnim.PopupVisible = true;
			Canvas.Control.Add(Popup);
			(CustomPopupFocus ?? Popup).Focus();
		}
	}

	public virtual void HidePopup()
	{
		PopupAnim.PopupVisible = false;
	}

	public virtual void ItemClicked(UIPopupMenuItem item)
	{
		HidePopup();
		if (PrePopupFocus)
		{
			Parent?.Focus();
		}
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (Popup.Parent != null && !Popup.Focused)
		{
			HidePopup();
		}
	}
}
