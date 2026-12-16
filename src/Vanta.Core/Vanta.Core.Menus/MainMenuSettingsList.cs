using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsList : UIScrollbox
{
	public List<MainMenuSettingsItem> Items = new List<MainMenuSettingsItem>();

	public float SplitFrac = 0.7f;

	public float RightPadding = 10f;

	public float ItemSpacing = 2f;

	public MainMenuSettingsList(float designSizeX, float designSizeY, float splitFrac)
	{
		SplitFrac = splitFrac;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.2f);
		ContentAutoResize = false;
		ContentArea.SetDesignSize(designSizeX, 30f);
		SetDesignSize(designSizeX, designSizeY);
		SetScrollIncrements(64f);
	}

	public override void AnchorChildren()
	{
		float num = 0f;
		for (int i = 0; i < Items.Count; i++)
		{
			MainMenuSettingsItem mainMenuSettingsItem = Items[i];
			if (mainMenuSettingsItem != null)
			{
				num += mainMenuSettingsItem.DesignSize.Y + ItemSpacing;
			}
		}
		ContentArea.SetSize(new Vector3(Size.X, num, 0f));
		base.AnchorChildren();
	}

	public void ShowItems(IEnumerable<MainMenuSettingsItem> items)
	{
		Items.Clear();
		if (items != null)
		{
			float num = 0f;
			foreach (MainMenuSettingsItem item in items)
			{
				item.SetDesignPosition(0f, num);
				item.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
				num += item.DesignSize.Y + ItemSpacing;
				Items.Add(item);
			}
		}
		ClearContent();
		AddContent(Items);
		AnchorChildren();
	}

	public void ShowItems(IEnumerable<Setting> settings)
	{
		List<MainMenuSettingsItem> list = null;
		if (settings != null)
		{
			list = new List<MainMenuSettingsItem>();
			foreach (Setting setting in settings)
			{
				list.Add(new MainMenuSettingsItem(this, setting));
			}
		}
		ShowItems(list);
	}
}
