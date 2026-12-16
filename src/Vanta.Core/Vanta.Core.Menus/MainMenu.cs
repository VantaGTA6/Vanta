using System;
using System.Collections.Generic;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenu : UIControl
{
	public SceneManager SceneManager;

	public UIScene UIScene;

	public MainMenuAnimation Animation;

	public UIControl LeftPanel;

	public UIControl LeftPanelLogo;

	public UIButton ResumeButton;

	public UIButton GameButton;

	public UIButton SettingsButton;

	public UIButton HelpButton;

	public UIButton AboutButton;

	public UIButton QuitButton;

	public List<MainMenuPanel> MainPanels = new List<MainMenuPanel>();

	public MainMenuGamesPanel GamesPanel;

	public MainMenuSettingsPanel SettingsPanel;

	public MainMenuHelpPanel HelpPanel;

	public MainMenuAboutPanel AboutPanel;

	public static Setting AutoStartGameSetting = Settings.Register("AutoStartGame", SettingType.String, "GTA6");

	private bool CursorWasVisible;

	public MainMenu(SceneManager sceneManager, UIScene uiScene)
	{
		SceneManager = sceneManager;
		UIScene = uiScene;
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		SortOrder = 1000000;
		Visible = false;
		CreateAnimation();
		CreateLeftPanel();
		CreateMainPanels();
		AutoStartGame();
	}

	protected virtual void CreateAnimation()
	{
		Animation = new MainMenuAnimation(this);
		SetAnims(Animation);
	}

	protected virtual void CreateLeftPanel()
	{
		LeftPanel = new UIControl();
		LeftPanel.SetDesignSize(250f, 1080f);
		LeftPanel.SetDesignPosition(0f, 0f);
		LeftPanel.Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		LeftPanel.DrawBacking = true;
		LeftPanel.BackColour = new ColourF(0f, 0f, 0f, 0.8f);
		LeftPanel.GradColourX = new ColourF(0f, 0f, 0f, -0.6f);
		LeftPanel.CanFocus = true;
		Add(LeftPanel);
		LeftPanelLogo = CreateLeftPanelLogo();
		ResumeButton = CreateLeftPanelButton("Resume", 80, ResumeButton_Click);
		GameButton = CreateLeftPanelButton("Game: None", 140, GameButton_Click);
		SettingsButton = CreateLeftPanelButton("Settings", 200, SettingsButton_Click);
		HelpButton = CreateLeftPanelButton("Help", 260, HelpButton_Click);
		AboutButton = CreateLeftPanelButton("About Vanta", 300, AboutButton_Click);
		QuitButton = CreateLeftPanelButton("Quit", 360, QuitButton_Click);
	}

	protected virtual UIControl CreateLeftPanelLogo()
	{
		UIText uIText = new UIText();
		uIText.SetDesignSize(200f, 50f);
		uIText.SetDesignPosition(20f, 20f);
		uIText.Anchor = UIAnchor.Left | UIAnchor.Top;
		uIText.ForeColour = new ColourF(1f);
		uIText.Font = UIFont.LargeFont;
		uIText.Text = "Vanta";
		uIText.TextShadow = true;
		uIText.TextOverflow = true;
		LeftPanel.Add(uIText);
		return uIText;
	}

	protected virtual UIButton CreateLeftPanelButton(string text, int y, Action<UIControl, int> onclick)
	{
		MainMenuButton mainMenuButton = new MainMenuButton(text);
		mainMenuButton.SetDesignPosition(25f, y);
		mainMenuButton.OnClick += onclick.Invoke;
		LeftPanel.Add(mainMenuButton);
		return mainMenuButton;
	}

	protected virtual void CreateMainPanels()
	{
		GamesPanel = CreateMainPanel<MainMenuGamesPanel>();
		SettingsPanel = CreateMainPanel<MainMenuSettingsPanel>();
		HelpPanel = CreateMainPanel<MainMenuHelpPanel>();
		AboutPanel = CreateMainPanel<MainMenuAboutPanel>();
	}

	protected virtual T CreateMainPanel<T>() where T : MainMenuPanel, new()
	{
		T val = new T
		{
			MainMenu = this
		};
		MainPanels.Add(val);
		Add(val);
		return val;
	}

	protected virtual void ShowMainPanel(MainMenuPanel panel)
	{
		foreach (MainMenuPanel mainPanel in MainPanels)
		{
			mainPanel.ShowMenu(mainPanel == panel);
		}
	}

	protected void ResumeButton_Click(UIControl control, int button)
	{
		ShowMenu(show: false);
	}

	protected void GameButton_Click(UIControl control, int button)
	{
		ShowMainPanel(GamesPanel);
	}

	protected void SettingsButton_Click(UIControl control, int button)
	{
		ShowMainPanel(SettingsPanel);
	}

	protected void HelpButton_Click(UIControl control, int button)
	{
		ShowMainPanel(HelpPanel);
	}

	protected void AboutButton_Click(UIControl control, int button)
	{
		ShowMainPanel(AboutPanel);
	}

	protected void QuitButton_Click(UIControl control, int button)
	{
		SceneManager?.Core?.Quit();
	}

	public void ShowMenu(bool show)
	{
		if (Visible == show)
		{
			return;
		}
		Visible = show;
		if (!show)
		{
			CursorWasVisible &= SceneManager.InputMan.MouseCursorVisible;
			UIScene.Control.Remove(this);
			UIScene.Control.Focus();
			if (GamesPanel.Visible)
			{
				ShowMainPanel(null);
			}
		}
		else
		{
			CursorWasVisible = SceneManager.InputMan.MouseCursorVisible;
			UIScene.Control.Add(this);
			ResumeButton.Focus();
			Canvas.Control.Visible = true;
			SceneManager.MainScene?.Player?.UI?.Menu?.Hide();
		}
		SceneManager.InputMan.SetMouseCursorVisible(Visible || CursorWasVisible);
	}

	public void ToggleMenu()
	{
		ShowMenu(!Visible);
	}

	public void UpdateSelectedGame(Game game)
	{
		GameButton.SetText("Game: " + ((game == null) ? "None" : game.ShortName));
	}

	public void StartGame(Game game, Game galaxia = null)
	{
		UpdateSelectedGame(game);
		SceneManager.ContentInvoke(() =>
		{
			Vanta.Core.Engine.Console.Clear();
			Commands.CleanupGameCommands();
			Game game2 = SceneManager.MainScene?.Game;
			if (game == null)
			{
				Scene s = Scenes.CreateTestScene(SceneManager, galaxia?.GetMapLevel());
				SceneManager.LoadScene(s, showLoadingScene: false);
			}
			else
			{
				Scene scene = game.GetScene(SceneManager);
				scene.DontRender = true;
				SceneManager.LoadScene(scene);
			}
			if (game2 != null && game == null)
			{
				Thread.Sleep(2000);
				GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
			}
		});
	}

	public void AutoStartGame()
	{
		string text = AutoStartGameSetting.GetString();
		Game game = null;
		Game galaxia = null;
		foreach (Game game2 in VantaCore.GetGames())
		{
			if (game2.ShortName == text)
			{
				game = game2;
			}
		}
		if (game != null && game.RequiresGameFolder && !game.GameFolderOk)
		{
			Vanta.Core.Engine.Console.Write("MainMenu", "Not starting " + game.Name + ": the game folder is not set or not found.");
			game = null;
			text = string.Empty;
		}
		StartGame(game, galaxia);
		if (game == null && string.IsNullOrEmpty(text))
		{
			ShowMenu(show: true);
			GamesPanel.ShowMenu(show: true);
		}
		else
		{
			ShowMenu(show: false);
		}
	}
}
