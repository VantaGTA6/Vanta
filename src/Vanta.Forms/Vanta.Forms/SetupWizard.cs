using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms;

/// <summary>
/// First-run setup shared by Vanta.exe and Vanta.Explorer.exe. One window asks for the game folder (required),
/// builds the game index once (<see cref="GameIndexer"/>: Vanta reads the archives itself and keeps the result in
/// %LOCALAPPDATA%\Vanta) and, under advanced options, an optional folder of imported dumps. Paths are checked as
/// they are typed and saved in Vanta.Settings.ini; the environment variables still win when set (see <see cref="SetupPaths"/>).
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
			Lang.T("No game folder is set for " + names + ", so its content will not be loaded.\n\n" +
			"Vanta stays open. Start it with " + SetupArgument + " to open this setup again, or set the folder under " +
			"Configure games (World Editor) or File > Configure Available Games (Explorer)."),
			Lang.T("Vanta setup"), MessageBoxButtons.OK, MessageBoxIcon.Information);
	}

	private sealed class SetupWizardForm : Form
	{
		private readonly List<(Game Game, TextBox Box, Label Status)> _gameRows = new();
		private readonly List<IndexRow> _indexRows = new();
		private TextBox _dumpsBox;
		private Label _dumpsStatus;
		private Button _saveButton;
		private CancellationTokenSource _building;
		private bool _closeWhenStopped;

		private sealed class IndexRow
		{
			public Game Game;
			public TextBox FolderBox;
			public Label State;
			public Label Activity;
			public ProgressBar Bar;
			public Button BuildButton;
			public TextBox Log;
		}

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
				"Tell Vanta where your game is, then build the game index once. Vanta reads your own copy of the " +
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

			foreach (var row in _gameRows.Where(r => r.Game.Indexer != null))
			{
				layout.Controls.Add(IndexSection(row.Game, row.Box));
			}

			string dumps = SetupPaths.DumpsFolder;
			if (SetupPaths.CheckDumpsFolder(dumps, out _) != SetupPaths.Status.Ok)
			{
				dumps = SetupPaths.DetectDumpsFolder() ?? dumps;
			}
			var dumpsSection = Section(
				"Imported dumps folder (optional, advanced)",
				"Leave this empty: Vanta builds what it needs itself. Only if you already have data exported by another " +
				"tool (names.json, toc_*.json, an index or a map folder) point here; Vanta then uses it only for what its " +
				"own index does not have, such as the encrypted archive tables. These files are data generated from the " +
				"game: keep them private and never share them.",
				dumps, BrowseDumps);
			_dumpsBox = dumpsSection.Box;
			_dumpsStatus = dumpsSection.Status;
			layout.Controls.Add(dumpsSection.Group);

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
			UpdateDumps();
			foreach (var row in _indexRows)
			{
				var r = row;
				r.FolderBox.TextChanged += (_, _) => UpdateIndex(r);
				UpdateIndex(r);
			}
			FormClosing += OnClosing;
			Theme.Apply(this);
		}

		private Control IndexSection(Game game, TextBox folderBox)
		{
			var group = new GroupBox
			{
				Text = game.Name + " index (built once)",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Dock = DockStyle.Fill,
				Padding = new Padding(8, 6, 8, 6),
				Margin = new Padding(3, 3, 3, 10),
			};
			var inner = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
			var row = new IndexRow { Game = game, FolderBox = folderBox };
			inner.Controls.Add(new Label { Text = game.Indexer.Description, AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(3, 3, 3, 6) });
			row.State = new Label { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(3, 2, 3, 3) };
			inner.Controls.Add(row.State);
			var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
			row.BuildButton = new Button { Text = "Build index", AutoSize = true, MinimumSize = new Size(110, 0) };
			row.BuildButton.Click += (_, _) => BuildOrStop(row);
			var open = new Button { Text = "Open folder", AutoSize = true };
			open.Click += (_, _) =>
			{
				try
				{
					Directory.CreateDirectory(game.Indexer.Folder);
					Process.Start(new ProcessStartInfo("explorer.exe", "\"" + game.Indexer.Folder + "\"") { UseShellExecute = true });
				}
				catch (Exception) { }
			};
			buttons.Controls.Add(row.BuildButton);
			buttons.Controls.Add(open);
			inner.Controls.Add(buttons);
			row.Bar = new ProgressBar { Width = 600, Height = 14, Visible = false, Minimum = 0, Maximum = 1000, Margin = new Padding(3, 4, 3, 2) };
			inner.Controls.Add(row.Bar);
			row.Activity = new Label { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(3, 0, 3, 3) };
			Theme.SetRole(row.Activity, ThemeRole.Muted);
			inner.Controls.Add(row.Activity);
			row.Log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 600, Height = 80, Visible = false, Margin = new Padding(3, 2, 3, 3) };
			inner.Controls.Add(row.Log);
			group.Controls.Add(inner);
			_indexRows.Add(row);
			return group;
		}

		private void UpdateIndex(IndexRow row)
		{
			if (_building != null) return;
			string folder = SetupPaths.Clean(row.FolderBox.Text);
			bool ok = row.Game.CheckGameFolder(folder);
			row.BuildButton.Enabled = ok;
			if (!ok)
			{
				row.State.Text = "Pick the game folder first.";
				Theme.SetRole(row.State, ThemeRole.Muted);
				return;
			}
			GameIndexState state;
			try
			{
				state = row.Game.Indexer.GetState(folder);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				state = new GameIndexState(false, "Cannot read the index folder: " + ex.Message, Array.Empty<string>());
			}
			row.State.Text = (state.Complete ? "OK: " : string.Empty) + Lang.T(state.Summary) + (state.Complete ? string.Empty :
				"\n" + Lang.T("Without it the archives still open, but names, peds, vehicles, cutscenes, text tables and the map are limited."));
			Theme.SetRole(row.State, state.Complete ? ThemeRole.Ok : ThemeRole.Muted);
			row.BuildButton.Text = state.Complete ? "Check again" : "Build index";
		}

		private void BuildOrStop(IndexRow row)
		{
			if (_building != null)
			{
				_building.Cancel();
				row.BuildButton.Enabled = false;
				row.Activity.Text = "Stopping... (what is finished is kept)";
				return;
			}
			string folder = SetupPaths.Clean(row.FolderBox.Text);
			if (!row.Game.CheckGameFolder(folder)) return;
			_building = new CancellationTokenSource();
			var token = _building.Token;
			row.BuildButton.Text = "Stop";
			row.Bar.Visible = true;
			row.Log.Visible = true;
			row.Log.Clear();
			_saveButton.Enabled = false;
			long lastUi = 0;
			Action<string, long, long> progress = (what, done, total) =>
			{
				long now = Environment.TickCount64;
				if (now - Interlocked.Read(ref lastUi) < 200) return;
				Interlocked.Exchange(ref lastUi, now);
				int permille = total > 0 ? (int)Math.Clamp(done * 1000 / total, 0, 1000) : 0;
				what = Lang.T(what);
				string text = total > 1 ? $"{what} ({permille / 10.0:F1}%)" : what;
				Post(() => { row.Bar.Value = permille; row.Activity.Text = text; });
			};
			Action<string> log = line => Post(() => row.Log.AppendText(line + Environment.NewLine));
			Task.Run(() =>
			{
				string result;
				try
				{
					row.Game.Indexer.Build(folder, progress, log, token);
					result = "Finished.";
				}
				catch (OperationCanceledException)
				{
					result = "Stopped. Click Build index again to continue where it stopped.";
				}
				catch (Exception ex)
				{
					result = "Failed: " + ex.Message;
				}
				Post(() =>
				{
					_building.Dispose();
					_building = null;
					row.Bar.Visible = false;
					row.Activity.Text = result;
					row.BuildButton.Enabled = true;
					_saveButton.Enabled = true;
					UpdateIndex(row);
					if (_closeWhenStopped) Close();
				});
			});
		}

		private void Post(Action action)
		{
			if (IsDisposed || !IsHandleCreated) return;
			try { BeginInvoke(action); } catch (InvalidOperationException) { }
		}

		private void OnClosing(object sender, FormClosingEventArgs e)
		{
			if (_building == null) return;
			if (MessageBox.Show(this, Lang.T("The index is still being built. Stop it? What is finished is kept and the next build continues from there."),
				Lang.T("Vanta setup"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
			{
				_closeWhenStopped = true;
				_building.Cancel();
			}
			e.Cancel = true;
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
			string text = Lang.T(prefix.Trim()) + (prefix.Length > 0 ? " " : "") + Lang.T(detail);
			string env = variable == null ? null : SetupPaths.EnvironmentOverride(variable);
			if (env != null)
			{
				text += "\n" + Lang.T("The environment variable " + variable + " is set and takes precedence: " + env);
			}
			label.Text = text;
			Theme.SetRole(label, status switch
			{
				SetupPaths.Status.Ok => ThemeRole.Ok,
				SetupPaths.Status.Invalid => ThemeRole.Bad,
				_ => ThemeRole.Muted,
			});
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
				status.Text += "\n" + Lang.T("The environment variable " + SetupPaths.GameDirVariable + " is also set: " + env);
			}
		}

		private void UpdateDumps()
		{
			var s = SetupPaths.CheckDumpsFolder(_dumpsBox.Text, out string detail);
			SetStatus(_dumpsStatus, s, detail, SetupPaths.DumpsVariable);
		}

		private Action<TextBox> BrowseFolderFor(Game game) => box => BrowseFolder(box,
			"Select your " + game.Name + " game folder (the folder with the .rpf files, such as common.rpf).");

		private void BrowseDumps(TextBox box) => BrowseFolder(box,
			"Select the imported dumps folder (it holds names.json, toc_*.json, an index or a map folder).");

		private void BrowseFolder(TextBox box, string description)
		{
			using var dialog = new FolderBrowserDialog
			{
				Description = Lang.T(description),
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

		private void SaveAndClose()
		{
			var badOptional = new List<string>();
			if (SetupPaths.CheckDumpsFolder(_dumpsBox.Text, out _) == SetupPaths.Status.Invalid) badOptional.Add(Lang.T("the imported dumps folder"));
			if (badOptional.Count > 0)
			{
				if (MessageBox.Show(this,
					Lang.T("The path for " + string.Join(" and ", badOptional) + " is not valid and will be saved as empty.\n\nContinue?"),
					Lang.T("Vanta setup"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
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
				Lang.T("The game folder is not set or not valid. Continue without game content?"),
				Lang.T("Vanta setup"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
			{
				return;
			}
			string dumps = SetupPaths.Clean(_dumpsBox.Text);
			SetupPaths.DumpsFolderSetting.Set(SetupPaths.CheckDumpsFolder(dumps, out _) == SetupPaths.Status.Ok ? dumps : string.Empty);
			if (gamesOk)
			{
				SetupPaths.SetupDoneSetting.Set(true);
			}
			DialogResult = DialogResult.OK;
			Close();
		}
	}
}
