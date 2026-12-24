using Vanta.Forms.Themes;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Engine;

namespace Vanta.Forms;

/// <summary>
/// First-run check shared by Vanta.exe and Vanta.Explorer.exe: every enabled game that needs a game folder
/// gets one before any content loads. Tries auto-detection first, then asks the user with a folder dialog,
/// and saves the choice in Vanta.Settings.ini. Cancelling never throws: the game is just left unloaded.
/// </summary>
public static class GameFolderPrompt
{
	/// <summary>Returns true when every enabled game that needs a folder has a valid one.</summary>
	public static bool EnsureGameFolders(IWin32Window owner = null)
	{
		Settings.Load();
		bool allOk = true;
		List<Game> games;
		try
		{
			games = VantaCore.GetGames();
		}
		catch (IOException)
		{
			return false;
		}
		foreach (Game game in games)
		{
			if (!game.RequiresGameFolder || game.GameFolderOk)
			{
				continue;
			}
			if (!EnsureGameFolder(game, owner))
			{
				allOk = false;
			}
		}
		return allOk;
	}

	public static bool EnsureGameFolder(Game game, IWin32Window owner = null)
	{
		if (game.AutoDetectGameFolder(out string source))
		{
			game.GameFolder = source;
			if (game.GameFolderOk)
			{
				Settings.Save();
				return true;
			}
		}
		string current = game.GameFolder;
		string reason = string.IsNullOrWhiteSpace(current)
			? "No game folder is set yet."
			: "The saved game folder was not found or is not valid:\n" + current;
		using FolderBrowserDialog dialog = new FolderBrowserDialog
		{
			Description = "Select your " + game.Name + " game folder (the folder that holds the game's .rpf files, such as common.rpf). " + reason,
			UseDescriptionForTitle = false,
			ShowNewFolderButton = false,
		};
		if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current))
		{
			dialog.InitialDirectory = current;
		}
		while (true)
		{
			if (dialog.ShowDialog(owner) != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
			{
				ShowCancelled(game, owner);
				return false;
			}
			string folder = dialog.SelectedPath.Trim().TrimEnd('/', '\\', ' ');
			if (game.CheckGameFolder(folder))
			{
				game.GameFolder = folder;
				Settings.Save();
				return true;
			}
			DialogResult retry = MessageBox.Show(owner,
				Lang.T("This folder does not look like a " + game.Name + " game folder:\n" + folder + "\n\nPick the folder that holds the game's .rpf files (for example common.rpf)."),
				Lang.T("Vanta - Game folder"), MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
			if (retry != DialogResult.Retry)
			{
				ShowCancelled(game, owner);
				return false;
			}
			dialog.InitialDirectory = folder;
		}
	}

	private static void ShowCancelled(Game game, IWin32Window owner)
	{
		MessageBox.Show(owner,
			Lang.T("No game folder selected, so " + game.Name + " content will not be loaded.\n\nVanta stays open. You can set the folder later under Configure games (Vanta) or File > Configure Available Games (Explorer)."),
			Lang.T("Vanta - Game folder"), MessageBoxButtons.OK, MessageBoxIcon.Information);
	}
}
