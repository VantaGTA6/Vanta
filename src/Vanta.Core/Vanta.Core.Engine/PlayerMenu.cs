namespace Vanta.Core.Engine;

public class PlayerMenu
{
	public Player Player;

	public PlayerUI PlayerUI;

	public bool MenuVisible;

	public PlayerMainbar Mainbar;

	public PlayerMenu(PlayerUI ui, PlayerUICreateOptions createOpt)
	{
		Player = ui.Player;
		PlayerUI = ui;
		if ((createOpt & PlayerUICreateOptions.Mainbar) != PlayerUICreateOptions.None)
		{
			CreateMainbar(createOpt);
		}
	}

	public virtual void CreateMainbar(PlayerUICreateOptions createOpt)
	{
		Mainbar = new PlayerMainbar(PlayerUI, createOpt);
	}

	public virtual void Show()
	{
		if (!MenuVisible)
		{
			MenuVisible = true;
			PlayerUI.Add(Mainbar);
		}
	}

	public virtual void Hide()
	{
		if (MenuVisible)
		{
			MenuVisible = false;
			PlayerUI.Remove(Mainbar);
		}
	}

	public void ToggleMainbarPage(string page)
	{
		if (Mainbar != null)
		{
			if (MenuVisible && Mainbar.TabManager.CurrentPageText == page)
			{
				Hide();
				return;
			}
			Mainbar.TabManager.SelectPage(page);
			Show();
		}
	}
}
