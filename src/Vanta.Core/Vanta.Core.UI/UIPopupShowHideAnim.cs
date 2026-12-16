using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIPopupShowHideAnim : UIAnim
{
	public UIControl Popup;

	public bool PopupVisible;

	public bool WasVisible;

	public bool Showing;

	public bool Hiding;

	public float ShowSpeed = 8f;

	public float HideSpeed = 4f;

	public float ShowValue;

	public float HideValue;

	public float StartFraction = 0.5f;

	public bool PinChildrenToTop = true;

	public UIPopupShowHideAnim(UIControl control, UIControl popup)
		: base(control, 0f)
	{
		Popup = popup;
	}

	public override void Update()
	{
		float elapsedTime = Control.Canvas.ElapsedTime;
		UIControl popup = Popup;
		bool popupVisible = PopupVisible;
		if (popupVisible && !WasVisible)
		{
			Showing = true;
		}
		if (!popupVisible && WasVisible)
		{
			Hiding = true;
		}
		if (Showing)
		{
			ShowValue += ShowSpeed * elapsedTime;
			if (ShowValue > 1f)
			{
				ShowValue = 1f;
			}
			Vector3 designSize = popup.DesignSize;
			designSize.Y *= ShowValue;
			popup.Size = designSize;
			Vector3 designPosition = popup.DesignPosition;
			Vector3 vector = Control.ClientToCanvas(Control.Size * StartFraction);
			designPosition.Y = designPosition.Y * ShowValue + vector.Y * (1f - ShowValue);
			popup.Position = designPosition;
			if (PinChildrenToTop && popup.Children != null)
			{
				for (int i = 0; i < popup.Children.Count; i++)
				{
					UIControl uIControl = popup.Children[i];
					uIControl.Position = uIControl.DesignPosition - new Vector3(0f, designPosition.Y, 0f);
				}
			}
		}
		if (Hiding)
		{
			HideValue += HideSpeed * elapsedTime;
			popup.Alpha = FloatUtil.Saturate(1f - HideValue);
			if (HideValue >= 1f)
			{
				Hiding = false;
				HideValue = 1f;
				ShowValue = 0f;
				Control.Canvas?.RemoveLater(popup);
			}
		}
		else
		{
			popup.Alpha = 1f;
		}
		if (popup.Parent == null)
		{
			Showing = false;
			Hiding = false;
			ShowValue = 0f;
			HideValue = 0f;
		}
		WasVisible = popupVisible;
	}
}
