using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerUI : UIControl
{
	public Player Player;

	public PlayerMenu Menu;

	public PlayerHotbar Hotbar;

	public PlayerChatbox Chatbox;

	public PlayerToolInfo ToolInfo;

	public PlayerCrosshair Crosshair;

	public PlayerHoverText HoverText;

	public PlayerSpeedometer Speedometer;

	public PlayerItem DragItem;

	public PlayerItemIcon DragIcon;

	public List<UIControl> KeepCachedControls = new List<UIControl>();

	public EditorUI EditorUI;

	public bool MenuVisible
	{
		get
		{
			return Menu?.MenuVisible ?? false;
		}
		set
		{
			if (Menu != null)
			{
				if (value)
				{
					Menu.Show();
				}
				else
				{
					Menu.Hide();
				}
			}
		}
	}

	public bool ChatboxVisible
	{
		get
		{
			return Chatbox?.Visible ?? false;
		}
		set
		{
			if (Chatbox != null)
			{
				if (value)
				{
					Chatbox.Show();
				}
				else
				{
					Chatbox.Hide();
				}
			}
		}
	}

	public bool SidebarVisible => EditorUI?.Sidebar?.Visible == true;

	public PlayerMainbar Mainbar => Menu?.Mainbar;

	public PlayerUI(Player player, PlayerUICreateOptions createOpt = PlayerUICreateOptions.All)
	{
		Player = player;
		EditorUI = Player.GetEditor()?.EditorUI;
		SortOrder = 10;
		SortChildrenByOrder = true;
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		Player.Scene.AddUIControl(this);
		if ((createOpt & PlayerUICreateOptions.Menu) != PlayerUICreateOptions.None)
		{
			CreateMenu(createOpt);
		}
		if ((createOpt & PlayerUICreateOptions.Hotbar) != PlayerUICreateOptions.None)
		{
			CreateHotbar();
		}
		if ((createOpt & PlayerUICreateOptions.Chatbox) != PlayerUICreateOptions.None)
		{
			CreateChatbox();
		}
		if ((createOpt & PlayerUICreateOptions.ToolInfo) != PlayerUICreateOptions.None)
		{
			CreateToolInfo();
		}
		if ((createOpt & PlayerUICreateOptions.HoverText) != PlayerUICreateOptions.None)
		{
			CreateHoverText();
		}
		if ((createOpt & PlayerUICreateOptions.Speedometer) != PlayerUICreateOptions.None)
		{
			CreateSpeedometer();
		}
		CreateCrosshair();
		if (Speedometer != null)
		{
			Add(Speedometer);
		}
		if (Crosshair != null)
		{
			Add(Crosshair);
		}
		if (HoverText != null)
		{
			Add(HoverText);
		}
		if (ToolInfo != null)
		{
			Add(ToolInfo);
		}
		if (Chatbox != null)
		{
			Add(Chatbox);
		}
		if (Hotbar != null)
		{
			Add(Hotbar);
		}
		if (KeepCachedControls.Count > 0)
		{
			KeepCachedArr = KeepCachedControls.ToArray();
		}
	}

	public virtual void CreateMenu(PlayerUICreateOptions createOpt)
	{
		Menu = new PlayerMenu(this, createOpt);
	}

	public virtual void CreateHotbar()
	{
		Hotbar = new PlayerHotbar(this);
	}

	public virtual void CreateChatbox()
	{
		Chatbox = new PlayerChatbox(this);
	}

	public virtual void CreateToolInfo()
	{
		ToolInfo = new PlayerToolInfo(this);
	}

	public virtual void CreateHoverText()
	{
		HoverText = new PlayerHoverText(this);
	}

	public virtual void CreateCrosshair()
	{
		Crosshair = new PlayerCrosshair(this);
	}

	public virtual void CreateSpeedometer()
	{
		Speedometer = new PlayerSpeedometer();
	}

	public virtual void DragItemBegin(PlayerItem item)
	{
		DragItem = item;
	}

	public virtual void DragItemContinue(UIControl source)
	{
		if (DragItem != null && source != null && !(source.DragPosition == source.Position))
		{
			if (DragIcon == null)
			{
				DragIcon = new PlayerItemIcon(DragItem);
				DragIcon.SortOrder = 10000000;
				Add(DragIcon);
			}
			Vector2 mousePosition = Canvas.MousePosition;
			DragIcon.SetPosition(new Vector3(mousePosition - DragIcon.Size.XY() * 0.5f, 0f));
		}
	}

	public virtual void DragItemEnd()
	{
		if (DragItem != null)
		{
			Hotbar?.TryDropItem(DragItem);
		}
		DragIcon?.Parent?.Remove(DragIcon);
		DragIcon = null;
		DragItem = null;
	}

	public virtual void UpdateCurrentToolUI(PlayerTool tool)
	{
		EditorUI?.Sidebar?.ToolPage?.ShowPlayerToolOptions(tool);
		ToolInfo?.UpdateToolInputHints(tool);
		Hotbar?.SetCurrentTool(tool);
	}
}
