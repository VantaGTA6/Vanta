using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Controls;
using Vanta.Forms.Explorer;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Panels;

public class ProjectPanel : UserControl
{
	private class FolderWrapper
	{
		public string Path { get; internal set; }

		public string Name { get; internal set; }

		public FolderWrapper(string path, string name)
		{
			Path = path;
			Name = name;
		}

		public override string ToString()
		{
			return Name;
		}
	}

	public SceneForm SceneForm;

	public EditorScene Editor;

	public ProjectManager ProjectMan;

	public ProjectItem[] SelectedItems;

	private Dictionary<object, TreeNode> ItemNodeLookup = new Dictionary<object, TreeNode>();

	private List<TreeNode> SelectedNodesTemp = new List<TreeNode>();

	private List<ProjectItem> SelectedItemsTemp = new List<ProjectItem>();

	private Dictionary<string, bool> FolderExpandStatus = new Dictionary<string, bool>();

	private List<ProjectItem> UnAddedItems = new List<ProjectItem>();

	private IContainer components;

	private MenuStrip MenuStrip;

	private ToolStripMenuItem FileMenu;

	private ToolStripMenuItem EditMenu;

	private ToolStripMenuItem ViewMenu;

	private ToolStripMenuItem ToolsMenu;

	private SplitContainer SplitContainer;

	private TreeViewFix ProjectTree;

	private PropertyGrid ItemPropertyGrid;

	private ToolStripMenuItem OptionsMenu;

	private ToolStripMenuItem FileNewMenu;

	private ToolStripSeparator FileMenuSeparator1;

	private ToolStripMenuItem FileOpenMenu;

	private ToolStripMenuItem FileOpenFolderMenu;

	private ToolStripSeparator FileMenuSeparator2;

	private ToolStripMenuItem FileSaveMenu;

	private ToolStripMenuItem FileSaveAsMenu;

	private ToolStripMenuItem FileSaveAllMenu;

	private ToolStripSeparator FileMenuSeparator3;

	private ToolStripMenuItem FileCloseProjectMenu;

	private ToolStripMenuItem ViewItemPropertiesMenu;

	private OpenFileDialog OpenFileDialog;

	private FolderBrowserDialog FolderBrowserDialog;

	private SaveFileDialog SaveFileDialog;

	private FileIcons FileIcons16;

	private ToolStripMenuItem FileRemoveMenu;

	private ToolStripSeparator FileMenuSeparator4;

	private ToolStripMenuItem OptionsDetectChangesMenu;

	public bool IsConfirmQuitRequired => ProjectMan.Project != null;

	public ProjectPanel(SceneForm sceneForm)
	{
		InitializeComponent();
		ProjectTree.ImageList = FileIcons16.Icons;
		Theme.Apply(this);
		SceneForm = sceneForm;
		Editor = SceneForm.Editor;
		ProjectMan = Editor.ProjectMan;
		ProjectMan.OnAction += ProjectMan_OnAction;
		ProjectMan.OnSelectionChanged += ProjectMan_OnSelectionChanged;
		ProjectMan.OnSelectionModified += ProjectMan_OnSelectionModified;
		OptionsDetectChangesMenu.Checked = ProjectManager.DetectFileChanges.GetBool();
	}

	private void ProjectMan_OnAction(ProjectAction action)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				ProjectMan_OnAction(action);
			});
			return;
		}
		switch (action)
		{
		case ProjectAction.GameChanged:
			GameChanged();
			break;
		case ProjectAction.OpenFiles:
			OpenFiles();
			break;
		case ProjectAction.OpenFolder:
			OpenFolder();
			break;
		case ProjectAction.SaveFiles:
			SaveFiles(saveAs: false);
			break;
		case ProjectAction.SaveFilesAs:
			SaveFiles(saveAs: true);
			break;
		case ProjectAction.SaveAll:
			SaveAll();
			break;
		case ProjectAction.NewFile:
			NewFile();
			break;
		case ProjectAction.NewProject:
			NewProject();
			break;
		case ProjectAction.RefreshUI:
			RefreshProjectUI();
			break;
		}
	}

	private void ProjectMan_OnSelectionChanged(ProjectItem[] selection)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				ProjectMan_OnSelectionChanged(selection);
			});
		}
		else
		{
			SelectItems(selection);
		}
	}

	private void ProjectMan_OnSelectionModified(ProjectItem[] selection)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() =>
			{
				ProjectMan_OnSelectionModified(selection);
			});
		}
		else
		{
			RefreshProjectUI();
			SelectItems(selection);
		}
	}

	private void GameChanged()
	{
		UpdateToolsMenuItems();
		SelectItems((ProjectItem[])null);
		RefreshProjectUI();
	}

	private void OpenFiles()
	{
		if (OpenFileDialog.ShowDialog() == DialogResult.OK)
		{
			Open(OpenFileDialog.FileNames);
		}
	}

	private void OpenFolder()
	{
		if (FolderBrowserDialog.ShowDialog() == DialogResult.OK)
		{
			Open(Directory.GetFiles(FolderBrowserDialog.SelectedPath, "*", SearchOption.AllDirectories));
		}
	}

	private void Open(params string[] files)
	{
		if (files == null)
		{
			return;
		}
		if (!Visible)
		{
			SceneForm.ToggleProject();
		}
		string[] array = files;
		foreach (string text in array)
		{
			if (Path.GetExtension(text) == ".cxproj")
			{
				OpenProject(text);
				return;
			}
		}
		string commonFolder = PathUtil.GetCommonFolder(files);
		Project project = ProjectMan.Project;
		if (project == null)
		{
			ProjectMan.CreateProject(commonFolder);
		}
		else if (string.IsNullOrEmpty(project.Path))
		{
			ProjectMan.SetProjectPath(commonFolder);
		}
		else if (string.Compare(commonFolder, project.Path, StringComparison.OrdinalIgnoreCase) != 0)
		{
			string commonFolder2 = PathUtil.GetCommonFolder(new string[2] { commonFolder, project.Path });
			if (!string.IsNullOrEmpty(commonFolder2) && string.IsNullOrEmpty(project.File))
			{
				ProjectMan.SetProjectPath(commonFolder2);
			}
		}
		string[] array2 = ProjectMan.Game?.GetProjectFileLoadOrder();
		if (array2 != null)
		{
			Dictionary<string, List<string>> dictionary = new Dictionary<string, List<string>>();
			array = array2;
			foreach (string text2 in array)
			{
				if (!string.IsNullOrEmpty(text2))
				{
					dictionary[text2] = new List<string>();
				}
			}
			array = files;
			foreach (string text3 in array)
			{
				if (!string.IsNullOrEmpty(text3))
				{
					string key = Path.GetExtension(text3).ToLowerInvariant();
					if (!dictionary.TryGetValue(key, out var value))
					{
						dictionary.TryGetValue("*", out value);
					}
					value?.Add(text3);
				}
			}
			array = array2;
			foreach (string text4 in array)
			{
				if (string.IsNullOrEmpty(text4))
				{
					continue;
				}
				foreach (string item in dictionary[text4])
				{
					ProjectMan.AddFileToProject(item, syncWatchers: false);
				}
			}
		}
		else
		{
			array = files;
			foreach (string file in array)
			{
				ProjectMan.AddFileToProject(file, syncWatchers: false);
			}
		}
		ProjectMan.SyncFileSystemWatchers();
		RefreshProjectUI();
	}

	private void OpenProject(string file)
	{
		if (CloseProject())
		{
			RefreshProjectUI();
		}
	}

	private bool CloseProject()
	{
		if (ProjectMan.Project == null)
		{
			return true;
		}
		if (MessageBoxEx.Show(SceneForm, "Are you sure you want to close the current project?\nAll changes will be lost!", "Confirm close project", MessageBoxButtons.YesNo) != DialogResult.Yes)
		{
			return false;
		}
		ProjectMan.UnloadProject();
		Editor.UIInvoke(Editor.ClearUndoHistory);
		UnAddedItems.Clear();
		FolderExpandStatus.Clear();
		UpdateSelectedItems((ProjectItem[])null);
		RefreshProjectUI();
		RefreshItemUI();
		return true;
	}

	private void RemoveSelectedItems()
	{
		if (MessageBoxEx.Show(SceneForm, "Are you sure you want to remove the selected files from the project?\nAll changes to those files will be lost!", "Confirm remove selected files", MessageBoxButtons.YesNo) == DialogResult.Yes && SelectedItems != null)
		{
			ProjectItem[] selectedItems = SelectedItems;
			foreach (ProjectItem item in selectedItems)
			{
				ProjectMan.RemoveItemFromProject(item, syncWatchers: false);
			}
			ProjectMan.SyncFileSystemWatchers();
			SelectedItems = null;
			Editor.UIInvoke(Editor.ClearSelection);
			RefreshProjectUI();
			RefreshItemUI();
		}
	}

	private void SaveFiles(bool saveAs)
	{
		List<ProjectItem> list = new List<ProjectItem>();
		list.AddRange(UnAddedItems);
		if (SelectedItems != null)
		{
			list.AddRange(SelectedItems);
		}
		if (list.Count == 0)
		{
			return;
		}
		foreach (ProjectItem item in list)
		{
			Save(item, saveAs);
		}
		foreach (ProjectItem unAddedItem in UnAddedItems)
		{
			ProjectMan.AddItemToProject(unAddedItem);
		}
		UnAddedItems.Clear();
		ProjectMan.SyncFileSystemWatchers();
		RefreshProjectUI();
	}

	private void SaveAll()
	{
		if (ProjectMan.Project == null)
		{
			return;
		}
		bool flag = false;
		foreach (ProjectItem item in ProjectMan.Project.Items)
		{
			if (item.ChangesPending)
			{
				Save(item, saveAs: false);
				flag = true;
			}
		}
		if (flag)
		{
			ProjectMan.SyncFileSystemWatchers();
		}
		RefreshProjectUI();
	}

	private void Save(ProjectItem item, bool saveAs)
	{
		if (item == null || (item.FilePack == null && item.FileData == null))
		{
			return;
		}
		string text = item.FilePath;
		if (string.IsNullOrEmpty(text))
		{
			saveAs = true;
		}
		else if (!text.Contains(':'))
		{
			saveAs = true;
		}
		if (saveAs)
		{
			SaveFileDialog.InitialDirectory = ProjectMan.Project?.Path;
			SaveFileDialog.FileName = (string.IsNullOrEmpty(text) ? item.Name : text);
			if (SaveFileDialog.ShowDialog() != DialogResult.OK)
			{
				return;
			}
			text = SaveFileDialog.FileName;
		}
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		item.EditorObject?.PreSaveUpdate();
		try
		{
			item.PrePack(text);
			byte[] array = item.FileData ?? item.FilePack.Save();
			if (array == null)
			{
				throw new Exception("Unable to pack file.");
			}
			File.Exists(text);
			item.PreSave(text);
			File.WriteAllBytes(text, array);
			item.PostSave(text);
		}
		catch (Exception ex)
		{
			item.SaveError(ex.ToString());
			MessageBoxEx.Show(SceneForm, $"There was an error saving the file:\n{text}\n{ex}");
		}
	}

	private void NewFile()
	{
		FileCreateInfo type = null;
		string name = "new";
		string path = ProjectMan.Project?.Path ?? FolderBrowserDialog.SelectedPath ?? "";
		Dictionary<string, FileCreateInfo> dictionary = ProjectMan.Game?.FileManager?.CreateInfos;
		if (dictionary == null || dictionary.Count == 0)
		{
			MessageBoxEx.Show(SceneForm, "Unable to create new file: No file types currently available!\nPlease load a compatible game first.");
			return;
		}
		Form form = new Form
		{
			Width = 450,
			Height = 270,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			Text = "Create New File...",
			StartPosition = FormStartPosition.CenterParent,
			MaximizeBox = false,
			MinimizeBox = false
		};
		Label value = new Label
		{
			Left = 20,
			Top = 22,
			Width = 80,
			Height = 20,
			Text = "File type:"
		};
		ListBox typeListBox = new ListBox
		{
			Left = 100,
			Top = 20,
			Width = 300,
			Height = 100
		};
		Label value2 = new Label
		{
			Left = 20,
			Top = 122,
			Width = 80,
			Height = 20,
			Text = "Folder:"
		};
		TextBox pathTextBox = new TextBox
		{
			Left = 100,
			Top = 120,
			Width = 265,
			Text = path
		};
		Button button = new Button
		{
			Left = 370,
			Top = 120,
			Width = 30,
			Text = "..."
		};
		Label value3 = new Label
		{
			Left = 20,
			Top = 152,
			Width = 80,
			Height = 20,
			Text = "File name:"
		};
		TextBox nameTextBox = new TextBox
		{
			Left = 100,
			Top = 150,
			Width = 300,
			Text = name
		};
		Button value4 = new Button
		{
			Left = 230,
			Top = 190,
			Width = 80,
			Text = "Cancel",
			DialogResult = DialogResult.Cancel
		};
		Button button2 = new Button
		{
			Left = 320,
			Top = 190,
			Width = 80,
			Text = "Ok"
		};
		typeListBox.SelectedIndexChanged += (object? sender, EventArgs e) =>
		{
			type = typeListBox.SelectedItem as FileCreateInfo;
			if (type?.FileType != null)
			{
				nameTextBox.Text = Path.GetFileNameWithoutExtension(nameTextBox.Text) + type.FileType.Extension;
			}
		};
		button.Click += (object? sender, EventArgs e) =>
		{
			path = pathTextBox.Text;
			if (!string.IsNullOrEmpty(path))
			{
				FolderBrowserDialog.SelectedPath = path;
			}
			if (FolderBrowserDialog.ShowDialog() == DialogResult.OK)
			{
				pathTextBox.Text = FolderBrowserDialog.SelectedPath;
			}
		};
		button2.Click += (object? sender, EventArgs e) =>
		{
			path = pathTextBox.Text;
			name = Path.GetFileNameWithoutExtension(nameTextBox.Text);
			string text3 = Path.Combine(path, name + type?.FileType?.Extension);
			if (typeListBox.SelectedIndex < 0)
			{
				MessageBoxEx.Show(form, "Please select a file type.");
				typeListBox.Focus();
			}
			else if (!Directory.Exists(path))
			{
				MessageBoxEx.Show(form, "Please select a valid folder.");
				pathTextBox.Focus();
			}
			else if (string.IsNullOrEmpty(name))
			{
				MessageBoxEx.Show(form, "Please enter a valid file name.");
				nameTextBox.Focus();
			}
			else if (File.Exists(text3))
			{
				MessageBoxEx.Show(form, "File already exists:\n" + text3 + "\nPlease enter a different file name.");
				nameTextBox.Focus();
			}
			else
			{
				form.DialogResult = DialogResult.OK;
				form.Close();
			}
		};
		foreach (KeyValuePair<string, FileCreateInfo> item in dictionary)
		{
			typeListBox.Items.Add(item.Value);
		}
		typeListBox.SelectedIndex = 0;
		form.Controls.Add(value);
		form.Controls.Add(typeListBox);
		form.Controls.Add(value2);
		form.Controls.Add(pathTextBox);
		form.Controls.Add(button);
		form.Controls.Add(value3);
		form.Controls.Add(nameTextBox);
		form.Controls.Add(value4);
		form.Controls.Add(button2);
		form.AcceptButton = button2;
		Theme.Apply(form);
		if (form.ShowDialog(SceneForm) == DialogResult.OK)
		{
			string text = Path.GetFileNameWithoutExtension(nameTextBox.Text) + type.FileType.Extension;
			string text2 = Path.Combine(pathTextBox.Text, text);
			try
			{
				byte[] bytes = type.Create(text);
				File.WriteAllBytes(text2, bytes);
			}
			catch (Exception value5)
			{
				MessageBoxEx.Show(SceneForm, $"There was an error creating the file:\n{text2}\n{value5}");
				return;
			}
			Open(text2);
		}
	}

	private void NewProject()
	{
		if (CloseProject() && ProjectMan.Project == null)
		{
			ProjectMan.CreateProject();
			RefreshProjectUI();
		}
	}

	private void RefreshProjectUI()
	{
		Project project = ProjectMan.Project;
		ProjectTree.ClearNodes();
		ItemNodeLookup.Clear();
		FileCloseProjectMenu.Enabled = project != null;
		ItemPropertyGrid.SelectedObject = null;
		Game game = ProjectMan.Game;
		FileManager fman = game?.FileManager;
		FileManager fileManager = fman;
		bool flag = fileManager != null && fileManager.CreateInfos.Count > 0;
		FileNewMenu.Enabled = flag;
		SceneForm?.MainToolbar?.SetNewEnabled(flag);
		UpdateToolsMenuVisibility();
		if (project == null)
		{
			SelectItems((ProjectItem[])null);
			return;
		}
		char directorySeparatorChar = Path.DirectorySeparatorChar;
		TreeNode treeNode = createProjectNode(project);
		string text = project.Path ?? "";
		if (text.EndsWith(directorySeparatorChar))
		{
			text = text.Substring(0, text.Length - 1);
		}
		string text2 = text.ToLowerInvariant();
		string text3 = text2 + directorySeparatorChar;
		List<TreeNode> list = new List<TreeNode>();
		Dictionary<string, TreeNode> dictionary = new Dictionary<string, TreeNode>();
		dictionary[text2] = treeNode;
		ProjectTree.Nodes.Add(treeNode);
		List<ProjectItem> list2 = new List<ProjectItem>();
		foreach (ProjectItem item in project.Items)
		{
			if (item != null)
			{
				list2.Add(item);
			}
		}
		if (!string.IsNullOrEmpty(text))
		{
			list2.Sort((ProjectItem a, ProjectItem b) => string.Compare(a.FilePath, b.FilePath));
			foreach (ProjectItem item2 in list2)
			{
				string filePath = item2.FilePath;
				if (string.IsNullOrEmpty(filePath))
				{
					continue;
				}
				if (filePath.ToLowerInvariant().StartsWith(text3))
				{
					string directoryName = Path.GetDirectoryName(filePath);
					dictionary.TryGetValue(directoryName.ToLowerInvariant(), out var value);
					if (value != null)
					{
						continue;
					}
					string[] array = directoryName.Substring(text3.Length).Split(directorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
					TreeNode treeNode2 = treeNode;
					string text4 = text;
					for (int num = 0; num < array.Length; num++)
					{
						text4 = text4 + directorySeparatorChar + array[num];
						string key = text4.ToLowerInvariant();
						if (!dictionary.TryGetValue(key, out var value2))
						{
							value2 = (dictionary[key] = createFolderNode(text4));
							treeNode2.Nodes.Add(value2);
							if (FolderExpandStatus.TryGetValue(key, out var value3) & value3)
							{
								list.Add(value2);
							}
						}
						treeNode2 = value2;
					}
				}
				else
				{
					string directoryName2 = Path.GetDirectoryName(filePath);
					TreeNode treeNode4 = createFolderNode(directoryName2);
					dictionary[directoryName2.ToLowerInvariant()] = treeNode4;
					ProjectTree.Nodes.Add(treeNode4);
				}
			}
		}
		list2.Sort((ProjectItem a, ProjectItem b) => string.Compare(a.Name, b.Name));
		foreach (ProjectItem item3 in list2)
		{
			TreeNodeCollection nodes = treeNode.Nodes;
			string directoryName3 = Path.GetDirectoryName(item3.FilePath);
			if (directoryName3 != null && dictionary.TryGetValue(directoryName3.ToLowerInvariant(), out var value4))
			{
				nodes = value4.Nodes;
			}
			TreeNode node = createItemNode(item3);
			nodes.Add(node);
		}
		treeNode.Expand();
		foreach (TreeNode item4 in list)
		{
			item4.Expand();
		}
		SelectItems(SelectedItems);
		TreeNode createFolderNode(string folderPath)
		{
			string fileName = Path.GetFileName(folderPath);
			int imgidx = 2;
			FolderWrapper obj = new FolderWrapper(folderPath, fileName);
			return createNode(obj, fileName, imgidx);
		}
		TreeNode createItemNode(ProjectItem item)
		{
			int imgidx = (int)((fman?.GetFileType(item.Name))?.Icon ?? FileTypeIcon.File);
			string text5 = (item.ChangesPending ? ("*" + item.Name) : item.Name);
			return createNode(item, text5, imgidx);
		}
		TreeNode createNode(object obj, string text5, int imgidx)
		{
			TreeNode treeNode5 = new TreeNode(text5)
			{
				Tag = obj,
				ImageIndex = imgidx,
				SelectedImageIndex = imgidx
			};
			if (obj != null)
			{
				ItemNodeLookup[obj] = treeNode5;
			}
			return treeNode5;
		}
		TreeNode createProjectNode(Project proj)
		{
			int imgidx = (int)((game != null) ? game.Icon : FileTypeIcon.Hotdog);
			return createNode(proj, proj.Name, imgidx);
		}
	}

	private void RefreshItemUI()
	{
		int num = ((SelectedItems != null) ? SelectedItems.Length : 0) + UnAddedItems.Count;
		bool flag = num > 0;
		bool flag2 = ProjectMan.Project != null;
		string text = "";
		if (num == 1)
		{
			text = ((UnAddedItems.Count > 0) ? UnAddedItems[0] : SelectedItems[0])?.Name ?? "file";
		}
		else if (num > 1)
		{
			text = $"{num} files";
		}
		bool flag3 = string.IsNullOrEmpty(text);
		string saveText = (flag3 ? "Save" : ("Save " + text));
		string text2 = (flag3 ? "Save File" : ("Save " + text));
		string text3 = (flag3 ? "Remove File" : ("Remove " + text + " from project"));
		FileSaveMenu.Text = text2;
		FileSaveAsMenu.Text = text2 + " As...";
		FileSaveMenu.Enabled = flag;
		FileSaveAsMenu.Enabled = flag;
		FileSaveAllMenu.Enabled = flag2;
		FileRemoveMenu.Enabled = SelectedItems != null && SelectedItems.Length != 0;
		FileRemoveMenu.Text = text3;
		(SceneForm?.MainToolbar)?.SetSaveEnabled(flag, flag2, saveText);
	}

	private void SelectItems(params ProjectItem[] items)
	{
		UnAddedItems.Clear();
		SelectedNodesTemp.Clear();
		if (items != null)
		{
			foreach (ProjectItem projectItem in items)
			{
				if (projectItem != null)
				{
					if (ItemNodeLookup.TryGetValue(projectItem, out var value))
					{
						SelectedNodesTemp.Add(value);
					}
					else
					{
						UnAddedItems.Add(projectItem);
					}
				}
			}
		}
		ProjectTree.SetSelectedNodes(SelectedNodesTemp);
		SelectedNodesTemp.Clear();
		RefreshItemUI();
	}

	private void UpdateSelectedItems(params ProjectItem[] items)
	{
		SelectedItems = items;
		if (items == null)
		{
			ItemPropertyGrid.SelectedObject = null;
		}
		else if (items.Length == 1)
		{
			ItemPropertyGrid.SelectedObject = items[0];
		}
		else
		{
			ItemPropertyGrid.SelectedObject = items;
		}
		RefreshItemUI();
		ProjectMan?.SetCurrentUISelection(SelectedItems);
	}

	private void UpdateSelectedObject(object obj)
	{
		SelectedItems = null;
		ItemPropertyGrid.SelectedObject = obj;
		RefreshItemUI();
	}

	private void SetFolderExpandStatus(FolderWrapper folder, bool expanded)
	{
		if (folder != null)
		{
			string key = folder.Path?.ToLowerInvariant() ?? "";
			FolderExpandStatus[key] = expanded;
		}
	}

	private void UpdateToolsMenuItems()
	{
		ToolsMenu.DropDownItems.Clear();
		ProjectTool[] array = Editor?.Game?.GetProjectTools();
		if (array == null)
		{
			return;
		}
		ProjectTool[] array2 = array;
		foreach (ProjectTool projectTool in array2)
		{
			if (projectTool != null)
			{
				ToolStripItem toolStripItem = ToolsMenu.DropDownItems.Add(projectTool.MenuText);
				toolStripItem.ToolTipText = projectTool.Description;
				toolStripItem.Tag = projectTool;
				toolStripItem.Click += ToolsMenuItem_Click;
			}
		}
	}

	private void UpdateToolsMenuVisibility()
	{
		Project project = ProjectMan.Project;
		bool hasDropDownItems = ToolsMenu.HasDropDownItems;
		ToolsMenu.Visible = hasDropDownItems && project != null;
	}

	private void ViewItem(ProjectItem item)
	{
		FileManager fileManager = ProjectMan.Game?.FileManager;
		if (fileManager == null)
		{
			return;
		}
		FileTypeInfo fileType = fileManager.GetFileType(item.Name);
		if (fileType == null)
		{
			return;
		}
		byte[] data = item.FileData;
		GameArchiveFileInfo gameArchiveFileInfo = item.FileInfo;
		if (data == null && gameArchiveFileInfo != null)
		{
			data = fileManager.EnsureFileData(gameArchiveFileInfo, data);
		}
		else if (data != null && gameArchiveFileInfo == null)
		{
			gameArchiveFileInfo = fileManager.CreateFileEntry(item.Name, item.FilePath, ref data);
		}
		if (data == null || gameArchiveFileInfo == null)
		{
			return;
		}
		try
		{
			switch (fileType.DefaultAction)
			{
			case FileTypeAction.ViewText:
				ViewText(item, data, gameArchiveFileInfo, fileManager);
				break;
			case FileTypeAction.ViewXml:
				ViewXml(item, data, gameArchiveFileInfo, fileManager);
				break;
			case FileTypeAction.ViewModels:
				ViewModels(item, data, gameArchiveFileInfo, fileManager);
				break;
			case FileTypeAction.ViewTextures:
				ViewTextures(item, data, gameArchiveFileInfo, fileManager);
				break;
			case FileTypeAction.ViewAudio:
				ViewAudio(item, data, gameArchiveFileInfo, fileManager);
				break;
			default:
				ViewHex(item, data, gameArchiveFileInfo, fileManager);
				break;
			}
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(ParentForm, ex.ToString());
		}
	}

	private void ViewHex(ProjectItem item, byte[] data, GameArchiveFileInfo entry, FileManager fman)
	{
		HexForm hexForm = new HexForm();
		hexForm.Show();
		hexForm.LoadData(item.Name, item.FilePath, data, entry);
	}

	private void ViewXml(ProjectItem item, byte[] data, GameArchiveFileInfo entry, FileManager fman)
	{
		string xml = fman.ConvertToXml(entry, data, out var newfilename, out var infoObject);
		MetaForm metaForm = new MetaForm(null);
		metaForm.Show();
		metaForm.LoadXml(entry, xml, newfilename, fman, infoObject);
	}

	private void ViewText(ProjectItem item, byte[] data, GameArchiveFileInfo entry, FileManager fman)
	{
		string text = fman.ConvertToText(entry, data, out var newfilename);
		MetaForm metaForm = new MetaForm(null);
		metaForm.Show();
		metaForm.LoadText(entry, text, newfilename, fman);
	}

	private void ViewModels(ProjectItem item, byte[] data, GameArchiveFileInfo entry, FileManager fman)
	{
		PiecePack piecePack = fman.LoadPiecePack(entry, data, loadDependencies: true);
		if (piecePack != null)
		{
			PreviewForm previewForm = new PreviewForm(null, previewMode: false);
			previewForm.Show();
			previewForm.LoadPiecePack(piecePack, fman);
		}
	}

	private void ViewTextures(ProjectItem item, byte[] data, GameArchiveFileInfo entry, FileManager fman)
	{
		TexturePack texturePack = fman.LoadTexturePackForViewer(entry, data);
		if (texturePack != null)
		{
			TextureForm textureForm = new TextureForm(null, inspectionOnly: texturePack.LoadViewerSlice != null);
			textureForm.Show();
			textureForm.LoadTexturePack(texturePack, fman);
		}
	}

	private void ViewAudio(ProjectItem item, byte[] data, GameArchiveFileInfo entry, FileManager fman)
	{
	}

	private void FileNewMenu_Click(object sender, EventArgs e)
	{
		NewFile();
	}

	private void FileOpenMenu_Click(object sender, EventArgs e)
	{
		OpenFiles();
	}

	private void FileOpenFolderMenu_Click(object sender, EventArgs e)
	{
		OpenFolder();
	}

	private void FileSaveMenu_Click(object sender, EventArgs e)
	{
		SaveFiles(saveAs: false);
	}

	private void FileSaveAsMenu_Click(object sender, EventArgs e)
	{
		SaveFiles(saveAs: true);
	}

	private void FileSaveAllMenu_Click(object sender, EventArgs e)
	{
		SaveAll();
	}

	private void FileRemoveMenu_Click(object sender, EventArgs e)
	{
		RemoveSelectedItems();
	}

	private void FileCloseProjectMenu_Click(object sender, EventArgs e)
	{
		CloseProject();
	}

	private void ViewItemPropertiesMenu_Click(object sender, EventArgs e)
	{
		SplitContainer.Panel2Collapsed = !SplitContainer.Panel2Collapsed;
		ViewItemPropertiesMenu.Checked = !SplitContainer.Panel2Collapsed;
	}

	private void ToolsMenuItem_Click(object sender, EventArgs e)
	{
		((sender as ToolStripItem)?.Tag as ProjectTool)?.Run(ProjectMan.Project);
	}

	private void OptionsDetectChangesMenu_Click(object sender, EventArgs e)
	{
		bool flag = !OptionsDetectChangesMenu.Checked;
		OptionsDetectChangesMenu.Checked = flag;
		ProjectManager.DetectFileChanges.Set(flag);
		ProjectMan?.SyncFileSystemWatchers();
	}

	private void ProjectTree_AfterSelect(object sender, TreeViewEventArgs e)
	{
		List<TreeNode> selectedNodes = ProjectTree.SelectedNodes;
		if (selectedNodes.Count == 0)
		{
			UpdateSelectedItems((ProjectItem[])null);
			return;
		}
		if (selectedNodes.Count == 1)
		{
			object obj = selectedNodes[0]?.Tag;
			if (obj is ProjectItem projectItem)
			{
				UpdateSelectedItems(projectItem);
			}
			else
			{
				UpdateSelectedObject(obj);
			}
			return;
		}
		SelectedItemsTemp.Clear();
		for (int i = 0; i < selectedNodes.Count; i++)
		{
			if (selectedNodes[i]?.Tag is ProjectItem item)
			{
				SelectedItemsTemp.Add(item);
			}
		}
		UpdateSelectedItems(SelectedItemsTemp.ToArray());
		SelectedItemsTemp.Clear();
	}

	private void ProjectTree_AfterExpand(object sender, TreeViewEventArgs e)
	{
		SetFolderExpandStatus(e.Node?.Tag as FolderWrapper, expanded: true);
	}

	private void ProjectTree_AfterCollapse(object sender, TreeViewEventArgs e)
	{
		SetFolderExpandStatus(e.Node?.Tag as FolderWrapper, expanded: false);
	}

	private void ProjectTree_NodeMouseDoubleClick(object sender, TreeNodeMouseClickEventArgs e)
	{
		if (e?.Node?.Tag is ProjectItem item)
		{
			ViewItem(item);
		}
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
		this.MenuStrip = new System.Windows.Forms.MenuStrip();
		this.FileMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileNewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileMenuSeparator1 = new System.Windows.Forms.ToolStripSeparator();
		this.FileOpenMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileOpenFolderMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileMenuSeparator2 = new System.Windows.Forms.ToolStripSeparator();
		this.FileSaveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveAsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileSaveAllMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileMenuSeparator3 = new System.Windows.Forms.ToolStripSeparator();
		this.FileRemoveMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.FileMenuSeparator4 = new System.Windows.Forms.ToolStripSeparator();
		this.FileCloseProjectMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ViewItemPropertiesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.ToolsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.OptionsMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.SplitContainer = new System.Windows.Forms.SplitContainer();
		this.ProjectTree = new Vanta.Forms.Controls.TreeViewFix();
		this.ItemPropertyGrid = new System.Windows.Forms.PropertyGrid();
		this.OpenFileDialog = new System.Windows.Forms.OpenFileDialog();
		this.FolderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
		this.SaveFileDialog = new System.Windows.Forms.SaveFileDialog();
		this.FileIcons16 = new Vanta.Forms.Utilities.FileIcons(this.components);
		this.OptionsDetectChangesMenu = new System.Windows.Forms.ToolStripMenuItem();
		this.MenuStrip.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.SplitContainer).BeginInit();
		this.SplitContainer.Panel1.SuspendLayout();
		this.SplitContainer.Panel2.SuspendLayout();
		this.SplitContainer.SuspendLayout();
		base.SuspendLayout();
		this.MenuStrip.Items.AddRange(this.FileMenu, this.EditMenu, this.ViewMenu, this.ToolsMenu, this.OptionsMenu);
		this.MenuStrip.Location = new System.Drawing.Point(0, 0);
		this.MenuStrip.Name = "MenuStrip";
		this.MenuStrip.Size = new System.Drawing.Size(250, 24);
		this.MenuStrip.TabIndex = 0;
		this.MenuStrip.Text = "MenuStrip";
		this.FileMenu.DropDownItems.AddRange(this.FileNewMenu, this.FileMenuSeparator1, this.FileOpenMenu, this.FileOpenFolderMenu, this.FileMenuSeparator2, this.FileSaveMenu, this.FileSaveAsMenu, this.FileSaveAllMenu, this.FileMenuSeparator3, this.FileRemoveMenu, this.FileMenuSeparator4, this.FileCloseProjectMenu);
		this.FileMenu.Name = "FileMenu";
		this.FileMenu.Size = new System.Drawing.Size(37, 20);
		this.FileMenu.Text = "File";
		this.FileNewMenu.Enabled = false;
		this.FileNewMenu.Name = "FileNewMenu";
		this.FileNewMenu.Size = new System.Drawing.Size(148, 22);
		this.FileNewMenu.Text = "New File...";
		this.FileNewMenu.Click += new System.EventHandler(this.FileNewMenu_Click);
		this.FileMenuSeparator1.Name = "FileMenuSeparator1";
		this.FileMenuSeparator1.Size = new System.Drawing.Size(145, 6);
		this.FileOpenMenu.Name = "FileOpenMenu";
		this.FileOpenMenu.Size = new System.Drawing.Size(148, 22);
		this.FileOpenMenu.Text = "Open...";
		this.FileOpenMenu.Click += new System.EventHandler(this.FileOpenMenu_Click);
		this.FileOpenFolderMenu.Name = "FileOpenFolderMenu";
		this.FileOpenFolderMenu.Size = new System.Drawing.Size(148, 22);
		this.FileOpenFolderMenu.Text = "Open Folder...";
		this.FileOpenFolderMenu.Click += new System.EventHandler(this.FileOpenFolderMenu_Click);
		this.FileMenuSeparator2.Name = "FileMenuSeparator2";
		this.FileMenuSeparator2.Size = new System.Drawing.Size(145, 6);
		this.FileSaveMenu.Enabled = false;
		this.FileSaveMenu.Name = "FileSaveMenu";
		this.FileSaveMenu.Size = new System.Drawing.Size(148, 22);
		this.FileSaveMenu.Text = "Save File";
		this.FileSaveMenu.Click += new System.EventHandler(this.FileSaveMenu_Click);
		this.FileSaveAsMenu.Enabled = false;
		this.FileSaveAsMenu.Name = "FileSaveAsMenu";
		this.FileSaveAsMenu.Size = new System.Drawing.Size(148, 22);
		this.FileSaveAsMenu.Text = "Save File As...";
		this.FileSaveAsMenu.Click += new System.EventHandler(this.FileSaveAsMenu_Click);
		this.FileSaveAllMenu.Enabled = false;
		this.FileSaveAllMenu.Name = "FileSaveAllMenu";
		this.FileSaveAllMenu.Size = new System.Drawing.Size(148, 22);
		this.FileSaveAllMenu.Text = "Save All";
		this.FileSaveAllMenu.Click += new System.EventHandler(this.FileSaveAllMenu_Click);
		this.FileMenuSeparator3.Name = "FileMenuSeparator3";
		this.FileMenuSeparator3.Size = new System.Drawing.Size(145, 6);
		this.FileRemoveMenu.Enabled = false;
		this.FileRemoveMenu.Name = "FileRemoveMenu";
		this.FileRemoveMenu.Size = new System.Drawing.Size(148, 22);
		this.FileRemoveMenu.Text = "Remove File";
		this.FileRemoveMenu.Click += new System.EventHandler(this.FileRemoveMenu_Click);
		this.FileMenuSeparator4.Name = "FileMenuSeparator4";
		this.FileMenuSeparator4.Size = new System.Drawing.Size(145, 6);
		this.FileCloseProjectMenu.Enabled = false;
		this.FileCloseProjectMenu.Name = "FileCloseProjectMenu";
		this.FileCloseProjectMenu.Size = new System.Drawing.Size(148, 22);
		this.FileCloseProjectMenu.Text = "Close Project";
		this.FileCloseProjectMenu.Click += new System.EventHandler(this.FileCloseProjectMenu_Click);
		this.EditMenu.Enabled = false;
		this.EditMenu.Name = "EditMenu";
		this.EditMenu.Size = new System.Drawing.Size(39, 20);
		this.EditMenu.Text = "Edit";
		this.EditMenu.Visible = false;
		this.ViewMenu.DropDownItems.AddRange(this.ViewItemPropertiesMenu);
		this.ViewMenu.Name = "ViewMenu";
		this.ViewMenu.Size = new System.Drawing.Size(44, 20);
		this.ViewMenu.Text = "View";
		this.ViewItemPropertiesMenu.Checked = true;
		this.ViewItemPropertiesMenu.CheckState = System.Windows.Forms.CheckState.Checked;
		this.ViewItemPropertiesMenu.Name = "ViewItemPropertiesMenu";
		this.ViewItemPropertiesMenu.Size = new System.Drawing.Size(154, 22);
		this.ViewItemPropertiesMenu.Text = "Item Properties";
		this.ViewItemPropertiesMenu.Click += new System.EventHandler(this.ViewItemPropertiesMenu_Click);
		this.ToolsMenu.Name = "ToolsMenu";
		this.ToolsMenu.Size = new System.Drawing.Size(46, 20);
		this.ToolsMenu.Text = "Tools";
		this.ToolsMenu.Visible = false;
		this.OptionsMenu.DropDownItems.AddRange(this.OptionsDetectChangesMenu);
		this.OptionsMenu.Name = "OptionsMenu";
		this.OptionsMenu.Size = new System.Drawing.Size(61, 20);
		this.OptionsMenu.Text = "Options";
		this.SplitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
		this.SplitContainer.Location = new System.Drawing.Point(0, 24);
		this.SplitContainer.Name = "SplitContainer";
		this.SplitContainer.Orientation = System.Windows.Forms.Orientation.Horizontal;
		this.SplitContainer.Panel1.Controls.Add(this.ProjectTree);
		this.SplitContainer.Panel2.Controls.Add(this.ItemPropertyGrid);
		this.SplitContainer.Size = new System.Drawing.Size(250, 626);
		this.SplitContainer.SplitterDistance = 500;
		this.SplitContainer.TabIndex = 1;
		this.SplitContainer.TabStop = false;
		this.ProjectTree.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
		this.ProjectTree.Dock = System.Windows.Forms.DockStyle.Fill;
		this.ProjectTree.DrawMode = System.Windows.Forms.TreeViewDrawMode.OwnerDrawText;
		this.ProjectTree.HideSelection = false;
		this.ProjectTree.Location = new System.Drawing.Point(0, 0);
		this.ProjectTree.Name = "ProjectTree";
		this.ProjectTree.Size = new System.Drawing.Size(250, 500);
		this.ProjectTree.TabIndex = 0;
		this.ProjectTree.TabStop = false;
		this.ProjectTree.AfterCollapse += new System.Windows.Forms.TreeViewEventHandler(this.ProjectTree_AfterCollapse);
		this.ProjectTree.AfterExpand += new System.Windows.Forms.TreeViewEventHandler(this.ProjectTree_AfterExpand);
		this.ProjectTree.AfterSelect += new System.Windows.Forms.TreeViewEventHandler(this.ProjectTree_AfterSelect);
		this.ProjectTree.NodeMouseDoubleClick += new System.Windows.Forms.TreeNodeMouseClickEventHandler(this.ProjectTree_NodeMouseDoubleClick);
		this.ItemPropertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
		this.ItemPropertyGrid.HelpVisible = false;
		this.ItemPropertyGrid.Location = new System.Drawing.Point(0, 0);
		this.ItemPropertyGrid.Name = "ItemPropertyGrid";
		this.ItemPropertyGrid.Size = new System.Drawing.Size(250, 122);
		this.ItemPropertyGrid.TabIndex = 0;
		this.ItemPropertyGrid.TabStop = false;
		this.ItemPropertyGrid.ToolbarVisible = false;
		this.OpenFileDialog.Multiselect = true;
		this.OptionsDetectChangesMenu.Checked = true;
		this.OptionsDetectChangesMenu.CheckState = System.Windows.Forms.CheckState.Checked;
		this.OptionsDetectChangesMenu.Name = "OptionsDetectChangesMenu";
		this.OptionsDetectChangesMenu.Size = new System.Drawing.Size(219, 22);
		this.OptionsDetectChangesMenu.Text = "Detect external file changes";
		this.OptionsDetectChangesMenu.Click += new System.EventHandler(this.OptionsDetectChangesMenu_Click);
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.Controls.Add(this.SplitContainer);
		base.Controls.Add(this.MenuStrip);
		this.DoubleBuffered = true;
		base.Name = "ProjectPanel";
		base.Size = new System.Drawing.Size(250, 650);
		this.MenuStrip.ResumeLayout(false);
		this.MenuStrip.PerformLayout();
		this.SplitContainer.Panel1.ResumeLayout(false);
		this.SplitContainer.Panel2.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize)this.SplitContainer).EndInit();
		this.SplitContainer.ResumeLayout(false);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
