using Vanta.Forms.Themes;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;

namespace Vanta;

public partial class MainForm
{
	private const string MapProjectFilter = "Projetos de mapa Vanta (*.vanta-map.json)|*.vanta-map.json";
	private const string MapProjectTitle = "Editor de mapa";

	private ToolStripDropDownButton mapProjectButton;
	private ToolStripMenuItem mapCopy;
	private ToolStripMenuItem mapPaste;
	private ToolStripMenuItem mapDuplicate;
	private ToolStripMenuItem mapDelete;
	private ToolStripMenuItem mapUndo;
	private ToolStripMenuItem mapRedo;
	private ToolStripMenuItem mapPhysicsPreview;
	private MapEditorState mapEditorState;
	private bool mapStatusPending;
	private bool mapCommandRunning;
	private bool mapCloseApproved;
	private IMapEditSession mapSelectReady;

	private sealed record MapEditorState(IMapEditSession Session, string ProjectPath, bool IsDirty,
		bool IsEditing, bool CanEditSelection, bool CanPaste, bool CanUndo, bool CanRedo,
		bool PhysicsPreviewAvailable, bool PhysicsPreviewActive, bool HasSelection, object EditStamp, bool CanOpenProject, CameraView? View, bool ObjectPanel);

	private void InitializeMapProjectMenu()
	{
		var toolStrip = MainToolbar?.GetToolStrip();
		if (toolStrip == null || Editor == null)
			return;

		mapProjectButton = new ToolStripDropDownButton("Mapa")
		{
			Enabled = false,
			ToolTipText = "Editor de mapa do Vanta"
		};
		toolStrip.Items.Insert(0, mapProjectButton);
		BuildMapMenu();
		Lang.Apply(toolStrip);

		components ??= new Container();
		var editor = Editor;
		editor.MapSaveRequested += RequestMapSave;
		editor.MapCommandRequested += RequestMapCommand;
		editor.AreaSelected += ShowAreaSelected;
		// The handles show from the start: without them a selected object cannot be moved with the mouse.
		editor.Invoke(() => editor.SetGizmoMode(GizmoMode.Transform));
		Disposed += (_, _) =>
		{
			editor.MapSaveRequested -= RequestMapSave;
			editor.MapCommandRequested -= RequestMapCommand;
			editor.AreaSelected -= ShowAreaSelected;
			mapRecovery.Dispose();
		};
		var timer = new System.Windows.Forms.Timer(components) { Interval = 300 };
		timer.Tick += async (_, _) => await RefreshMapEditorStateAsync();
		timer.Start();
	}

	private void RequestMapSave(bool saveAs)
	{
		if (!IsDisposed && !Disposing && IsHandleCreated)
			BeginInvoke(() => _ = RunMapCommandAsync(state => SaveMapProjectAsync(state, saveAs)));
	}

	/// <summary>The menu follows the work: the project, finding things, changing objects, the look of the map, and what comes from or goes to other programs.</summary>
	private void BuildMapMenu()
	{
		var items = mapProjectButton.DropDownItems;
		ToolStripMenuItem Edit(string text, Func<IMapEditSession, EditorScene, bool> action, string done, string keys) =>
			MapItem(text, state => EditMapObjectsAsync(state, action, done), keys);

		items.Add(MapItem("Novo projeto", NewMapProjectAsync, "Ctrl+N"));
		items.Add(MapItem("Abrir projeto…", OpenMapProjectAsync, "Ctrl+O"));
		items.Add(BuildMapRecentMenu());
		items.Add(MapItem("Salvar projeto", state => SaveMapProjectAsync(state, saveAs: false), "Ctrl+S"));
		items.Add(MapItem("Salvar como…", state => SaveMapProjectAsync(state, saveAs: true), "Ctrl+Shift+S"));
		items.Add(MapItem("Alterações do projeto…", state => { ShowMapChanges(state); return Task.CompletedTask; }));
		items.Add(new ToolStripSeparator());

		items.Add(MapItem("Ir para… (lugares e coordenadas)", state => { ShowMapPlaces(state); return Task.CompletedTask; }, "Ctrl+G"));
		items.Add(MapItem("Onde está… (buscar placements)", FindMapPlacementsAsync));
		items.Add(mapFrame = MapItem("Enquadrar seleção", state => OnMapEditorThreadAsync(editor => editor.FrameSelection()), "Home"));
		items.Add(new ToolStripSeparator());

		items.Add(BuildMapSelectMenu());
		items.Add(MapItem("Adicionar objeto…", AddMapObjectAsync));
		items.Add(MapItem("Biblioteca de modelos (com miniaturas)", _ =>
		{
			Editor?.InvokeAction("PlayerMenu", new BaseValue("Objects"));
			return Task.CompletedTask;
		}));
		items.Add(mapCopy = Edit("Copiar seleção", (session, editor) => session.CopySelection(editor), "Seleção copiada.", "Ctrl+C"));
		items.Add(mapPaste = Edit("Colar objetos", (session, editor) => session.PasteSelection(editor), "Objetos colados.", "Ctrl+V"));
		items.Add(mapDuplicate = Edit("Duplicar seleção", (session, editor) => session.Duplicate(editor), "Seleção duplicada.", "Ctrl+D"));
		items.Add(mapMore = MapItem("Colocar mais iguais", PlaceMoreMapObjectsAsync, "Ctrl+M"));
		items.Add(mapRepeat = MapItem("Repetir em linha…", RepeatMapSelectionAsync, "Ctrl+R"));
		items.Add(mapDelete = Edit("Excluir seleção", (session, editor) => session.Delete(editor), "Seleção excluída.", "Del"));
		items.Add(mapDrop = MapItem("Encostar no chão", DropMapSelectionAsync, "End"));
		items.Add(mapRevert = MapItem("Voltar ao original", RevertMapSelectionAsync));
		items.Add(BuildMapSnappingMenu());
		items.Add(mapUndo = MapItem("Desfazer", state => ReplayMapEditAsync(state, redo: false), "Ctrl+Z"));
		items.Add(mapRedo = MapItem("Refazer", state => ReplayMapEditAsync(state, redo: true), "Ctrl+Y"));
		items.Add(new ToolStripSeparator());

		items.Add(mapObjectPanel = MapItem("Painel do objeto", ToggleMapObjectPanelAsync, "N"));
		items.Add(BuildMapLayersMenu());
		items.Add(BuildMapHourMenu());
		items.Add(MapItem("Estados de interiores…", PreviewInteriorsAsync));
		mapPhysicsPreview = MapItem("Simular física da seleção", ToggleMapPhysicsPreviewAsync);
		mapPhysicsPreview.Visible = false;
		items.Add(MapSubMenu("Animação e física",
			MapItem("Tocar/pausar animação do objeto", ToggleMapPropAnimationAsync),
			MapItem("Parar animações de objetos", StopMapPropAnimationsAsync),
			mapPhysicsPreview));
		items.Add(new ToolStripSeparator());

		items.Add(BuildMapBlenderMenu());
		mapCopyText = MapItem("Copiar seleção como texto", CopyMapSceneTextAsync);
		items.Add(MapSubMenu("Compartilhar como texto", mapCopyText,
			MapItem("Colar texto na frente da câmera", state => PasteMapSceneTextAsync(state, atCamera: true)),
			MapItem("Colar texto na posição original", state => PasteMapSceneTextAsync(state, atCamera: false))));
		items.Add(MapSubMenu("Terreno autoral",
			MapItem("Carregar prévia de terreno autoral…", LoadAuthoredTerrainAsync),
			MapItem("Remover prévias de terreno", RemoveAuthoredTerrainAsync)));
		items.Add(MapItem("Exportar cena para SixM…", ExportSixMSceneAsync));
		UpdateMapSnappingChecks();
	}

	private ToolStripMenuItem MapItem(string text, Func<MapEditorState, Task> action, string keys = null)
	{
		var item = new ToolStripMenuItem(text) { ShortcutKeyDisplayString = keys };
		item.Click += async (_, _) => await RunMapCommandAsync(action);
		return item;
	}

	private static ToolStripMenuItem MapSubMenu(string text, params ToolStripItem[] items)
	{
		var menu = new ToolStripMenuItem(text);
		menu.DropDownItems.AddRange(items);
		return menu;
	}

	/// <summary>The Ctrl shortcuts of the menu, pressed over the map.</summary>
	private void RequestMapCommand(string command)
	{
		Func<MapEditorState, Task> action = command switch
		{
			"New" => NewMapProjectAsync,
			"Open" => OpenMapProjectAsync,
			"More" => PlaceMoreMapObjectsAsync,
			"Repeat" => RepeatMapSelectionAsync,
			_ => state => { ShowMapPlaces(state); return Task.CompletedTask; }
		};
		if (!IsDisposed && !Disposing && IsHandleCreated)
			BeginInvoke(() => _ = RunMapCommandAsync(action));
	}

	private IMapEditSession FindMapSession(EditorScene editor)
	{
		var scene = Core?.SceneMan?.MainScene;
		if (scene == null)
			return null;
		if (editor.CurrentLevel?.Scene == scene && editor.CurrentLevel is IMapEditSession current)
			return current;
		return scene.AllLevels.OfType<IMapEditSession>().FirstOrDefault()
			?? scene.FixedLevels.OfType<IMapEditSession>().FirstOrDefault();
	}

	private MapEditorState ReadMapEditorState(EditorScene editor)
	{
		var session = FindMapSession(editor);
		if (session == null)
			return null;
		var scene = Core.SceneMan.MainScene;
		bool editing = scene != null && !scene.DontRender && editor.CurrentScene == scene &&
			editor.CurrentPlayer?.Mode == PlayerMode.Editor;
		// A map opens ready to select: otherwise a click on an object does nothing until the arrow of the toolbar is found.
		if (editing && !ReferenceEquals(mapSelectReady, session))
		{
			mapSelectReady = session;
			if (editor.CurrentTool == null)
				editor.SetSelectEnabled(true);
			if (watched && MapObjectPanelSetting.GetBool())
				editor.EditorUI?.Sidebar?.ShowPage("Item");
		}
		var selection = editor.CurrentSelection?.Items;
		bool canEditSelection = selection is { Length: > 0 } && selection.All(item =>
			item.Type == EditorSelectionType.Entity && item.Entity is { EditorLocked: false } entity
			&& entity.Level == session && item.InstanceID < 0);
		var physicsPreview = session as IMapPhysicsPreviewSession;
		return new MapEditorState(session, session.ProjectPath, session.HasUnsavedChanges, editing,
			canEditSelection, session.HasCopiedPlacements,
			editor.UndoStack.Count > 0, editor.RedoStack.Count > 0,
			physicsPreview?.PhysicsPreviewAvailable == true, physicsPreview?.PhysicsPreviewStatus != null, selection is { Length: > 0 },
			(session as IMapRecoverySession)?.EditStamp, session is not IMapRecoverySession { CanOpenProject: false }, editor.GetView(),
			editor.EditorUI?.Sidebar?.Visible == true);
	}

	private async Task<T> OnMapEditorThreadAsync<T>(Func<EditorScene, T> action)
	{
		var editor = Editor ?? throw new InvalidOperationException("O editor de mapa não está disponível.");
		var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		int claimed = 0;
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
		using var registration = timeout.Token.Register(() =>
		{
			if (Interlocked.Exchange(ref claimed, 1) == 0)
				completion.TrySetException(new TimeoutException("O editor de mapa ainda não respondeu."));
		});
		editor.Invoke(() =>
		{
			if (Interlocked.Exchange(ref claimed, 1) != 0)
				return;
			try { completion.TrySetResult(action(editor)); }
			catch (Exception ex) { completion.TrySetException(ex); }
		});
		return await completion.Task;
	}

	private async Task RefreshMapEditorStateAsync()
	{
		if (mapStatusPending || mapCommandRunning || IsDisposed || Disposing)
			return;
		mapStatusPending = true;
		try { mapEditorState = await OnMapEditorThreadAsync(ReadMapEditorState); }
		catch (TimeoutException) { }
		finally
		{
			mapStatusPending = false;
			if (!IsDisposed && !Disposing)
				UpdateMapMenu();
		}
		await KeepMapWorkAsync();
	}

	private void UpdateMapMenu()
	{
		bool ready = !mapCommandRunning && mapEditorState?.IsEditing == true;
		mapProjectButton.Enabled = ready;
		mapProjectButton.Text = mapEditorState?.IsDirty == true ? "Mapa *" : "Mapa";
		UpdateMapTitle();
		mapCopy.Enabled = ready && mapEditorState.CanEditSelection;
		mapPaste.Enabled = ready && mapEditorState.CanPaste;
		mapDuplicate.Enabled = ready && mapEditorState.CanEditSelection;
		mapDelete.Enabled = ready && mapEditorState.CanEditSelection;
		mapUndo.Enabled = ready && mapEditorState.CanUndo;
		mapRedo.Enabled = ready && mapEditorState.CanRedo;
		bool simulatingPhysics = mapEditorState?.PhysicsPreviewActive == true;
		mapPhysicsPreview.Visible = mapEditorState?.PhysicsPreviewAvailable == true;
		mapPhysicsPreview.Enabled = ready && (simulatingPhysics || mapEditorState.CanEditSelection);
		mapPhysicsPreview.Text = simulatingPhysics ? "Encerrar prévia de física" : "Simular física da seleção";
		UpdateMapToolsMenu(ready);
		MainToolbar.SetMapProjectCommands(mapEditorState?.IsEditing == true ? ready : null, mapCopy.Enabled, mapPaste.Enabled);
	}

	private async Task RunMapCommandAsync(Func<MapEditorState, Task> action)
	{
		if (mapCommandRunning)
			return;
		mapCommandRunning = true;
		UpdateMapMenu();
		try
		{
			mapEditorState = await OnMapEditorThreadAsync(ReadMapEditorState);
			if (mapEditorState?.IsEditing != true)
				throw new InvalidOperationException("Abra o mapa no modo de edição para usar este comando.");
			await action(mapEditorState);
		}
		catch (Exception ex)
		{
			ShowMapProjectError(ex);
		}
		finally
		{
			mapCommandRunning = false;
			await RefreshMapEditorStateAsync();
		}
	}

	private Task<T> UseMapSessionAsync<T>(MapEditorState state, Func<IMapEditSession, EditorScene, T> action)
	{
		return OnMapEditorThreadAsync(editor =>
		{
			var session = FindMapSession(editor);
			if (!ReferenceEquals(session, state.Session))
				throw new InvalidOperationException("O mapa ativo mudou durante a operação.");
			return action(session, editor);
		});
	}

	private async Task NewMapProjectAsync(MapEditorState state)
	{
		if (!await ConfirmMapChangesAsync(state))
			return;
		RememberMapView(state);
		await UseMapSessionAsync(state, (session, _) =>
		{
			session.NewProject();
			return true;
		});
		UpdateStatus("Novo projeto de mapa.");
	}

	private async Task OpenMapProjectAsync(MapEditorState state)
	{
		using var dialog = new OpenFileDialog
		{
			Title = Lang.T("Abrir projeto de mapa"),
			Filter = Lang.T(MapProjectFilter),
			RestoreDirectory = true
		};
		if (dialog.ShowDialog(this) == DialogResult.OK && await ConfirmMapChangesAsync(state))
			await OpenMapProjectAsync(state, dialog.FileName);
	}

	private async Task<bool> SaveMapProjectAsync(MapEditorState state, bool saveAs)
	{
		string path = state.ProjectPath;
		if (saveAs || string.IsNullOrWhiteSpace(path))
		{
			using var dialog = new SaveFileDialog
			{
				Title = Lang.T("Salvar projeto de mapa"),
				Filter = Lang.T(MapProjectFilter),
				DefaultExt = "vanta-map.json",
				AddExtension = true,
				SupportMultiDottedExtensions = true,
				FileName = string.IsNullOrWhiteSpace(path) ? "meu-mapa.vanta-map.json" : System.IO.Path.GetFileName(path),
				OverwritePrompt = true,
				RestoreDirectory = true
			};
			if (dialog.ShowDialog(this) != DialogResult.OK)
				return false;
			path = dialog.FileName;
		}
		await UseMapSessionAsync(state, (session, _) =>
		{
			session.SaveProject(path);
			return true;
		});
		RememberMapProject(path, state.View);
		UpdateStatus($"Projeto de mapa salvo. {System.IO.Path.GetFileName(path)}");
		return true;
	}

	private async Task<bool> ConfirmMapChangesAsync(MapEditorState state)
	{
		if (state?.IsDirty != true)
			return true;
		var answer = MessageBox.Show(this, Lang.T("Salvar as alterações no projeto de mapa antes de continuar?"),
			MapProjectTitle, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning,
			MessageBoxDefaultButton.Button3);
		return answer switch
		{
			DialogResult.Yes => await SaveMapProjectAsync(state, saveAs: false),
			DialogResult.No => true,
			_ => false
		};
	}

	private async Task AddMapObjectAsync(MapEditorState state)
	{
		string model = PromptMapModel(state);
		if (model != null && !await BeginGhostPlacementAsync(state, model))
			await EditMapObjectsAsync(state, (session, editor) => session.Add(editor, model), "Objeto adicionado.");
	}

	private async Task ToggleMapPhysicsPreviewAsync(MapEditorState state)
	{
		bool started = await UseMapSessionAsync(state, (session, editor) =>
		{
			if (session is not IMapPhysicsPreviewSession { PhysicsPreviewAvailable: true } physicsPreview)
				throw new InvalidOperationException("A prévia de física dinâmica está indisponível.");
			if (physicsPreview.PhysicsPreviewStatus != null)
			{
				physicsPreview.StopPhysicsPreview();
				return false;
			}
			physicsPreview.StartPhysicsPreview(editor);
			return true;
		});
		UpdateStatus(started ? "Prévia de física em execução." : "Prévia de física encerrada.");
	}

	private async Task ToggleMapPropAnimationAsync(MapEditorState state)
	{
		string status = await UseMapSessionAsync(state, (session, editor) =>
			session is IMapPropAnimationSession props ? props.TogglePropAnimation(editor)
				: throw new InvalidOperationException("Este mapa não tem animações de objetos."));
		UpdateStatus(status);
	}

	private async Task StopMapPropAnimationsAsync(MapEditorState state)
	{
		await UseMapSessionAsync(state, (session, _) => { (session as IMapPropAnimationSession)?.StopPropAnimations(); return true; });
		UpdateStatus("Animações de objetos encerradas.");
	}

	private async Task EditMapObjectsAsync(MapEditorState state, Func<IMapEditSession, EditorScene, bool> action,
		string successText)
	{
		bool changed = await UseMapSessionAsync(state, action);
		UpdateStatus(changed ? successText : "Nenhum objeto editável foi alterado.");
	}

	private async Task ReplayMapEditAsync(MapEditorState state, bool redo)
	{
		await UseMapSessionAsync(state, (_, editor) =>
		{
			if (redo)
				editor.Redo();
			else
				editor.Undo();
			return true;
		});
	}

	private string PromptMapModel(MapEditorState state)
	{
		using var dialog = new Form
		{
			Text = "Adicionar objeto ao mapa",
			ClientSize = new Size(560, 365),
			AutoScaleMode = AutoScaleMode.Font,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			ShowIcon = false,
			ShowInTaskbar = false,
			MinimizeBox = false,
			MaximizeBox = false
		};
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 4, ColumnCount = 1 };
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.Controls.Add(new Label { Text = "Digite partes do nome, em qualquer ordem (ex.: prop bench)", AutoSize = true }, 0, 0);
		var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
		searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		var query = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Nome ou ID do modelo", MaxLength = 512 };
		var search = new Button { Text = "Buscar", AutoSize = true };
		searchRow.Controls.Add(query, 0, 0);
		searchRow.Controls.Add(search, 1, 0);
		body.Controls.Add(searchRow, 0, 1);
		var models = new ListBox { Dock = DockStyle.Fill, AccessibleName = "Modelos encontrados", DisplayMember = nameof(MapEditAsset.Name) };
		body.Controls.Add(models, 0, 2);
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
		var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
		var add = new Button { Text = "Adicionar", DialogResult = DialogResult.OK, AutoSize = true, Enabled = false };
		buttons.Controls.AddRange([cancel, add]);
		body.Controls.Add(buttons, 0, 3);
		dialog.Controls.Add(body);
		dialog.AcceptButton = add;
		dialog.CancelButton = cancel;
		dialog.ActiveControl = query;
		models.SelectedIndexChanged += (_, _) => add.Enabled = models.SelectedItem is MapEditAsset;
		models.DoubleClick += (_, _) => { if (add.Enabled) add.PerformClick(); };
		models.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Enter && add.Enabled)
			{
				e.SuppressKeyPress = true;
				add.PerformClick();
			}
		};
		async Task SearchAsync()
		{
			if (!search.Enabled)
				return;
			search.Enabled = false;
			models.Items.Clear();
			try
			{
				string text = query.Text;
				var result = await UseMapSessionAsync(state, (session, _) => session.FindAssets(text));
				if (dialog.IsDisposed)
					return;
				models.Items.AddRange(result.ToArray());
				if (models.Items.Count > 0)
					models.SelectedIndex = 0;
			}
			catch (Exception ex) { if (!dialog.IsDisposed) ShowMapProjectError(ex); }
			finally
			{
				if (!dialog.IsDisposed)
					search.Enabled = true;
			}
		}
		search.Click += async (_, _) => await SearchAsync();
		// Searches while typing, a moment after the last key.
		var typing = new System.Windows.Forms.Timer { Interval = 250 };
		dialog.Disposed += (_, _) => typing.Dispose();
		typing.Tick += async (_, _) =>
		{
			if (!search.Enabled)
				return;
			typing.Stop();
			await SearchAsync();
		};
		query.TextChanged += (_, _) => { add.Enabled = false; typing.Stop(); typing.Start(); };
		dialog.Shown += async (_, _) => await SearchAsync();
		Theme.Apply(dialog);
		return dialog.ShowDialog(this) == DialogResult.OK && models.SelectedItem is MapEditAsset model ? model.ModelId : null;
	}

	private void ShowMapProjectError(Exception ex)
	{
		if (!IsDisposed && !Disposing)
			MessageBox.Show(this, Lang.T(ex.Message), Lang.T(MapProjectTitle), MessageBoxButtons.OK, MessageBoxIcon.Error);
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if (!mapCloseApproved && mapProjectButton != null &&
			e.CloseReason != CloseReason.WindowsShutDown && Core?.SceneMan?.MainScene != null)
		{
			e.Cancel = true;
			base.OnFormClosing(e);
			if (!mapCommandRunning)
				BeginInvoke(async () => await ConfirmMapCloseAsync());
			else
				UpdateStatus("Aguarde a operação do projeto de mapa antes de fechar.");
			return;
		}

		base.OnFormClosing(e);
		if (e.Cancel)
			mapCloseApproved = false;
	}

	private async Task ConfirmMapCloseAsync()
	{
		if (mapCommandRunning || IsDisposed || Disposing)
			return;
		mapCommandRunning = true;
		UpdateMapMenu();
		try
		{
			// The renderer pauses the editor update loop while the window is minimized.
			if (WindowState == FormWindowState.Minimized)
				WindowState = FormWindowState.Normal;
			var state = await OnMapEditorThreadAsync(ReadMapEditorState);
			if (await ConfirmMapChangesAsync(state))
			{
				while (mapKeeping)
					await Task.Delay(50);
				RememberMapView(state);
				ForgetMapCopy();
				mapCloseApproved = true;
				Close();
			}
		}
		catch (Exception ex)
		{
			ShowMapProjectError(ex);
		}
		finally
		{
			mapCommandRunning = false;
			if (!IsDisposed && !Disposing)
				UpdateMapMenu();
		}
	}
}
