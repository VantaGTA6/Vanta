using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuGamesPanel : MainMenuPanel
{
	public UIListbox GamesListbox;

	public UIButton ConfigureButton;

	public UICheckbox AutoStartCheckbox;

	public MainMenuSettingsList SettingsList;

	public Game SelectedGame;

	public MainMenuGamesPanel()
		: base("Select Game")
	{
		CreateBackButton("Cancel");
		CreateOkButton("Start", StartButton_Click);
		GamesListbox = new UIListbox();
		GamesListbox.SetDesignPosition(20f, 90f);
		GamesListbox.SetDesignSize(650f, 750f);
		GamesListbox.Anchor = UIAnchor.LeftFrac | UIAnchor.RightFrac | UIAnchor.TopFrac | UIAnchor.BottomFrac;
		GamesListbox.OnSelectedItemChanged += GamesListbox_OnSelectedItemChanged;
		Add(GamesListbox);
		ConfigureButton = new MainMenuButton("Configure games...");
		ConfigureButton.SetDesignPosition(690f, 90f);
		ConfigureButton.SetDesignSize(150f, 29f);
		ConfigureButton.Anchor = UIAnchor.LeftFrac | UIAnchor.TopFrac;
		ConfigureButton.OnClick += ConfigureButton_OnClick;
		Add(ConfigureButton);
		AutoStartCheckbox = new UICheckbox("Auto Start");
		AutoStartCheckbox.SetDesignPosition(1500f, 95f);
		AutoStartCheckbox.Anchor = UIAnchor.RightFrac | UIAnchor.TopFrac;
		Add(AutoStartCheckbox);
		SettingsList = new MainMenuSettingsList(920f, 670f, 0.5f);
		SettingsList.SetDesignPosition(690f, 170f);
		SettingsList.Anchor = UIAnchor.LeftFrac | UIAnchor.RightFrac | UIAnchor.TopFrac | UIAnchor.BottomFrac;
		Add(SettingsList);
	}

	public override void ShowMenu(bool show)
	{
		if (show)
		{
			LoadGames();
		}
		base.ShowMenu(show);
	}

	private void LoadGames()
	{
		GamesListbox.ClearItems();
		GamesListbox.AddItem("None");
		string text = MainMenu.AutoStartGameSetting.GetString();
		Game game = null;
		foreach (Game game2 in VantaCore.GetGames(enabledOnly: false))
		{
			if (game2.EnableMapView && game2.GameFolderOk)
			{
				GamesListbox.AddItem(game2);
				if (game2.ShortName == text)
				{
					game = game2;
				}
			}
		}
		GamesListbox.SelectItemByValue(((object)game) ?? ((object)"None"));
		AutoStartCheckbox.Checked = !string.IsNullOrEmpty(text);
	}

	private void SelectGame(Game g)
	{
		SelectedGame = g;
		SettingsList.ShowItems((g != null) ? g.GetMapSettings() : Scenes.TestSceneSettings);
	}

	private void SaveSelectedSettings()
	{
		bool flag = false;
		string text = "";
		if (AutoStartCheckbox.Checked)
		{
			text = SelectedGame?.ShortName ?? "None";
		}
		if (text != MainMenu.AutoStartGameSetting.GetString())
		{
			MainMenu.AutoStartGameSetting.Set(text);
			flag = true;
		}
		foreach (MainMenuSettingsItem item in SettingsList.Items)
		{
			item.ApplySetting();
			flag = true;
		}
		if (flag)
		{
			Settings.Save();
		}
	}

	private void StartSelectedGame()
	{
		MainMenu.StartGame(SelectedGame);
		MainMenu.ShowMenu(show: false);
	}

	private void GamesListbox_OnSelectedItemChanged(UIControl control)
	{
		SelectGame(GamesListbox.SelectedValue as Game);
	}

	private void ConfigureButton_OnClick(UIControl control, int button)
	{
		MainMenu?.SceneManager?.Core?.Form?.ShowGamesConfig(() =>
		{
			Canvas?.Invoke(LoadGames);
		});
	}

	private void StartButton_Click(UIControl control, int button)
	{
		SaveSelectedSettings();
		StartSelectedGame();
	}
}
