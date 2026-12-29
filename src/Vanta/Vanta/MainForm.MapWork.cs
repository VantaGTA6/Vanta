using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms;
using Vanta.Forms.Themes;

namespace Vanta;

/// <summary>The project at hand: its name in the title, the recent ones, and the copy kept for when the app ends without saving.</summary>
public partial class MainForm
{
	private const string MapProjectExtension = ".vanta-map.json";
	private static readonly Setting MapRecentSetting = Settings.Register("Editor.MapRecent", SettingType.String, "");
	private static readonly TimeSpan MapCopyInterval = TimeSpan.FromSeconds(20);

	private readonly string appTitle = AppVersion.Title("Vanta World Editor");
	private readonly MapRecovery mapRecovery = new(MapRecovery.DefaultFolder);
	private ToolStripMenuItem mapRecent;
	private bool mapWorkStarted, mapKeeping, mapKept;
	private object mapKeptStamp;
	private DateTime mapKeptAt;
	private string mapRecovered;

	private readonly string projectAtStart;
	private readonly bool offerLostWork;

	private static string MapProjectName(string path)
	{
		string file = Path.GetFileName(path);
		return file.EndsWith(MapProjectExtension, StringComparison.OrdinalIgnoreCase) ? file[..^MapProjectExtension.Length] : file;
	}

	private void UpdateMapTitle()
	{
		var state = mapEditorState;
		string project = state?.ProjectPath != null ? MapProjectName(state.ProjectPath) : state?.IsDirty == true ? Lang.T("Projeto sem nome") : null;
		string title = project == null ? appTitle : $"{project}{(state.IsDirty ? " *" : "")} - {appTitle}";
		if (Text != title)
			Text = title;
	}

	// ------------------------------------------------------------------ recent projects

	private static List<MapRecentProject> RecentMapProjects() => MapRecentProjects.Read(MapRecentSetting.GetString());

	private void SetRecentMapProjects(IEnumerable<MapRecentProject> projects)
	{
		MapRecentSetting.Set(MapRecentProjects.Write(projects));
		Settings.Save();
		FillMapRecentMenu();
	}

	private void RememberMapProject(string path, CameraView? view) => SetRecentMapProjects(MapRecentProjects.With(RecentMapProjects(), path, view));

	/// <summary>Leaving a project: the next time it opens where the camera is now.</summary>
	private void RememberMapView(MapEditorState state)
	{
		if (state?.ProjectPath != null)
			RememberMapProject(state.ProjectPath, state.View);
	}

	private ToolStripMenuItem BuildMapRecentMenu()
	{
		mapRecent = new ToolStripMenuItem("Projetos recentes");
		FillMapRecentMenu();
		return mapRecent;
	}

	private void FillMapRecentMenu()
	{
		var items = mapRecent.DropDownItems;
		while (items.Count > 0)
			items[0].Dispose();
		var recent = RecentMapProjects();
		foreach (var project in recent)
		{
			var item = MapItem(MapProjectName(project.Path).Replace("&", "&&"), state => OpenRecentMapProjectAsync(state, project.Path));
			item.ToolTipText = project.Path;
			items.Add(item);
		}
		if (recent.Count == 0)
		{
			items.Add(new ToolStripMenuItem(Lang.T("Nenhum projeto recente")) { Enabled = false });
			return;
		}
		items.Add(new ToolStripSeparator());
		var clear = new ToolStripMenuItem(Lang.T("Limpar esta lista"));
		// after the click: the menu cannot lose its items while it handles one
		clear.Click += (_, _) => BeginInvoke(() => SetRecentMapProjects([]));
		items.Add(clear);
	}

	private async Task OpenRecentMapProjectAsync(MapEditorState state, string path)
	{
		if (!File.Exists(path))
		{
			SetRecentMapProjects(RecentMapProjects().Where(p => !MapRecentProjects.Same(p.Path, path)));
			throw new FileNotFoundException("O projeto não está mais nesta pasta e saiu da lista de recentes.");
		}
		if (await ConfirmMapChangesAsync(state))
			await OpenMapProjectAsync(state, path);
	}

	/// <summary>Opens a project where the camera was left in it, or else at the change nearest to the camera.</summary>
	private async Task OpenMapProjectAsync(MapEditorState state, string path)
	{
		path = Path.GetFullPath(path);
		RememberMapView(state);
		var view = RecentMapProjects().FirstOrDefault(p => MapRecentProjects.Same(p.Path, path))?.View;
		await UseMapSessionAsync(state, (session, editor) =>
		{
			session.OpenProject(path);
			if (view is { } left)
				return editor.SetView(left);
			var from = editor.GetView()?.Position ?? Vector3.Zero;
			return (session as IMapPlacesSession)?.ListChanges().MinBy(c => Vector3.DistanceSquared(c.Position, from)) is { } change
				&& editor.FrameView(change.Position, 5f) != null;
		});
		RememberMapProject(path, view);
		UpdateStatus($"Projeto de mapa aberto. {Path.GetFileName(path)}");
	}

	// ------------------------------------------------------------------ work not saved

	private async Task KeepMapWorkAsync()
	{
		var state = mapEditorState;
		if (state?.IsEditing != true || !state.CanOpenProject || state.EditStamp == null || mapKeeping || mapCommandRunning || IsDisposed || Disposing)
			return;
		if (!mapWorkStarted)
		{
			mapWorkStarted = true;
			if (projectAtStart != null || offerLostWork)
				await RunMapCommandAsync(StartMapWorkAsync);
			return;
		}
		if (!state.IsDirty)
		{
			if (mapKept || mapRecovered != null)
				ForgetMapCopy();
			return;
		}
		if (ReferenceEquals(state.EditStamp, mapKeptStamp) || DateTime.UtcNow - mapKeptAt < MapCopyInterval)
			return;
		mapKeeping = true;
		try
		{
			var copy = await UseMapSessionAsync(state, (session, _) => ((IMapRecoverySession)session).TakeCopy());
			await Task.Run(() => mapRecovery.Write(copy, state.ProjectPath, state.View));
			(mapKept, mapKeptStamp) = (true, state.EditStamp);
			if (mapRecovered != null)
				MapRecovery.Discard(mapRecovered);
			mapRecovered = null;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			UpdateStatus("Não foi possível guardar a cópia de segurança do projeto. Salve com Ctrl+S.");
		}
		catch (Exception ex) when (ex is TimeoutException or InvalidOperationException) { }
		finally
		{
			mapKeptAt = DateTime.UtcNow;
			mapKeeping = false;
		}
	}

	private void ForgetMapCopy()
	{
		mapRecovery.Clear();
		if (mapRecovered != null)
			MapRecovery.Discard(mapRecovered);
		(mapKept, mapKeptStamp, mapRecovered) = (false, null, null);
	}

	private async Task StartMapWorkAsync(MapEditorState state)
	{
		var lost = offerLostWork ? await Task.Run(() => MapRecovery.Find(MapRecovery.DefaultFolder)) : [];
		foreach (var copy in lost)
		{
			string name = copy.Project != null ? MapProjectName(copy.Project) : Lang.T("Projeto sem nome");
			var answer = MessageBox.Show(this, Lang.T($"O Vanta fechou antes de salvar \"{name}\". Recuperar o trabalho de {copy.Written:g}?")
				+ "\n\n" + Lang.T("Sim: abre o trabalho, ainda por salvar.") + "\n" + Lang.T("Não: apaga esta cópia.") + "\n" + Lang.T("Cancelar: pergunta de novo na próxima vez."),
				Lang.T(MapProjectTitle), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
			if (answer == DialogResult.No)
			{
				MapRecovery.Discard(copy.Path);
				continue;
			}
			if (answer != DialogResult.Yes)
				break;
			await UseMapSessionAsync(state, (session, editor) =>
			{
				((IMapRecoverySession)session).OpenCopy(copy.Path, copy.Project);
				return copy.View is { } view && editor.SetView(view);
			});
			mapRecovered = copy.Path;
			UpdateStatus("Trabalho recuperado. Salve com Ctrl+S.");
			return;
		}
		if (projectAtStart != null)
			await OpenMapProjectAsync(state, projectAtStart);
	}
}
