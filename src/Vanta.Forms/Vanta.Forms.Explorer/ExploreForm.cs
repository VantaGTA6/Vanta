using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Controls;
using Vanta.Forms.Explorer.Tools;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

public partial class ExploreForm : Form
{
	private Console EngineConsole = new Console();

	public List<Game> Games;

	public List<FileManager> FileManagers;

	public Dictionary<Game, FileManager> GameFileManagers;

	private List<MainTreeFolder> RootFolders = new List<MainTreeFolder>();

	private List<MainTreeFolder> ExtraRootFolders = new List<MainTreeFolder>();

	private MainTreeFolder CurrentFolder;

	private List<MainListItem> CurrentFiles;

	private bool FirstRefreshed;

	private List<MainListItem> CopiedFiles = new List<MainListItem>();

	private Stack<MainTreeFolder> BackSteps = new Stack<MainTreeFolder>();

	private Stack<MainTreeFolder> ForwardSteps = new Stack<MainTreeFolder>();

	private bool HistoryNavigating;

	private int SortColumnIndex;

	private SortOrder SortDirection = SortOrder.Ascending;

	private int PreviousPathColumnWidth;

	public volatile bool Searching;

	private MainTreeFolder SearchResults;

	private volatile bool Ready;

	private PreviewForm PreviewForm;

	public static Setting StartFolderSetting = Settings.Register("Explorer.StartFolder", SettingType.String, "");

	public static Setting StartInEditModeSetting = Settings.Register("Explorer.StartInEditMode", SettingType.Bool, false);

	public static Setting SelectedFolderSetting = Settings.Register("Explorer.SelectedFolder", SettingType.String, "");

	public static Setting ExtraFoldersSetting = Settings.Register("Explorer.ExtraFolders", SettingType.String, "");

	private IContainer components;

	private MenuStrip MainMenu;

	private ToolStripMenuItem FileMenu;

	private ToolStripMenuItem FileOpenFolderMenu;

	private ToolStripSeparator toolStripSeparator7;

	private ToolStripMenuItem FileExitMenu;

	private ToolStripMenuItem EditMenu;

	private ToolStripMenuItem EditViewMenu;

	private ToolStripMenuItem EditViewHexMenu;

	private ToolStripSeparator toolStripSeparator3;

	private ToolStripMenuItem EditExportXmlMenu;

	private ToolStripMenuItem EditExtractRawMenu;

	private ToolStripSeparator toolStripSeparator4;

	private ToolStripMenuItem EditImportXmlMenu;

	private ToolStripMenuItem EditImportRawMenu;

	private ToolStripSeparator EditImportMenuSeparator;

	private ToolStripMenuItem EditCopyMenu;

	private ToolStripMenuItem EditCopyPathMenu;

	private ToolStripMenuItem EditCopyFileListMenu;

	private ToolStripMenuItem EditPasteMenu;

	private ToolStripSeparator toolStripSeparator9;

	private ToolStripMenuItem EditRenameMenu;

	private ToolStripMenuItem EditDeleteMenu;

	private ToolStripSeparator EditEditModeMenuSeparator;

	private ToolStripMenuItem EditSelectAllMenu;

	private ToolStripMenuItem ViewMenu;

	private ToolStripMenuItem ViewLargeIconsMenu;

	private ToolStripMenuItem ViewSmallIconsMenu;

	private ToolStripMenuItem ViewListMenu;

	private ToolStripMenuItem ViewDetailsMenu;

	private ToolStripSeparator toolStripSeparator11;

	private ToolStripMenuItem ViewThemeMenu;

	private ToolStripMenuItem ViewThemeWindowsMenu;

	private ToolStripMenuItem ViewThemeDarkMenu;

	private ToolStripMenuItem ToolsMenu;

	private ToolStripMenuItem ToolsBinSearchMenu;

	private ToolStripMenuItem ToolsAudioExplorerMenu;

	private ToolStripMenuItem ToolsTextTablesMenu;

	private ToolStripMenuItem ToolsLearnedNamesMenu;

	private ToolStripMenuItem ToolsScriptsMenu;

	private ToolStripMenuItem ToolsMetadataViewerMenu;

	private ToolStripMenuItem ToolsHashGeneratorMenu;

	private ToolStripMenuItem ToolsHashLookupMenu;

	private ToolStripMenuItem OptionsMenu;

	private ToolStripMenuItem OptionsStartInEditModeMenu;

	private ToolStripMenuItem OptionsStartInFolderMenu;

	private ToolStripMenuItem OptionsStartInFolderValueMenu;

	private ToolStripSeparator toolStripSeparator12;

	private ToolStripMenuItem OptionsStartInFolderDefaultMenu;

	private ToolStripMenuItem OptionsStartInFolderCurrentMenu;

	private ToolStripSeparator toolStripSeparator1;

	private ToolStripFix MainToolbar;

	private ToolStripSplitButton BackButton;

	private ToolStripMenuItem BackListButton;

	private ToolStripSplitButton ForwardButton;

	private ToolStripMenuItem ForwardListButton;

	private ToolStripSplitButton UpButton;

	private ToolStripMenuItem UpListButton;

	private ToolStripSpringTextBox LocationTextBox;

	private ToolStripButton GoButton;

	private ToolStripButton RefreshButton;

	private ToolStripSeparator toolStripSeparator10;

	private ToolStripButton EditModeButton;

	private ToolStripSeparator toolStripSeparator2;

	private ToolStripTextBox SearchTextBox;

	private ToolStripSplitButtonFix SearchButton;

	private ToolStripMenuItem SearchGlobalButton;

	private ToolStripMenuItem SearchFilterButton;

	private StatusStrip MainStatusBar;

	private ToolStripStatusLabel StatusLabel;

	private ContextMenuStrip TreeContextMenu;

	private ToolStripMenuItem TreeContextCopyPathMenu;

	private ToolStripMenuItem TreeContextWinExplorerMenu;

	private ToolStripSeparator toolStripSeparator8;

	private ToolStripMenuItem TreeContextExpandMenu;

	private ToolStripMenuItem TreeContextCollapseMenu;

	private ToolStripMenuItem TreeContextCollapseAllMenu;

	private ToolStripSeparator TreeContextCloseFolderSeparator;

	private ToolStripMenuItem TreeContextCloseFolderMenu;

	private ContextMenuStrip ListContextMenu;

	private ToolStripMenuItem ListContextViewMenu;

	private ToolStripMenuItem ListContextOpenMapEditorMenu;

	private ToolStripMenuItem ListContextViewHexMenu;

	private ToolStripSeparator toolStripSeparator5;

	private ToolStripMenuItem ListContextExportXmlMenu;

	private ToolStripMenuItem ListContextExtractRawMenu;

	private ToolStripMenuItem ListContextExtractUncompressedMenu;

	private ToolStripSeparator toolStripSeparator6;

	private ToolStripMenuItem ListContextNewMenu;

	private ToolStripMenuItem ListContextNewFolderMenu;

	private ToolStripMenuItem ListContextNewArchiveMenu;

	private ToolStripSeparator toolStripSeparator13;

	private ToolStripMenuItem ListContextNewFileMenu;

	private ToolStripMenuItem ListContextImportXmlMenu;

	private ToolStripMenuItem ListContextImportRawMenu;

	private ToolStripSeparator ListContextImportSeparator;

	private ToolStripMenuItem ListContextCopyMenu;

	private ToolStripMenuItem ListContextCopyPathMenu;

	private ToolStripMenuItem ListContextCopyFileListMenu;

	private ToolStripMenuItem ListContextPasteMenu;

	private ToolStripSeparator toolStripSeparator14;

	private ToolStripMenuItem ListContextOpenFileLocationMenu;

	private ToolStripSeparator ListContextOpenFileLocationSeparator;

	private ToolStripMenuItem ListContextRenameMenu;

	private ToolStripMenuItem ListContextDeleteMenu;

	private ToolStripSeparator ListContextEditSeparator;

	private ToolStripMenuItem ListContextDefragmentMenu;

	private ToolStripSeparator ListContextDefragmentSeparator;

	private ToolStripMenuItem ListContextSelectAllMenu;

	private SaveFileDialog SaveFileDialog;

	private OpenFileDialog OpenFileDialog;

	private FolderBrowserDialog FolderBrowserDialog;

	private SplitContainer MainSplitContainer;

	private TreeView MainTreeView;

	private ThemeListView MainListView;

	private ColumnHeader MainNameColumnHeader;

	private ColumnHeader MainTypeColumnHeader;

	private ColumnHeader MainSizeColumnHeader;

	private ColumnHeader MainAttrColumnHeader;

	private ColumnHeader MainPathColumnHeader;

	private ThemeIgnorePanel EditModeBaseWarningPanel;

	private PictureBox pictureBox1;

	private Label label1;

	private ThemeIgnorePanel EditModeModsWarningPanel;

	private PictureBox pictureBox2;

	private Label label2;

	private ToolStripMenuItem FileConfigureGamesMenu;

	private ToolStripSeparator toolStripSeparator15;

	private ToolStripButton SelectionPreviewButton;

	private ToolStripSeparator toolStripSeparator16;

	private ToolStripMenuItem EditViewAnalysisMenu;

	private ToolStripMenuItem ListContextViewAnalysisMenu;

	private FileIcons FileIcons16;

	private PreviewForm localPropPreview;
	private AnimationViewerForm animationViewer;

	/// <summary>Open (or bring up) the Animation Viewer; with an entry, show that clip dictionary.</summary>
	public AnimationViewerForm OpenAnimationViewer(FileManager manager = null, GameArchiveFileInfo dictionary = null)
	{
		if (animationViewer == null || animationViewer.IsDisposed)
		{
			animationViewer = new AnimationViewerForm(() => FileManagers ?? new List<FileManager>());
			animationViewer.Show(this);
		}
		else animationViewer.ReloadDictionaries();
		if (manager != null && dictionary != null) animationViewer.ShowDictionary(manager, dictionary);
		animationViewer.Activate();
		return animationViewer;
	}
	public bool EditMode { get; private set; }

	public ExploreForm()
	{
		InitializeComponent();
		MainTreeView.ImageList = FileIcons16.Icons;
		MainListView.SmallImageList = FileIcons16.Icons;
		EngineConsole.OnMessage += EngineConsole_OnMessage;
		Settings.Load();
		Theme.Apply(this);
		UpdateSettingsUI();
		ShowMainListViewPathColumn(show: false);
		InitGames();
		var pedMenu = new ToolStripMenuItem("Ped Viewer...") { Name = "LocalPedViewerMenu" };
		pedMenu.Click += (_, _) => ChooseLocalPed();
		ToolsMenu.DropDownItems.Add(pedMenu);
		var nativePedMenu = new ToolStripMenuItem("Native Peds...") { Name = "NativePedViewerMenu" };
		nativePedMenu.Click += (_, _) => OpenNativePeds();
		ToolsMenu.DropDownItems.Add(nativePedMenu);
		var vehicleMenu = new ToolStripMenuItem("Vehicles...") { Name = "VehicleViewerMenu" };
		vehicleMenu.Click += (_, _) => OpenVehicles();
		ToolsMenu.DropDownItems.Add(vehicleMenu);
		AddWorkflowTools();
		var particleMenu = new ToolStripMenuItem("Particle Viewer...") { Name = "LocalParticleViewerMenu" };
		particleMenu.Click += (_, _) => ChooseLocalParticle();
		ToolsMenu.DropDownItems.Add(particleMenu);
		var animationMenu = new ToolStripMenuItem("Animation Viewer...") { Name = "AnimationViewerMenu" };
		animationMenu.Click += (_, _) => OpenAnimationViewer();
		ToolsMenu.DropDownItems.Add(animationMenu);
		var cutsceneMenu = new ToolStripMenuItem("Cutscenes...") { Name = "CutsceneViewerMenu" };
		cutsceneMenu.Click += (_, _) => OpenCutsceneViewer();
		ToolsMenu.DropDownItems.Add(cutsceneMenu);
		var propMenu = new ToolStripMenuItem("Open local prop...") { Name = "LocalPropOpenMenu" };
		propMenu.Click += (_, _) => ChooseLocalProp();
		FileMenu.DropDownItems.Insert(2, propMenu);
	}

	/// <summary>Open the native ped panel for the first game file manager that can list native peds.</summary>
	private void OpenNativePeds()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is INativePedProvider);
		if (manager == null)
		{
			MessageBox.Show(this, "No loaded game can list native peds. Set the game folder first.", "Native Peds", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		new NativePedForm((INativePedProvider)manager, manager).Show(this);
	}

	/// <summary>Open the vehicle panel for the first game file manager that can list vehicles.</summary>
	private void OpenVehicles()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is IVehicleProvider);
		if (manager == null)
		{
			MessageBox.Show(this, "No loaded game can list vehicles. Set the game folder first.", "Vehicles", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		new VehicleViewerForm((IVehicleProvider)manager, manager).Show(this);
	}

	private void ChooseLocalProp()
	{
		using var dialog = new OpenFileDialog { Filter = "Vanta local prop (*.vanta-prop.json)|*.vanta-prop.json",
			Title = "Open local prop", CheckFileExists = true, Multiselect = false };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		try { OpenLocalProp(dialog.FileName); }
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or System.Text.Json.JsonException or NotSupportedException)
		{ MessageBox.Show(this, ex.Message, "Cannot open local prop", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}

	public PreviewForm OpenLocalProp(string path)
	{
		var provider = Games.OfType<ILocalPropPreviewProvider>().FirstOrDefault()
			?? VantaCore.GetGames(false).OfType<ILocalPropPreviewProvider>().FirstOrDefault();
		if (provider == null) throw new NotSupportedException("No local prop preview provider is installed.");
		var (pack, manager) = provider.ReadLocalProp(path);
		if (localPropPreview == null || localPropPreview.IsDisposed)
		{
			localPropPreview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
			localPropPreview.Show(this);
		}
		localPropPreview.LoadPiecePack(pack, manager);
		localPropPreview.Activate();
		return localPropPreview;
	}

	private void ChooseLocalParticle()
	{
		using var dialog = new OpenFileDialog { Filter = "Vanta local emitter (*.vanta-particle.json)|*.vanta-particle.json",
			Title = "Choose an owned or licensed local emitter", CheckFileExists = true, Multiselect = false };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		try { OpenLocalParticle(dialog.FileName); }
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or System.Text.Json.JsonException or NotSupportedException)
		{ MessageBox.Show(this, ex.Message, "Cannot open emitter", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}

	public PreviewForm OpenLocalParticle(string path)
	{
		var provider = Games.OfType<ILocalParticlePreviewProvider>().FirstOrDefault()
			?? VantaCore.GetGames(false).OfType<ILocalParticlePreviewProvider>().FirstOrDefault();
		if (provider == null) throw new NotSupportedException("No local particle preview provider is installed.");
		var (pack, manager, factory) = provider.ReadLocalParticle(path);
		var preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
		preview.Show();
		try { preview.LoadLocalParticle(pack, manager, factory); return preview; }
		catch { preview.Close(); throw; }
	}

	private void ChooseLocalPed()
	{
		using var dialog = new OpenFileDialog { Filter = "Vanta local character (*.vanta-ped.json)|*.vanta-ped.json",
			Title = "Choose an owned or licensed local character", CheckFileExists = true, Multiselect = false };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		try { OpenLocalPed(dialog.FileName); }
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or System.Text.Json.JsonException or NotSupportedException)
		{ MessageBox.Show(this, ex.Message, "Cannot open character", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}

	/// <summary>Open a dedicated Explorer preview, independent of selection preview and map editor.</summary>
	public PreviewForm OpenLocalPed(string path)
	{
		var provider = Games.OfType<ILocalPedPreviewProvider>().FirstOrDefault()
			?? VantaCore.GetGames(false).OfType<ILocalPedPreviewProvider>().FirstOrDefault();
		if (provider == null) throw new NotSupportedException("No local character preview provider is installed.");
		PiecePack pack; FileManager manager; LocalPedClothingVariant[] variants = null;
		if (provider is ILocalPedWardrobeProvider wardrobe)
			(pack, manager, variants) = wardrobe.ReadLocalPedWardrobe(path);
		else (pack, manager) = provider.ReadLocalPed(path);
		var preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
		preview.Show();
		try { preview.LoadLocalPed(pack, manager, variants); return preview; }
		catch { preview.Close(); throw; }
	}

	public void InitGames()
	{
		Games = VantaCore.GetGames();
		FileManagers = new List<FileManager>();
		GameFileManagers = new Dictionary<Game, FileManager>();
		foreach (Game game in Games)
		{
			if (game.RequiresGameFolder && game.GameFolderOk)
			{
				FileManager fileManager = game.GetFileManager(initOnCreate: false);
				if (fileManager != null)
				{
					FileManagers.Add(fileManager);
					GameFileManagers[game] = fileManager;
				}
			}
		}
		LoadExtraFolders();
	}

	public void Init()
	{
		Task.Run(() =>
		{
			foreach (FileManager fileManager in FileManagers)
			{
				UpdateStatus("Initialising " + fileManager.Game.Name + "...");
				if (!fileManager.Init())
				{
					MessageBoxEx.Show(this, "Unable to initialise game files for " + fileManager.Game.Name + ".\nPlease verify that your game files are all ok.");
				}
			}
			RefreshMainTreeView();
		});
	}

	private void EngineConsole_OnMessage(object sender, ConsoleMessage e)
	{
		UpdateStatus(e.Message);
	}

	public void UpdateStatus(string text)
	{
		try
		{
			if (InvokeRequired)
			{
				BeginInvoke(() =>
				{
					UpdateStatus(text);
				});
			}
			else
			{
				StatusLabel.Text = text;
			}
		}
		catch
		{
		}
	}

	public void UpdateErrorLog(string text)
	{
		try
		{
			if (InvokeRequired)
			{
				BeginInvoke(() =>
				{
					UpdateErrorLog(text);
				});
			}
		}
		catch
		{
		}
	}

	private void RefreshMainTreeView()
	{
		Ready = false;
		ClearMainTreeView();
		UpdateStatus("Scanning...");
		RootFolders.Clear();
		foreach (FileManager fileManager in FileManagers)
		{
			fileManager.Clear();
			MainTreeFolder mainTreeFolder = new MainTreeFolder();
			mainTreeFolder.FullPath = fileManager.Folder + "\\";
			mainTreeFolder.Path = fileManager.Game.GamePathPrefix;
			mainTreeFolder.Name = fileManager.Game.GamePathPrefix.Replace("\\", "");
			mainTreeFolder.Game = fileManager.Game;
			mainTreeFolder.Icon = fileManager.Game.Icon;
			RootFolders.Add(mainTreeFolder);
			RefreshMainTreeViewRoot(mainTreeFolder);
		}
		List<MainTreeFolder> list = new List<MainTreeFolder>();
		foreach (MainTreeFolder extraRootFolder in ExtraRootFolders)
		{
			extraRootFolder.Clear();
			if (Directory.Exists(extraRootFolder.FullPath))
			{
				RefreshMainTreeViewRoot(extraRootFolder, extra: true);
			}
			else
			{
				list.Add(extraRootFolder);
			}
		}
		foreach (MainTreeFolder item in list)
		{
			ExtraRootFolders.Remove(item);
		}
		Ready = true;
		MainTreeViewRefreshComplete();
		foreach (FileManager fileManager2 in FileManagers)
		{
			fileManager2.InitArchivesComplete();
		}
		UpdateStatus("Scan complete.");
	}

	private void RefreshMainTreeViewRoot(MainTreeFolder f, bool extra = false)
	{
		string fullPath = f.FullPath;
		string path = f.Path;
		string[] fileSystemEntries = Directory.GetFileSystemEntries(fullPath, "*", SearchOption.AllDirectories);
		Dictionary<string, MainTreeFolder> dictionary = new Dictionary<string, MainTreeFolder>();
		FileManager fileManager = GetFileManager(f);
		string[] array = fileSystemEntries;
		foreach (string text in array)
		{
			string text2 = text.Replace(fullPath, "");
			string filename = text.ToLowerInvariant();
			string text3 = (extra ? text : (f.Game.GamePathPrefix + text2));
			bool flag = File.Exists(text);
			UpdateStatus(text3 + "...");
			MainTreeFolder mainTreeFolder = null;
			MainTreeFolder mainTreeFolder2 = null;
			MainTreeFolder value = null;
			int num = (flag ? text2.LastIndexOf('\\') : text2.Length);
			while (num > 0)
			{
				string text4 = text2.Substring(0, num);
				int num2 = text4.LastIndexOf('\\');
				string name = text4.Substring(num2 + 1);
				bool flag2 = dictionary.TryGetValue(text4, out value);
				if (!flag2)
				{
					value = (dictionary[text4] = CreateRootDirTreeFolder(f.Game, name, path + text4, fullPath + text4));
				}
				if (mainTreeFolder == null)
				{
					mainTreeFolder = value;
				}
				if (mainTreeFolder2 != null)
				{
					value.AddChild(mainTreeFolder2);
				}
				mainTreeFolder2 = value;
				num = text2.LastIndexOf('\\', num - 1);
				if (flag2)
				{
					break;
				}
				if (num < 0)
				{
					f.AddChild(value);
				}
			}
			if (!flag)
			{
				continue;
			}
			if (fileManager != null && fileManager.IsArchive(filename))
			{
				GameArchive archive = fileManager.GetArchive(text, text2);
				if (archive?.AllEntries != null)
				{
					fileManager.RootArchives.Add(archive);
					value = CreateArchiveTreeFolder(f.Game, archive, text3, text);
					RecurseMainTreeViewArchive(fileManager, value, fileManager.AllArchives, extra ? f.Path : null);
					if (mainTreeFolder != null)
					{
						mainTreeFolder.AddChild(value);
					}
					else
					{
						f.AddChild(value);
					}
				}
			}
			else if (mainTreeFolder != null)
			{
				mainTreeFolder.AddFile(text);
			}
			else
			{
				f.AddFile(text);
			}
		}
		AddMainTreeViewRoot(f);
		if (f.Children == null)
		{
			return;
		}
		f.Children.Sort((MainTreeFolder n1, MainTreeFolder n2) => n1.Name.CompareTo(n2.Name));
		foreach (MainTreeFolder child in f.Children)
		{
			AddMainTreeViewNode(child);
		}
	}

	private void RecurseMainTreeViewArchive(FileManager fman, MainTreeFolder f, List<GameArchive> allarchives, string rootpath = null)
	{
		if (rootpath == null)
		{
			rootpath = f.Game.GameFolder + "\\";
		}
		bool flag = !rootpath.StartsWith(f.Game.GameFolder);
		GameArchiveDirectory archiveFolder = f.ArchiveFolder;
		if (archiveFolder != null && archiveFolder.Directories != null)
		{
			foreach (GameArchiveDirectory directory in archiveFolder.Directories)
			{
				string text = rootpath + directory.Path;
				string relpath = (flag ? text : (f.Game.GamePathPrefix + directory.Path));
				MainTreeFolder mainTreeFolder = CreateArchiveDirTreeFolder(f.Game, directory, relpath, text);
				f.AddChild(mainTreeFolder);
				RecurseMainTreeViewArchive(fman, mainTreeFolder, allarchives, rootpath);
			}
		}
		GameArchive archive = f.Archive;
		if (archive == null)
		{
			return;
		}
		allarchives.Add(archive);
		if (archive.Children == null)
		{
			return;
		}
		foreach (GameArchive child in archive.Children)
		{
			string text2 = rootpath + child.Path;
			string relpath2 = (flag ? text2 : (f.Game.GamePathPrefix + child.Path));
			MainTreeFolder mainTreeFolder2 = CreateArchiveTreeFolder(f.Game, child, relpath2, text2);
			f.AddChildToHierarchy(mainTreeFolder2);
			RecurseMainTreeViewArchive(fman, mainTreeFolder2, allarchives, rootpath);
		}
	}

	private void ClearMainTreeView()
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					ClearMainTreeView();
				});
				return;
			}
			GoButton.Enabled = false;
			UpButton.Enabled = false;
			BackButton.Enabled = false;
			ForwardButton.Enabled = false;
			RefreshButton.Enabled = false;
			SearchButton.Enabled = false;
			EditModeButton.Enabled = false;
			MainTreeView.Nodes.Clear();
			MainListView.VirtualListSize = 0;
		}
		catch
		{
		}
	}

	private void AddMainTreeViewRoot(MainTreeFolder f)
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					AddMainTreeViewRoot(f);
				});
				return;
			}
			int icon = (int)f.Icon;
			TreeNode treeNode = MainTreeView.Nodes.Add(f.Path, f.Name, icon, icon);
			treeNode.ToolTipText = f.FullPath;
			treeNode.Tag = f;
			f.TreeNode = treeNode;
		}
		catch
		{
		}
	}

	private void AddMainTreeViewNode(MainTreeFolder f)
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					AddMainTreeViewNode(f);
				});
				return;
			}
			_ = f.Name;
			TreeNode treeNode = f.Parent?.TreeNode;
			RecurseAddMainTreeViewNodes(f, treeNode);
			treeNode.Expand();
		}
		catch
		{
		}
	}

	private void RecurseAddMainTreeViewNodes(MainTreeFolder f, TreeNode parent)
	{
		int icon = (int)f.Icon;
		TreeNode treeNode = ((parent != null) ? parent.Nodes : MainTreeView.Nodes).Add(f.Path, f.Name, icon, icon);
		treeNode.ToolTipText = f.Path;
		treeNode.Tag = f;
		f.TreeNode = treeNode;
		if (f.Children == null)
		{
			return;
		}
		f.Children.Sort((MainTreeFolder n1, MainTreeFolder n2) => n1.Name.CompareTo(n2.Name));
		foreach (MainTreeFolder child in f.Children)
		{
			RecurseAddMainTreeViewNodes(child, treeNode);
		}
	}

	private void MainTreeViewRefreshComplete()
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					MainTreeViewRefreshComplete();
				});
				return;
			}
			string text = StartFolderSetting.GetString();
			if (!FirstRefreshed && !string.IsNullOrEmpty(text))
			{
				Navigate(text);
			}
			else if (CurrentFolder != null)
			{
				if (CurrentFolder.IsSearchResults)
				{
					Search(CurrentFolder.SearchTerm);
				}
				else
				{
					string path = CurrentFolder.Path;
					CurrentFolder = null;
					Navigate(path);
				}
			}
			else if (RootFolders.Count > 0)
			{
				Navigate(RootFolders[0]);
			}
			if (!FirstRefreshed && StartInEditModeSetting.GetBool())
			{
				EnableEditMode(enable: true, warn: false);
			}
			FirstRefreshed = true;
		}
		catch
		{
		}
	}

	private void AddNewFolderTreeNode(MainTreeFolder f)
	{
		if (CurrentFolder != null)
		{
			RecurseAddMainTreeViewNodes(f, CurrentFolder.TreeNode);
			CurrentFolder.AddChild(f);
			RefreshMainListView();
		}
	}

	private MainTreeFolder CreateArchiveTreeFolder(Game game, GameArchive archive, string relpath, string fullpath)
	{
		return new MainTreeFolder
		{
			Archive = archive,
			ArchiveFolder = archive.Root,
			Name = archive.Name,
			Path = relpath,
			FullPath = fullpath,
			Game = game,
			Icon = FileTypeIcon.Archive
		};
	}

	private MainTreeFolder CreateArchiveDirTreeFolder(Game game, GameArchiveDirectory dir, string relpath, string fullpath)
	{
		return new MainTreeFolder
		{
			ArchiveFolder = dir,
			Name = dir.Name,
			Path = relpath,
			FullPath = fullpath,
			Game = game,
			Icon = FileTypeIcon.Folder
		};
	}

	private MainTreeFolder CreateRootDirTreeFolder(Game game, string name, string path, string fullpath)
	{
		return new MainTreeFolder
		{
			Name = name,
			Path = path,
			FullPath = fullpath,
			Game = game,
			Icon = FileTypeIcon.Folder
		};
	}

	private void RenameTreeFolder(MainTreeFolder f, string newname)
	{
		if (f.Parent == null)
		{
			return;
		}
		f.Name = newname;
		f.Path = f.Parent.Path + "\\" + newname.ToLowerInvariant();
		f.FullPath = f.Parent.FullPath + "\\" + newname;
		if (f.TreeNode != null)
		{
			f.TreeNode.Text = newname;
		}
		if (f.Children != null)
		{
			foreach (MainTreeFolder child in f.Children)
			{
				RenameTreeFolder(child, child.Name);
			}
		}
		if (f.ListItems == null)
		{
			return;
		}
		foreach (MainListItem listItem in f.ListItems)
		{
			RenameListItem(listItem, listItem.Name);
		}
	}

	private void RenameListItem(MainListItem i, string newname)
	{
		if (i.Parent == null)
		{
			return;
		}
		i.Name = newname;
		i.Path = i.Parent.Path + "\\" + newname.ToLowerInvariant();
		i.FullPath = i.Parent.FullPath + "\\" + newname;
		if (i.Parent == CurrentFolder)
		{
			int num = CurrentFiles.IndexOf(i);
			if (num >= 0)
			{
				MainListView.RedrawItems(num, num, invalidateOnly: false);
			}
		}
	}

	private void RemoveTreeFolder(MainTreeFolder f)
	{
		if (f.Parent != null)
		{
			f.Parent.Children?.Remove(f);
			if (f.TreeNode != null)
			{
				f.TreeNode.Remove();
			}
		}
	}

	private void RemoveListItem(MainListItem i)
	{
		if (i.Parent != null)
		{
			MainListView.VirtualListSize = 0;
			i.Parent.ListItems?.Remove(i);
			if (i.Parent == CurrentFolder)
			{
				CurrentFiles.Remove(i);
			}
			MainListView.VirtualListSize = CurrentFiles.Count;
		}
	}

	private void EnsureImportedArchive(Game game, GameArchiveEntry entry, GameArchiveDirectory parentfldr)
	{
		if (entry == null || parentfldr == null)
		{
			return;
		}
		GameArchive gameArchive = parentfldr.Archive?.FindChildArchive(entry);
		if (gameArchive == null)
		{
			return;
		}
		string text = game.GameFolder + "\\";
		string fullpath = text + gameArchive.Path;
		string relpath = game.GamePathPrefix + gameArchive.Path;
		if (!GameFileManagers.TryGetValue(game, out var value))
		{
			return;
		}
		MainTreeFolder mainTreeFolder = CreateArchiveTreeFolder(game, gameArchive, relpath, fullpath);
		CurrentFolder.AddChildToHierarchy(mainTreeFolder);
		MainTreeFolder parent = mainTreeFolder.Parent;
		if (parent.Children != null)
		{
			foreach (MainTreeFolder child in parent.Children)
			{
				if (child != mainTreeFolder && child.Path == mainTreeFolder.Path)
				{
					parent.Children.Remove(child);
					child.TreeNode.Remove();
					break;
				}
			}
		}
		RecurseMainTreeViewArchive(value, mainTreeFolder, value.AllArchives, text);
		RecurseAddMainTreeViewNodes(mainTreeFolder, parent.TreeNode);
	}

	private void EnsureImportedFolder(Game game, GameArchiveDirectory entry, GameArchiveDirectory parentfldr)
	{
		if (entry == null || parentfldr == null)
		{
			return;
		}
		string fullpath = string.Concat(game.GameFolder + "\\", entry.Path);
		string relpath = game.GamePathPrefix + entry.Path;
		if (!GameFileManagers.TryGetValue(game, out var _))
		{
			return;
		}
		MainTreeFolder mainTreeFolder = CreateArchiveDirTreeFolder(game, entry, relpath, fullpath);
		CurrentFolder.AddChildToHierarchy(mainTreeFolder);
		if (mainTreeFolder.Parent.TreeNode != null)
		{
			RecurseAddMainTreeViewNodes(mainTreeFolder, mainTreeFolder.Parent.TreeNode);
		}
		foreach (GameArchiveDirectory directory in entry.Directories)
		{
			EnsureImportedFolder(game, directory, entry);
		}
		foreach (GameArchiveFileInfo file in entry.Files)
		{
			EnsureImportedArchive(game, file, entry);
		}
	}

	public void RefreshMainListViewInvoke()
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				RefreshMainListView();
			});
		}
		else
		{
			RefreshMainListView();
		}
	}

	private void RefreshMainListView()
	{
		MainListView.VirtualListSize = 0;
		if (CurrentFolder != null)
		{
			if (!CurrentFolder.IsSearchResults)
			{
				CurrentFolder.ListItems = null;
			}
			CurrentFiles = CurrentFolder.GetListItems();
			if (CurrentFolder.Game != null && GameFileManagers.TryGetValue(CurrentFolder.Game, out var value))
			{
				foreach (MainListItem currentFile in CurrentFiles)
				{
					currentFile.CacheDetails(this, value);
				}
			}
			SortMainListView(SortColumnIndex, SortDirection);
			ShowMainListViewPathColumn(CurrentFolder.IsSearchResults);
		}
		else
		{
			UpdateSelectionUI();
			ShowMainListViewPathColumn(show: false);
		}
	}

	private void SortMainListView(int col, SortOrder dir)
	{
		if (dir == SortOrder.None)
		{
			dir = SortOrder.Ascending;
		}
		SortColumnIndex = col;
		SortDirection = dir;
		MainListView.SetSortIcon(col, dir);
		MainListView.VirtualListSize = 0;
		if (CurrentFiles != null)
		{
			CurrentFiles.Sort((MainListItem i1, MainListItem i2) => i1.SortCompare(i2, col, dir));
			MainListView.VirtualListSize = CurrentFiles.Count;
			UpdateSelectionUI();
		}
	}

	private void ShowMainListViewPathColumn(bool show)
	{
		bool flag = MainPathColumnHeader.Width > 0;
		if (show && !flag)
		{
			MainPathColumnHeader.Width = PreviousPathColumnWidth;
		}
		else if (!show & flag)
		{
			PreviousPathColumnWidth = MainPathColumnHeader.Width;
			MainPathColumnHeader.Width = 0;
			if (SortColumnIndex == 4)
			{
				SortMainListView(0, SortDirection);
			}
		}
	}

	public Game GetOrSelectGame()
	{
		if (GameFileManagers.Count == 1)
		{
			using Dictionary<Game, FileManager>.Enumerator enumerator = GameFileManagers.GetEnumerator();
			if (enumerator.MoveNext())
			{
				return enumerator.Current.Key;
			}
		}
		Form frm = new Form();
		frm.Text = "Select Game";
		frm.Size = new Size(300, 160);
		frm.FormBorderStyle = FormBorderStyle.FixedDialog;
		frm.MinimizeBox = false;
		frm.MaximizeBox = false;
		frm.StartPosition = FormStartPosition.CenterParent;
		Label value = new Label
		{
			AutoSize = true,
			Text = "Please select the game to open a folder for:",
			Location = new Point(10, 10)
		};
		ComboBox comboBox = new ComboBox
		{
			Width = 240,
			Location = new Point(20, 37),
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		foreach (KeyValuePair<Game, FileManager> gameFileManager in GameFileManagers)
		{
			comboBox.Items.Add(gameFileManager.Key);
		}
		Game currentGame = GetCurrentGame();
		if (currentGame != null)
		{
			comboBox.SelectedItem = currentGame;
		}
		else
		{
			comboBox.SelectedIndex = 0;
		}
		Button button = new Button
		{
			Width = 80,
			Height = 23,
			Text = "Ok",
			Location = new Point(190, 90)
		};
		Button button2 = new Button
		{
			Width = 80,
			Height = 23,
			Text = "Cancel",
			Location = new Point(15, 90)
		};
		frm.Controls.Add(value);
		frm.Controls.Add(comboBox);
		frm.Controls.Add(button);
		frm.Controls.Add(button2);
		frm.CancelButton = button2;
		button.Select();
		button.Click += (object? obj, EventArgs e) =>
		{
			frm.DialogResult = DialogResult.OK;
			frm.Close();
		};
		if (frm.ShowDialog(this) == DialogResult.Cancel)
		{
			return null;
		}
		return comboBox.SelectedItem as Game;
	}

	public Game GetCurrentGame()
	{
		if (CurrentFolder == null)
		{
			return null;
		}
		if (CurrentFolder.Game != null)
		{
			return CurrentFolder.Game;
		}
		return null;
	}

	public Game GetFileGame(GameArchiveEntry file)
	{
		if (file.Parent == CurrentFolder.ArchiveFolder && CurrentFolder.Game != null)
		{
			return CurrentFolder.Game;
		}
		if (file.Archive != null)
		{
			string text = file.Archive.GetPhysicalFilePath().ToLowerInvariant();
			foreach (Game game in Games)
			{
				if (game.RequiresGameFolder && game.GameFolder != null && text.StartsWith(game.GameFolder, StringComparison.InvariantCultureIgnoreCase))
				{
					return game;
				}
			}
		}
		return null;
	}

	public FileManager GetFileManager(Game game)
	{
		if (game != null && GameFileManagers.TryGetValue(game, out var value))
		{
			return value;
		}
		return null;
	}

	public FileManager GetFileManager(GameArchiveEntry file)
	{
		return GetFileManager(GetFileGame(file));
	}

	public FileManager GetFileManager(MainListItem item)
	{
		if (item?.Parent?.Game != null)
		{
			return GetFileManager(item.Parent.Game);
		}
		return GetFileManager(item.File);
	}

	public FileManager GetFileManager(MainTreeFolder folder)
	{
		return GetFileManager(folder.Game);
	}

	public FileManager GetCurrentFileManager()
	{
		return GetFileManager(GetCurrentGame());
	}

	public void Navigate(MainTreeFolder f)
	{
		if (!Ready || f == CurrentFolder)
		{
			return;
		}
		if (f.IsSearchResults)
		{
			AddMainTreeViewRoot(f);
			TreeNode treeNode = FindTreeNode(f, null);
			if (treeNode != null)
			{
				MainTreeView.SelectedNode = treeNode;
			}
			{
				foreach (TreeNode node in MainTreeView.Nodes)
				{
					MainTreeFolder mainTreeFolder = node.Tag as MainTreeFolder;
					if (node != treeNode && mainTreeFolder != null && mainTreeFolder.IsSearchResults)
					{
						MainTreeView.Nodes.Remove(node);
						break;
					}
				}
				return;
			}
		}
		List<MainTreeFolder> list = new List<MainTreeFolder>();
		for (MainTreeFolder mainTreeFolder2 = f; mainTreeFolder2 != null; mainTreeFolder2 = mainTreeFolder2.Parent)
		{
			list.Add(mainTreeFolder2);
		}
		TreeNode treeNode3 = null;
		for (int num = list.Count - 1; num >= 0; num--)
		{
			treeNode3 = FindTreeNode(list[num], treeNode3);
		}
		if (treeNode3 != null)
		{
			if (MainTreeView.SelectedNode != treeNode3)
			{
				MainTreeView.SelectedNode = treeNode3;
			}
		}
		else
		{
			Navigate(f.Path);
		}
	}

	public void Navigate(string path)
	{
		if (!Ready)
		{
			return;
		}
		string text = path.ToLowerInvariant().Replace('/', '\\');
		if (CurrentFolder != null && CurrentFolder.Path.ToLowerInvariant() == text)
		{
			return;
		}
		foreach (MainTreeFolder extraRootFolder in ExtraRootFolders)
		{
			MainTreeFolder mainTreeFolder = extraRootFolder.TryFindSubFolder(text);
			if (mainTreeFolder != null)
			{
				Navigate(mainTreeFolder);
				return;
			}
		}
		string[] array = text.Split(new char[1] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
		TreeNode treeNode = MainTreeView.Nodes[0];
		if (!string.IsNullOrEmpty(path))
		{
			string text2 = array[0];
			for (int i = 0; i < MainTreeView.Nodes.Count; i++)
			{
				treeNode = MainTreeView.Nodes[i];
				if (treeNode.Text.ToLowerInvariant() == text2)
				{
					break;
				}
			}
			for (int j = 1; j < array.Length; j++)
			{
				treeNode = FindTreeNode(array[j], treeNode);
			}
		}
		if (treeNode != null)
		{
			if (MainTreeView.SelectedNode != treeNode)
			{
				MainTreeView.SelectedNode = treeNode;
			}
		}
		else
		{
			NavigateFailed(path);
		}
	}

	private void NavigateFailed(string path)
	{
		MessageBoxEx.Show(this, "Unable to navigate to \"" + path + "\".");
	}

	private void NavigateComplete(MainTreeFolder prevFolder)
	{
		UpdateNavigateUI();
		EnsureEditModeWarning();
		if (!HistoryNavigating)
		{
			if (prevFolder != null)
			{
				ForwardSteps.Clear();
				BackSteps.Push(prevFolder);
			}
			UpdateHistoryUI();
		}
		GoButton.Enabled = true;
		RefreshButton.Enabled = true;
		SearchButton.Enabled = true;
		SearchButton.Checked = false;
		SearchFilterButton.Checked = false;
		EditModeButton.Enabled = true;
	}

	public void GoUp(MainTreeFolder toFolder = null)
	{
		MainTreeFolder mainTreeFolder = ((toFolder != null) ? toFolder : CurrentFolder?.Parent);
		if (mainTreeFolder != null)
		{
			Navigate(mainTreeFolder);
		}
	}

	public void GoBack(MainTreeFolder toFolder = null)
	{
		if (BackSteps.Count != 0)
		{
			MainTreeFolder mainTreeFolder = BackSteps.Pop();
			ForwardSteps.Push(CurrentFolder);
			while (toFolder != null && mainTreeFolder != toFolder && BackSteps.Count > 0)
			{
				ForwardSteps.Push(mainTreeFolder);
				mainTreeFolder = BackSteps.Pop();
			}
			HistoryNavigating = true;
			Navigate(mainTreeFolder);
			HistoryNavigating = false;
			UpdateHistoryUI();
		}
	}

	public void GoForward(MainTreeFolder toFolder = null)
	{
		if (ForwardSteps.Count != 0)
		{
			MainTreeFolder mainTreeFolder = ForwardSteps.Pop();
			BackSteps.Push(CurrentFolder);
			while (toFolder != null && mainTreeFolder != toFolder && ForwardSteps.Count > 0)
			{
				BackSteps.Push(mainTreeFolder);
				mainTreeFolder = ForwardSteps.Pop();
			}
			HistoryNavigating = true;
			Navigate(mainTreeFolder);
			HistoryNavigating = false;
			UpdateHistoryUI();
		}
	}

	private void UpdateNavigateUI()
	{
		UpButton.DropDownItems.Clear();
		MainTreeFolder mainTreeFolder = CurrentFolder?.Parent;
		int num = 0;
		while (mainTreeFolder != null)
		{
			ToolStripItem toolStripItem = UpButton.DropDownItems.Add(mainTreeFolder.GetToolText());
			toolStripItem.Tag = mainTreeFolder;
			toolStripItem.Click += UpListButton_Click;
			mainTreeFolder = mainTreeFolder.Parent;
			if (num >= 10)
			{
				break;
			}
		}
		UpButton.Enabled = UpButton.DropDownItems.Count > 0;
	}

	private void UpdateHistoryUI()
	{
		BackButton.DropDownItems.Clear();
		ForwardButton.DropDownItems.Clear();
		int num = 0;
		foreach (MainTreeFolder backStep in BackSteps)
		{
			ToolStripItem toolStripItem = BackButton.DropDownItems.Add(backStep.GetToolText());
			toolStripItem.Tag = backStep;
			toolStripItem.Click += BackListButton_Click;
			num++;
			if (num >= 10)
			{
				break;
			}
		}
		num = 0;
		foreach (MainTreeFolder forwardStep in ForwardSteps)
		{
			ToolStripItem toolStripItem2 = ForwardButton.DropDownItems.Add(forwardStep.GetToolText());
			toolStripItem2.Tag = forwardStep;
			toolStripItem2.Click += ForwardListButton_Click;
			num++;
			if (num >= 10)
			{
				break;
			}
		}
		BackButton.Enabled = BackSteps.Count > 0;
		ForwardButton.Enabled = ForwardSteps.Count > 0;
	}

	private void UpdateSelectionUI()
	{
		int virtualListSize = MainListView.VirtualListSize;
		int count = MainListView.SelectedIndices.Count;
		string text = virtualListSize + " item" + ((virtualListSize != 1) ? "s" : "") + " shown";
		bool enabled = false;
		bool flag = false;
		bool flag2 = CurrentFolder?.IsSearchResults ?? false;
		bool flag3 = false;
		bool visible = false;
		bool flag4 = false;
		bool flag5 = false;
		bool visible2 = EditMode && !flag2;
		bool enabled2 = EditMode && CopiedFiles.Count > 0;
		if (count != 0)
		{
			long num = 0L;
			if (CurrentFiles != null)
			{
				foreach (int selectedIndex in MainListView.SelectedIndices)
				{
					if (selectedIndex >= 0 && selectedIndex < CurrentFiles.Count)
					{
						MainListItem mainListItem = CurrentFiles[selectedIndex];
						if (mainListItem.Folder == null || mainListItem.Folder.Archive != null)
						{
							num += mainListItem.FileSize;
						}
						enabled = true;
						flag = flag || mainListItem.Folder == null;
						flag3 = flag3 || CanViewFile(mainListItem);
						flag4 = flag4 || CanAnalyze(mainListItem);
						flag5 = flag5 || CanExportXml(mainListItem);
						visible = EditMode && !flag2;
					}
				}
			}
			text = text + ", " + count + " selected";
			if (num > 0)
			{
				text = text + ", " + TextUtil.GetBytesReadable(num);
			}
		}
		UpdateStatus(text);
		EditViewMenu.Enabled = flag3;
		EditViewHexMenu.Enabled = flag;
		EditViewAnalysisMenu.Visible = flag4;
		EditExportXmlMenu.Enabled = flag5;
		EditExtractRawMenu.Enabled = flag;
		EditImportRawMenu.Visible = visible2;
		EditImportXmlMenu.Visible = visible2;
		EditImportMenuSeparator.Visible = visible2;
		EditCopyMenu.Enabled = flag;
		EditCopyPathMenu.Enabled = enabled;
		EditPasteMenu.Enabled = enabled2;
		EditPasteMenu.Visible = EditMode;
		EditRenameMenu.Visible = visible;
		EditDeleteMenu.Visible = visible;
		EditEditModeMenuSeparator.Visible = visible;
	}

	private TreeNode FindTreeNode(MainTreeFolder f, TreeNode parent)
	{
		foreach (TreeNode item in (parent != null) ? parent.Nodes : MainTreeView.Nodes)
		{
			if (item.Tag == f)
			{
				return item;
			}
		}
		return null;
	}

	private TreeNode FindTreeNode(string text, TreeNode parent)
	{
		foreach (TreeNode item in (parent != null) ? parent.Nodes : MainTreeView.Nodes)
		{
			if (item.Text.ToLowerInvariant() == text)
			{
				return item;
			}
		}
		return null;
	}

	private Form FindExistingForm(GameArchiveFileInfo e)
	{
		if (e == null)
		{
			return null;
		}
		FormCollection openForms = Application.OpenForms;
		string text = e.Path.ToLowerInvariant();
		foreach (object item in openForms)
		{
			HexForm hexForm = item as HexForm;
			if (hexForm?.FileEntry == e)
			{
				return hexForm;
			}
			MetaForm metaForm = item as MetaForm;
			if (metaForm?.FileEntry == e)
			{
				return metaForm;
			}
			if (metaForm?.FileEntry?.Path?.ToLowerInvariant() == text)
			{
				return metaForm;
			}
			PreviewForm previewForm = item as PreviewForm;
			if (previewForm == null || !previewForm.PreviewMode)
			{
				if (previewForm?.FileEntry == e)
				{
					return previewForm;
				}
				TextureForm textureForm = item as TextureForm;
				if (textureForm?.FileEntry == e)
				{
					return textureForm;
				}
			}
		}
		return null;
	}

	private bool CanViewFile(MainListItem item)
	{
		if (item == null)
		{
			return false;
		}
		if (item.FileType == null)
		{
			return false;
		}
		FileTypeAction defaultAction = item.FileType.DefaultAction;
		if (defaultAction != FileTypeAction.ViewHex && (uint)(defaultAction - 1) <= 4u)
		{
			return true;
		}
		return false;
	}

	private bool CanAnalyze(MainListItem item)
	{
		if (item == null)
		{
			return false;
		}
		if (item.FileType == null)
		{
			return false;
		}
		return item.FileType.CanAnalyze;
	}

	private bool CanExportXml(MainListItem item)
	{
		if (item == null)
		{
			return false;
		}
		if (item.FileType == null)
		{
			return false;
		}
		return item.FileType.XmlConvertible;
	}

	private bool ExportXmlNeedsFolder(MainListItem item)
	{
		if (item == null)
		{
			return false;
		}
		if (item.FileType == null)
		{
			return false;
		}
		return item.FileType.XmlExportNeedsFolder;
	}

	private void ViewSelected()
	{
		for (int i = 0; i < MainListView.SelectedIndices.Count; i++)
		{
			int num = MainListView.SelectedIndices[i];
			if (num >= 0 && num < CurrentFiles.Count)
			{
				MainListItem mainListItem = CurrentFiles[num];
				if (mainListItem.Folder == null)
				{
					View(mainListItem);
				}
			}
		}
	}

	private void ViewSelectedHex()
	{
		for (int i = 0; i < MainListView.SelectedIndices.Count; i++)
		{
			int num = MainListView.SelectedIndices[i];
			if (num >= 0 && num < CurrentFiles.Count)
			{
				MainListItem mainListItem = CurrentFiles[num];
				if (mainListItem.Folder == null)
				{
					ViewHex(mainListItem);
				}
			}
		}
	}

	private void ViewSelectedAnalysis()
	{
		for (int i = 0; i < MainListView.SelectedIndices.Count; i++)
		{
			int num = MainListView.SelectedIndices[i];
			if (num >= 0 && num < CurrentFiles.Count)
			{
				MainListItem mainListItem = CurrentFiles[num];
				if (mainListItem.Folder == null)
				{
					ViewAnalysis(mainListItem);
				}
			}
		}
	}

	public void View(MainListItem item)
	{
		try
		{
			Form form = FindExistingForm(item?.File);
			if (form != null)
			{
				form.Focus();
				return;
			}
			if (item.File != null && GetFileManager(item) is INativeClipProvider clips && clips.IsClipDictionary(item.File))
			{
				OpenAnimationViewer(GetFileManager(item), item.File);
				return;
			}
			byte[] data = null;
			string name = "";
			string path = "";
			if (item.File != null)
			{
				if (item.File.Archive == null)
				{
					return;
				}
				data = item.File.Archive.ExtractFile(item.File);
				name = item.Name;
				path = item.FullPath;
			}
			else if (!string.IsNullOrEmpty(item.FullPath))
			{
				data = File.ReadAllBytes(item.FullPath);
				name = new FileInfo(item.FullPath).Name;
				path = item.FullPath;
			}
			if (data != null)
			{
				FileTypeInfo fileType = item.FileType;
				GameArchiveFileInfo gameArchiveFileInfo = item.File;
				if (gameArchiveFileInfo == null)
				{
					gameArchiveFileInfo = CreateFileEntry(item, name, path, ref data);
				}
				switch (fileType.DefaultAction)
				{
				case FileTypeAction.ViewText:
					ViewText(item, name, path, data, gameArchiveFileInfo);
					break;
				case FileTypeAction.ViewXml:
					ViewXml(item, name, path, data, gameArchiveFileInfo);
					break;
				case FileTypeAction.ViewModels:
					ViewModels(item, name, path, data, gameArchiveFileInfo);
					break;
				case FileTypeAction.ViewTextures:
					ViewTextures(item, name, path, data, gameArchiveFileInfo);
					break;
				case FileTypeAction.ViewAudio:
					ViewAudio(item, name, path, data, gameArchiveFileInfo);
					break;
				case FileTypeAction.ViewScript:
					ViewScript(item, name, path, data, gameArchiveFileInfo);
					break;
				default:
					ViewHex(item, name, path, data, gameArchiveFileInfo);
					break;
				}
			}
		}
		catch (Exception ex)
		{
			UpdateErrorLog(ex.ToString());
		}
	}

	private void ViewHex(MainListItem item)
	{
		try
		{
			byte[] array = null;
			string name = "";
			string path = "";
			if (item.File != null)
			{
				if (item.File.Archive == null)
				{
					return;
				}
				array = item.File.Archive.ExtractFile(item.File);
				name = item.Name;
				path = item.FullPath;
			}
			else if (!string.IsNullOrEmpty(item.FullPath))
			{
				array = File.ReadAllBytes(item.FullPath);
				name = new FileInfo(item.FullPath).Name;
				path = item.FullPath;
			}
			if (array != null)
			{
				ViewHex(item, name, path, array, item.File);
			}
		}
		catch (Exception ex)
		{
			UpdateErrorLog(ex.ToString());
		}
	}

	private void ViewHex(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		HexForm hexForm = new HexForm();
		hexForm.Show();
		hexForm.LoadData(name, path, data, e);
	}

	private void ViewXml(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		try
		{
			FileManager fileManager = GetFileManager(item);
			string xml = fileManager.ConvertToXml(e, data, out var newfilename, out var infoObject);
			MetaForm metaForm = new MetaForm(this);
			metaForm.Show();
			metaForm.LoadXml(e, xml, newfilename, fileManager, infoObject);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ViewText(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		try
		{
			FileManager fileManager = GetFileManager(item);
			string text = fileManager.ConvertToText(e, data, out var newfilename);
			MetaForm metaForm = new MetaForm(this);
			metaForm.Show();
			metaForm.LoadText(e, text, newfilename, fileManager);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ViewModels(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		try
		{
			FileManager fileManager = GetFileManager(item);
			PiecePack piecePack = fileManager.LoadPiecePack(e, data, loadDependencies: true);
			if (piecePack != null)
			{
				PreviewForm previewForm = new PreviewForm(this, previewMode: false);
				previewForm.Show();
				previewForm.LoadPiecePack(piecePack, fileManager);
				return;
			}
			FileTypeInfo fileType = item.FileType;
			if (fileType != null && fileType.XmlConvertible)
			{
				ViewXml(item, name, path, data, e);
			}
			else
			{
				ViewHex(item, name, path, data, e);
			}
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ViewTextures(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		try
		{
			FileManager fileManager = GetFileManager(item);
			TexturePack texturePack = fileManager.LoadTexturePackForViewer(e, data);
			TextureForm textureForm = new TextureForm(this, inspectionOnly: texturePack?.LoadViewerSlice != null);
			if (texturePack != null)
			{
				textureForm.Show();
				textureForm.LoadTexturePack(texturePack, fileManager);
				return;
			}
			FileTypeInfo fileType = item.FileType;
			if (fileType != null && fileType.XmlConvertible)
			{
				ViewXml(item, name, path, data, e);
			}
			else
			{
				ViewHex(item, name, path, data, e);
			}
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ViewScript(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		try
		{
			FileManager fileManager = GetFileManager(item);
			ScriptDocument script = fileManager.LoadScript(e, data);
			if (script == null)
			{
				ViewHex(item, name, path, data, e);
				return;
			}
			ScriptViewerForm form = NewScriptViewer(fileManager);
			form.Show(this);
			form.AddScript(script);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex is InvalidDataException ? ex.Message : ex.ToString());
		}
	}

	private static ScriptViewerForm NewScriptViewer(FileManager fileManager) =>
		new ScriptViewerForm(fileManager == null ? null : (string path) =>
		{
			byte[] bytes = File.ReadAllBytes(path);
			return fileManager.LoadScript(fileManager.CreateFileEntry(Path.GetFileName(path), path, ref bytes), bytes);
		}, fileManager);

	private void ViewAudio(MainListItem item, string name, string path, byte[] data, GameArchiveFileInfo e)
	{
		try
		{
			AudioPack audioPack = GetFileManager(item).LoadAudioPack(e, data);
			if (audioPack == null)
			{
				ViewHex(item, name, path, data, e);
				return;
			}
			AudioForm audioForm = new AudioForm();
			audioForm.Show(this);
			audioForm.LoadPack(audioPack, name);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ViewAnalysis(MainListItem item)
	{
		try
		{
			FileManager fileManager = GetFileManager(item);
			GameArchiveFileInfo file = item.File;
			byte[] data = null;
			string text = "";
			if (item.File != null)
			{
				if (item.File.Archive == null)
				{
					return;
				}
				data = item.File.Archive.ExtractFile(item.File);
				text = item.Name;
			}
			else if (!string.IsNullOrEmpty(item.FullPath))
			{
				data = File.ReadAllBytes(item.FullPath);
				text = new FileInfo(item.FullPath).Name;
				file = fileManager.CreateFileEntry(text, item.FullPath, ref data);
			}
			object info = fileManager.AnalyzeFile(file, data);
			InfoForm infoForm = new InfoForm();
			infoForm.Show();
			infoForm.LoadInfo(text, info, "Analysis");
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ExportXml()
	{
		bool flag = false;
		if (MainListView.SelectedIndices.Count == 1)
		{
			int num = MainListView.SelectedIndices[0];
			if (num < 0 || num >= CurrentFiles.Count)
			{
				return;
			}
			MainListItem item = CurrentFiles[num];
			flag = ExportXmlNeedsFolder(item);
		}
		if (MainListView.SelectedIndices.Count == 1 && !flag)
		{
			int num2 = MainListView.SelectedIndices[0];
			if (num2 < 0 || num2 >= CurrentFiles.Count)
			{
				return;
			}
			MainListItem mainListItem = CurrentFiles[num2];
			if (mainListItem.Folder == null)
			{
				doExport(mainListItem, "", (string error) =>
				{
					MessageBoxEx.Show(this, error);
				});
			}
			return;
		}
		string text = SelectFolder();
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		StringBuilder errors = new StringBuilder();
		for (int num3 = 0; num3 < MainListView.SelectedIndices.Count; num3++)
		{
			int num4 = MainListView.SelectedIndices[num3];
			if (num4 < 0 || num4 >= CurrentFiles.Count)
			{
				continue;
			}
			MainListItem mainListItem2 = CurrentFiles[num4];
			if (mainListItem2.Folder == null)
			{
				doExport(mainListItem2, text, (string error) =>
				{
					errors.AppendLine(error);
				});
			}
		}
		string text2 = errors.ToString();
		if (!string.IsNullOrEmpty(text2))
		{
			MessageBoxEx.Show(this, "Errors were encountered:\n" + text2);
		}
		void doExport(MainListItem file, string folderpath, Action<string> errorAction)
		{
			if (CanExportXml(file))
			{
				byte[] data = GetFileData(file);
				if (data == null)
				{
					errorAction("Unable to extract file: " + file.Path);
				}
				else
				{
					string newfilename = null;
					GameArchiveFileInfo gameArchiveFileInfo = file?.File;
					if (gameArchiveFileInfo == null)
					{
						string name = new FileInfo(file.FullPath).Name;
						gameArchiveFileInfo = CreateFileEntry(file, name, file.FullPath, ref data);
					}
					FileManager fileManager = GetFileManager(file);
					string text3;
					try
					{
						text3 = fileManager.ConvertToXml(gameArchiveFileInfo, data, out newfilename, out var _, folderpath);
					}
					catch (Exception ex)
					{
						errorAction("Unable to convert file to XML: " + file.Path + "\n" + ex.Message);
						return;
					}
					if (string.IsNullOrEmpty(text3))
					{
						errorAction("Unable to convert file to XML: " + file.Path);
					}
					else
					{
						if (!string.IsNullOrEmpty(folderpath))
						{
							string text4 = folderpath + newfilename;
							try
							{
								File.WriteAllText(text4, text3);
								return;
							}
							catch (Exception ex2)
							{
								errorAction("Error saving file " + text4 + ":\n" + ex2.ToString());
								return;
							}
						}
						SaveFileDialog.FileName = newfilename;
						if (SaveFileDialog.ShowDialog() == DialogResult.OK)
						{
							string fileName = SaveFileDialog.FileName;
							try
							{
								File.WriteAllText(fileName, text3);
							}
							catch (Exception ex3)
							{
								errorAction("Error saving file " + fileName + ":\n" + ex3.ToString());
							}
						}
					}
				}
			}
		}
	}

	private void ExtractRaw()
	{
		if (MainListView.SelectedIndices.Count == 1)
		{
			int num = MainListView.SelectedIndices[0];
			if (num < 0 || num >= CurrentFiles.Count)
			{
				return;
			}
			MainListItem mainListItem = CurrentFiles[num];
			if (mainListItem.Folder != null && mainListItem.Folder.Archive == null)
			{
				return;
			}
			byte[] fileData = GetFileData(mainListItem, compressed: true);
			if (fileData == null)
			{
				MessageBoxEx.Show(this, "Unable to extract file: " + mainListItem.Path);
				return;
			}
			SaveFileDialog.FileName = mainListItem.Name;
			if (SaveFileDialog.ShowDialog() != DialogResult.OK)
			{
				return;
			}
			string fileName = SaveFileDialog.FileName;
			try
			{
				File.WriteAllBytes(fileName, fileData);
				return;
			}
			catch (Exception ex)
			{
				MessageBoxEx.Show(this, "Error saving file " + fileName + ":\n" + ex.ToString());
				return;
			}
		}
		string text = SelectFolder();
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < MainListView.SelectedIndices.Count; i++)
		{
			int num2 = MainListView.SelectedIndices[i];
			if (num2 < 0 || num2 >= CurrentFiles.Count)
			{
				continue;
			}
			MainListItem mainListItem2 = CurrentFiles[num2];
			if (mainListItem2.Folder != null && mainListItem2.Folder.Archive == null)
			{
				continue;
			}
			string text2 = text + mainListItem2.Name;
			try
			{
				byte[] fileData2 = GetFileData(mainListItem2, compressed: true);
				if (fileData2 == null)
				{
					stringBuilder.AppendLine("Unable to extract file: " + mainListItem2.Path);
				}
				else
				{
					File.WriteAllBytes(text2, fileData2);
				}
			}
			catch (Exception ex2)
			{
				stringBuilder.AppendLine("Error saving file " + text2 + ":\n" + ex2.ToString());
			}
		}
		string text3 = stringBuilder.ToString();
		if (!string.IsNullOrEmpty(text3))
		{
			MessageBoxEx.Show(this, "Errors were encountered:\n" + text3);
		}
	}

	private void ExtractUncompressed()
	{
		if (MainListView.SelectedIndices.Count == 1)
		{
			int num = MainListView.SelectedIndices[0];
			if (num < 0 || num >= CurrentFiles.Count)
			{
				return;
			}
			MainListItem mainListItem = CurrentFiles[num];
			if (mainListItem.Folder != null)
			{
				return;
			}
			byte[] fileData = GetFileData(mainListItem);
			if (fileData == null)
			{
				MessageBoxEx.Show(this, "Unable to extract file: " + mainListItem.Path);
				return;
			}
			SaveFileDialog.FileName = mainListItem.Name;
			if (SaveFileDialog.ShowDialog() != DialogResult.OK)
			{
				return;
			}
			string fileName = SaveFileDialog.FileName;
			try
			{
				File.WriteAllBytes(fileName, fileData);
				return;
			}
			catch (Exception ex)
			{
				MessageBoxEx.Show(this, "Error saving file " + fileName + ":\n" + ex.ToString());
				return;
			}
		}
		string text = SelectFolder();
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < MainListView.SelectedIndices.Count; i++)
		{
			int num2 = MainListView.SelectedIndices[i];
			if (num2 < 0 || num2 >= CurrentFiles.Count)
			{
				continue;
			}
			MainListItem mainListItem2 = CurrentFiles[num2];
			if (mainListItem2.Folder != null)
			{
				continue;
			}
			string text2 = text + mainListItem2.Name;
			byte[] fileData2 = GetFileData(mainListItem2);
			if (fileData2 == null)
			{
				stringBuilder.AppendLine("Unable to extract file: " + mainListItem2.Path);
				continue;
			}
			try
			{
				File.WriteAllBytes(text2, fileData2);
			}
			catch (Exception ex2)
			{
				stringBuilder.AppendLine("Error saving file " + text2 + ":\n" + ex2.ToString());
			}
		}
		string text3 = stringBuilder.ToString();
		if (!string.IsNullOrEmpty(text3))
		{
			MessageBoxEx.Show(this, "Errors were encountered:\n" + text3);
		}
	}

	private void ExtractAll()
	{
		if (CurrentFiles == null)
		{
			return;
		}
		string text = SelectFolder();
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (MainListItem currentFile in CurrentFiles)
		{
			if (currentFile.Folder != null && currentFile.Folder.Archive == null)
			{
				continue;
			}
			string text2 = text + currentFile.Name;
			try
			{
				byte[] fileData = GetFileData(currentFile, compressed: true);
				if (fileData == null)
				{
					stringBuilder.AppendLine("Unable to extract file: " + currentFile.Path);
				}
				else
				{
					File.WriteAllBytes(text2, fileData);
				}
			}
			catch (Exception ex)
			{
				stringBuilder.AppendLine("Error saving file " + text2 + ":\n" + ex.ToString());
			}
		}
		string text3 = stringBuilder.ToString();
		if (!string.IsNullOrEmpty(text3))
		{
			MessageBoxEx.Show(this, "Errors were encountered:\n" + text3);
		}
	}

	private void NewFolder()
	{
		if (CurrentFolder == null)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if (currentFolder != null && currentFolder.IsSearchResults)
		{
			return;
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null)
		{
			return;
		}
		string text = Prompt.ShowDialog(this, "Enter a name for the new folder:", "Create folder", "folder");
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		string[] array = text.Split(new char[2] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
		GameArchiveDirectory gameArchiveDirectory = null;
		MainTreeFolder mainTreeFolder = null;
		MainTreeFolder mainTreeFolder2 = null;
		string text2 = fileManager.Folder + "\\";
		string text3 = "";
		bool flag = false;
		string text4 = CurrentFolder.FullPath;
		if (string.IsNullOrEmpty(text4))
		{
			text4 = "";
		}
		if (!text4.EndsWith("\\"))
		{
			text4 += "\\";
		}
		if (text4.StartsWith(text2, StringComparison.InvariantCultureIgnoreCase))
		{
			text4 = text4.Substring(text2.Length);
		}
		else
		{
			bool flag2 = false;
			foreach (MainTreeFolder extraRootFolder in ExtraRootFolders)
			{
				if (extraRootFolder.TryFindSubFolder(text4) != null)
				{
					text2 = extraRootFolder.Path;
					text4 = text4.Substring(text2.Length);
					flag2 = true;
					flag = true;
					break;
				}
			}
			if (!flag2)
			{
				MessageBoxEx.Show(this, "Error: Couldn't determine new folder path!");
				return;
			}
		}
		string[] array2 = array;
		foreach (string text5 in array2)
		{
			if (!IsFilenameOk(text5))
			{
				break;
			}
			text3 += text5;
			string text6 = text4 + text3.ToLowerInvariant();
			string text7 = text2 + text6;
			string text8 = (flag ? text7 : (currentGame.GamePathPrefix + text6));
			try
			{
				if (CurrentFolder.ArchiveFolder != null)
				{
					if (!EnsureArchiveEditable())
					{
						return;
					}
					gameArchiveDirectory = fileManager.CreateDirectory(gameArchiveDirectory ?? CurrentFolder.ArchiveFolder, text5);
					MainTreeFolder mainTreeFolder3 = CreateArchiveDirTreeFolder(currentGame, gameArchiveDirectory, text8, text7);
					if (mainTreeFolder == null)
					{
						mainTreeFolder = mainTreeFolder3;
						mainTreeFolder2 = mainTreeFolder3;
					}
					else
					{
						mainTreeFolder2.AddChild(mainTreeFolder3);
						mainTreeFolder2 = mainTreeFolder3;
					}
				}
				else
				{
					if (Directory.Exists(text7))
					{
						throw new Exception("Folder " + text7 + " already exists!");
					}
					Directory.CreateDirectory(text7);
					MainTreeFolder mainTreeFolder4 = CreateRootDirTreeFolder(currentGame, text5, text8, text7);
					if (mainTreeFolder == null)
					{
						mainTreeFolder = mainTreeFolder4;
						mainTreeFolder2 = mainTreeFolder4;
					}
					else
					{
						mainTreeFolder2.AddChild(mainTreeFolder4);
						mainTreeFolder2 = mainTreeFolder4;
					}
				}
			}
			catch (Exception ex)
			{
				MessageBoxEx.Show(this, "Error creating new folder: " + ex.Message, "Unable to create new folder");
				return;
			}
			text3 += "\\";
		}
		if (mainTreeFolder != null)
		{
			AddNewFolderTreeNode(mainTreeFolder);
		}
	}

	private void NewArchive()
	{
		if (CurrentFolder == null)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if (currentFolder != null && currentFolder.IsSearchResults)
		{
			return;
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null)
		{
			return;
		}
		string archiveTypeName = fileManager.ArchiveTypeName;
		string archiveExtension = fileManager.ArchiveExtension;
		string text = Prompt.ShowDialog(this, "Enter a name for the new archive:", "Create " + archiveTypeName + " archive", "new");
		if (string.IsNullOrEmpty(text) || !IsFilenameOk(text))
		{
			return;
		}
		if (!text.ToLowerInvariant().EndsWith(archiveExtension))
		{
			text += archiveExtension;
		}
		GameArchive gameArchive;
		try
		{
			if (CurrentFolder.ArchiveFolder != null)
			{
				if (!EnsureArchiveEditable())
				{
					return;
				}
				gameArchive = fileManager.CreateArchive(CurrentFolder.ArchiveFolder, text);
			}
			else
			{
				string text2 = (string.IsNullOrEmpty(CurrentFolder.FullPath) ? "" : (CurrentFolder.FullPath + "\\"));
				string text3 = text.ToLowerInvariant();
				string text4 = fileManager.Folder + "\\";
				if (text2.StartsWith(text4, StringComparison.InvariantCultureIgnoreCase))
				{
					text3 = text2.Substring(text4.Length) + text3;
				}
				else
				{
					MainTreeFolder mainTreeFolder = CurrentFolder;
					while (mainTreeFolder.Parent != null)
					{
						text3 = mainTreeFolder.Name + "\\" + text3;
						mainTreeFolder = mainTreeFolder.Parent;
					}
					if (mainTreeFolder == null)
					{
						throw new Exception("Unable to find root for new archive! BUG!");
					}
					text4 = mainTreeFolder.FullPath;
				}
				gameArchive = fileManager.CreateArchive(text4, text3);
			}
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, "Error creating archive: " + ex.Message, "Unable to create new archive");
			return;
		}
		if (gameArchive != null)
		{
			string text5 = fileManager.Folder + "\\" + gameArchive.Path;
			string relpath = currentGame.GamePathPrefix + gameArchive.Path;
			if (CurrentFolder?.GetRoot()?.IsExtraFolder == true)
			{
				text5 = gameArchive.FilePath;
				relpath = text5;
			}
			MainTreeFolder f = CreateArchiveTreeFolder(currentGame, gameArchive, relpath, text5);
			RecurseMainTreeViewArchive(fileManager, f, fileManager.AllArchives);
			AddNewFolderTreeNode(f);
		}
	}

	private void NewFile(FileCreateInfo info)
	{
		if (CurrentFolder == null)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if (currentFolder != null && currentFolder.IsSearchResults)
		{
			return;
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null)
		{
			return;
		}
		string typeName = info.TypeName;
		string name = info.FileType.Name;
		string extension = info.FileType.Extension;
		if (info.Create == null)
		{
			return;
		}
		string text = Prompt.ShowDialog(this, "Enter a name for the new " + typeName + " file:", "Create " + typeName + " (" + name + ")", "new");
		if (string.IsNullOrEmpty(text) || !IsFilenameOk(text))
		{
			return;
		}
		if (!text.ToLowerInvariant().EndsWith(extension))
		{
			text += extension;
		}
		byte[] array = info.Create(text);
		if (array == null)
		{
			return;
		}
		if (CurrentFolder.ArchiveFolder != null)
		{
			fileManager.CreateFile(CurrentFolder.ArchiveFolder, text, array);
		}
		else
		{
			string text2 = Path.Combine(CurrentFolder.FullPath, text);
			if (File.Exists(text2) && MessageBoxEx.Show(this, "File " + text2 + " already exists.\nWould you like to replace it?", "Confirm overwrite file", MessageBoxButtons.YesNo) == DialogResult.No)
			{
				return;
			}
			File.WriteAllBytes(text2, array);
			CurrentFolder.EnsureFile(text2);
		}
		RefreshMainListView();
	}

	private void ImportXmlDialog()
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if ((currentFolder == null || !currentFolder.IsSearchResults) && EnsureCurrentFolderEditable() && (EnsureArchiveEditable() || CurrentFolder.ArchiveFolder == null))
		{
			OpenFileDialog.Filter = "XML Files|*.xml";
			if (OpenFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				ImportXml(OpenFileDialog.FileNames, checkEditable: false);
			}
		}
	}

	private void ImportXml(string[] fpaths, bool checkEditable = true, Dictionary<string, GameArchiveDirectory> dirdict = null)
	{
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null || !EnsureCurrentFolderEditable() || (checkEditable && !EnsureArchiveEditable() && CurrentFolder.ArchiveFolder != null))
		{
			return;
		}
		foreach (string text in fpaths)
		{
			try
			{
				if (!File.Exists(text))
				{
					continue;
				}
				string text2 = new FileInfo(text).Name;
				string text3 = text2.ToLowerInvariant();
				string filename = text3;
				string text4 = text;
				if (!text3.EndsWith(".xml"))
				{
					MessageBoxEx.Show(this, text2 + ": Not an XML file!", "Cannot import XML");
					continue;
				}
				byte[] array = null;
				string text5 = "XML";
				if (text3.IndexOf('.') == text3.LastIndexOf('.'))
				{
					array = File.ReadAllBytes(text);
				}
				else
				{
					int trimlength = 4;
					text5 = fileManager.GetXmlFormatName(text3, out trimlength);
					text2 = text2.Substring(0, text2.Length - trimlength);
					text3 = text3.Substring(0, text3.Length - trimlength);
					text4 = text4.Substring(0, text4.Length - trimlength);
					text4 = Path.Combine(Path.GetDirectoryName(text4), Path.GetFileNameWithoutExtension(text4));
					string xml = File.ReadAllText(text);
					array = fileManager.ConvertFromXml(xml, filename, text4);
				}
				if (array != null)
				{
					if (CurrentFolder.ArchiveFolder != null)
					{
						GameArchiveDirectory dir = CurrentFolder.ArchiveFolder;
						if (dirdict != null && dirdict.ContainsKey(text))
						{
							dir = dirdict[text];
						}
						fileManager.CreateFile(dir, text2, array);
					}
					else if (!string.IsNullOrEmpty(CurrentFolder.FullPath))
					{
						string text6 = Path.Combine(CurrentFolder.FullPath, text2);
						File.WriteAllBytes(text6, array);
						CurrentFolder.EnsureFile(text6);
					}
				}
				else
				{
					MessageBoxEx.Show(this, text2 + ": Schema not supported.", "Cannot import " + text5);
				}
			}
			catch (Exception ex)
			{
				MessageBoxEx.Show(this, ex.Message, "Unable to import file");
			}
		}
		RefreshMainListView();
	}

	private void ImportRaw()
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if ((currentFolder == null || !currentFolder.IsSearchResults) && (EnsureArchiveEditable() || CurrentFolder.ArchiveFolder == null))
		{
			OpenFileDialog.Filter = string.Empty;
			if (OpenFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				string[] fileNames = OpenFileDialog.FileNames;
				ImportRaw(fileNames, checkEditable: false);
			}
		}
	}

	private void ImportRaw(string[] fpaths, bool checkEditable = true, Dictionary<string, GameArchiveDirectory> dirdict = null)
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if (currentFolder != null && currentFolder.IsSearchResults)
		{
			return;
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null || !EnsureCurrentFolderEditable() || (checkEditable && !EnsureArchiveEditable() && CurrentFolder.ArchiveFolder != null))
		{
			return;
		}
		foreach (string text in fpaths)
		{
			try
			{
				if (!File.Exists(text))
				{
					continue;
				}
				FileInfo fileInfo = new FileInfo(text);
				string name = fileInfo.Name;
				if (fileInfo.Length > 1073741823)
				{
					MessageBoxEx.Show(this, "File " + name + " is too big! Max 1GB supported.", "Unable to import file");
					continue;
				}
				Cursor = Cursors.WaitCursor;
				byte[] array = File.ReadAllBytes(text);
				if (CurrentFolder.ArchiveFolder != null)
				{
					GameArchiveDirectory gameArchiveDirectory = CurrentFolder.ArchiveFolder;
					if (dirdict != null && dirdict.ContainsKey(text))
					{
						gameArchiveDirectory = dirdict[text];
					}
					GameArchiveFileInfo entry = fileManager.CreateFile(gameArchiveDirectory, name, array);
					EnsureImportedArchive(currentGame, entry, gameArchiveDirectory);
				}
				else
				{
					string text2 = Path.Combine(CurrentFolder.FullPath, name);
					File.WriteAllBytes(text2, array);
					CurrentFolder.EnsureFile(text2);
				}
				Cursor = Cursors.Default;
			}
			catch (Exception ex)
			{
				MessageBoxEx.Show(this, ex.Message, "Unable to import file");
			}
		}
		RefreshMainListView();
	}

	private void ImportFolderStructure(string[] fpaths, List<string> filelist, Dictionary<string, GameArchiveDirectory> dirdict)
	{
		if (filelist == null)
		{
			filelist = new List<string>();
		}
		if (dirdict == null)
		{
			dirdict = new Dictionary<string, GameArchiveDirectory>();
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null || !EnsureCurrentFolderEditable() || (!EnsureArchiveEditable() && CurrentFolder.ArchiveFolder != null))
		{
			return;
		}
		foreach (string text in fpaths)
		{
			try
			{
				if (File.Exists(text))
				{
					filelist.Add(text);
				}
				else
				{
					if (!Directory.Exists(text) || CurrentFolder.ArchiveFolder == null)
					{
						continue;
					}
					DirectoryInfo directoryInfo = new DirectoryInfo(text);
					GameArchiveDirectory gameArchiveDirectory = (dirdict[text] = fileManager.CreateDirectory(CurrentFolder.ArchiveFolder, directoryInfo.Name));
					string[] fileSystemEntries = Directory.GetFileSystemEntries(text, "*", SearchOption.AllDirectories);
					List<string> list = new List<string>();
					string[] array = fileSystemEntries;
					foreach (string text2 in array)
					{
						if (File.Exists(text2))
						{
							list.Add(text2);
						}
						else if (Directory.Exists(text2))
						{
							DirectoryInfo directoryInfo2 = new DirectoryInfo(text2);
							if (!dirdict.TryGetValue(directoryInfo2.Parent.FullName, out var value))
							{
								value = gameArchiveDirectory;
							}
							if (value != null)
							{
								GameArchiveDirectory value2 = fileManager.CreateDirectory(value, directoryInfo2.Name);
								dirdict[text2] = value2;
							}
						}
					}
					foreach (string item in list)
					{
						FileInfo fileInfo = new FileInfo(item);
						if (!dirdict.TryGetValue(fileInfo.DirectoryName, out var value3))
						{
							value3 = gameArchiveDirectory;
						}
						filelist.Add(item);
						dirdict[item] = value3;
					}
					EnsureImportedFolder(currentGame, gameArchiveDirectory, CurrentFolder.ArchiveFolder);
					continue;
				}
			}
			catch (Exception ex)
			{
				MessageBoxEx.Show(this, text + "\n" + ex.Message, "Unable to import folder");
			}
		}
	}

	private void CopySelected()
	{
		CopiedFiles.Clear();
		if (MainListView.SelectedIndices.Count <= 0)
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (int selectedIndex in MainListView.SelectedIndices)
		{
			if (selectedIndex >= 0 && selectedIndex < CurrentFiles.Count)
			{
				MainListItem mainListItem = CurrentFiles[selectedIndex];
				CopiedFiles.Add(mainListItem);
				if (stringBuilder.Length > 0)
				{
					stringBuilder.AppendLine();
				}
				stringBuilder.Append(mainListItem.Name);
			}
		}
		if (stringBuilder.Length > 0)
		{
			System.Windows.Forms.Clipboard.SetText(stringBuilder.ToString());
		}
		UpdateStatus(CopiedFiles.Count + " item" + ((CopiedFiles.Count != 1) ? "s" : "") + " copied");
	}

	private void CopyPath()
	{
		Game game = CurrentFolder?.Game;
		if (MainListView.SelectedIndices.Count == 0)
		{
			System.Windows.Forms.Clipboard.SetText(CurrentFolder?.FullPath ?? (game.GameFolder + "\\"));
			return;
		}
		if (MainListView.SelectedIndices.Count == 1)
		{
			int num = MainListView.SelectedIndices[0];
			if (num >= 0 && num < CurrentFiles.Count)
			{
				MainListItem mainListItem = CurrentFiles[num];
				if (mainListItem.FullPath != null)
				{
					System.Windows.Forms.Clipboard.SetText(mainListItem.FullPath);
				}
			}
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (int selectedIndex in MainListView.SelectedIndices)
		{
			if (selectedIndex < 0 || selectedIndex >= CurrentFiles.Count)
			{
				return;
			}
			MainListItem mainListItem2 = CurrentFiles[selectedIndex];
			if (mainListItem2.FullPath != null)
			{
				stringBuilder.AppendLine(mainListItem2.FullPath);
			}
		}
		System.Windows.Forms.Clipboard.SetText(stringBuilder.ToString());
	}

	private void CopyPath(string path)
	{
		System.Windows.Forms.Clipboard.SetText(path);
	}

	private void CopyFileList()
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (CurrentFiles != null)
		{
			foreach (MainListItem currentFile in CurrentFiles)
			{
				stringBuilder.AppendLine(currentFile.Name);
			}
		}
		System.Windows.Forms.Clipboard.SetText(stringBuilder.ToString());
	}

	private void RenameSelected()
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if ((currentFolder != null && currentFolder.IsSearchResults) || MainListView.SelectedIndices.Count != 1)
		{
			return;
		}
		int num = MainListView.SelectedIndices[0];
		if (CurrentFiles != null && CurrentFiles.Count > num)
		{
			MainListItem mainListItem = CurrentFiles[num];
			string text = Prompt.ShowDialog(this, "Enter the new name for this item:", "Rename item", mainListItem.Name);
			if (!string.IsNullOrEmpty(text))
			{
				RenameItem(mainListItem, text);
			}
		}
	}

	private void RenameItem(MainListItem item, string newname)
	{
		if (!EditMode || item.Name == newname)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if ((currentFolder != null && currentFolder.IsSearchResults) || !IsFilenameOk(newname))
		{
			return;
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null)
		{
			return;
		}
		GameArchive gameArchive = item.Folder?.Archive;
		GameArchiveEntry gameArchiveEntry = item.GetGameArchiveEntry();
		try
		{
			if (gameArchive != null)
			{
				fileManager.RenameArchive(gameArchive, newname);
			}
			if (gameArchiveEntry != null)
			{
				if (!EnsureArchiveEditable())
				{
					return;
				}
				fileManager.RenameEntry(gameArchiveEntry, newname);
			}
			else
			{
				string text = Path.Combine(new DirectoryInfo(item.FullPath).Parent.FullName, newname);
				if (item.FullPath.ToLowerInvariant() == text.ToLowerInvariant())
				{
					return;
				}
				if (item.Folder != null && item.Folder.Archive == null)
				{
					Directory.Move(item.FullPath, text);
				}
				else
				{
					File.Move(item.FullPath, text);
				}
			}
			if (item.Folder != null)
			{
				RenameTreeFolder(item.Folder, newname);
			}
			RenameListItem(item, newname);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, "Error renaming " + item.Path + ": " + ex.Message, "Unable to rename item");
		}
	}

	private void DeleteSelected()
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if ((currentFolder != null && currentFolder.IsSearchResults) || MainListView.SelectedIndices.Count <= 0)
		{
			return;
		}
		List<MainListItem> list = new List<MainListItem>();
		foreach (int selectedIndex in MainListView.SelectedIndices)
		{
			if (selectedIndex < 0 || selectedIndex >= CurrentFiles.Count)
			{
				return;
			}
			MainListItem item = CurrentFiles[selectedIndex];
			list.Add(item);
		}
		foreach (MainListItem item2 in list)
		{
			DeleteItem(item2);
		}
	}

	private void DeleteItem(MainListItem item)
	{
		FileManager currentFileManager = GetCurrentFileManager();
		if (currentFileManager == null)
		{
			return;
		}
		try
		{
			if (item.Folder?.Archive != null)
			{
				if (MessageBoxEx.Show(this, "Are you sure you want to delete this archive?\n" + item.Path, "Confirm delete archive", MessageBoxButtons.YesNo) != DialogResult.Yes)
				{
					return;
				}
			}
			else if ((item.Folder?.GetItemCount() ?? 0) > 0 && MessageBoxEx.Show(this, "Are you sure you want to delete this folder and all its contents?\n" + item.Path, "Confirm delete folder", MessageBoxButtons.YesNo) != DialogResult.Yes)
			{
				return;
			}
			if (item.Parent.ArchiveFolder != null)
			{
				if (!EnsureArchiveEditable())
				{
					return;
				}
				GameArchiveEntry gameArchiveEntry = item.GetGameArchiveEntry();
				currentFileManager.DeleteEntry(gameArchiveEntry);
			}
			else if (item.Folder != null && item.Folder.Archive == null)
			{
				Directory.Delete(item.FullPath);
			}
			else
			{
				File.Delete(item.FullPath);
				item.Parent?.RemoveFile(item.FullPath);
			}
			if (item.Folder != null)
			{
				RemoveTreeFolder(item.Folder);
			}
			RemoveListItem(item);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, "Error deleting " + item.Path + ": " + ex.Message, "Unable to delete " + item.Name);
		}
	}

	private void DefragmentSelected()
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if (currentFolder != null && currentFolder.IsSearchResults)
		{
			return;
		}
		FileManager fman = GetCurrentFileManager();
		if (fman == null)
		{
			return;
		}
		if (MainListView.SelectedIndices.Count != 1)
		{
			MessageBoxEx.Show(this, "Can only defragment one item at a time. Please have only one item selected.");
			return;
		}
		int num = MainListView.SelectedIndices[0];
		if (CurrentFiles == null || CurrentFiles.Count <= num)
		{
			return;
		}
		MainListItem mainListItem = CurrentFiles[num];
		GameArchive archive = mainListItem.Folder?.Archive;
		if (archive == null)
		{
			MessageBoxEx.Show(this, "Can only defragment archives!");
			return;
		}
		Form form = new Form
		{
			Width = 450,
			Height = 290,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			Text = "Defragment Archive - Vanta",
			StartPosition = FormStartPosition.CenterParent,
			MaximizeBox = false,
			MinimizeBox = false
		};
		addLabel(20, "Archive: " + archive.Path);
		Control curSizeLabel = addLabel(40, string.Empty);
		Control newSizeLabel = addLabel(60, string.Empty);
		Control redSizeLabel = addLabel(80, string.Empty);
		Control statusLabel = addLabel(110, string.Empty);
		CheckBox recursiveCheckbox = addCheckbox(130, "Recursive", defaultVal: true) as CheckBox;
		ProgressBar progressBar = addCtrl(new ProgressBar
		{
			Left = 30,
			Top = 180,
			Width = 370,
			Height = 20,
			Minimum = 0,
			Maximum = 1000,
			MarqueeAnimationSpeed = 50
		}) as ProgressBar;
		Button beginButton = addCtrl(new Button
		{
			Text = "Begin Defragment",
			Left = 30,
			Top = 210,
			Width = 120
		}) as Button;
		Button closeButton = addCtrl(new Button
		{
			Text = "Close",
			Left = 320,
			Top = 210,
			Width = 80
		}) as Button;
		bool inProgress = false;
		updateSizeLabels(init: true);
		beginButton.Click += (object? sender, EventArgs e) =>
		{
			defragment(recursiveCheckbox.Checked);
		};
		closeButton.Click += (object? sender, EventArgs e) =>
		{
			form.Close();
		};
		recursiveCheckbox.Click += (object? sender, EventArgs e) =>
		{
			updateSizeLabels(init: false);
		};
		form.FormClosing += (object? s, FormClosingEventArgs e) =>
		{
			e.Cancel = inProgress;
		};
		form.ShowDialog(this);
		RefreshMainListView();
		Control addCheckbox(int y, string t, bool defaultVal)
		{
			return addCtrl(new CheckBox
			{
				Left = 33,
				Top = y,
				Width = 370,
				Height = 20,
				Text = t,
				Checked = defaultVal
			});
		}
		Control addCtrl(Control c)
		{
			form.Controls.Add(c);
			return c;
		}
		Control addLabel(int y, string t)
		{
			return addCtrl(new Label
			{
				Left = 30,
				Top = y,
				Width = 370,
				Height = 20,
				Text = t
			});
		}
		void defragment(bool recursive)
		{
			Task.Run(() =>
			{
				if (!inProgress && EnsureArchiveEditable(archive))
				{
					inProgress = true;
					enableUi(enable: false);
					fman.Defragment(archive, updateProgress, recursive);
					updateProgress("Defragment complete.", 1f);
					enableUi(enable: true);
					form.Invoke(() =>
					{
						updateSizeLabels(init: false);
					});
					inProgress = false;
				}
			});
		}
		void enableUi(bool enable)
		{
			form.Invoke(() =>
			{
				beginButton.Enabled = enable;
				closeButton.Enabled = enable;
			});
		}
		void updateProgress(string s, float p)
		{
			form.Invoke(() =>
			{
				statusLabel.Text = s;
				progressBar.Value = Math.Max(0, Math.Min((int)(p * 1000f), 1000));
			});
		}
		void updateSizeLabels(bool init)
		{
			long size = archive.Size;
			long defragmentedSize = archive.GetDefragmentedSize(recursiveCheckbox.Checked);
			long num2 = size - defragmentedSize;
			curSizeLabel.Text = "Archive current size: " + TextUtil.GetBytesReadable(size);
			newSizeLabel.Text = "Defragmented size: " + TextUtil.GetBytesReadable(defragmentedSize);
			redSizeLabel.Text = "Size reduction: " + TextUtil.GetBytesReadable(num2);
			if (init)
			{
				statusLabel.Text = ((num2 <= 0) ? "Defragmentation not required." : "Ready to defragment.");
			}
		}
	}

	private void SelectAll()
	{
		MainListView.SelectAllItems();
		UpdateSelectionUI();
	}

	private void ShowInExplorer(string path)
	{
		try
		{
			Process.Start("explorer", "/select, \"" + path + "\"");
		}
		catch (Exception ex)
		{
			UpdateErrorLog(ex.ToString());
		}
	}

	private void OpenFileLocation()
	{
		int num = -1;
		if (MainListView.SelectedIndices.Count == 1)
		{
			num = MainListView.SelectedIndices[0];
		}
		if (num >= 0 && CurrentFiles != null && CurrentFiles.Count > num)
		{
			string text = CurrentFiles[num].Path.Replace('/', '\\');
			int num2 = text.LastIndexOf('\\');
			if (num2 > 0)
			{
				text = text.Substring(0, num2);
			}
			Navigate(text);
		}
	}

	private void OpenFolder()
	{
		Game orSelectGame = GetOrSelectGame();
		if (orSelectGame == null)
		{
			return;
		}
		string text = SelectFolder();
		if (string.IsNullOrEmpty(text) || !Directory.Exists(text))
		{
			return;
		}
		foreach (MainTreeFolder extraRootFolder in ExtraRootFolders)
		{
			if (extraRootFolder.FullPath == text)
			{
				Navigate(extraRootFolder);
				return;
			}
		}
		MainTreeFolder root = new MainTreeFolder();
		root.FullPath = text;
		root.Path = text;
		root.Name = Path.GetFileName(Path.GetDirectoryName(text));
		root.IsExtraFolder = true;
		root.Icon = FileTypeIcon.Folder;
		root.Game = orSelectGame;
		ExtraRootFolders.Add(root);
		SaveExtraFolders();
		Task.Run(() =>
		{
			RefreshMainTreeViewRoot(root);
			Invoke(() =>
			{
				MainTreeView.SelectedNode = root.TreeNode;
			});
		});
	}

	private void CloseFolder(MainTreeFolder folder)
	{
		if (folder != null && folder.IsExtraFolder)
		{
			folder.TreeNode.Remove();
			ExtraRootFolders.Remove(folder);
			SaveExtraFolders();
		}
	}

	private void Paste()
	{
		if (!EditMode || CopiedFiles.Count == 0)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if (currentFolder != null && currentFolder.IsSearchResults)
		{
			return;
		}
		Game currentGame = GetCurrentGame();
		FileManager fileManager = GetFileManager(currentGame);
		if (fileManager == null || !EnsureCurrentFolderEditable() || (!EnsureArchiveEditable() && CurrentFolder.ArchiveFolder != null))
		{
			return;
		}
		foreach (MainListItem copiedFile in CopiedFiles)
		{
			if (copiedFile.Parent?.FullPath == CurrentFolder?.FullPath || (copiedFile.Folder != null && copiedFile.Folder.Archive == null))
			{
				continue;
			}
			byte[] fileData = GetFileData(copiedFile, compressed: true);
			if (fileData != null)
			{
				string name = copiedFile.Name;
				if (CurrentFolder.ArchiveFolder != null)
				{
					GameArchiveDirectory archiveFolder = CurrentFolder.ArchiveFolder;
					GameArchiveFileInfo entry = fileManager.CreateFile(archiveFolder, name, fileData);
					EnsureImportedArchive(currentGame, entry, archiveFolder);
				}
				else
				{
					string text = Path.Combine(CurrentFolder.FullPath, name);
					File.WriteAllBytes(text, fileData);
					CurrentFolder.EnsureFile(text);
				}
			}
		}
		RefreshMainListView();
	}

	private byte[] GetFileData(MainListItem file, bool compressed = false)
	{
		byte[] result = null;
		if (file.Folder != null)
		{
			GameArchiveFileInfo gameArchiveFileInfo = file.Folder.Archive?.ParentFileInfo;
			if (gameArchiveFileInfo != null)
			{
				result = gameArchiveFileInfo.Archive.ExtractFile(gameArchiveFileInfo);
			}
			else if (!string.IsNullOrEmpty(file.FullPath) && file.Folder.Archive != null)
			{
				result = File.ReadAllBytes(file.FullPath);
			}
		}
		else if (file.File != null)
		{
			if (file.File.Archive != null)
			{
				result = file.File.Archive.ExtractFile(file.File, compressed);
			}
		}
		else if (!string.IsNullOrEmpty(file.FullPath))
		{
			result = File.ReadAllBytes(file.FullPath);
		}
		return result;
	}

	private GameArchiveFileInfo CreateFileEntry(MainListItem item, string name, string path, ref byte[] data)
	{
		return GetFileManager(item)?.CreateFileEntry(name, path, ref data);
	}

	public void Search(string text)
	{
		if (!Ready || Searching || string.IsNullOrEmpty(text))
		{
			return;
		}
		string[] array = text.ToLowerInvariant().Split(new char[1] { '*' }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Length == 0)
		{
			return;
		}
		SearchTextBox.Text = text;
		SearchButton.Image = SearchGlobalButton.Image;
		SearchButton.Text = SearchGlobalButton.Text;
		SearchButton.Checked = false;
		SearchGlobalButton.Checked = true;
		SearchFilterButton.Checked = false;
		SearchResults = new MainTreeFolder();
		SearchResults.Name = "Search Results: " + text;
		SearchResults.Path = SearchResults.Name;
		SearchResults.IsSearchResults = true;
		SearchResults.SearchTerm = text;
		SearchResults.Icon = FileTypeIcon.Folder;
		Navigate(SearchResults);
		SortDirection = SortOrder.None;
		MainListView.SetSortIcon(SortColumnIndex, SortDirection);
		MainListView.VirtualListSize = 0;
		CurrentFiles.Clear();
		UpdateStatus("Searching...");
		Searching = true;
		Cursor = Cursors.WaitCursor;
		int num = 0;
		foreach (MainTreeFolder rootFolder in RootFolders)
		{
			num += rootFolder.Search(array, this);
		}
		if (Searching)
		{
			Searching = false;
			UpdateStatus("Search complete. " + num + " items found.");
		}
		else
		{
			UpdateStatus("Search aborted. " + num + " items found.");
		}
		Cursor = Cursors.Default;
	}

	public void Filter(string text)
	{
		SearchGlobalButton.Checked = false;
		SearchFilterButton.Checked = !SearchFilterButton.Checked;
		SearchTextBox.Text = text;
		SearchButton.Image = SearchFilterButton.Image;
		SearchButton.Text = SearchFilterButton.Text;
		SearchButton.Checked = SearchFilterButton.Checked;
		FilterUpdate();
	}

	private void FilterUpdate()
	{
		string text = SearchTextBox.Text;
		string[] array = text.Split(new char[1] { '*' }, StringSplitOptions.RemoveEmptyEntries);
		if (SearchFilterButton.Checked && array.Length != 0 && !string.IsNullOrEmpty(text))
		{
			List<MainListItem> listItems = CurrentFolder.GetListItems();
			List<MainListItem> list = new List<MainListItem>();
			foreach (MainListItem item in listItems)
			{
				if (MainTreeFolder.SearchMatch(item.Name.ToLowerInvariant(), array))
				{
					list.Add(item);
				}
			}
			CurrentFiles = list;
		}
		else
		{
			CurrentFiles = CurrentFolder.GetListItems();
		}
		SortMainListView(SortColumnIndex, SortDirection);
	}

	public void AddSearchResult(MainListItem item)
	{
		if (SearchResults == null || SearchResults.ListItems != CurrentFiles)
		{
			return;
		}
		if (item != null)
		{
			FileManager fileManager = GetFileManager(item);
			if (fileManager != null)
			{
				item.CacheDetails(this, fileManager);
				CurrentFiles.Add(item);
			}
		}
		else
		{
			MainListView.VirtualListSize = CurrentFiles.Count;
		}
	}

	private void EnableEditMode(bool enable, bool warn = true)
	{
		if (EditMode != enable && (!(enable & warn) || MessageBoxEx.Show(this, "While in edit mode, all changes are automatically saved.\nDo you want to continue?", "Warning - Entering edit mode", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes))
		{
			EditMode = enable;
			EditModeButton.Checked = enable;
			MainListView.LabelEdit = enable;
			EnsureEditModeWarning();
			UpdateSelectionUI();
		}
	}

	private void EnsureEditModeWarning()
	{
		FileManager fileManager = GetFileManager(CurrentFolder);
		string text = CurrentFolder?.FullPath ?? "";
		string text2 = ((fileManager != null) ? (fileManager.Folder + "\\") : "");
		if (text.StartsWith(text2, StringComparison.InvariantCultureIgnoreCase))
		{
			text = text.Substring(text2.Length);
		}
		bool flag = text.StartsWith("mods", StringComparison.InvariantCultureIgnoreCase);
		bool valueOrDefault = CurrentFolder?.GetRoot()?.IsExtraFolder == true;
		bool flag2 = CurrentFolder?.IsSearchResults ?? false;
		bool flag3 = CurrentFolder?.ArchiveFolder == null;
		bool flag4 = CurrentFolder?.Path != CurrentFolder?.FullPath;
		bool flag5 = EditMode && !flag && !valueOrDefault && !flag2 && (!flag3 | flag4);
		int num = 3;
		int bottom = MainListView.Bottom;
		EditModeBaseWarningPanel.Top = num;
		EditModeModsWarningPanel.Top = num;
		EditModeModsWarningPanel.Visible = false;
		MainListView.Top = (flag5 ? (EditModeBaseWarningPanel.Bottom + num) : num);
		MainListView.Height = bottom - MainListView.Top;
	}

	public bool EnsureArchiveEditable(GameArchive file = null)
	{
		if (file == null && CurrentFolder.ArchiveFolder == null)
		{
			return false;
		}
		GameArchive gameArchive = file ?? CurrentFolder.ArchiveFolder.Archive;
		if (gameArchive == null)
		{
			return false;
		}
		Func<string, string, bool> confirm = (string msg, string title) => MessageBoxEx.Show(this, msg, title, MessageBoxButtons.YesNo) == DialogResult.Yes;
		return gameArchive.EnsureEditable(confirm);
	}

	public bool EnsureCurrentFolderEditable()
	{
		if (!EditMode)
		{
			return false;
		}
		GameArchiveDirectory archiveFolder = CurrentFolder.ArchiveFolder;
		string fullPath = CurrentFolder.FullPath;
		if (archiveFolder == null && string.IsNullOrEmpty(fullPath))
		{
			MessageBoxEx.Show(this, "No parent folder selected! This shouldn't happen. Refresh the view and try again.");
			return false;
		}
		return true;
	}

	public string SelectFolder()
	{
		string text = SelectedFolderSetting.GetString();
		if (!string.IsNullOrEmpty(text))
		{
			FolderBrowserDialog.SelectedPath = text;
		}
		if (FolderBrowserDialog.ShowDialog() != DialogResult.OK)
		{
			return "";
		}
		string text2 = FolderBrowserDialog.SelectedPath;
		if (!text2.EndsWith("\\"))
		{
			text2 += "\\";
		}
		SelectedFolderSetting.Set(text2);
		return text2;
	}

	private bool IsFilenameOk(string name)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		foreach (char value in invalidFileNameChars)
		{
			if (name.Contains(value))
			{
				return false;
			}
		}
		return true;
	}

	private void TryPreviewItem(MainListItem item)
	{
		if (PreviewForm == null)
		{
			return;
		}
		FileTypeInfo fileType = item.FileType;
		GameArchiveFileInfo file = item.File;
		if (file == null)
		{
			return;
		}
		FileTypeAction defaultAction = fileType.DefaultAction;
		if ((uint)(defaultAction - 3) > 1u)
		{
			return;
		}
		FileManager fileManager = GetFileManager(item);
		byte[] array = null;
		if (item.File != null)
		{
			if (item.File.Archive == null)
			{
				return;
			}
			array = item.File.Archive.ExtractFile(item.File);
		}
		else if (!string.IsNullOrEmpty(item.FullPath))
		{
			array = File.ReadAllBytes(item.FullPath);
		}
		if (array != null)
		{
			if (fileType.DefaultAction == FileTypeAction.ViewModels)
			{
				PiecePack pcp = fileManager.LoadPiecePack(file, array, loadDependencies: true);
				PreviewForm.LoadPiecePack(pcp, fileManager);
			}
			if (fileType.DefaultAction == FileTypeAction.ViewTextures)
			{
				TexturePack txp = fileManager.LoadTexturePack(file, array);
				PreviewForm.LoadTexturePack(txp);
			}
		}
	}

	private void ToggleSelectionPreview()
	{
		if (PreviewForm == null)
		{
			ShowSelectionPreview();
		}
		else
		{
			CloseSelectionPreview();
		}
		SelectionPreviewButton.Checked = PreviewForm != null;
	}

	private void ShowSelectionPreview()
	{
		PreviewForm = new PreviewForm(this);
		PreviewForm.StartPosition = FormStartPosition.Manual;
		PreviewForm.Location = new Point(Location.X + Width - 15, Location.Y);
		PreviewForm.Show();
		MainListView_SelectedIndexChanged(null, null);
	}

	private void CloseSelectionPreview()
	{
		PreviewForm.Close();
	}

	public void SelectionPreviewClosed()
	{
		PreviewForm = null;
		SelectionPreviewButton.Checked = false;
	}

	private void ShowTreeContextMenu(TreeNode n, Point p)
	{
		MainTreeFolder mainTreeFolder = n?.Tag as MainTreeFolder;
		bool enabled = mainTreeFolder.ArchiveFolder == null && mainTreeFolder.Archive == null;
		bool enabled2 = n?.IsExpanded ?? false;
		bool enabled3 = n != null && !n.IsExpanded;
		bool visible = n?.Parent == null && (mainTreeFolder?.IsExtraFolder ?? false);
		if (mainTreeFolder.Archive != null && mainTreeFolder.Archive.Parent == null)
		{
			enabled = true;
		}
		TreeContextWinExplorerMenu.Enabled = enabled;
		TreeContextExpandMenu.Enabled = enabled3;
		TreeContextCollapseMenu.Enabled = enabled2;
		TreeContextCloseFolderSeparator.Visible = visible;
		TreeContextCloseFolderMenu.Visible = visible;
		TreeContextMenu.Show(MainTreeView, p);
	}

	private void ShowListContextMenu(MainListItem item)
	{
		bool enabled = false;
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		_ = CurrentFolder?.ArchiveFolder;
		bool flag4 = CurrentFolder?.IsSearchResults ?? false;
		bool enabled2 = false;
		bool visible = false;
		bool enabled3 = false;
		bool enabled4 = false;
		bool visible2 = EditMode && !flag4;
		bool flag5 = EditMode && !flag4;
		bool flag6 = false;
		bool visible3 = false;
		bool enabled5 = EditMode && CopiedFiles.Count > 0;
		if (item != null)
		{
			GameArchiveEntry gameArchiveEntry = item.GetGameArchiveEntry();
			enabled = true;
			flag3 = gameArchiveEntry == null;
			flag2 = item.Folder?.Archive != null;
			flag = item.Folder == null;
			enabled2 = CanViewFile(item);
			visible = CanAnalyze(item);
			enabled3 = CanExportXml(item);
			flag6 = EditMode && !flag4;
			enabled4 = flag || (flag2 && !flag3);
			visible3 = flag2 & flag6;
		}
		if (flag5)
		{
			ListContextNewMenu.DropDownItems.Clear();
			ListContextNewMenu.DropDownItems.Add(ListContextNewFolderMenu);
			ListContextNewMenu.DropDownItems.Add(ListContextNewArchiveMenu);
			Dictionary<string, FileCreateInfo> dictionary = GetCurrentFileManager()?.CreateInfos;
			if (dictionary != null && dictionary.Count > 0)
			{
				ListContextNewMenu.DropDownItems.Add(toolStripSeparator13);
				foreach (KeyValuePair<string, FileCreateInfo> item2 in dictionary)
				{
					ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(item2.Key + " file...", null, ListContextNewFileMenu_Click);
					toolStripMenuItem.Tag = item2.Value;
					ListContextNewMenu.DropDownItems.Add(toolStripMenuItem);
				}
			}
		}
		ListContextViewMenu.Enabled = enabled2;
		ListContextOpenMapEditorMenu.Visible = item != null && (item.Name?.EndsWith(".ymap", StringComparison.OrdinalIgnoreCase) ?? false);
		ListContextViewHexMenu.Enabled = flag;
		ListContextViewAnalysisMenu.Visible = visible;
		ListContextExportXmlMenu.Enabled = enabled3;
		ListContextExtractRawMenu.Enabled = enabled4;
		ListContextExtractUncompressedMenu.Enabled = flag;
		ListContextNewMenu.Visible = flag5;
		ListContextImportRawMenu.Visible = visible2;
		ListContextImportXmlMenu.Visible = visible2;
		ListContextImportSeparator.Visible = flag5;
		ListContextCopyMenu.Enabled = flag;
		ListContextCopyPathMenu.Enabled = enabled;
		ListContextPasteMenu.Enabled = enabled5;
		ListContextPasteMenu.Visible = EditMode;
		ListContextOpenFileLocationMenu.Visible = flag4;
		ListContextOpenFileLocationSeparator.Visible = flag4;
		ListContextRenameMenu.Visible = flag6;
		ListContextDeleteMenu.Visible = flag6;
		ListContextEditSeparator.Visible = flag6;
		ListContextDefragmentMenu.Visible = visible3;
		ListContextDefragmentSeparator.Visible = visible3;
		UpdateBlenderExportMenu(item);
		UpdateMaterialInspectorMenu(item);
		ListContextMenu.Show(System.Windows.Forms.Cursor.Position);
	}

	private ToolStripMenuItem ListContextMaterialInspectorMenu;

	private void UpdateMaterialInspectorMenu(MainListItem item)
	{
		if (ListContextMaterialInspectorMenu == null)
		{
			ListContextMaterialInspectorMenu = new ToolStripMenuItem("Inspecionar materiais...");
			ListContextMaterialInspectorMenu.Click += (_, _) =>
			{
				if (ListContextMaterialInspectorMenu.Tag is not MainListItem selected) return;
				try
				{
					var manager = GetFileManager(selected);
					var rows = manager.InspectMaterials(selected.File);
					new MaterialInspectorForm(this, manager, selected.File, rows).Show(this);
				}
				catch (Exception ex) { MessageBoxEx.Show(this, ex.ToString()); }
			};
			ListContextMenu.Items.Insert(ListContextMenu.Items.IndexOf(ListContextViewMenu) + 1, ListContextMaterialInspectorMenu);
		}
		ListContextMaterialInspectorMenu.Tag = item;
		ListContextMaterialInspectorMenu.Visible = item?.File != null && MainListView.SelectedIndices.Count == 1
			&& GetFileManager(item)?.CanInspectMaterials(item.File) == true;
	}

	private ToolStripMenuItem ListContextBlenderMenu;

	/// <summary>"Exportar para Blender" submenu: the game's file manager says which exports a file has.</summary>
	private void UpdateBlenderExportMenu(MainListItem item)
	{
		if (ListContextBlenderMenu == null)
		{
			ListContextBlenderMenu = new ToolStripMenuItem("Exportar para Blender");
			int at = ListContextMenu.Items.IndexOf(ListContextExportXmlMenu);
			ListContextMenu.Items.Insert(at + 1, ListContextBlenderMenu);
		}
		ListContextBlenderMenu.DropDownItems.Clear();
		string[] options = Array.Empty<string>();
		GameArchiveFileInfo file = item?.File;
		FileManager fileManager = file != null ? GetFileManager(item) : null;
		if (fileManager != null && MainListView.SelectedIndices.Count == 1)
		{
			try
			{
				options = fileManager.GetBlenderExports(file) ?? Array.Empty<string>();
			}
			catch
			{
				options = Array.Empty<string>();
			}
		}
		for (int i = 0; i < options.Length; i++)
		{
			int option = i;
			ListContextBlenderMenu.DropDownItems.Add(new ToolStripMenuItem(options[i], null, (s, e) => ExportForBlender(item, option)));
		}
		ListContextBlenderMenu.Visible = options.Length > 0;
	}

	private void ExportForBlender(MainListItem item, int option)
	{
		FileManager fileManager = GetFileManager(item);
		GameArchiveFileInfo file = item?.File;
		if (fileManager == null || file == null)
		{
			return;
		}
		string folder = SelectFolder();
		if (string.IsNullOrEmpty(folder))
		{
			return;
		}
		UseWaitCursor = true;
		System.Threading.Tasks.Task.Run(() =>
		{
			try
			{
				return "Exportado:\n" + fileManager.ExportForBlender(file, option, folder);
			}
			catch (Exception ex)
			{
				return "Falha ao exportar " + file.Name + ":\n" + ex.Message;
			}
		}).ContinueWith(t => BeginInvoke(() =>
		{
			UseWaitCursor = false;
			MessageBoxEx.Show(this, t.Result);
		}));
	}

	private void ChangeTheme(string theme)
	{
		Theme.ThemeSetting.Set(theme);
		Theme.Apply(this);
		UpdateSelectedThemeUI();
		Settings.Save();
	}

	private void UpdateSelectedThemeUI()
	{
		string text = Theme.ThemeSetting.GetString().ToLowerInvariant();
		if (!(text == "windows"))
		{
			if (text == "dark")
			{
				ViewThemeWindowsMenu.Checked = false;
				ViewThemeDarkMenu.Checked = true;
			}
		}
		else
		{
			ViewThemeWindowsMenu.Checked = true;
			ViewThemeDarkMenu.Checked = false;
		}
	}

	private void UpdateSettingsUI()
	{
		OptionsStartInFolderValueMenu.Text = (string.IsNullOrEmpty(StartFolderSetting.GetString()) ? "(Default)" : StartFolderSetting.GetString());
		OptionsStartInEditModeMenu.Checked = StartInEditModeSetting.GetBool();
		UpdateSelectedThemeUI();
	}

	private void SetView(View v)
	{
		MainListView.View = v;
		foreach (object dropDownItem in ViewMenu.DropDownItems)
		{
			if (dropDownItem is ToolStripMenuItem toolStripMenuItem)
			{
				toolStripMenuItem.Checked = false;
			}
		}
		switch (v)
		{
		case System.Windows.Forms.View.LargeIcon:
			ViewLargeIconsMenu.Checked = true;
			break;
		case System.Windows.Forms.View.SmallIcon:
			ViewSmallIconsMenu.Checked = true;
			break;
		case System.Windows.Forms.View.List:
			ViewListMenu.Checked = true;
			break;
		case System.Windows.Forms.View.Details:
			ViewDetailsMenu.Checked = true;
			break;
		}
	}

	private string GetDropFolder()
	{
		return Path.Combine(Path.GetTempPath(), "VantaDrop");
	}

	private string CreateDropFolder()
	{
		string dropFolder = GetDropFolder();
		if (!Directory.Exists(dropFolder))
		{
			Directory.CreateDirectory(dropFolder);
		}
		string text = Path.Combine(dropFolder, Guid.NewGuid().ToString());
		if (!Directory.Exists(text))
		{
			Directory.CreateDirectory(text);
		}
		return text;
	}

	private void CleanupDropFolder()
	{
		string dropFolder = GetDropFolder();
		if (Directory.Exists(dropFolder))
		{
			try
			{
				Directory.Delete(dropFolder, recursive: true);
			}
			catch
			{
			}
		}
	}

	private void LoadExtraFolders()
	{
		string[] array = ExtraFoldersSetting.GetString().Split(';');
		Dictionary<string, Game> dictionary = new Dictionary<string, Game>();
		foreach (KeyValuePair<Game, FileManager> gameFileManager in GameFileManagers)
		{
			dictionary[gameFileManager.Key.ShortName] = gameFileManager.Key;
		}
		ExtraRootFolders.Clear();
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string[] array3 = array2[i].Split('|');
			if (array3.Length == 2 && dictionary.TryGetValue(array3[0], out var value))
			{
				string text = array3[1];
				MainTreeFolder mainTreeFolder = new MainTreeFolder();
				mainTreeFolder.FullPath = text;
				mainTreeFolder.Path = text;
				mainTreeFolder.Name = Path.GetFileName(Path.GetDirectoryName(text));
				mainTreeFolder.IsExtraFolder = true;
				mainTreeFolder.Icon = FileTypeIcon.Folder;
				mainTreeFolder.Game = value;
				ExtraRootFolders.Add(mainTreeFolder);
			}
		}
	}

	private void SaveExtraFolders()
	{
		string[] array = ExtraFoldersSetting.GetString().Split(';');
		List<string> list = new List<string>();
		Dictionary<string, Game> dictionary = new Dictionary<string, Game>();
		foreach (KeyValuePair<Game, FileManager> gameFileManager in GameFileManagers)
		{
			dictionary[gameFileManager.Key.ShortName] = gameFileManager.Key;
		}
		foreach (MainTreeFolder extraRootFolder in ExtraRootFolders)
		{
			if (extraRootFolder != null && extraRootFolder.Game != null)
			{
				list.Add(extraRootFolder.Game.ShortName + "|" + extraRootFolder.FullPath);
			}
		}
		string[] array2 = array;
		foreach (string text in array2)
		{
			string[] array3 = text.Split('|');
			if (array3.Length == 2 && !dictionary.ContainsKey(array3[0]))
			{
				list.Add(text);
			}
		}
		string value = string.Join(";", list);
		ExtraFoldersSetting.Set(value);
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 793)
		{
			long num = (((IntPtr)m.LParam).ToInt64() >> 16) & 0xFFF;
			if (num == 1)
			{
				GoBack();
			}
			if (num == 2)
			{
				GoForward();
			}
		}
		base.WndProc(ref m);
	}

	private void ExploreForm_Load(object sender, EventArgs e)
	{
		Init();
	}

	private void ExploreForm_FormClosed(object sender, FormClosedEventArgs e)
	{
		ClearMainTreeView();
		CleanupDropFolder();
		Settings.Save();
	}

	private void MainTreeView_AfterSelect(object sender, TreeViewEventArgs e)
	{
		MainTreeFolder currentFolder = CurrentFolder;
		CurrentFolder = e.Node?.Tag as MainTreeFolder;
		LocationTextBox.Text = CurrentFolder?.Path ?? "";
		if (!string.IsNullOrEmpty(CurrentFolder?.SearchTerm))
		{
			SearchTextBox.Text = CurrentFolder.SearchTerm;
		}
		RefreshMainListView();
		NavigateComplete(currentFolder);
	}

	private void MainTreeView_MouseUp(object sender, MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Right)
		{
			Point point = new Point(e.X, e.Y);
			TreeNode nodeAt = MainTreeView.GetNodeAt(point);
			if (nodeAt != null)
			{
				MainTreeView.SelectedNode = nodeAt;
				ShowTreeContextMenu(nodeAt, point);
			}
		}
	}

	private void MainListView_RetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
	{
		ListViewItem listViewItem = new ListViewItem();
		if (CurrentFiles != null && e.ItemIndex < CurrentFiles.Count)
		{
			MainListItem mainListItem = CurrentFiles[e.ItemIndex];
			_ = mainListItem.Folder;
			listViewItem.Tag = mainListItem;
			listViewItem.Text = mainListItem.Name;
			listViewItem.ToolTipText = mainListItem.Path;
			listViewItem.ImageIndex = (int)mainListItem.Icon;
			listViewItem.SubItems.Add(mainListItem.FileTypeText);
			listViewItem.SubItems.Add(mainListItem.FileSizeText);
			listViewItem.SubItems.Add(mainListItem.Attributes);
			listViewItem.SubItems.Add(mainListItem.Path);
		}
		e.Item = listViewItem;
	}

	private void MainListView_SearchForVirtualItem(object sender, SearchForVirtualItemEventArgs e)
	{
		if (CurrentFiles == null)
		{
			return;
		}
		string text = e.Text;
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		int startIndex = e.StartIndex;
		bool flag = true;
		SearchDirectionHint direction = e.Direction;
		bool num = direction == SearchDirectionHint.Up || direction == SearchDirectionHint.Left;
		int count = CurrentFiles.Count;
		int num2 = ((!num) ? 1 : (-1));
		for (int i = startIndex; i >= 0 && i < count; i += num2)
		{
			string text2 = CurrentFiles[i]?.Name;
			if (string.IsNullOrEmpty(text2))
			{
				continue;
			}
			if (flag)
			{
				if (text2.StartsWith(text, StringComparison.InvariantCultureIgnoreCase))
				{
					e.Index = i;
					break;
				}
			}
			else if (text2.Contains(text, StringComparison.InvariantCultureIgnoreCase))
			{
				e.Index = i;
				break;
			}
		}
	}

	private void MainListView_ColumnClick(object sender, ColumnClickEventArgs e)
	{
		SortOrder dir = SortDirection;
		int column = e.Column;
		if (column == SortColumnIndex)
		{
			switch (SortDirection)
			{
			case SortOrder.None:
				dir = SortOrder.Ascending;
				break;
			case SortOrder.Ascending:
				dir = SortOrder.Descending;
				break;
			case SortOrder.Descending:
				dir = SortOrder.Ascending;
				break;
			}
		}
		SortMainListView(column, dir);
	}

	private void MainListView_MouseUp(object sender, MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Right)
		{
			MainListItem item = null;
			if (MainListView.FocusedItem != null && MainListView.FocusedItem.Bounds.Contains(e.Location))
			{
				item = MainListView.FocusedItem.Tag as MainListItem;
			}
			ShowListContextMenu(item);
		}
		UpdateSelectionUI();
	}

	private void MainListView_KeyDown(object sender, KeyEventArgs e)
	{
		bool flag = e.Control && !e.Shift;
		bool flag2 = e.Control && e.Shift;
		bool flag3 = e.Shift && !e.Control;
		switch (e.KeyCode)
		{
		case Keys.P:
			if (flag)
			{
				ViewSelected();
			}
			break;
		case Keys.H:
			if (flag)
			{
				ViewSelectedHex();
			}
			break;
		case Keys.S:
			if (flag)
			{
				ExportXml();
			}
			break;
		case Keys.E:
			if (flag2)
			{
				ExtractAll();
			}
			else if (flag)
			{
				ExtractRaw();
			}
			break;
		case Keys.Insert:
			if (flag3)
			{
				ImportXmlDialog();
			}
			else if (!flag)
			{
				ImportRaw();
			}
			break;
		case Keys.C:
			if (flag2)
			{
				CopyPath();
			}
			else if (flag)
			{
				CopySelected();
			}
			break;
		case Keys.V:
			if (flag)
			{
				Paste();
			}
			break;
		case Keys.F2:
			RenameSelected();
			break;
		case Keys.Delete:
			if (flag3)
			{
				DeleteSelected();
			}
			break;
		case Keys.A:
			if (flag)
			{
				SelectAll();
			}
			break;
		}
	}

	private void MainListView_KeyUp(object sender, KeyEventArgs e)
	{
		if (!e.Control && e.KeyCode != Keys.ControlKey)
		{
			UpdateSelectionUI();
		}
	}

	private void MainListView_ItemActivate(object sender, EventArgs e)
	{
		if (MainListView.SelectedIndices.Count != 1)
		{
			return;
		}
		int num = MainListView.SelectedIndices[0];
		if (num >= 0 && num < CurrentFiles.Count)
		{
			MainListItem mainListItem = CurrentFiles[num];
			if (mainListItem.Folder != null)
			{
				Navigate(mainListItem.Folder);
			}
			else
			{
				View(mainListItem);
			}
		}
	}

	private void MainListView_AfterLabelEdit(object sender, LabelEditEventArgs e)
	{
		if (CurrentFiles != null && CurrentFiles.Count > e.Item && !string.IsNullOrEmpty(e.Label))
		{
			RenameItem(CurrentFiles[e.Item], e.Label);
		}
	}

	private void MainListView_ItemDrag(object sender, ItemDragEventArgs e)
	{
		if (MainListView.SelectedIndices.Count <= 0)
		{
			return;
		}
		string text = CreateDropFolder();
		List<string> filenames = new List<string>();
		List<string> errors = new List<string>();
		Cursor = Cursors.WaitCursor;
		Action<MainListItem, string, bool> action = (MainListItem file, string outdir, bool addfilename) =>
		{
			if (file.FileSize > 104857600)
			{
				errors.Add(file.Name + " is greater than 100MB, drag-drop for large files is disabled.");
				return;
			}
			try
			{
				byte[] fileData = GetFileData(file, compressed: true);
				string text4 = Path.Combine(outdir, file.Name);
				File.WriteAllBytes(text4, fileData);
				if (addfilename)
				{
					filenames.Add(text4);
				}
			}
			catch (Exception ex)
			{
				errors.Add(ex.ToString());
			}
		};
		for (int num = 0; num < MainListView.SelectedIndices.Count; num++)
		{
			int num2 = MainListView.SelectedIndices[num];
			if (num2 < 0 || num2 >= CurrentFiles.Count)
			{
				continue;
			}
			MainListItem mainListItem = CurrentFiles[num2];
			if (mainListItem.Folder == null || mainListItem.Folder.Archive != null)
			{
				action(mainListItem, text, arg3: true);
				continue;
			}
			string path = mainListItem.Parent.Path;
			Stack<MainTreeFolder> stack = new Stack<MainTreeFolder>();
			stack.Push(mainListItem.Folder);
			while (stack.Count > 0)
			{
				MainTreeFolder mainTreeFolder = stack.Pop();
				List<MainListItem> listItems = mainTreeFolder.GetListItems();
				string text2 = mainTreeFolder.Path.Replace(path, "");
				string text3 = text + text2;
				if (!Directory.Exists(text3))
				{
					Directory.CreateDirectory(text3);
				}
				foreach (MainListItem item in listItems)
				{
					if (item.Folder == null || item.Folder.Archive != null)
					{
						action(item, text3, arg3: false);
					}
					else
					{
						stack.Push(item.Folder);
					}
				}
			}
			filenames.Add(text + "\\" + mainListItem.Name);
		}
		Cursor = Cursors.Default;
		if (filenames.Count > 0)
		{
			DataObject data = new DataObject(DataFormats.FileDrop, filenames.ToArray());
			DoDragDrop(data, DragDropEffects.Copy);
		}
		else if (errors.Count > 0)
		{
			MessageBoxEx.Show(this, "Errors encountered while dragging:\n" + string.Join("\n", errors.ToArray()));
		}
	}

	private void MainListView_DragEnter(object sender, DragEventArgs e)
	{
		if (EditMode)
		{
			MainTreeFolder currentFolder = CurrentFolder;
			if ((currentFolder == null || !currentFolder.IsSearchResults) && e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] array && array.Length != 0 && !array[0].StartsWith(GetDropFolder(), StringComparison.InvariantCultureIgnoreCase))
			{
				e.Effect = DragDropEffects.Copy;
			}
		}
	}

	private void MainListView_DragDrop(object sender, DragEventArgs e)
	{
		if (!EditMode)
		{
			return;
		}
		MainTreeFolder currentFolder = CurrentFolder;
		if ((currentFolder != null && currentFolder.IsSearchResults) || !e.Data.GetDataPresent(DataFormats.FileDrop) || !(e.Data.GetData(DataFormats.FileDrop) is string[] array) || array.Length == 0 || array[0].StartsWith(GetDropFolder(), StringComparison.InvariantCultureIgnoreCase) || (!EnsureArchiveEditable() && CurrentFolder.ArchiveFolder != null))
		{
			return;
		}
		List<string> list = new List<string>();
		Dictionary<string, GameArchiveDirectory> dirdict = new Dictionary<string, GameArchiveDirectory>();
		ImportFolderStructure(array, list, dirdict);
		string[] array2 = list.ToArray();
		if ((e.KeyState & 4) == 4)
		{
			ImportRaw(array2, checkEditable: false, dirdict);
			return;
		}
		IEnumerable<string> enumerable = array2.Where((string x) => x.EndsWith(".xml") && x.IndexOf('.') != x.LastIndexOf('.'));
		IEnumerable<string> source = array2.Except(enumerable);
		if (source.Count() > 0)
		{
			ImportRaw(source.ToArray(), checkEditable: false, dirdict);
		}
		if (enumerable.Count() > 0)
		{
			ImportXml(enumerable.ToArray(), checkEditable: false, dirdict);
		}
	}

	private void MainListView_SelectedIndexChanged(object sender, EventArgs e)
	{
		int num = -1;
		if (MainListView.SelectedIndices.Count == 1)
		{
			num = MainListView.SelectedIndices[0];
		}
		if (num >= 0 && CurrentFiles != null && CurrentFiles.Count > num)
		{
			MainListItem item = CurrentFiles[num];
			TryPreviewItem(item);
		}
	}

	private void FileConfigureGamesMenu_Click(object sender, EventArgs e)
	{
		GamesForm gamesForm = new GamesForm();
		gamesForm.ShowDialog(this);
		if (gamesForm.GamesChanged)
		{
			ClearMainTreeView();
			InitGames();
			Init();
		}
	}

	private void FileOpenFolderMenu_Click(object sender, EventArgs e)
	{
		OpenFolder();
	}

	private void FileExitMenu_Click(object sender, EventArgs e)
	{
		Close();
	}

	private void EditViewMenu_Click(object sender, EventArgs e)
	{
		ViewSelected();
	}

	private void EditViewHexMenu_Click(object sender, EventArgs e)
	{
		ViewSelectedHex();
	}

	private void EditViewAnalysisMenu_Click(object sender, EventArgs e)
	{
		ViewSelectedAnalysis();
	}

	private void EditExportXmlMenu_Click(object sender, EventArgs e)
	{
		ExportXml();
	}

	private void EditExtractRawMenu_Click(object sender, EventArgs e)
	{
		ExtractRaw();
	}

	private void EditImportXmlMenu_Click(object sender, EventArgs e)
	{
		ImportXmlDialog();
	}

	private void EditImportRawMenu_Click(object sender, EventArgs e)
	{
		ImportRaw();
	}

	private void EditCopyMenu_Click(object sender, EventArgs e)
	{
		CopySelected();
	}

	private void EditCopyPathMenu_Click(object sender, EventArgs e)
	{
		CopyPath();
	}

	private void EditCopyFileListMenu_Click(object sender, EventArgs e)
	{
		CopyFileList();
	}

	private void EditPasteMenu_Click(object sender, EventArgs e)
	{
		Paste();
	}

	private void EditRenameMenu_Click(object sender, EventArgs e)
	{
		RenameSelected();
	}

	private void EditDeleteMenu_Click(object sender, EventArgs e)
	{
		DeleteSelected();
	}

	private void EditSelectAllMenu_Click(object sender, EventArgs e)
	{
		SelectAll();
	}

	private void ViewLargeIconsMenu_Click(object sender, EventArgs e)
	{
		SetView(System.Windows.Forms.View.LargeIcon);
	}

	private void ViewSmallIconsMenu_Click(object sender, EventArgs e)
	{
		SetView(System.Windows.Forms.View.SmallIcon);
	}

	private void ViewListMenu_Click(object sender, EventArgs e)
	{
		SetView(System.Windows.Forms.View.List);
	}

	private void ViewDetailsMenu_Click(object sender, EventArgs e)
	{
		SetView(System.Windows.Forms.View.Details);
	}

	private void ViewThemeWindowsMenu_Click(object sender, EventArgs e)
	{
		ChangeTheme("windows");
	}

	private void ViewThemeDarkMenu_Click(object sender, EventArgs e)
	{
		ChangeTheme("dark");
	}

	private void ToolsBinSearchMenu_Click(object sender, EventArgs e)
	{
		new BinarySearchForm(this).Show();
	}

	private void ToolsHashGeneratorMenu_Click(object sender, EventArgs e)
	{
		new HashGenForm(this).Show();
	}

	private void ToolsHashLookupMenu_Click(object sender, EventArgs e)
	{
		new HashLookupForm(this).Show();
	}

	private void ToolsAudioExplorerMenu_Click(object sender, EventArgs e)
	{
		FileManager fileManager = GetCurrentFileManager();
		new AudioForm(fileManager == null ? null : (string path) =>
		{
			byte[] data = File.ReadAllBytes(path);
			return fileManager.LoadAudioPack(fileManager.CreateFileEntry(Path.GetFileName(path), path, ref data), data);
		}).Show(this);
	}

	/// <summary>The files selected in the list, with their bytes (archive entries extracted, loose files read).</summary>
	private IEnumerable<(MainListItem Item, GameArchiveFileInfo File, byte[] Data)> SelectedFileData()
	{
		foreach (int index in MainListView.SelectedIndices)
		{
			if (index < 0 || index >= CurrentFiles.Count)
			{
				continue;
			}
			MainListItem item = CurrentFiles[index];
			if (item.File?.Archive != null)
			{
				yield return (item, item.File, item.File.Archive.ExtractFile(item.File));
			}
			else if (item.Folder == null && !string.IsNullOrEmpty(item.FullPath) && File.Exists(item.FullPath))
			{
				byte[] data = File.ReadAllBytes(item.FullPath);
				yield return (item, GetFileManager(item).CreateFileEntry(item.Name, item.FullPath, ref data), data);
			}
		}
	}

	private void ToolsTextTablesMenu_Click(object sender, EventArgs e)
	{
		try
		{
			TextTablesForm form = new TextTablesForm();
			var selected = MainListView.SelectedIndices.Count == 1 ? SelectedFileData().FirstOrDefault() : default;
			IReadOnlyList<StringTable> tables = selected.Item != null ? GetFileManager(selected.Item).LoadStringTables(selected.File, selected.Data) : null;
			form.Show(this);
			if (tables != null)
			{
				form.LoadTables(tables, selected.Item.Name);
				return;
			}
			FileManager fileManager = GetCurrentFileManager();
			if (fileManager != null)
			{
				form.LoadTablesAsync(progress => fileManager.LoadGameStringTables(progress), "Game");
			}
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ToolsScriptsMenu_Click(object sender, EventArgs e)
	{
		try
		{
			ScriptViewerForm form = NewScriptViewer(GetCurrentFileManager());
			form.Show(this);
			var errors = new List<string>();
			foreach (var (item, file, data) in SelectedFileData())
			{
				try
				{
					form.AddScript(GetFileManager(item).LoadScript(file, data));
				}
				catch (InvalidDataException ex)
				{
					errors.Add(ex.Message);
				}
			}
			if (errors.Count > 0)
			{
				MessageBoxEx.Show(this, string.Join(Environment.NewLine, errors.Take(20)));
			}
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ToolsMetadataViewerMenu_Click(object sender, EventArgs e)
	{
		try
		{
			FileManager fileManager = GetCurrentFileManager();
			MetadataViewerForm form = new MetadataViewerForm(fileManager == null ? null : (string path) =>
			{
				byte[] bytes = File.ReadAllBytes(path);
				string xml = fileManager.ConvertToXml(fileManager.CreateFileEntry(Path.GetFileName(path), path, ref bytes), bytes, out _, out _);
				return (xml, Path.GetFileName(path));
			});
			form.Show(this);
			var selected = MainListView.SelectedIndices.Count == 1 ? SelectedFileData().FirstOrDefault() : default;
			if (selected.Item != null)
			{
				string xml = GetFileManager(selected.Item).ConvertToXml(selected.File, selected.Data, out _, out _);
				form.LoadXml(xml, selected.Item.Name);
			}
		}
		catch (System.Xml.XmlException ex)
		{
			MessageBoxEx.Show(this, "The selected file did not turn into XML: " + ex.Message);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ToolsLearnedNamesMenu_Click(object sender, EventArgs e)
	{
		FileManager fileManager = GetCurrentFileManager();
		LearnedNameStore store = fileManager?.NameStore;
		if (store == null)
		{
			MessageBoxEx.Show(this, "This game plugin does not learn names.");
			return;
		}
		new LearnedNamesForm(store, () => SelectedFileData().Sum(f => f.Data == null ? 0 : store.Learn(f.File, f.Data))).Show(this);
	}

	private void OptionsStartInEditModeMenu_Click(object sender, EventArgs e)
	{
		OptionsStartInEditModeMenu.Checked = !OptionsStartInEditModeMenu.Checked;
		StartInEditModeSetting.Set(OptionsStartInEditModeMenu.Checked);
	}

	private void OptionsStartInFolderDefaultMenu_Click(object sender, EventArgs e)
	{
		StartFolderSetting.Set(string.Empty);
		OptionsStartInFolderValueMenu.Text = "(Default)";
	}

	private void OptionsStartInFolderCurrentMenu_Click(object sender, EventArgs e)
	{
		if (CurrentFolder != null)
		{
			StartFolderSetting.Set(CurrentFolder.Path);
			OptionsStartInFolderValueMenu.Text = (string.IsNullOrEmpty(CurrentFolder.Path) ? "(Default)" : CurrentFolder.Path);
		}
	}

	private void BackButton_ButtonClick(object sender, EventArgs e)
	{
		GoBack();
	}

	private void BackListButton_Click(object sender, EventArgs e)
	{
		if ((sender as ToolStripItem)?.Tag is MainTreeFolder toFolder)
		{
			GoBack(toFolder);
		}
	}

	private void ForwardButton_ButtonClick(object sender, EventArgs e)
	{
		GoForward();
	}

	private void ForwardListButton_Click(object sender, EventArgs e)
	{
		if ((sender as ToolStripItem)?.Tag is MainTreeFolder toFolder)
		{
			GoForward(toFolder);
		}
	}

	private void UpButton_ButtonClick(object sender, EventArgs e)
	{
		GoUp();
	}

	private void UpListButton_Click(object sender, EventArgs e)
	{
		if ((sender as ToolStripItem)?.Tag is MainTreeFolder toFolder)
		{
			GoUp(toFolder);
		}
	}

	private void LocationTextBox_KeyPress(object sender, KeyPressEventArgs e)
	{
		if (e.KeyChar == '\r')
		{
			Navigate(LocationTextBox.Text);
			e.Handled = true;
		}
	}

	private void LocationTextBox_Enter(object sender, EventArgs e)
	{
		BeginInvoke(() =>
		{
			LocationTextBox.SelectAll();
		});
	}

	private void GoButton_Click(object sender, EventArgs e)
	{
		Navigate(LocationTextBox.Text);
	}

	private void RefreshButton_Click(object sender, EventArgs e)
	{
		Task.Run(() =>
		{
			RefreshMainTreeView();
		});
	}

	private void EditModeButton_Click(object sender, EventArgs e)
	{
		EnableEditMode(!EditMode);
	}

	private void SelectionPreviewButton_Click(object sender, EventArgs e)
	{
		ToggleSelectionPreview();
	}

	private void SearchTextBox_KeyPress(object sender, KeyPressEventArgs e)
	{
		if (e.KeyChar == '\r')
		{
			SearchButton_ButtonClick(sender, e);
			e.Handled = true;
		}
	}

	private void SearchTextBox_TextChanged(object sender, EventArgs e)
	{
		if (SearchFilterButton.Checked)
		{
			FilterUpdate();
		}
	}

	private void SearchTextBox_Enter(object sender, EventArgs e)
	{
		BeginInvoke(() =>
		{
			SearchTextBox.SelectAll();
		});
	}

	private void SearchButton_ButtonClick(object sender, EventArgs e)
	{
		if (SearchGlobalButton.Checked)
		{
			Search(SearchTextBox.Text);
		}
		else
		{
			Filter(SearchTextBox.Text);
		}
	}

	private void SearchGlobalButton_Click(object sender, EventArgs e)
	{
		Search(SearchTextBox.Text);
	}

	private void SearchFilterButton_Click(object sender, EventArgs e)
	{
		Filter(SearchTextBox.Text);
	}

	private void TreeContextCopyPathMenu_Click(object sender, EventArgs e)
	{
		if (MainTreeView.SelectedNode?.Tag is MainTreeFolder mainTreeFolder)
		{
			CopyPath(mainTreeFolder.FullPath);
		}
	}

	private void TreeContextWinExplorerMenu_Click(object sender, EventArgs e)
	{
		string path = (MainTreeView.SelectedNode?.Tag as MainTreeFolder)?.FullPath ?? CurrentFolder?.Game?.GameFolder ?? "";
		ShowInExplorer(path);
	}

	private void TreeContextExpandMenu_Click(object sender, EventArgs e)
	{
		if (MainTreeView.SelectedNode != null)
		{
			MainTreeView.SelectedNode.Expand();
		}
	}

	private void TreeContextCollapseMenu_Click(object sender, EventArgs e)
	{
		if (MainTreeView.SelectedNode != null)
		{
			MainTreeView.SelectedNode.Collapse();
		}
	}

	private void TreeContextCollapseAllMenu_Click(object sender, EventArgs e)
	{
		TreeNode selectedNode = MainTreeView.SelectedNode;
		foreach (TreeNode node in MainTreeView.Nodes)
		{
			foreach (TreeNode node2 in node.Nodes)
			{
				node2.Collapse(ignoreChildren: false);
			}
		}
		if (MainTreeView.SelectedNode != selectedNode)
		{
			TreeViewEventArgs e2 = new TreeViewEventArgs(MainTreeView.SelectedNode);
			MainTreeView_AfterSelect(MainTreeView, e2);
		}
	}

	private void TreeContextCloseFolderMenu_Click(object sender, EventArgs e)
	{
		MainTreeFolder folder = MainTreeView.SelectedNode?.Tag as MainTreeFolder;
		CloseFolder(folder);
	}

	private void ListContextViewMenu_Click(object sender, EventArgs e)
	{
		ViewSelected();
	}

	private void ListContextOpenMapEditorMenu_Click(object sender, EventArgs e)
	{
		if (MainListView.SelectedItems.Count == 0 || !(MainListView.SelectedItems[0].Tag is MainListItem item))
		{
			return;
		}
		try
		{
			FileManager fileManager = GetFileManager(item);
			byte[] data = item.File != null ? item.File.Archive?.ExtractFile(item.File) : (File.Exists(item.FullPath) ? File.ReadAllBytes(item.FullPath) : null);
			GameArchiveFileInfo entry = item.File ?? CreateFileEntry(item, item.Name, item.FullPath, ref data);
			if (entry == null || fileManager == null)
			{
				return;
			}
			MapEditorForm editorForm = new MapEditorForm(this);
			editorForm.Show();
			editorForm.LoadYmap(entry, fileManager, data);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.ToString());
		}
	}

	private void ListContextViewHexMenu_Click(object sender, EventArgs e)
	{
		ViewSelectedHex();
	}

	private void ListContextViewAnalysisMenu_Click(object sender, EventArgs e)
	{
		ViewSelectedAnalysis();
	}

	private void ListContextExportXmlMenu_Click(object sender, EventArgs e)
	{
		ExportXml();
	}

	private void ListContextExtractRawMenu_Click(object sender, EventArgs e)
	{
		ExtractRaw();
	}

	private void ListContextExtractUncompressedMenu_Click(object sender, EventArgs e)
	{
		ExtractUncompressed();
	}

	private void ListContextNewFolderMenu_Click(object sender, EventArgs e)
	{
		NewFolder();
	}

	private void ListContextNewArchiveMenu_Click(object sender, EventArgs e)
	{
		NewArchive();
	}

	private void ListContextNewFileMenu_Click(object sender, EventArgs e)
	{
		if (sender is ToolStripMenuItem { Tag: FileCreateInfo tag })
		{
			NewFile(tag);
		}
	}

	private void ListContextImportXmlMenu_Click(object sender, EventArgs e)
	{
		ImportXmlDialog();
	}

	private void ListContextImportRawMenu_Click(object sender, EventArgs e)
	{
		ImportRaw();
	}

	private void ListContextCopyMenu_Click(object sender, EventArgs e)
	{
		CopySelected();
	}

	private void ListContextCopyPathMenu_Click(object sender, EventArgs e)
	{
		CopyPath();
	}

	private void ListContextCopyFileListMenu_Click(object sender, EventArgs e)
	{
		CopyFileList();
	}

	private void ListContextPasteMenu_Click(object sender, EventArgs e)
	{
		Paste();
	}

	private void ListContextOpenFileLocationMenu_Click(object sender, EventArgs e)
	{
		OpenFileLocation();
	}

	private void ListContextRenameMenu_Click(object sender, EventArgs e)
	{
		RenameSelected();
	}

	private void ListContextDeleteMenu_Click(object sender, EventArgs e)
	{
		DeleteSelected();
	}

	private void ListContextDefragmentMenu_Click(object sender, EventArgs e)
	{
		DefragmentSelected();
	}

	private void ListContextSelectAllMenu_Click(object sender, EventArgs e)
	{
		SelectAll();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		this.components = new System.ComponentModel.Container();
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.ExploreForm));
		this.MainMenu = new System.Windows.Forms.MenuStrip();
		this.FileMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileConfigureGamesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator15 = new System.Windows.Forms.ToolStripSeparator();
		this.FileOpenFolderMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator7 = new System.Windows.Forms.ToolStripSeparator();
		this.FileExitMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditViewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditViewHexMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditViewAnalysisMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator3 = new System.Windows.Forms.ToolStripSeparator();
		this.EditExportXmlMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditExtractRawMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator4 = new System.Windows.Forms.ToolStripSeparator();
		this.EditImportXmlMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditImportRawMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditImportMenuSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.EditCopyMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditCopyPathMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditCopyFileListMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditPasteMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator9 = new System.Windows.Forms.ToolStripSeparator();
		this.EditRenameMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditDeleteMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditEditModeMenuSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.EditSelectAllMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewLargeIconsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewSmallIconsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewListMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewDetailsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator11 = new System.Windows.Forms.ToolStripSeparator();
		this.ViewThemeMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewThemeWindowsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewThemeDarkMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsBinSearchMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsHashGeneratorMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsHashLookupMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator1 = new System.Windows.Forms.ToolStripSeparator();
		this.ToolsAudioExplorerMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsTextTablesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsLearnedNamesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsScriptsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsMetadataViewerMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsStartInEditModeMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsStartInFolderMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsStartInFolderValueMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator12 = new System.Windows.Forms.ToolStripSeparator();
		this.OptionsStartInFolderDefaultMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsStartInFolderCurrentMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.MainToolbar = new Vanta.Forms.Controls.ToolStripFix();
		this.BackButton = new System.Windows.Forms.ToolStripSplitButton();
		this.BackListButton = new System.Windows.Forms.ToolStripMenuItem();
		this.ForwardButton = new System.Windows.Forms.ToolStripSplitButton();
		this.ForwardListButton = new System.Windows.Forms.ToolStripMenuItem();
		this.UpButton = new System.Windows.Forms.ToolStripSplitButton();
		this.UpListButton = new System.Windows.Forms.ToolStripMenuItem();
		this.LocationTextBox = new Vanta.Forms.Controls.ToolStripSpringTextBox();
		this.GoButton = new System.Windows.Forms.ToolStripButton();
		this.RefreshButton = new System.Windows.Forms.ToolStripButton();
		this.toolStripSeparator10 = new System.Windows.Forms.ToolStripSeparator();
		this.EditModeButton = new System.Windows.Forms.ToolStripButton();
		this.toolStripSeparator2 = new System.Windows.Forms.ToolStripSeparator();
		this.SelectionPreviewButton = new System.Windows.Forms.ToolStripButton();
		this.toolStripSeparator16 = new System.Windows.Forms.ToolStripSeparator();
		this.SearchTextBox = new System.Windows.Forms.ToolStripTextBox();
		this.SearchButton = new Vanta.Forms.Controls.ToolStripSplitButtonFix();
		this.SearchGlobalButton = new System.Windows.Forms.ToolStripMenuItem();
		this.SearchFilterButton = new System.Windows.Forms.ToolStripMenuItem();
		this.MainStatusBar = new System.Windows.Forms.StatusStrip();
		this.StatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.TreeContextMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
		this.TreeContextCopyPathMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.TreeContextWinExplorerMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator8 = new System.Windows.Forms.ToolStripSeparator();
		this.TreeContextExpandMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.TreeContextCollapseMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.TreeContextCollapseAllMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.TreeContextCloseFolderSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.TreeContextCloseFolderMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
		this.ListContextViewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextOpenMapEditorMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextViewHexMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextViewAnalysisMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator5 = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextExportXmlMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextExtractRawMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextExtractUncompressedMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator6 = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextNewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextNewFolderMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextNewArchiveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator13 = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextNewFileMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextImportXmlMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextImportRawMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextImportSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextCopyMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextCopyPathMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextCopyFileListMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextPasteMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.toolStripSeparator14 = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextOpenFileLocationMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextOpenFileLocationSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextRenameMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextDeleteMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextEditSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextDefragmentMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ListContextDefragmentSeparator = new System.Windows.Forms.ToolStripSeparator();
		this.ListContextSelectAllMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.SaveFileDialog = new System.Windows.Forms.SaveFileDialog();
		this.OpenFileDialog = new System.Windows.Forms.OpenFileDialog();
		this.FolderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
		this.MainSplitContainer = new System.Windows.Forms.SplitContainer();
		this.MainTreeView = new System.Windows.Forms.TreeView();
		this.MainListView = new Vanta.Forms.Themes.ThemeListView();
		this.MainNameColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.MainTypeColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.MainSizeColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.MainAttrColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.MainPathColumnHeader = new System.Windows.Forms.ColumnHeader();
		this.EditModeBaseWarningPanel = new Vanta.Forms.Themes.ThemeIgnorePanel();
		this.pictureBox1 = new System.Windows.Forms.PictureBox();
		this.label1 = new System.Windows.Forms.Label();
		this.EditModeModsWarningPanel = new Vanta.Forms.Themes.ThemeIgnorePanel();
		this.pictureBox2 = new System.Windows.Forms.PictureBox();
		this.label2 = new System.Windows.Forms.Label();
		this.FileIcons16 = new Vanta.Forms.Utilities.FileIcons(this.components);
		this.MainMenu.SuspendLayout();
		this.MainToolbar.SuspendLayout();
		this.MainStatusBar.SuspendLayout();
		this.TreeContextMenu.SuspendLayout();
		this.ListContextMenu.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.MainSplitContainer).BeginInit();
		this.MainSplitContainer.Panel1.SuspendLayout();
		this.MainSplitContainer.Panel2.SuspendLayout();
		this.MainSplitContainer.SuspendLayout();
		this.EditModeBaseWarningPanel.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.pictureBox1).BeginInit();
		this.EditModeModsWarningPanel.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.pictureBox2).BeginInit();
		base.SuspendLayout();
		this.MainMenu.Items.AddRange(this.FileMenu, this.EditMenu, this.ViewMenu, this.ToolsMenu, this.OptionsMenu);
		this.MainMenu.Location = new System.Drawing.Point(0, 0);
		this.MainMenu.Name = "MainMenu";
		this.MainMenu.Padding = new System.Windows.Forms.Padding(7, 2, 0, 2);
		this.MainMenu.RenderMode = System.Windows.Forms.ToolStripRenderMode.Professional;
		this.MainMenu.Size = new System.Drawing.Size(1008, 24);
		this.MainMenu.TabIndex = 1;
		this.MainMenu.Text = "menuStrip1";
		this.FileMenu.DropDownItems.AddRange(this.FileConfigureGamesMenu, this.toolStripSeparator15, this.FileOpenFolderMenu, this.toolStripSeparator7, this.FileExitMenu);
		this.FileMenu.Name = "FileMenu";
		this.FileMenu.Size = new System.Drawing.Size(37, 20);
		this.FileMenu.Text = "File";
		this.FileConfigureGamesMenu.Name = "FileConfigureGamesMenu";
		this.FileConfigureGamesMenu.Size = new System.Drawing.Size(226, 22);
		this.FileConfigureGamesMenu.Text = "Configure Available Games...";
		this.FileConfigureGamesMenu.Click += new System.EventHandler(this.FileConfigureGamesMenu_Click);
		this.toolStripSeparator15.Name = "toolStripSeparator15";
		this.toolStripSeparator15.Size = new System.Drawing.Size(223, 6);
		this.FileOpenFolderMenu.Name = "FileOpenFolderMenu";
		this.FileOpenFolderMenu.Size = new System.Drawing.Size(226, 22);
		this.FileOpenFolderMenu.Text = "Open Folder...";
		this.FileOpenFolderMenu.Click += new System.EventHandler(this.FileOpenFolderMenu_Click);
		this.toolStripSeparator7.Name = "toolStripSeparator7";
		this.toolStripSeparator7.Size = new System.Drawing.Size(223, 6);
		this.FileExitMenu.Name = "FileExitMenu";
		this.FileExitMenu.ShortcutKeyDisplayString = "Alt+F4";
		this.FileExitMenu.Size = new System.Drawing.Size(226, 22);
		this.FileExitMenu.Text = "Exit";
		this.FileExitMenu.Click += new System.EventHandler(this.FileExitMenu_Click);
		this.EditMenu.DropDownItems.AddRange(this.EditViewMenu, this.EditViewHexMenu, this.EditViewAnalysisMenu, this.toolStripSeparator3, this.EditExportXmlMenu, this.EditExtractRawMenu, this.toolStripSeparator4, this.EditImportXmlMenu, this.EditImportRawMenu, this.EditImportMenuSeparator, this.EditCopyMenu, this.EditCopyPathMenu, this.EditCopyFileListMenu, this.EditPasteMenu, this.toolStripSeparator9, this.EditRenameMenu, this.EditDeleteMenu, this.EditEditModeMenuSeparator, this.EditSelectAllMenu);
		this.EditMenu.Name = "EditMenu";
		this.EditMenu.Size = new System.Drawing.Size(39, 20);
		this.EditMenu.Text = "Edit";
		this.EditViewMenu.Image = (System.Drawing.Image)resources.GetObject("EditViewMenu.Image");
		this.EditViewMenu.Name = "EditViewMenu";
		this.EditViewMenu.ShortcutKeyDisplayString = "Ctrl+P";
		this.EditViewMenu.Size = new System.Drawing.Size(203, 22);
		this.EditViewMenu.Text = "View...";
		this.EditViewMenu.Click += new System.EventHandler(this.EditViewMenu_Click);
		this.EditViewHexMenu.Image = (System.Drawing.Image)resources.GetObject("EditViewHexMenu.Image");
		this.EditViewHexMenu.Name = "EditViewHexMenu";
		this.EditViewHexMenu.ShortcutKeyDisplayString = "Ctrl+H";
		this.EditViewHexMenu.Size = new System.Drawing.Size(203, 22);
		this.EditViewHexMenu.Text = "View Hex...";
		this.EditViewHexMenu.Click += new System.EventHandler(this.EditViewHexMenu_Click);
		this.EditViewAnalysisMenu.Name = "EditViewAnalysisMenu";
		this.EditViewAnalysisMenu.Size = new System.Drawing.Size(203, 22);
		this.EditViewAnalysisMenu.Text = "View Analysis...";
		this.EditViewAnalysisMenu.Click += new System.EventHandler(this.EditViewAnalysisMenu_Click);
		this.toolStripSeparator3.Name = "toolStripSeparator3";
		this.toolStripSeparator3.Size = new System.Drawing.Size(200, 6);
		this.EditExportXmlMenu.Image = (System.Drawing.Image)resources.GetObject("EditExportXmlMenu.Image");
		this.EditExportXmlMenu.Name = "EditExportXmlMenu";
		this.EditExportXmlMenu.ShortcutKeyDisplayString = "Ctrl+S";
		this.EditExportXmlMenu.Size = new System.Drawing.Size(203, 22);
		this.EditExportXmlMenu.Text = "Export XML...";
		this.EditExportXmlMenu.Click += new System.EventHandler(this.EditExportXmlMenu_Click);
		this.EditExtractRawMenu.Image = (System.Drawing.Image)resources.GetObject("EditExtractRawMenu.Image");
		this.EditExtractRawMenu.Name = "EditExtractRawMenu";
		this.EditExtractRawMenu.ShortcutKeyDisplayString = "Ctrl+E";
		this.EditExtractRawMenu.Size = new System.Drawing.Size(203, 22);
		this.EditExtractRawMenu.Text = "Extract Raw...";
		this.EditExtractRawMenu.Click += new System.EventHandler(this.EditExtractRawMenu_Click);
		this.toolStripSeparator4.Name = "toolStripSeparator4";
		this.toolStripSeparator4.Size = new System.Drawing.Size(200, 6);
		this.EditImportXmlMenu.Image = (System.Drawing.Image)resources.GetObject("EditImportXmlMenu.Image");
		this.EditImportXmlMenu.Name = "EditImportXmlMenu";
		this.EditImportXmlMenu.ShortcutKeyDisplayString = "Shift+Ins";
		this.EditImportXmlMenu.Size = new System.Drawing.Size(203, 22);
		this.EditImportXmlMenu.Text = "Import XML...";
		this.EditImportXmlMenu.Visible = false;
		this.EditImportXmlMenu.Click += new System.EventHandler(this.EditImportXmlMenu_Click);
		this.EditImportRawMenu.Image = (System.Drawing.Image)resources.GetObject("EditImportRawMenu.Image");
		this.EditImportRawMenu.Name = "EditImportRawMenu";
		this.EditImportRawMenu.ShortcutKeyDisplayString = "Ins";
		this.EditImportRawMenu.Size = new System.Drawing.Size(203, 22);
		this.EditImportRawMenu.Text = "Import Raw...";
		this.EditImportRawMenu.Visible = false;
		this.EditImportRawMenu.Click += new System.EventHandler(this.EditImportRawMenu_Click);
		this.EditImportMenuSeparator.Name = "EditImportMenuSeparator";
		this.EditImportMenuSeparator.Size = new System.Drawing.Size(200, 6);
		this.EditImportMenuSeparator.Visible = false;
		this.EditCopyMenu.Image = (System.Drawing.Image)resources.GetObject("EditCopyMenu.Image");
		this.EditCopyMenu.Name = "EditCopyMenu";
		this.EditCopyMenu.ShortcutKeyDisplayString = "Ctrl+C";
		this.EditCopyMenu.Size = new System.Drawing.Size(203, 22);
		this.EditCopyMenu.Text = "Copy";
		this.EditCopyMenu.Click += new System.EventHandler(this.EditCopyMenu_Click);
		this.EditCopyPathMenu.Name = "EditCopyPathMenu";
		this.EditCopyPathMenu.ShortcutKeyDisplayString = "Ctrl+Shift+C";
		this.EditCopyPathMenu.Size = new System.Drawing.Size(203, 22);
		this.EditCopyPathMenu.Text = "Copy Path";
		this.EditCopyPathMenu.Click += new System.EventHandler(this.EditCopyPathMenu_Click);
		this.EditCopyFileListMenu.Name = "EditCopyFileListMenu";
		this.EditCopyFileListMenu.Size = new System.Drawing.Size(203, 22);
		this.EditCopyFileListMenu.Text = "Copy File List";
		this.EditCopyFileListMenu.Click += new System.EventHandler(this.EditCopyFileListMenu_Click);
		this.EditPasteMenu.Name = "EditPasteMenu";
		this.EditPasteMenu.Size = new System.Drawing.Size(203, 22);
		this.EditPasteMenu.Text = "Paste";
		this.EditPasteMenu.Click += new System.EventHandler(this.EditPasteMenu_Click);
		this.toolStripSeparator9.Name = "toolStripSeparator9";
		this.toolStripSeparator9.Size = new System.Drawing.Size(200, 6);
		this.EditRenameMenu.Image = (System.Drawing.Image)resources.GetObject("EditRenameMenu.Image");
		this.EditRenameMenu.Name = "EditRenameMenu";
		this.EditRenameMenu.ShortcutKeyDisplayString = "F2";
		this.EditRenameMenu.Size = new System.Drawing.Size(203, 22);
		this.EditRenameMenu.Text = "Rename...";
		this.EditRenameMenu.Visible = false;
		this.EditRenameMenu.Click += new System.EventHandler(this.EditRenameMenu_Click);
		this.EditDeleteMenu.Image = (System.Drawing.Image)resources.GetObject("EditDeleteMenu.Image");
		this.EditDeleteMenu.Name = "EditDeleteMenu";
		this.EditDeleteMenu.ShortcutKeyDisplayString = "Shift+Del";
		this.EditDeleteMenu.Size = new System.Drawing.Size(203, 22);
		this.EditDeleteMenu.Text = "Delete";
		this.EditDeleteMenu.Visible = false;
		this.EditDeleteMenu.Click += new System.EventHandler(this.EditDeleteMenu_Click);
		this.EditEditModeMenuSeparator.Name = "EditEditModeMenuSeparator";
		this.EditEditModeMenuSeparator.Size = new System.Drawing.Size(200, 6);
		this.EditEditModeMenuSeparator.Visible = false;
		this.EditSelectAllMenu.Name = "EditSelectAllMenu";
		this.EditSelectAllMenu.ShortcutKeyDisplayString = "Ctrl+A";
		this.EditSelectAllMenu.Size = new System.Drawing.Size(203, 22);
		this.EditSelectAllMenu.Text = "Select All";
		this.EditSelectAllMenu.Click += new System.EventHandler(this.EditSelectAllMenu_Click);
		this.ViewMenu.DropDownItems.AddRange(this.ViewLargeIconsMenu, this.ViewSmallIconsMenu, this.ViewListMenu, this.ViewDetailsMenu, this.toolStripSeparator11, this.ViewThemeMenu);
		this.ViewMenu.Name = "ViewMenu";
		this.ViewMenu.Size = new System.Drawing.Size(44, 20);
		this.ViewMenu.Text = "View";
		this.ViewLargeIconsMenu.Name = "ViewLargeIconsMenu";
		this.ViewLargeIconsMenu.Size = new System.Drawing.Size(134, 22);
		this.ViewLargeIconsMenu.Text = "Large Icons";
		this.ViewLargeIconsMenu.Click += new System.EventHandler(this.ViewLargeIconsMenu_Click);
		this.ViewSmallIconsMenu.Name = "ViewSmallIconsMenu";
		this.ViewSmallIconsMenu.Size = new System.Drawing.Size(134, 22);
		this.ViewSmallIconsMenu.Text = "Small Icons";
		this.ViewSmallIconsMenu.Click += new System.EventHandler(this.ViewSmallIconsMenu_Click);
		this.ViewListMenu.Name = "ViewListMenu";
		this.ViewListMenu.Size = new System.Drawing.Size(134, 22);
		this.ViewListMenu.Text = "List";
		this.ViewListMenu.Click += new System.EventHandler(this.ViewListMenu_Click);
		this.ViewDetailsMenu.Checked = true;
		this.ViewDetailsMenu.CheckState = System.Windows.Forms.CheckState.Checked;
		this.ViewDetailsMenu.Name = "ViewDetailsMenu";
		this.ViewDetailsMenu.Size = new System.Drawing.Size(134, 22);
		this.ViewDetailsMenu.Text = "Details";
		this.ViewDetailsMenu.Click += new System.EventHandler(this.ViewDetailsMenu_Click);
		this.toolStripSeparator11.Name = "toolStripSeparator11";
		this.toolStripSeparator11.Size = new System.Drawing.Size(131, 6);
		this.ViewThemeMenu.DropDownItems.AddRange(this.ViewThemeWindowsMenu, this.ViewThemeDarkMenu);
		this.ViewThemeMenu.Name = "ViewThemeMenu";
		this.ViewThemeMenu.Size = new System.Drawing.Size(134, 22);
		this.ViewThemeMenu.Text = "Theme";
		this.ViewThemeWindowsMenu.Checked = true;
		this.ViewThemeWindowsMenu.CheckState = System.Windows.Forms.CheckState.Checked;
		this.ViewThemeWindowsMenu.Name = "ViewThemeWindowsMenu";
		this.ViewThemeWindowsMenu.Size = new System.Drawing.Size(123, 22);
		this.ViewThemeWindowsMenu.Text = "Windows";
		this.ViewThemeWindowsMenu.Click += new System.EventHandler(this.ViewThemeWindowsMenu_Click);
		this.ViewThemeDarkMenu.Name = "ViewThemeDarkMenu";
		this.ViewThemeDarkMenu.Size = new System.Drawing.Size(123, 22);
		this.ViewThemeDarkMenu.Text = "Dark";
		this.ViewThemeDarkMenu.Click += new System.EventHandler(this.ViewThemeDarkMenu_Click);
		this.ToolsMenu.DropDownItems.AddRange(this.ToolsBinSearchMenu, this.ToolsHashGeneratorMenu, this.ToolsHashLookupMenu, this.toolStripSeparator1, this.ToolsAudioExplorerMenu, this.ToolsTextTablesMenu, this.ToolsLearnedNamesMenu, this.ToolsScriptsMenu, this.ToolsMetadataViewerMenu);
		this.ToolsMenu.Name = "ToolsMenu";
		this.ToolsMenu.Size = new System.Drawing.Size(46, 20);
		this.ToolsMenu.Text = "Tools";
		this.ToolsBinSearchMenu.Name = "ToolsBinSearchMenu";
		this.ToolsBinSearchMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsBinSearchMenu.Text = "Binary Search...";
		this.ToolsBinSearchMenu.Click += new System.EventHandler(this.ToolsBinSearchMenu_Click);
		this.ToolsHashGeneratorMenu.Name = "ToolsHashGeneratorMenu";
		this.ToolsHashGeneratorMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsHashGeneratorMenu.Text = "Hash Generator...";
		this.ToolsHashGeneratorMenu.Click += new System.EventHandler(this.ToolsHashGeneratorMenu_Click);
		this.ToolsHashLookupMenu.Name = "ToolsHashLookupMenu";
		this.ToolsHashLookupMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsHashLookupMenu.Text = "Hash Lookup...";
		this.ToolsHashLookupMenu.Click += new System.EventHandler(this.ToolsHashLookupMenu_Click);
		this.toolStripSeparator1.Name = "toolStripSeparator1";
		this.toolStripSeparator1.Size = new System.Drawing.Size(162, 6);
		this.ToolsAudioExplorerMenu.Name = "ToolsAudioExplorerMenu";
		this.ToolsAudioExplorerMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsAudioExplorerMenu.Text = "Audio Explorer...";
		this.ToolsAudioExplorerMenu.Click += new System.EventHandler(this.ToolsAudioExplorerMenu_Click);
		this.ToolsTextTablesMenu.Name = "ToolsTextTablesMenu";
		this.ToolsTextTablesMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsTextTablesMenu.Text = "Text Tables...";
		this.ToolsTextTablesMenu.Click += new System.EventHandler(this.ToolsTextTablesMenu_Click);
		this.ToolsLearnedNamesMenu.Name = "ToolsLearnedNamesMenu";
		this.ToolsLearnedNamesMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsLearnedNamesMenu.Text = "Learned Names...";
		this.ToolsLearnedNamesMenu.Click += new System.EventHandler(this.ToolsLearnedNamesMenu_Click);
		this.ToolsScriptsMenu.Name = "ToolsScriptsMenu";
		this.ToolsScriptsMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsScriptsMenu.Text = "Scripts...";
		this.ToolsScriptsMenu.Click += new System.EventHandler(this.ToolsScriptsMenu_Click);
		this.ToolsMetadataViewerMenu.Name = "ToolsMetadataViewerMenu";
		this.ToolsMetadataViewerMenu.Size = new System.Drawing.Size(165, 22);
		this.ToolsMetadataViewerMenu.Text = "Metadata Viewer...";
		this.ToolsMetadataViewerMenu.Click += new System.EventHandler(this.ToolsMetadataViewerMenu_Click);
		this.OptionsMenu.DropDownItems.AddRange(this.OptionsStartInEditModeMenu, this.OptionsStartInFolderMenu);
		this.OptionsMenu.Name = "OptionsMenu";
		this.OptionsMenu.Size = new System.Drawing.Size(61, 20);
		this.OptionsMenu.Text = "Options";
		this.OptionsStartInEditModeMenu.Name = "OptionsStartInEditModeMenu";
		this.OptionsStartInEditModeMenu.Size = new System.Drawing.Size(168, 22);
		this.OptionsStartInEditModeMenu.Text = "Start in Edit mode";
		this.OptionsStartInEditModeMenu.Click += new System.EventHandler(this.OptionsStartInEditModeMenu_Click);
		this.OptionsStartInFolderMenu.DropDownItems.AddRange(this.OptionsStartInFolderValueMenu, this.toolStripSeparator12, this.OptionsStartInFolderDefaultMenu, this.OptionsStartInFolderCurrentMenu);
		this.OptionsStartInFolderMenu.Name = "OptionsStartInFolderMenu";
		this.OptionsStartInFolderMenu.Size = new System.Drawing.Size(168, 22);
		this.OptionsStartInFolderMenu.Text = "Start in Folder";
		this.OptionsStartInFolderValueMenu.Enabled = false;
		this.OptionsStartInFolderValueMenu.Name = "OptionsStartInFolderValueMenu";
		this.OptionsStartInFolderValueMenu.Size = new System.Drawing.Size(183, 22);
		this.OptionsStartInFolderValueMenu.Text = "(Default)";
		this.toolStripSeparator12.Name = "toolStripSeparator12";
		this.toolStripSeparator12.Size = new System.Drawing.Size(180, 6);
		this.OptionsStartInFolderDefaultMenu.Name = "OptionsStartInFolderDefaultMenu";
		this.OptionsStartInFolderDefaultMenu.Size = new System.Drawing.Size(183, 22);
		this.OptionsStartInFolderDefaultMenu.Text = "Set to Default";
		this.OptionsStartInFolderDefaultMenu.Click += new System.EventHandler(this.OptionsStartInFolderDefaultMenu_Click);
		this.OptionsStartInFolderCurrentMenu.Name = "OptionsStartInFolderCurrentMenu";
		this.OptionsStartInFolderCurrentMenu.Size = new System.Drawing.Size(183, 22);
		this.OptionsStartInFolderCurrentMenu.Text = "Set to Current Folder";
		this.OptionsStartInFolderCurrentMenu.Click += new System.EventHandler(this.OptionsStartInFolderCurrentMenu_Click);
		this.MainToolbar.CanOverflow = false;
		this.MainToolbar.Items.AddRange(this.BackButton, this.ForwardButton, this.UpButton, this.LocationTextBox, this.GoButton, this.RefreshButton, this.toolStripSeparator10, this.EditModeButton, this.toolStripSeparator2, this.SelectionPreviewButton, this.toolStripSeparator16, this.SearchTextBox, this.SearchButton);
		this.MainToolbar.Location = new System.Drawing.Point(0, 24);
		this.MainToolbar.Name = "MainToolbar";
		this.MainToolbar.Size = new System.Drawing.Size(1008, 25);
		this.MainToolbar.TabIndex = 2;
		this.MainToolbar.Text = "Main Toolbar";
		this.BackButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.BackButton.DropDownItems.AddRange(this.BackListButton);
		this.BackButton.Enabled = false;
		this.BackButton.Image = (System.Drawing.Image)resources.GetObject("BackButton.Image");
		this.BackButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.BackButton.Name = "BackButton";
		this.BackButton.Size = new System.Drawing.Size(32, 22);
		this.BackButton.Text = "Back";
		this.BackButton.ButtonClick += new System.EventHandler(this.BackButton_ButtonClick);
		this.BackListButton.Name = "BackListButton";
		this.BackListButton.Size = new System.Drawing.Size(100, 22);
		this.BackListButton.Text = "[List]";
		this.BackListButton.Click += new System.EventHandler(this.BackListButton_Click);
		this.ForwardButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ForwardButton.DropDownItems.AddRange(this.ForwardListButton);
		this.ForwardButton.Enabled = false;
		this.ForwardButton.Image = (System.Drawing.Image)resources.GetObject("ForwardButton.Image");
		this.ForwardButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ForwardButton.Name = "ForwardButton";
		this.ForwardButton.Size = new System.Drawing.Size(32, 22);
		this.ForwardButton.Text = "Forward";
		this.ForwardButton.ButtonClick += new System.EventHandler(this.ForwardButton_ButtonClick);
		this.ForwardListButton.Name = "ForwardListButton";
		this.ForwardListButton.Size = new System.Drawing.Size(100, 22);
		this.ForwardListButton.Text = "[List]";
		this.ForwardListButton.Click += new System.EventHandler(this.ForwardListButton_Click);
		this.UpButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.UpButton.DropDownItems.AddRange(this.UpListButton);
		this.UpButton.Enabled = false;
		this.UpButton.Image = (System.Drawing.Image)resources.GetObject("UpButton.Image");
		this.UpButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.UpButton.Name = "UpButton";
		this.UpButton.Size = new System.Drawing.Size(32, 22);
		this.UpButton.Text = "Up";
		this.UpButton.ButtonClick += new System.EventHandler(this.UpButton_ButtonClick);
		this.UpListButton.Name = "UpListButton";
		this.UpListButton.Size = new System.Drawing.Size(100, 22);
		this.UpListButton.Text = "[List]";
		this.UpListButton.Click += new System.EventHandler(this.UpListButton_Click);
		this.LocationTextBox.Name = "LocationTextBox";
		this.LocationTextBox.Size = new System.Drawing.Size(503, 25);
		this.LocationTextBox.Enter += new System.EventHandler(this.LocationTextBox_Enter);
		this.LocationTextBox.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.LocationTextBox_KeyPress);
		this.GoButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.GoButton.Enabled = false;
		this.GoButton.Image = (System.Drawing.Image)resources.GetObject("GoButton.Image");
		this.GoButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.GoButton.Name = "GoButton";
		this.GoButton.Size = new System.Drawing.Size(23, 22);
		this.GoButton.Text = "Go";
		this.GoButton.Click += new System.EventHandler(this.GoButton_Click);
		this.RefreshButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.RefreshButton.Enabled = false;
		this.RefreshButton.Image = (System.Drawing.Image)resources.GetObject("RefreshButton.Image");
		this.RefreshButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.RefreshButton.Name = "RefreshButton";
		this.RefreshButton.Size = new System.Drawing.Size(23, 22);
		this.RefreshButton.Text = "Refresh All";
		this.RefreshButton.Click += new System.EventHandler(this.RefreshButton_Click);
		this.toolStripSeparator10.Name = "toolStripSeparator10";
		this.toolStripSeparator10.Size = new System.Drawing.Size(6, 25);
		this.EditModeButton.Enabled = false;
		this.EditModeButton.Image = (System.Drawing.Image)resources.GetObject("EditModeButton.Image");
		this.EditModeButton.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
		this.EditModeButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.EditModeButton.Name = "EditModeButton";
		this.EditModeButton.Size = new System.Drawing.Size(81, 22);
		this.EditModeButton.Text = "Edit mode";
		this.EditModeButton.Click += new System.EventHandler(this.EditModeButton_Click);
		this.toolStripSeparator2.Name = "toolStripSeparator2";
		this.toolStripSeparator2.Size = new System.Drawing.Size(6, 25);
		this.SelectionPreviewButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SelectionPreviewButton.Image = (System.Drawing.Image)resources.GetObject("SelectionPreviewButton.Image");
		this.SelectionPreviewButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SelectionPreviewButton.Name = "SelectionPreviewButton";
		this.SelectionPreviewButton.Size = new System.Drawing.Size(23, 22);
		this.SelectionPreviewButton.Text = "Selection Preview";
		this.SelectionPreviewButton.ToolTipText = "Preview Selected Items";
		this.SelectionPreviewButton.Click += new System.EventHandler(this.SelectionPreviewButton_Click);
		this.toolStripSeparator16.Name = "toolStripSeparator16";
		this.toolStripSeparator16.Size = new System.Drawing.Size(6, 25);
		this.SearchTextBox.Name = "SearchTextBox";
		this.SearchTextBox.Size = new System.Drawing.Size(163, 25);
		this.SearchTextBox.Enter += new System.EventHandler(this.SearchTextBox_Enter);
		this.SearchTextBox.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.SearchTextBox_KeyPress);
		this.SearchTextBox.TextChanged += new System.EventHandler(this.SearchTextBox_TextChanged);
		this.SearchButton.CheckedBorderColor = System.Drawing.SystemColors.MenuHighlight;
		this.SearchButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SearchButton.DropDownItems.AddRange(this.SearchGlobalButton, this.SearchFilterButton);
		this.SearchButton.Enabled = false;
		this.SearchButton.Image = (System.Drawing.Image)resources.GetObject("SearchButton.Image");
		this.SearchButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SearchButton.Margin = new System.Windows.Forms.Padding(0, 1, 1, 2);
		this.SearchButton.Name = "SearchButton";
		this.SearchButton.Size = new System.Drawing.Size(32, 22);
		this.SearchButton.Text = "Global Search";
		this.SearchButton.ButtonClick += new System.EventHandler(this.SearchButton_ButtonClick);
		this.SearchGlobalButton.Checked = true;
		this.SearchGlobalButton.CheckState = System.Windows.Forms.CheckState.Checked;
		this.SearchGlobalButton.Image = (System.Drawing.Image)resources.GetObject("SearchGlobalButton.Image");
		this.SearchGlobalButton.Name = "SearchGlobalButton";
		this.SearchGlobalButton.Size = new System.Drawing.Size(146, 22);
		this.SearchGlobalButton.Text = "Global Search";
		this.SearchGlobalButton.Click += new System.EventHandler(this.SearchGlobalButton_Click);
		this.SearchFilterButton.Image = (System.Drawing.Image)resources.GetObject("SearchFilterButton.Image");
		this.SearchFilterButton.Name = "SearchFilterButton";
		this.SearchFilterButton.Size = new System.Drawing.Size(146, 22);
		this.SearchFilterButton.Text = "Filter";
		this.SearchFilterButton.Click += new System.EventHandler(this.SearchFilterButton_Click);
		this.MainStatusBar.Items.AddRange(this.StatusLabel);
		this.MainStatusBar.Location = new System.Drawing.Point(0, 707);
		this.MainStatusBar.Name = "MainStatusBar";
		this.MainStatusBar.Padding = new System.Windows.Forms.Padding(1, 0, 16, 0);
		this.MainStatusBar.Size = new System.Drawing.Size(1008, 22);
		this.MainStatusBar.TabIndex = 3;
		this.MainStatusBar.Text = "MainStatusBar";
		this.StatusLabel.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(991, 17);
		this.StatusLabel.Spring = true;
		this.StatusLabel.Text = "Initialising...";
		this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.TreeContextMenu.Items.AddRange(this.TreeContextCopyPathMenu, this.TreeContextWinExplorerMenu, this.toolStripSeparator8, this.TreeContextExpandMenu, this.TreeContextCollapseMenu, this.TreeContextCollapseAllMenu, this.TreeContextCloseFolderSeparator, this.TreeContextCloseFolderMenu);
		this.TreeContextMenu.Name = "MainContextMenu";
		this.TreeContextMenu.Size = new System.Drawing.Size(215, 148);
		this.TreeContextCopyPathMenu.Image = (System.Drawing.Image)resources.GetObject("TreeContextCopyPathMenu.Image");
		this.TreeContextCopyPathMenu.Name = "TreeContextCopyPathMenu";
		this.TreeContextCopyPathMenu.Size = new System.Drawing.Size(214, 22);
		this.TreeContextCopyPathMenu.Text = "Copy Path";
		this.TreeContextCopyPathMenu.Click += new System.EventHandler(this.TreeContextCopyPathMenu_Click);
		this.TreeContextWinExplorerMenu.Image = (System.Drawing.Image)resources.GetObject("TreeContextWinExplorerMenu.Image");
		this.TreeContextWinExplorerMenu.Name = "TreeContextWinExplorerMenu";
		this.TreeContextWinExplorerMenu.Size = new System.Drawing.Size(214, 22);
		this.TreeContextWinExplorerMenu.Text = "Show in Windows Explorer";
		this.TreeContextWinExplorerMenu.Click += new System.EventHandler(this.TreeContextWinExplorerMenu_Click);
		this.toolStripSeparator8.Name = "toolStripSeparator8";
		this.toolStripSeparator8.Size = new System.Drawing.Size(211, 6);
		this.TreeContextExpandMenu.Name = "TreeContextExpandMenu";
		this.TreeContextExpandMenu.Size = new System.Drawing.Size(214, 22);
		this.TreeContextExpandMenu.Text = "Expand";
		this.TreeContextExpandMenu.Click += new System.EventHandler(this.TreeContextExpandMenu_Click);
		this.TreeContextCollapseMenu.Name = "TreeContextCollapseMenu";
		this.TreeContextCollapseMenu.Size = new System.Drawing.Size(214, 22);
		this.TreeContextCollapseMenu.Text = "Collapse";
		this.TreeContextCollapseMenu.Click += new System.EventHandler(this.TreeContextCollapseMenu_Click);
		this.TreeContextCollapseAllMenu.Name = "TreeContextCollapseAllMenu";
		this.TreeContextCollapseAllMenu.Size = new System.Drawing.Size(214, 22);
		this.TreeContextCollapseAllMenu.Text = "Collapse All";
		this.TreeContextCollapseAllMenu.Click += new System.EventHandler(this.TreeContextCollapseAllMenu_Click);
		this.TreeContextCloseFolderSeparator.Name = "TreeContextCloseFolderSeparator";
		this.TreeContextCloseFolderSeparator.Size = new System.Drawing.Size(211, 6);
		this.TreeContextCloseFolderMenu.Name = "TreeContextCloseFolderMenu";
		this.TreeContextCloseFolderMenu.Size = new System.Drawing.Size(214, 22);
		this.TreeContextCloseFolderMenu.Text = "Close Folder";
		this.TreeContextCloseFolderMenu.Click += new System.EventHandler(this.TreeContextCloseFolderMenu_Click);
		this.ListContextMenu.Items.AddRange(this.ListContextViewMenu, this.ListContextOpenMapEditorMenu, this.ListContextViewHexMenu, this.ListContextViewAnalysisMenu, this.toolStripSeparator5, this.ListContextExportXmlMenu, this.ListContextExtractRawMenu, this.ListContextExtractUncompressedMenu, this.toolStripSeparator6, this.ListContextNewMenu, this.ListContextImportXmlMenu, this.ListContextImportRawMenu, this.ListContextImportSeparator, this.ListContextCopyMenu, this.ListContextCopyPathMenu, this.ListContextCopyFileListMenu, this.ListContextPasteMenu, this.toolStripSeparator14, this.ListContextOpenFileLocationMenu, this.ListContextOpenFileLocationSeparator, this.ListContextRenameMenu, this.ListContextDeleteMenu, this.ListContextEditSeparator, this.ListContextDefragmentMenu, this.ListContextDefragmentSeparator, this.ListContextSelectAllMenu);
		this.ListContextMenu.Name = "MainContextMenu";
		this.ListContextMenu.Size = new System.Drawing.Size(204, 442);
		this.ListContextViewMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextViewMenu.Image");
		this.ListContextViewMenu.Name = "ListContextViewMenu";
		this.ListContextViewMenu.ShortcutKeyDisplayString = "Ctrl+P";
		this.ListContextViewMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextViewMenu.Text = "View...";
		this.ListContextViewMenu.Click += new System.EventHandler(this.ListContextViewMenu_Click);
		this.ListContextOpenMapEditorMenu.Name = "ListContextOpenMapEditorMenu";
		this.ListContextOpenMapEditorMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextOpenMapEditorMenu.Text = "Open in 3D Map Editor...";
		this.ListContextOpenMapEditorMenu.Click += new System.EventHandler(this.ListContextOpenMapEditorMenu_Click);
		this.ListContextViewHexMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextViewHexMenu.Image");
		this.ListContextViewHexMenu.Name = "ListContextViewHexMenu";
		this.ListContextViewHexMenu.ShortcutKeyDisplayString = "Ctrl+H";
		this.ListContextViewHexMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextViewHexMenu.Text = "View Hex...";
		this.ListContextViewHexMenu.Click += new System.EventHandler(this.ListContextViewHexMenu_Click);
		this.ListContextViewAnalysisMenu.Name = "ListContextViewAnalysisMenu";
		this.ListContextViewAnalysisMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextViewAnalysisMenu.Text = "View Analysis...";
		this.ListContextViewAnalysisMenu.Click += new System.EventHandler(this.ListContextViewAnalysisMenu_Click);
		this.toolStripSeparator5.Name = "toolStripSeparator5";
		this.toolStripSeparator5.Size = new System.Drawing.Size(200, 6);
		this.ListContextExportXmlMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextExportXmlMenu.Image");
		this.ListContextExportXmlMenu.Name = "ListContextExportXmlMenu";
		this.ListContextExportXmlMenu.ShortcutKeyDisplayString = "Ctrl+S";
		this.ListContextExportXmlMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextExportXmlMenu.Text = "Export XML...";
		this.ListContextExportXmlMenu.Click += new System.EventHandler(this.ListContextExportXmlMenu_Click);
		this.ListContextExtractRawMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextExtractRawMenu.Image");
		this.ListContextExtractRawMenu.Name = "ListContextExtractRawMenu";
		this.ListContextExtractRawMenu.ShortcutKeyDisplayString = "Ctrl+E";
		this.ListContextExtractRawMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextExtractRawMenu.Text = "Extract Raw...";
		this.ListContextExtractRawMenu.Click += new System.EventHandler(this.ListContextExtractRawMenu_Click);
		this.ListContextExtractUncompressedMenu.Name = "ListContextExtractUncompressedMenu";
		this.ListContextExtractUncompressedMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextExtractUncompressedMenu.Text = "Extract Uncompressed...";
		this.ListContextExtractUncompressedMenu.Click += new System.EventHandler(this.ListContextExtractUncompressedMenu_Click);
		this.toolStripSeparator6.Name = "toolStripSeparator6";
		this.toolStripSeparator6.Size = new System.Drawing.Size(200, 6);
		this.ListContextNewMenu.DropDownItems.AddRange(this.ListContextNewFolderMenu, this.ListContextNewArchiveMenu, this.toolStripSeparator13, this.ListContextNewFileMenu);
		this.ListContextNewMenu.Name = "ListContextNewMenu";
		this.ListContextNewMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextNewMenu.Text = "New";
		this.ListContextNewFolderMenu.Name = "ListContextNewFolderMenu";
		this.ListContextNewFolderMenu.Size = new System.Drawing.Size(123, 22);
		this.ListContextNewFolderMenu.Text = "Folder...";
		this.ListContextNewFolderMenu.Click += new System.EventHandler(this.ListContextNewFolderMenu_Click);
		this.ListContextNewArchiveMenu.Name = "ListContextNewArchiveMenu";
		this.ListContextNewArchiveMenu.Size = new System.Drawing.Size(123, 22);
		this.ListContextNewArchiveMenu.Text = "Archive...";
		this.ListContextNewArchiveMenu.Click += new System.EventHandler(this.ListContextNewArchiveMenu_Click);
		this.toolStripSeparator13.Name = "toolStripSeparator13";
		this.toolStripSeparator13.Size = new System.Drawing.Size(120, 6);
		this.ListContextNewFileMenu.Name = "ListContextNewFileMenu";
		this.ListContextNewFileMenu.Size = new System.Drawing.Size(123, 22);
		this.ListContextNewFileMenu.Text = "File...";
		this.ListContextNewFileMenu.Click += new System.EventHandler(this.ListContextNewFileMenu_Click);
		this.ListContextImportXmlMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextImportXmlMenu.Image");
		this.ListContextImportXmlMenu.Name = "ListContextImportXmlMenu";
		this.ListContextImportXmlMenu.ShortcutKeyDisplayString = "Shift+Ins";
		this.ListContextImportXmlMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextImportXmlMenu.Text = "Import XML...";
		this.ListContextImportXmlMenu.Click += new System.EventHandler(this.ListContextImportXmlMenu_Click);
		this.ListContextImportRawMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextImportRawMenu.Image");
		this.ListContextImportRawMenu.Name = "ListContextImportRawMenu";
		this.ListContextImportRawMenu.ShortcutKeyDisplayString = "Ins";
		this.ListContextImportRawMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextImportRawMenu.Text = "Import Raw...";
		this.ListContextImportRawMenu.Click += new System.EventHandler(this.ListContextImportRawMenu_Click);
		this.ListContextImportSeparator.Name = "ListContextImportSeparator";
		this.ListContextImportSeparator.Size = new System.Drawing.Size(200, 6);
		this.ListContextCopyMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextCopyMenu.Image");
		this.ListContextCopyMenu.Name = "ListContextCopyMenu";
		this.ListContextCopyMenu.ShortcutKeyDisplayString = "Ctrl+C";
		this.ListContextCopyMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextCopyMenu.Text = "Copy";
		this.ListContextCopyMenu.Click += new System.EventHandler(this.ListContextCopyMenu_Click);
		this.ListContextCopyPathMenu.Name = "ListContextCopyPathMenu";
		this.ListContextCopyPathMenu.ShortcutKeyDisplayString = "Ctrl+Shift+C";
		this.ListContextCopyPathMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextCopyPathMenu.Text = "Copy Path";
		this.ListContextCopyPathMenu.Click += new System.EventHandler(this.ListContextCopyPathMenu_Click);
		this.ListContextCopyFileListMenu.Name = "ListContextCopyFileListMenu";
		this.ListContextCopyFileListMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextCopyFileListMenu.Text = "Copy File List";
		this.ListContextCopyFileListMenu.Click += new System.EventHandler(this.ListContextCopyFileListMenu_Click);
		this.ListContextPasteMenu.Name = "ListContextPasteMenu";
		this.ListContextPasteMenu.ShortcutKeyDisplayString = "Ctrl+V";
		this.ListContextPasteMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextPasteMenu.Text = "Paste";
		this.ListContextPasteMenu.Click += new System.EventHandler(this.ListContextPasteMenu_Click);
		this.toolStripSeparator14.Name = "toolStripSeparator14";
		this.toolStripSeparator14.Size = new System.Drawing.Size(200, 6);
		this.ListContextOpenFileLocationMenu.Name = "ListContextOpenFileLocationMenu";
		this.ListContextOpenFileLocationMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextOpenFileLocationMenu.Text = "Open File Location";
		this.ListContextOpenFileLocationMenu.Click += new System.EventHandler(this.ListContextOpenFileLocationMenu_Click);
		this.ListContextOpenFileLocationSeparator.Name = "ListContextOpenFileLocationSeparator";
		this.ListContextOpenFileLocationSeparator.Size = new System.Drawing.Size(200, 6);
		this.ListContextRenameMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextRenameMenu.Image");
		this.ListContextRenameMenu.Name = "ListContextRenameMenu";
		this.ListContextRenameMenu.ShortcutKeyDisplayString = "F2";
		this.ListContextRenameMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextRenameMenu.Text = "Rename";
		this.ListContextRenameMenu.Click += new System.EventHandler(this.ListContextRenameMenu_Click);
		this.ListContextDeleteMenu.Image = (System.Drawing.Image)resources.GetObject("ListContextDeleteMenu.Image");
		this.ListContextDeleteMenu.Name = "ListContextDeleteMenu";
		this.ListContextDeleteMenu.ShortcutKeyDisplayString = "Shift+Del";
		this.ListContextDeleteMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextDeleteMenu.Text = "Delete";
		this.ListContextDeleteMenu.Click += new System.EventHandler(this.ListContextDeleteMenu_Click);
		this.ListContextEditSeparator.Name = "ListContextEditSeparator";
		this.ListContextEditSeparator.Size = new System.Drawing.Size(200, 6);
		this.ListContextDefragmentMenu.Name = "ListContextDefragmentMenu";
		this.ListContextDefragmentMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextDefragmentMenu.Text = "Defragment Archive...";
		this.ListContextDefragmentMenu.Click += new System.EventHandler(this.ListContextDefragmentMenu_Click);
		this.ListContextDefragmentSeparator.Name = "ListContextDefragmentSeparator";
		this.ListContextDefragmentSeparator.Size = new System.Drawing.Size(200, 6);
		this.ListContextSelectAllMenu.Name = "ListContextSelectAllMenu";
		this.ListContextSelectAllMenu.ShortcutKeyDisplayString = "Ctrl+A";
		this.ListContextSelectAllMenu.Size = new System.Drawing.Size(203, 22);
		this.ListContextSelectAllMenu.Text = "Select All";
		this.ListContextSelectAllMenu.Click += new System.EventHandler(this.ListContextSelectAllMenu_Click);
		this.OpenFileDialog.Multiselect = true;
		this.MainSplitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
		this.MainSplitContainer.FixedPanel = System.Windows.Forms.FixedPanel.Panel1;
		this.MainSplitContainer.Location = new System.Drawing.Point(0, 49);
		this.MainSplitContainer.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainSplitContainer.Name = "MainSplitContainer";
		this.MainSplitContainer.Panel1.Controls.Add(this.MainTreeView);
		this.MainSplitContainer.Panel2.Controls.Add(this.MainListView);
		this.MainSplitContainer.Panel2.Controls.Add(this.EditModeBaseWarningPanel);
		this.MainSplitContainer.Panel2.Controls.Add(this.EditModeModsWarningPanel);
		this.MainSplitContainer.Size = new System.Drawing.Size(1008, 658);
		this.MainSplitContainer.SplitterDistance = 309;
		this.MainSplitContainer.SplitterWidth = 5;
		this.MainSplitContainer.TabIndex = 6;
		this.MainTreeView.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MainTreeView.BorderStyle = System.Windows.Forms.BorderStyle.None;
		this.MainTreeView.FullRowSelect = true;
		this.MainTreeView.HideSelection = false;
		this.MainTreeView.ItemHeight = 20;
		this.MainTreeView.Location = new System.Drawing.Point(4, 3);
		this.MainTreeView.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainTreeView.Name = "MainTreeView";
		this.MainTreeView.ShowLines = false;
		this.MainTreeView.ShowNodeToolTips = true;
		this.MainTreeView.Size = new System.Drawing.Size(305, 655);
		this.MainTreeView.TabIndex = 0;
		this.MainTreeView.AfterSelect += new System.Windows.Forms.TreeViewEventHandler(this.MainTreeView_AfterSelect);
		this.MainTreeView.MouseUp += new System.Windows.Forms.MouseEventHandler(this.MainTreeView_MouseUp);
		this.MainListView.AllowDrop = true;
		this.MainListView.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.MainListView.BorderStyle = System.Windows.Forms.BorderStyle.None;
		this.MainListView.Columns.AddRange(this.MainNameColumnHeader, this.MainTypeColumnHeader, this.MainSizeColumnHeader, this.MainAttrColumnHeader, this.MainPathColumnHeader);
		this.MainListView.FullRowSelect = true;
		this.MainListView.Location = new System.Drawing.Point(1, 3);
		this.MainListView.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.MainListView.Name = "MainListView";
		this.MainListView.ShowItemToolTips = true;
		this.MainListView.Size = new System.Drawing.Size(688, 655);
		this.MainListView.TabIndex = 0;
		this.MainListView.UseCompatibleStateImageBehavior = false;
		this.MainListView.View = System.Windows.Forms.View.Details;
		this.MainListView.VirtualMode = true;
		this.MainListView.AfterLabelEdit += new System.Windows.Forms.LabelEditEventHandler(this.MainListView_AfterLabelEdit);
		this.MainListView.ColumnClick += new System.Windows.Forms.ColumnClickEventHandler(this.MainListView_ColumnClick);
		this.MainListView.ItemActivate += new System.EventHandler(this.MainListView_ItemActivate);
		this.MainListView.ItemDrag += new System.Windows.Forms.ItemDragEventHandler(this.MainListView_ItemDrag);
		this.MainListView.RetrieveVirtualItem += new System.Windows.Forms.RetrieveVirtualItemEventHandler(this.MainListView_RetrieveVirtualItem);
		this.MainListView.SearchForVirtualItem += new System.Windows.Forms.SearchForVirtualItemEventHandler(this.MainListView_SearchForVirtualItem);
		this.MainListView.SelectedIndexChanged += new System.EventHandler(this.MainListView_SelectedIndexChanged);
		this.MainListView.DragDrop += new System.Windows.Forms.DragEventHandler(this.MainListView_DragDrop);
		this.MainListView.DragEnter += new System.Windows.Forms.DragEventHandler(this.MainListView_DragEnter);
		this.MainListView.KeyDown += new System.Windows.Forms.KeyEventHandler(this.MainListView_KeyDown);
		this.MainListView.KeyUp += new System.Windows.Forms.KeyEventHandler(this.MainListView_KeyUp);
		this.MainListView.MouseUp += new System.Windows.Forms.MouseEventHandler(this.MainListView_MouseUp);
		this.MainNameColumnHeader.Text = "Name";
		this.MainNameColumnHeader.Width = 200;
		this.MainTypeColumnHeader.Text = "Type";
		this.MainTypeColumnHeader.Width = 120;
		this.MainSizeColumnHeader.Text = "Size";
		this.MainSizeColumnHeader.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
		this.MainSizeColumnHeader.Width = 70;
		this.MainAttrColumnHeader.Text = "Attributes";
		this.MainAttrColumnHeader.Width = 118;
		this.MainPathColumnHeader.Text = "Path";
		this.MainPathColumnHeader.Width = 160;
		this.EditModeBaseWarningPanel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.EditModeBaseWarningPanel.BackColor = System.Drawing.Color.DarkRed;
		this.EditModeBaseWarningPanel.Controls.Add(this.pictureBox1);
		this.EditModeBaseWarningPanel.Controls.Add(this.label1);
		this.EditModeBaseWarningPanel.Location = new System.Drawing.Point(1, 3);
		this.EditModeBaseWarningPanel.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.EditModeBaseWarningPanel.Name = "EditModeBaseWarningPanel";
		this.EditModeBaseWarningPanel.Size = new System.Drawing.Size(688, 26);
		this.EditModeBaseWarningPanel.TabIndex = 1;
		this.pictureBox1.Image = (System.Drawing.Image)resources.GetObject("pictureBox1.Image");
		this.pictureBox1.Location = new System.Drawing.Point(7, 3);
		this.pictureBox1.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.pictureBox1.Name = "pictureBox1";
		this.pictureBox1.Size = new System.Drawing.Size(19, 18);
		this.pictureBox1.TabIndex = 1;
		this.pictureBox1.TabStop = false;
		this.label1.AutoSize = true;
		this.label1.BackColor = System.Drawing.Color.Transparent;
		this.label1.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
		this.label1.ForeColor = System.Drawing.Color.White;
		this.label1.Location = new System.Drawing.Point(29, 6);
		this.label1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label1.Name = "label1";
		this.label1.Size = new System.Drawing.Size(285, 13);
		this.label1.TabIndex = 0;
		this.label1.Text = "Warning: You are directly editing base game files";
		this.EditModeModsWarningPanel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.EditModeModsWarningPanel.BackColor = System.Drawing.Color.DarkGreen;
		this.EditModeModsWarningPanel.Controls.Add(this.pictureBox2);
		this.EditModeModsWarningPanel.Controls.Add(this.label2);
		this.EditModeModsWarningPanel.Location = new System.Drawing.Point(1, 32);
		this.EditModeModsWarningPanel.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.EditModeModsWarningPanel.Name = "EditModeModsWarningPanel";
		this.EditModeModsWarningPanel.Size = new System.Drawing.Size(688, 26);
		this.EditModeModsWarningPanel.TabIndex = 2;
		this.pictureBox2.Image = (System.Drawing.Image)resources.GetObject("pictureBox2.Image");
		this.pictureBox2.Location = new System.Drawing.Point(7, 3);
		this.pictureBox2.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		this.pictureBox2.Name = "pictureBox2";
		this.pictureBox2.Size = new System.Drawing.Size(19, 18);
		this.pictureBox2.TabIndex = 1;
		this.pictureBox2.TabStop = false;
		this.label2.AutoSize = true;
		this.label2.BackColor = System.Drawing.Color.Transparent;
		this.label2.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
		this.label2.ForeColor = System.Drawing.Color.White;
		this.label2.Location = new System.Drawing.Point(29, 6);
		this.label2.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
		this.label2.Name = "label2";
		this.label2.Size = new System.Drawing.Size(225, 13);
		this.label2.TabIndex = 0;
		this.label2.Text = "You are editing files in the mods folder";
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(1008, 729);
		base.Controls.Add(this.MainSplitContainer);
		base.Controls.Add(this.MainStatusBar);
		base.Controls.Add(this.MainToolbar);
		base.Controls.Add(this.MainMenu);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		base.Name = "ExploreForm";
		this.Text = "Vanta Explorer";
		base.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.ExploreForm_FormClosed);
		base.Load += new System.EventHandler(this.ExploreForm_Load);
		this.MainMenu.ResumeLayout(false);
		this.MainMenu.PerformLayout();
		this.MainToolbar.ResumeLayout(false);
		this.MainToolbar.PerformLayout();
		this.MainStatusBar.ResumeLayout(false);
		this.MainStatusBar.PerformLayout();
		this.TreeContextMenu.ResumeLayout(false);
		this.ListContextMenu.ResumeLayout(false);
		this.MainSplitContainer.Panel1.ResumeLayout(false);
		this.MainSplitContainer.Panel2.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize)this.MainSplitContainer).EndInit();
		this.MainSplitContainer.ResumeLayout(false);
		this.EditModeBaseWarningPanel.ResumeLayout(false);
		this.EditModeBaseWarningPanel.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.pictureBox1).EndInit();
		this.EditModeModsWarningPanel.ResumeLayout(false);
		this.EditModeModsWarningPanel.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.pictureBox2).EndInit();
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
