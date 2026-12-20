using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Engine;

namespace Vanta.Forms;

/// <summary>
/// First-run setup shared by Vanta.exe and Vanta.Explorer.exe. One window asks for the game folder (required),
/// the SixNG dumps folder and sixng.exe (both optional), explains what each one is for, checks them as they are
/// typed and saves them in Vanta.Settings.ini. Replaces the environment-variable-only setup; the variables still
/// win when set (see <see cref="SetupPaths"/>).
/// <para>
/// Shown when setup was never completed, when a required game folder is missing or no longer valid, or when the
/// app starts with --setup. Cancelling never throws: the app opens without game content, as before.
/// </para>
/// </summary>
public static class SetupWizard
{
	public const string SetupArgument = "--setup";

	/// <summary>Runs before the main form. Always publishes the saved paths to the process environment.</summary>
	public static void Run(string[] args, IWin32Window owner = null)
	{
		Settings.Load();
		List<Game> games;
		try
		{
			games = VantaCore.GetGames().Where(g => g.RequiresGameFolder).ToList();
		}
		catch (IOException)
		{
			games = new List<Game>();
		}

		bool changed = false;
		foreach (Game game in games)
		{
			if (!game.GameFolderOk && game.AutoDetectGameFolder(out string detected) && game.CheckGameFolder(detected))
			{
				game.GameFolder = detected;
				changed = true;
			}
		}

		bool force = args != null && args.Any(a => string.Equals(a, SetupArgument, StringComparison.OrdinalIgnoreCase));
		bool foldersOk = games.All(g => g.GameFolderOk);
		if (force || !SetupPaths.SetupDone || !foldersOk)
		{
			using var form = new SetupWizardForm(games);
			DialogResult result = form.ShowDialog(owner);
			foldersOk = games.All(g => g.GameFolderOk);
			if (result != DialogResult.OK && foldersOk && !SetupPaths.SetupDone)
			{
				// Seen and dismissed with everything required in place: do not ask again on every start.
				SetupPaths.SetupDoneSetting.Set(true);
			}
			changed = true;
			if (!foldersOk && result != DialogResult.OK)
			{
				ShowNoGameFolder(games.Where(g => !g.GameFolderOk), owner);
			}
		}

		if (changed)
		{
			Settings.Save();
		}
		Game gta6 = games.FirstOrDefault(g => g.ShortName == "GTA6" && g.GameFolderOk);
		SetupPaths.ApplyToEnvironment(gta6?.GameFolder);
	}

	private static void ShowNoGameFolder(IEnumerable<Game> games, IWin32Window owner)
	{
		string names = string.Join(", ", games.Select(g => g.Name));
		MessageBox.Show(owner,
			"No game folder is set for " + names + ", so its content will not be loaded.\n\n" +
			"Vanta stays open. Start it with " + SetupArgument + " to open this setup again, or set the folder under " +
			"Configure games (World Editor) or File > Configure Available Games (Explorer).",
			"Vanta setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
	}

	private sealed class SetupWizardForm : Form
	{
		private static readonly Color OkColor = Color.FromArgb(0, 128, 0);
		private static readonly Color BadColor = Color.FromArgb(192, 0, 0);
		private static readonly Color InfoColor = SystemColors.GrayText;

		private readonly List<(Game Game, TextBox Box, Label Status)> _gameRows = new();
		private TextBox _dumpsBox;
		private Label _dumpsStatus;
		private TextBox _exeBox;
		private Label _exeStatus;
		private Button _saveButton;

		public SetupWizardForm(List<Game> games)
		{
			Text = "Vanta setup";
			Font = SystemFonts.MessageBoxFont;
			AutoScaleMode = AutoScaleMode.Font;
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = false;
			MinimizeBox = false;
			ShowInTaskbar = true;
			StartPosition = FormStartPosition.CenterScreen;
			AutoSize = true;
			AutoSizeMode = AutoSizeMode.GrowAndShrink;
			try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

			var layout = new TableLayoutPanel
			{
				ColumnCount = 1,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(14),
				Dock = DockStyle.Fill,
			};
			Controls.Add(layout);

			layout.Controls.Add(Paragraph(
				"Tell Vanta where your files are. Only the game folder is required. Vanta reads your own copy of the " +
				"game and never changes it, and it never downloads or ships game files.\n" +
				"Everything is saved in Vanta.Settings.ini next to the program. Start the app with " + SetupArgument +
				" to change it later.", bold: false));

			foreach (Game game in games)
			{
				string initial = game.GameFolder;
				var (group, box, status) = Section(
					game.Name + " game folder (required)",
					"The folder of your copy of the game that holds the .rpf archives, for example common.rpf. " +
					"Vanta opens the archives from there.",
					initial, BrowseFolderFor(game));
				_gameRows.Add((game, box, status));
				layout.Controls.Add(group);
			}

			string dumps = SetupPaths.DumpsFolder;
			if (SetupPaths.CheckDumpsFolder(dumps, out _) != SetupPaths.Status.Ok)
			{
				dumps = SetupPaths.DetectDumpsFolder() ?? dumps;
			}
			var dumpsSection = Section(
				"SixNG dumps folder (optional)",
				"JSON files that SixNG writes from your copy of the game: names.json, toc_*.json, shader_effects.json " +
				"and a map folder. With them Vanta shows real asset names instead of hashes, resolves materials and " +
				"loads map placements and ped data. Without them the archives still open. These files are data " +
				"generated from the game: keep them private and never share them.",
				dumps, BrowseDumps);
			_dumpsBox = dumpsSection.Box;
			_dumpsStatus = dumpsSection.Status;
			layout.Controls.Add(dumpsSection.Group);

			string exe = SetupPaths.SixngExe;
			if (SetupPaths.CheckSixngExe(exe, out _) != SetupPaths.Status.Ok)
			{
				exe = SetupPaths.DetectSixngExe(dumps) ?? exe;
			}
			var exeSection = Section(
				"sixng.exe (optional)",
				"The SixNG command-line tool that you build yourself (usually target\\release\\sixng.exe in the SixNG " +
				"folder). Vanta runs it to export whole characters to Blender and uses the SixNG index next to it " +
				"(work\\index) for the archive tree. Vanta never downloads or bundles SixNG.",
				exe, BrowseExe);
			_exeBox = exeSection.Box;
			_exeStatus = exeSection.Status;
			layout.Controls.Add(exeSection.Group);

			var link = new LinkLabel
			{
				Text = "What is SixNG? https://github.com/holdmysocks/SixNG",
				AutoSize = true,
				Margin = new Padding(3, 0, 3, 8),
			};
			link.LinkArea = new LinkArea(link.Text.IndexOf("https", StringComparison.Ordinal), link.Text.Length - link.Text.IndexOf("https", StringComparison.Ordinal));
			link.LinkClicked += (_, _) =>
			{
				try { Process.Start(new ProcessStartInfo("https://github.com/holdmysocks/SixNG") { UseShellExecute = true }); }
				catch (Exception) { }
			};
			layout.Controls.Add(link);

			var buttons = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.RightToLeft,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Dock = DockStyle.Fill,
				WrapContents = false,
			};
			var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(90, 0) };
			_saveButton = new Button { Text = "Save and continue", AutoSize = true, MinimumSize = new Size(140, 0) };
			_saveButton.Click += (_, _) => SaveAndClose();
			buttons.Controls.Add(cancel);
			buttons.Controls.Add(_saveButton);
			layout.Controls.Add(buttons);
			AcceptButton = _saveButton;
			CancelButton = cancel;

			foreach (var row in _gameRows)
			{
				var r = row;
				r.Box.TextChanged += (_, _) => UpdateGame(r.Game, r.Box, r.Status);
				UpdateGame(r.Game, r.Box, r.Status);
			}
			_dumpsBox.TextChanged += (_, _) => UpdateDumps();
			_exeBox.TextChanged += (_, _) => UpdateExe();
			UpdateDumps();
			UpdateExe();
		}

		private static Label Paragraph(string text, bool bold)
		{
			return new Label
			{
				Text = text,
				AutoSize = true,
				MaximumSize = new Size(640, 0),
				Margin = new Padding(3, 0, 3, 10),
				Font = bold ? new Font(SystemFonts.MessageBoxFont, FontStyle.Bold) : SystemFonts.MessageBoxFont,
			};
		}

		private (GroupBox Group, TextBox Box, Label Status) Section(string title, string explanation, string value, Action<TextBox> browse)
		{
			var group = new GroupBox
			{
				Text = title,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Dock = DockStyle.Fill,
				Padding = new Padding(8, 6, 8, 6),
				Margin = new Padding(3, 3, 3, 10),
			};
			var inner = new TableLayoutPanel
			{
				ColumnCount = 2,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Dock = DockStyle.Fill,
			};
			inner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			inner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			var text = new Label { Text = explanation, AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(3, 3, 3, 6) };
			inner.Controls.Add(text, 0, 0);
			inner.SetColumnSpan(text, 2);
			var box = new TextBox { Text = value ?? string.Empty, Width = 520, Margin = new Padding(3) };
			var button = new Button { Text = "Browse...", AutoSize = true, Margin = new Padding(3, 2, 3, 3) };
			button.Click += (_, _) => browse(box);
			inner.Controls.Add(box, 0, 1);
			inner.Controls.Add(button, 1, 1);
			var status = new Label { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(3, 2, 3, 3) };
			inner.Controls.Add(status, 0, 2);
			inner.SetColumnSpan(status, 2);
			group.Controls.Add(inner);
			return (group, box, status);
		}

		private static void SetStatus(Label label, SetupPaths.Status status, string detail, string variable)
		{
			string prefix = status switch
			{
				SetupPaths.Status.Ok => "OK: ",
				SetupPaths.Status.Invalid => "Problem: ",
				_ => string.Empty,
			};
			string text = prefix + detail;
			string env = variable == null ? null : SetupPaths.EnvironmentOverride(variable);
			if (env != null)
			{
				text += "\nThe environment variable " + variable + " is set and takes precedence: " + env;
			}
			label.Text = text;
			label.ForeColor = status switch
			{
				SetupPaths.Status.Ok => OkColor,
				SetupPaths.Status.Invalid => BadColor,
				_ => InfoColor,
			};
		}

		private void UpdateGame(Game game, TextBox box, Label status)
		{
			string folder = SetupPaths.Clean(box.Text);
			if (folder.Length == 0)
				SetStatus(status, SetupPaths.Status.Invalid, "Required: pick the game folder.", null);
			else if (!Directory.Exists(folder))
				SetStatus(status, SetupPaths.Status.Invalid, "Folder not found.", null);
			else if (!game.CheckGameFolder(folder))
				SetStatus(status, SetupPaths.Status.Invalid, "This does not look like the game folder: no common.rpf or game executable here.", null);
			else
				SetStatus(status, SetupPaths.Status.Ok, "Game folder found.", null);
			if (game.ShortName == "GTA6" && SetupPaths.EnvironmentOverride(SetupPaths.GameDirVariable) is { } env &&
				!string.Equals(env, folder, StringComparison.OrdinalIgnoreCase))
			{
				status.Text += "\nThe environment variable " + SetupPaths.GameDirVariable + " is also set: " + env;
			}
		}

		private void UpdateDumps()
		{
			var s = SetupPaths.CheckDumpsFolder(_dumpsBox.Text, out string detail);
			SetStatus(_dumpsStatus, s, detail, SetupPaths.DumpsVariable);
		}

		private void UpdateExe()
		{
			var s = SetupPaths.CheckSixngExe(_exeBox.Text, out string detail);
			SetStatus(_exeStatus, s, detail, SetupPaths.SixngExeVariable);
		}

		private Action<TextBox> BrowseFolderFor(Game game) => box => BrowseFolder(box,
			"Select your " + game.Name + " game folder (the folder with the .rpf files, such as common.rpf).");

		private void BrowseDumps(TextBox box) => BrowseFolder(box,
			"Select the SixNG dumps folder (it holds names.json, toc_*.json or a map folder).");

		private void BrowseFolder(TextBox box, string description)
		{
			using var dialog = new FolderBrowserDialog
			{
				Description = description,
				UseDescriptionForTitle = true,
				ShowNewFolderButton = false,
			};
			string current = SetupPaths.Clean(box.Text);
			if (current.Length > 0 && Directory.Exists(current))
			{
				dialog.InitialDirectory = current;
			}
			if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
			{
				box.Text = dialog.SelectedPath;
			}
		}

		private void BrowseExe(TextBox box)
		{
			using var dialog = new OpenFileDialog
			{
				Title = "Select sixng.exe",
				Filter = "sixng.exe|sixng.exe|Programs (*.exe)|*.exe",
				CheckFileExists = true,
			};
			string current = SetupPaths.Clean(box.Text);
			string dir = current.Length > 0 ? Path.GetDirectoryName(current) : null;
			if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
			{
				dialog.InitialDirectory = dir;
			}
			if (dialog.ShowDialog(this) == DialogResult.OK)
			{
				box.Text = dialog.FileName;
			}
		}

		private void SaveAndClose()
		{
			var badOptional = new List<string>();
			if (SetupPaths.CheckDumpsFolder(_dumpsBox.Text, out _) == SetupPaths.Status.Invalid) badOptional.Add("the SixNG dumps folder");
			if (SetupPaths.CheckSixngExe(_exeBox.Text, out _) == SetupPaths.Status.Invalid) badOptional.Add("sixng.exe");
			if (badOptional.Count > 0)
			{
				if (MessageBox.Show(this,
					"The path for " + string.Join(" and ", badOptional) + " is not valid and will be saved as empty.\n\nContinue?",
					"Vanta setup", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
				{
					return;
				}
			}
			bool gamesOk = true;
			foreach (var (game, box, _) in _gameRows)
			{
				string folder = SetupPaths.Clean(box.Text);
				if (game.CheckGameFolder(folder))
				{
					game.GameFolder = folder;
				}
				else
				{
					gamesOk = false;
				}
			}
			if (!gamesOk && MessageBox.Show(this,
				"The game folder is not set or not valid. Continue without game content?",
				"Vanta setup", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
			{
				return;
			}
			string dumps = SetupPaths.Clean(_dumpsBox.Text);
			SetupPaths.DumpsFolderSetting.Set(SetupPaths.CheckDumpsFolder(dumps, out _) == SetupPaths.Status.Ok ? dumps : string.Empty);
			string exe = SetupPaths.Clean(_exeBox.Text);
			SetupPaths.SixngExeSetting.Set(SetupPaths.CheckSixngExe(exe, out _) == SetupPaths.Status.Ok ? exe : string.Empty);
			if (gamesOk)
			{
				SetupPaths.SetupDoneSetting.Set(true);
			}
			DialogResult = DialogResult.OK;
			Close();
		}
	}
}
