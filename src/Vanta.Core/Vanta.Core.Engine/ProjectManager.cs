using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

public class ProjectManager
{
	public EditorScene Editor;

	public Game Game;

	public Project Project;

	public ProjectItem[] CurrentUISelection;

	public StreamingLevelBase StreamLevel;

	public ConcurrentQueue<(ProjectItem, ProjectItemAction)> ActionQueue = new ConcurrentQueue<(ProjectItem, ProjectItemAction)>();

	private Dictionary<FilePack, ProjectItem> ItemCache = new Dictionary<FilePack, ProjectItem>();

	private HashSet<ProjectItem> SelectionItemsTemp = new HashSet<ProjectItem>();

	private HashSet<BaseObject> SelectionObjectsTemp = new HashSet<BaseObject>();

	private List<string> SyncFileSystemWatchersRemList = new List<string>();

	private HashSet<string> SyncFileSystemWatchersTempSet = new HashSet<string>();

	private Dictionary<string, FileSystemWatcher> FileSystemWatchers = new Dictionary<string, FileSystemWatcher>();

	private ConcurrentDictionary<string, ProjectItem> FileSystemItemLookup = new ConcurrentDictionary<string, ProjectItem>();

	public static Setting DetectFileChanges = Settings.Register("ProjectManager.DetectFileChanges", SettingType.Bool, true);

	public event ProjectEventHandler OnProjectLoaded;

	public event ProjectEventHandler OnProjectUnloaded;

	public event ProjectActionEventHandler OnAction;

	public event ProjectSelectionEventHandler OnSelectionUIChanged;

	public event ProjectSelectionEventHandler OnSelectionChanged;

	public event ProjectSelectionEventHandler OnSelectionModified;

	public event ProjectItemEventHandler OnItemAdded;

	public event ProjectItemEventHandler OnItemRemoved;

	public event ProjectItemEventHandler OnItemUpdated;

	public void RaiseProjectLoaded(Project project)
	{
		OnProjectLoaded?.Invoke(project);
	}

	public void RaiseProjectUnloaded(Project project)
	{
		OnProjectUnloaded?.Invoke(project);
	}

	public void RaiseAction(ProjectAction action)
	{
		OnAction?.Invoke(action);
	}

	public void RaiseSelectionUIChanged(ProjectItem[] selection)
	{
		OnSelectionUIChanged?.Invoke(selection);
	}

	public void RaiseSelectionChanged(ProjectItem[] selection)
	{
		OnSelectionChanged?.Invoke(selection);
	}

	public void RaiseSelectionModified(ProjectItem[] selection)
	{
		OnSelectionModified?.Invoke(selection);
	}

	public void RaiseItemAdded(ProjectItem item)
	{
		OnItemAdded?.Invoke(item);
	}

	public void RaiseItemRemoved(ProjectItem item)
	{
		OnItemRemoved?.Invoke(item);
	}

	public void RaiseItemUpdated(ProjectItem item)
	{
		OnItemUpdated?.Invoke(item);
	}

	public ProjectManager(EditorScene editor)
	{
		Editor = editor;
		Editor.Notify += Editor_Notify;
		RegisterCommands();
	}

	private void RegisterCommands()
	{
		Commands.Register("Project.Save", "", (Action)Save, (Game)null);
		Commands.Register("Project.SaveAs", "", (Action)SaveAs, (Game)null);
		Commands.Register("Project.SaveAll", "", (Action)SaveAll, (Game)null);
		Commands.Register("Project.OpenFiles", "", (Action)OpenFiles, (Game)null);
		Commands.Register("Project.OpenFolder", "", (Action)OpenFolder, (Game)null);
		Commands.Register("Project.NewFile", "", (Action)NewFile, (Game)null);
		Commands.Register("Project.NewProject", "", (Action)NewProject, (Game)null);
	}

	public void Save()
	{
		RaiseAction(ProjectAction.SaveFiles);
	}

	public void SaveAs()
	{
		RaiseAction(ProjectAction.SaveFilesAs);
	}

	public void SaveAll()
	{
		RaiseAction(ProjectAction.SaveAll);
	}

	public void NewFile()
	{
		RaiseAction(ProjectAction.NewFile);
	}

	public void NewProject()
	{
		RaiseAction(ProjectAction.NewProject);
	}

	public void OpenFiles()
	{
		RaiseAction(ProjectAction.OpenFiles);
	}

	public void OpenFolder()
	{
		RaiseAction(ProjectAction.OpenFolder);
	}

	public Project CreateProject(string path = null)
	{
		string text = (string.IsNullOrEmpty(path) ? "" : Path.GetFileName(Path.GetDirectoryName(path)));
		Project project = new Project();
		project.Name = (string.IsNullOrEmpty(text) ? "New Project" : text);
		project.Game = Game?.ShortName;
		project.Path = path;
		project.ProjectMan = this;
		Project = project;
		return project;
	}

	public void LoadProject(Project p)
	{
		Project = p;
		if (p?.Items == null)
		{
			return;
		}
		foreach (ProjectItem item in p.Items)
		{
			if (item != null)
			{
				ActionQueue.Enqueue((item, ProjectItemAction.LoadFile));
			}
		}
		SyncFileSystemWatchers();
		RaiseProjectLoaded(p);
	}

	public void UnloadProject()
	{
		Project project = Project;
		Project = null;
		if (project?.Items == null)
		{
			return;
		}
		foreach (ProjectItem item in project.Items)
		{
			if (item != null)
			{
				ActionQueue.Enqueue((item, ProjectItemAction.UnloadFile));
			}
		}
		SyncFileSystemWatchers();
		RaiseProjectUnloaded(project);
	}

	public void SetProjectPath(string path)
	{
		if (Project != null)
		{
			Project.Path = path;
			string text = (string.IsNullOrEmpty(path) ? "" : Path.GetFileName(Path.GetDirectoryName(path)));
			if (!string.IsNullOrEmpty(text))
			{
				Project.Name = text;
			}
		}
	}

	public ProjectItem CreateOrAddFileToProject(string file, byte[] data)
	{
		if (Project == null)
		{
			CreateProject();
		}
		string filePath = Path.Combine(Project.Path ?? "", file);
		ProjectItem projectItem = Project.FindItem(file);
		if (projectItem == null)
		{
			projectItem = new ProjectItem();
			projectItem.Name = Path.GetFileName(file);
			projectItem.FilePath = filePath;
			projectItem.FileData = data;
			projectItem.ChangesPending = true;
			Project.AddItem(projectItem);
			RaiseItemAdded(projectItem);
		}
		else
		{
			projectItem.FileData = data;
			projectItem.ChangesPending = true;
		}
		RaiseSelectionModified(new ProjectItem[1] { projectItem });
		return projectItem;
	}

	public ProjectItem AddFileToProject(string file, bool syncWatchers = true)
	{
		if (Project == null)
		{
			CreateProject();
		}
		ProjectItem projectItem = Project.FindItem(file);
		if (projectItem != null)
		{
			return projectItem;
		}
		projectItem = new ProjectItem();
		projectItem.Name = Path.GetFileName(file);
		projectItem.FilePath = file;
		Project.AddItem(projectItem);
		ActionQueue.Enqueue((projectItem, ProjectItemAction.LoadFile));
		if (syncWatchers)
		{
			SyncFileSystemWatchers();
		}
		RaiseItemAdded(projectItem);
		return projectItem;
	}

	public bool AddItemToProject(ProjectItem item)
	{
		if (item == null)
		{
			return false;
		}
		if (Project == null)
		{
			CreateProject();
		}
		if (Project.ContainsItem(item))
		{
			return false;
		}
		Project.AddItem(item);
		RaiseItemAdded(item);
		return true;
	}

	public void AddObjectToProject(BaseObject obj, bool refreshUI = true)
	{
		if (obj == null)
		{
			return;
		}
		FilePack projectFilePack = obj.GetProjectFilePack();
		AddFilePackToProject(projectFilePack, refreshUI: false);
		FilePack[] extraFilePacks = obj.GetExtraFilePacks();
		if (extraFilePacks != null)
		{
			FilePack[] array = extraFilePacks;
			foreach (FilePack filePack in array)
			{
				AddFilePackToProject(filePack, refreshUI: false);
			}
		}
		if (refreshUI)
		{
			RaiseAction(ProjectAction.RefreshUI);
		}
	}

	public bool AddFilePackToProject(FilePack filePack, bool refreshUI = true)
	{
		if (filePack == null)
		{
			return false;
		}
		ProjectItem projectItem = GetProjectItem(filePack);
		if (projectItem == null)
		{
			return false;
		}
		projectItem.ChangesPending = true;
		if (AddItemToProject(projectItem))
		{
			if (refreshUI)
			{
				RaiseAction(ProjectAction.RefreshUI);
			}
			return true;
		}
		return false;
	}

	public bool RemoveItemFromProject(ProjectItem item, bool syncWatchers = true)
	{
		if (item == null)
		{
			return false;
		}
		if (Project == null)
		{
			return false;
		}
		Project.RemoveItem(item);
		ActionQueue.Enqueue((item, ProjectItemAction.UnloadFile));
		if (syncWatchers)
		{
			SyncFileSystemWatchers();
		}
		RaiseItemRemoved(item);
		return true;
	}

	public void SetCurrentUISelection(ProjectItem[] selection)
	{
		CurrentUISelection = selection;
		RaiseSelectionUIChanged(selection);
		Editor?.Invoke(() =>
		{
			Editor.RaiseNotify(EditorNotifyType.ProjectSelectionUIChanged, selection);
		});
	}

	private ProjectItem GetProjectItem(FilePack filePack)
	{
		if (filePack == null)
		{
			return null;
		}
		if (filePack.FileInfo == null)
		{
			return null;
		}
		if (!ItemCache.TryGetValue(filePack, out var value))
		{
			if (Project != null)
			{
				foreach (ProjectItem item in Project.Items)
				{
					if (item != null && item.FileInfo == filePack.FileInfo)
					{
						ItemCache[filePack] = item;
						return item;
					}
				}
			}
			value = new ProjectItem();
			value.Name = filePack.FileInfo.Name;
			value.GamePath = filePack.FileInfo.PathLower;
			value.FileInfo = filePack.FileInfo;
			value.OrigFile = filePack.FileInfo;
			ItemCache[filePack] = value;
		}
		return value;
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		switch (type)
		{
		case EditorNotifyType.GameChanged:
			Editor_GameChanged();
			break;
		case EditorNotifyType.SelectionChanged:
			Editor_SelectionChanged();
			break;
		case EditorNotifyType.SelectionModified:
			Editor_SelectionModified();
			break;
		case EditorNotifyType.LevelChanged:
		case EditorNotifyType.GizmoModeChanged:
			break;
		}
	}

	private void Editor_GameChanged()
	{
		ActionQueue.Clear();
		ItemCache.Clear();
		Game = Editor.Game;
		StreamLevel = Editor.CurrentLevel as StreamingLevelBase;
		LoadProject(Project);
		RaiseAction(ProjectAction.GameChanged);
	}

	private void Editor_SelectionChanged()
	{
		EditorSelectionItem[] items = Editor.CurrentSelection.Items;
		if (items == null)
		{
			return;
		}
		SelectionItemsTemp.Clear();
		SelectionObjectsTemp.Clear();
		EditorSelectionItem[] array = items;
		foreach (EditorSelectionItem editorSelectionItem in array)
		{
			BaseObject baseObject = editorSelectionItem.Object;
			if (baseObject == null || SelectionObjectsTemp.Contains(baseObject))
			{
				continue;
			}
			SelectionObjectsTemp.Add(baseObject);
			FilePack projectFilePack = baseObject.GetProjectFilePack();
			if (projectFilePack == null)
			{
				continue;
			}
			ProjectItem projectItem = GetProjectItem(projectFilePack);
			if (projectItem == null)
			{
				continue;
			}
			if (projectItem.FilePack != projectFilePack)
			{
				projectItem.FilePack = projectFilePack;
				ActionQueue.Enqueue((projectItem, ProjectItemAction.PinObject));
			}
			SelectionItemsTemp.Add(projectItem);
			FilePack[] extraFilePacks = baseObject.GetExtraFilePacks();
			if (extraFilePacks == null)
			{
				continue;
			}
			FilePack[] array2 = extraFilePacks;
			foreach (FilePack filePack in array2)
			{
				if (filePack != null)
				{
					ProjectItem projectItem2 = GetProjectItem(filePack);
					if (projectItem2 != null && projectItem2.FilePack != filePack)
					{
						projectItem2.FilePack = filePack;
						ActionQueue.Enqueue((projectItem2, ProjectItemAction.PinObject));
					}
				}
			}
		}
		RaiseSelectionChanged(SelectionItemsTemp.ToArray());
		SelectionItemsTemp.Clear();
		SelectionObjectsTemp.Clear();
	}

	private void Editor_SelectionModified()
	{
		EditorSelectionItem[] items = Editor.CurrentSelection.Items;
		if (items == null)
		{
			return;
		}
		bool flag = false;
		SelectionItemsTemp.Clear();
		SelectionObjectsTemp.Clear();
		EditorSelectionItem[] array = items;
		foreach (EditorSelectionItem editorSelectionItem in array)
		{
			BaseObject baseObject = editorSelectionItem.Object;
			if (baseObject == null || SelectionObjectsTemp.Contains(baseObject))
			{
				continue;
			}
			SelectionObjectsTemp.Add(baseObject);
			FilePack projectFilePack = baseObject.GetProjectFilePack();
			if (projectFilePack == null)
			{
				continue;
			}
			ProjectItem projectItem = GetProjectItem(projectFilePack);
			if (projectItem == null)
			{
				continue;
			}
			if (!projectItem.ChangesPending)
			{
				flag = true;
			}
			projectItem.ChangesPending = true;
			if (AddItemToProject(projectItem))
			{
				flag = true;
			}
			SelectionItemsTemp.Add(projectItem);
			FilePack[] extraFilePacks = baseObject.GetExtraFilePacks();
			if (extraFilePacks == null)
			{
				continue;
			}
			FilePack[] array2 = extraFilePacks;
			foreach (FilePack filePack in array2)
			{
				if (filePack == null)
				{
					continue;
				}
				ProjectItem projectItem2 = GetProjectItem(filePack);
				if (projectItem2 != null)
				{
					if (!projectItem2.ChangesPending)
					{
						flag = true;
					}
					projectItem2.ChangesPending = true;
					if (AddItemToProject(projectItem2))
					{
						flag = true;
					}
				}
			}
		}
		if (flag)
		{
			RaiseSelectionModified(SelectionItemsTemp.ToArray());
		}
		SelectionItemsTemp.Clear();
		SelectionObjectsTemp.Clear();
	}

	public void SyncFileSystemWatchers()
	{
		FileSystemItemLookup.Clear();
		bool flag = DetectFileChanges.GetBool();
		if (!flag && FileSystemWatchers.Count == 0)
		{
			return;
		}
		SyncFileSystemWatchersTempSet.Clear();
		SyncFileSystemWatchersRemList.Clear();
		if (flag)
		{
			List<ProjectItem> list = Project?.Items;
			if (list != null)
			{
				foreach (ProjectItem item in list)
				{
					if (item != null && !string.IsNullOrEmpty(item.FilePath))
					{
						string text = item.FilePath.ToLowerInvariant();
						string directoryName = Path.GetDirectoryName(text);
						if (!string.IsNullOrEmpty(directoryName))
						{
							SyncFileSystemWatchersTempSet.Add(directoryName);
							FileSystemItemLookup[text] = item;
						}
					}
				}
			}
		}
		foreach (KeyValuePair<string, FileSystemWatcher> fileSystemWatcher in FileSystemWatchers)
		{
			if (!SyncFileSystemWatchersTempSet.Contains(fileSystemWatcher.Key))
			{
				SyncFileSystemWatchersRemList.Add(fileSystemWatcher.Key);
			}
		}
		foreach (string syncFileSystemWatchersRem in SyncFileSystemWatchersRemList)
		{
			FileSystemWatchers.TryGetValue(syncFileSystemWatchersRem, out var value);
			FileSystemWatchers.Remove(syncFileSystemWatchersRem);
			if (value != null)
			{
				value.EnableRaisingEvents = false;
				value.Dispose();
			}
		}
		foreach (string item2 in SyncFileSystemWatchersTempSet)
		{
			FileSystemWatchers.TryGetValue(item2, out var value2);
			if (value2 == null)
			{
				value2 = new FileSystemWatcher(item2);
				value2.Changed += FileSystemWatcher_Changed;
				value2.Renamed += FileSystemWatcher_Renamed;
				value2.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
				value2.IncludeSubdirectories = false;
				value2.EnableRaisingEvents = true;
				FileSystemWatchers[item2] = value2;
			}
		}
		SyncFileSystemWatchersTempSet.Clear();
		SyncFileSystemWatchersRemList.Clear();
	}

	private void FileSystemWatcher_Changed(object sender, FileSystemEventArgs e)
	{
		TryRefreshChangedFile(e.FullPath, e.ChangeType);
	}

	private void FileSystemWatcher_Renamed(object sender, RenamedEventArgs e)
	{
		TryRefreshChangedFile(e.FullPath, e.ChangeType);
	}

	private void TryRefreshChangedFile(string path, WatcherChangeTypes changeType)
	{
		if (!FileSystemItemLookup.TryGetValue(path, out var item) || item.FilePath == null)
		{
			return;
		}
		DateTime now = DateTime.Now;
		if (!(item.SuppressFileSystemWatchersUntil >= now))
		{
			item.SuppressFileSystemWatchersUntil = now + new TimeSpan(0, 0, 0, 0, 100);
			Task.Run(() =>
			{
				Thread.Sleep(100);
				ActionQueue.Enqueue((item, ProjectItemAction.UnloadFile));
				ActionQueue.Enqueue((item, ProjectItemAction.LoadFile));
			});
		}
	}

	public void ContentThreadProc()
	{
		FileManager fileManager = Game?.FileManager;
		StreamingLevelBase streamLevel = StreamLevel;
		(ProjectItem, ProjectItemAction) result;
		while (ActionQueue.TryDequeue(out result))
		{
			var (projectItem, action) = result;
			try
			{
				fileManager?.UpdateProjectItem(projectItem, action);
				streamLevel?.UpdateProjectItem(projectItem, action);
				RaiseItemUpdated(projectItem);
			}
			catch (Exception ex)
			{
				projectItem.Message = ex.ToString();
				Project?.AddError(projectItem.Message);
			}
		}
	}
}
