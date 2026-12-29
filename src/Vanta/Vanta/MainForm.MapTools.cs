using Vanta.Forms;
using Vanta.Forms.Themes;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;

namespace Vanta;

/// <summary>Map editor tools: snapping, "where" search, scene text on the clipboard and the Blender round-trip.</summary>
public partial class MainForm
{
	private static readonly Setting MapGridStepSetting = Settings.Register("Editor.MapGridStep", SettingType.Float, 1f);
	private static readonly Setting MapAngleStepSetting = Settings.Register("Editor.MapAngleStep", SettingType.Float, 15f);
	private static readonly float[] GridSteps = [0.1f, 0.25f, 0.5f, 1f, 2f, 5f, 10f];
	private static readonly float[] AngleSteps = [1f, 5f, 15f, 30f, 45f, 90f];
	private const string BlenderSceneFilter = "Cena Vanta para Blender (*.vanta-blender.json)|*.vanta-blender.json";

	private ToolStripMenuItem mapGridSnap;
	private ToolStripMenuItem mapAngleSnap;
	private ToolStripMenuItem mapCopyText;
	private ToolStripMenuItem mapFrame;
	private ToolStripMenuItem mapDrop;
	private readonly List<ToolStripMenuItem> mapGridStepItems = new();
	private readonly List<ToolStripMenuItem> mapAngleStepItems = new();

	private void InitializeMapToolsMenu()
	{
		if (mapProjectButton == null)
			return;
		var items = mapProjectButton.DropDownItems;
		items.Add(new ToolStripSeparator());
		mapCopyText = AddMapCommand("Copiar seleção como texto", CopyMapSceneTextAsync);
		AddMapCommand("Colar texto na frente da câmera", state => PasteMapSceneTextAsync(state, atCamera: true));
		AddMapCommand("Colar texto na posição original", state => PasteMapSceneTextAsync(state, atCamera: false));
		InitializeMapPlacesMenu();
		AddMapCommand("Onde está… (buscar placements)", FindMapPlacementsAsync);
		mapFrame = AddMapCommand("Enquadrar seleção", state => OnMapEditorThreadAsync(editor => editor.FrameSelection()));
		mapFrame.ShortcutKeyDisplayString = "Home";
		mapDrop = AddMapCommand("Encostar no chão", async state =>
		{
			int moved = await OnMapEditorThreadAsync(editor => editor.DropSelectionToGround());
			UpdateStatus(moved == 0 ? "Nada a mover: já está no chão ou não há nada embaixo." : $"{moved} objeto(s) encostados no chão.");
		});
		mapDrop.ShortcutKeyDisplayString = "End";

		var snapping = new ToolStripMenuItem("Snap");
		mapGridSnap = new ToolStripMenuItem("Snap à grade") { CheckOnClick = false };
		mapGridSnap.Click += async (_, _) => await ApplyMapSnappingAsync(toggleGrid: true, toggleAngle: false);
		snapping.DropDownItems.Add(mapGridSnap);
		foreach (float step in GridSteps)
		{
			var item = new ToolStripMenuItem(string.Create(CultureInfo.CurrentCulture, $"   Grade de {step:0.##} m")) { Tag = step };
			item.Click += async (_, _) =>
			{
				MapGridStepSetting.Set(step);
				await ApplyMapSnappingAsync(toggleGrid: false, toggleAngle: false, enableGrid: true);
			};
			mapGridStepItems.Add(item);
			snapping.DropDownItems.Add(item);
		}
		snapping.DropDownItems.Add(new ToolStripSeparator());
		mapAngleSnap = new ToolStripMenuItem("Snap de ângulo");
		mapAngleSnap.Click += async (_, _) => await ApplyMapSnappingAsync(toggleGrid: false, toggleAngle: true);
		snapping.DropDownItems.Add(mapAngleSnap);
		foreach (float step in AngleSteps)
		{
			var item = new ToolStripMenuItem(string.Create(CultureInfo.CurrentCulture, $"   Passo de {step:0.#}°")) { Tag = step };
			item.Click += async (_, _) =>
			{
				MapAngleStepSetting.Set(step);
				await ApplyMapSnappingAsync(toggleGrid: false, toggleAngle: false, enableAngle: true);
			};
			mapAngleStepItems.Add(item);
			snapping.DropDownItems.Add(item);
		}
		items.Add(snapping);

		var blender = new ToolStripMenuItem("Blender");
		AddMapSubCommand(blender, "Exportar edições do projeto para Blender…", state => ExportBlenderSceneAsync(state, area: false));
		AddMapSubCommand(blender, "Exportar área ao redor da câmera para Blender…", state => ExportBlenderSceneAsync(state, area: true));
		AddMapSubCommand(blender, "Importar alterações do Blender…", ImportBlenderSceneAsync);
		blender.DropDownItems.Add(new ToolStripSeparator());
		AddMapSubCommand(blender, "Salvar complemento do Blender…", SaveBlenderAddonAsync);
		items.Add(blender);

		var show = new ToolStripMenuItem("Mostrar no mapa");
		foreach (var (text, name) in new[] { ("Luzes do mapa", "GTA6Map.MapLights"), ("Grama", "GTA6Map.Grass"), ("Árvores distantes", "GTA6Map.VegetationImpostors") })
		{
			var item = new ToolStripMenuItem(text);
			item.Click += async (_, _) => await ToggleMapLayerAsync(name, !item.Checked);
			show.DropDownItems.Add(item);
			show.DropDownOpening += (_, _) => item.Checked = bool.TryParse(Setting.Get(name), out bool on) && on;
		}
		items.Add(show);

		var hour = new ToolStripMenuItem("Hora do dia");
		foreach (var (text, value) in new[] { ("Amanhecer (6h30)", 6.5f), ("Manhã (9h)", 9f), ("Meio-dia (12h)", 12f), ("Tarde (15h)", 15f), ("Pôr do sol (17h30)", 17.5f), ("Noite (22h)", 22f) })
			AddMapSubCommand(hour, text, _ => OnMapEditorThreadAsync(editor =>
			{
				if (editor.CurrentPlayer is not { } player)
					return false;
				player.SetTimeOfDay(value);
				return true;
			}));
		items.Add(hour);
		UpdateMapSnappingChecks();
	}

	/// <summary>Turns a layer of the map on or off and has the map stream again, so that it shows at once.</summary>
	private async Task ToggleMapLayerAsync(string setting, bool on)
	{
		Setting.Set(setting, on.ToString());
		try
		{
			await OnMapEditorThreadAsync(editor =>
			{
				if (editor.CurrentLevel is StreamingLevelBase level)
					level.StreamUpdateRequest = true;
				return true;
			});
		}
		catch (Exception ex) { ShowMapProjectError(ex); }
	}

	private void AddMapSubCommand(ToolStripMenuItem parent, string text, Func<MapEditorState, Task> action)
	{
		var item = new ToolStripMenuItem(text);
		item.Click += async (_, _) => await RunMapCommandAsync(action);
		parent.DropDownItems.Add(item);
	}

	private void UpdateMapToolsMenu(bool ready)
	{
		if (mapCopyText != null)
			mapCopyText.Enabled = ready && mapEditorState?.CanEditSelection == true;
		if (mapFrame != null)
			mapFrame.Enabled = ready && mapEditorState?.HasSelection == true;
		if (mapDrop != null)
			mapDrop.Enabled = ready && mapEditorState?.CanEditSelection == true;
	}

	private static IMapEditorToolsSession MapTools(MapEditorState state) =>
		state.Session as IMapEditorToolsSession
		?? throw new InvalidOperationException("O mapa ativo não oferece estas ferramentas de edição.");

	// ------------------------------------------------------------------ snapping

	private void UpdateMapSnappingChecks()
	{
		float grid = EditorScene.MoveSnappingSetting.GetFloat();
		float angle = EditorScene.RotationSnappingSetting.GetFloat();
		mapGridSnap.Checked = grid > 0f;
		mapAngleSnap.Checked = angle > 0f;
		float gridStep = grid > 0f ? grid : MapGridStepSetting.GetFloat();
		float angleStep = angle > 0f ? angle : MapAngleStepSetting.GetFloat();
		foreach (var item in mapGridStepItems)
			item.Checked = Math.Abs((float)item.Tag - gridStep) < 1e-4f;
		foreach (var item in mapAngleStepItems)
			item.Checked = Math.Abs((float)item.Tag - angleStep) < 1e-4f;
	}

	private async Task ApplyMapSnappingAsync(bool toggleGrid, bool toggleAngle, bool enableGrid = false, bool enableAngle = false)
	{
		bool grid = (EditorScene.MoveSnappingSetting.GetFloat() > 0f) ^ toggleGrid || enableGrid;
		bool angle = (EditorScene.RotationSnappingSetting.GetFloat() > 0f) ^ toggleAngle || enableAngle;
		float gridStep = MapGridStepSetting.GetFloat() > 0f ? MapGridStepSetting.GetFloat() : 1f;
		float angleStep = MapAngleStepSetting.GetFloat() > 0f ? MapAngleStepSetting.GetFloat() : 15f;
		try
		{
			await OnMapEditorThreadAsync(editor =>
			{
				editor.SetMoveSnapping(grid ? gridStep : 0f);
				editor.SetRotationSnappingDeg(angle ? angleStep : 0f);
				return true;
			});
			UpdateStatus(string.Create(CultureInfo.CurrentCulture,
				$"Snap à grade {(grid ? $"{gridStep:0.##} m" : "desligado")}; snap de ângulo {(angle ? $"{angleStep:0.#}°" : "desligado")}."));
		}
		catch (Exception ex) { ShowMapProjectError(ex); }
		finally { UpdateMapSnappingChecks(); }
	}

	// ------------------------------------------------------------------ ghost placement

	/// <summary>Returns false when the map has no ghost placement; the caller then adds in front of the camera.</summary>
	private async Task<bool> BeginGhostPlacementAsync(MapEditorState state, string model)
	{
		if (state.Session is not IMapEditorToolsSession)
			return false;
		await UseMapSessionAsync(state, (session, editor) => ((IMapEditorToolsSession)session).BeginGhostPlacement(editor, model));
		UpdateStatus("Clique esquerdo posiciona (repete), Q/E giram, Shift ignora o snap, clique direito encerra.");
		return true;
	}

	// ------------------------------------------------------------------ scene text

	private async Task CopyMapSceneTextAsync(MapEditorState state)
	{
		MapTools(state);
		string text = await UseMapSessionAsync(state, (session, editor) => ((IMapEditorToolsSession)session).CopySelectionAsText(editor));
		if (text == null)
		{
			UpdateStatus("Selecione objetos editáveis para copiar como texto.");
			return;
		}
		Clipboard.SetText(text);
		int count = text.Split('\n').Count(line => line.StartsWith("o ", StringComparison.Ordinal));
		UpdateStatus($"{count} objeto(s) copiados como texto. Cole em outro Vanta ou compartilhe.");
	}

	private async Task PasteMapSceneTextAsync(MapEditorState state, bool atCamera)
	{
		MapTools(state);
		string text = Clipboard.ContainsText() ? Clipboard.GetText() : null;
		if (string.IsNullOrWhiteSpace(text))
		{
			UpdateStatus("A área de transferência não tem texto.");
			return;
		}
		var result = await UseMapSessionAsync(state, (session, editor) =>
			((IMapEditorToolsSession)session).PasteSceneText(editor, text, atCamera));
		UpdateStatus(result.SkippedLines == 0
			? $"{result.Created} objeto(s) colados."
			: $"{result.Created} objeto(s) colados; {result.SkippedLines} linha(s) ignoradas.");
	}

	// ------------------------------------------------------------------ where <model>

	private async Task FindMapPlacementsAsync(MapEditorState state)
	{
		var tools = MapTools(state);
		using var dialog = new Form
		{
			Text = "Onde está…",
			ClientSize = new Size(760, 440),
			AutoScaleMode = AutoScaleMode.Font,
			StartPosition = FormStartPosition.CenterParent,
			ShowIcon = false,
			ShowInTaskbar = false,
			MinimizeBox = false,
		};
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 4, ColumnCount = 1 };
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.Controls.Add(new Label { Text = "Nome do arquétipo, ID do modelo ou hash (0x…)", AutoSize = true }, 0, 0);
		var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
		row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		var query = new TextBox { Dock = DockStyle.Fill, MaxLength = 256, AccessibleName = "Modelo a buscar" };
		var wholeMap = new CheckBox { Text = "Mapa inteiro (lento)", AutoSize = true, Anchor = AnchorStyles.Left };
		var search = new Button { Text = "Buscar", AutoSize = true };
		row.Controls.Add(query, 0, 0);
		row.Controls.Add(wholeMap, 1, 0);
		row.Controls.Add(search, 2, 0);
		body.Controls.Add(row, 0, 1);
		var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
		list.Columns.Add("Nome", 220);
		list.Columns.Add("Distância", 80, HorizontalAlignment.Right);
		list.Columns.Add("Modelo", 170);
		list.Columns.Add("Chave", 220);
		body.Controls.Add(list, 0, 2);
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
		var close = new Button { Text = "Fechar", DialogResult = DialogResult.Cancel, AutoSize = true };
		var go = new Button { Text = "Ir até", AutoSize = true, Enabled = false };
		var status = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 12, 0) };
		buttons.Controls.AddRange([close, go, status]);
		body.Controls.Add(buttons, 0, 3);
		dialog.Controls.Add(body);
		dialog.AcceptButton = search;
		dialog.CancelButton = close;
		dialog.ActiveControl = query;

		CancellationTokenSource running = null;
		dialog.FormClosed += (_, _) => running?.Cancel();
		list.SelectedIndexChanged += (_, _) => go.Enabled = list.SelectedItems.Count == 1;
		async Task FlyAsync()
		{
			if (list.SelectedItems.Count != 1 || list.SelectedItems[0].Tag is not MapPlacementMatch match)
				return;
			try
			{
				await OnMapEditorThreadAsync(editor =>
				{
					if (!tools.FocusPlacement(editor, match))
						throw new InvalidOperationException("A câmera do mapa não está disponível.");
					return true;
				});
				UpdateStatus($"Câmera em {match.Name} ({match.Key}).");
			}
			catch (Exception ex) { ShowMapProjectError(ex); }
		}
		go.Click += async (_, _) => await FlyAsync();
		list.DoubleClick += async (_, _) => await FlyAsync();
		search.Click += async (_, _) =>
		{
			if (running != null)
			{
				running.Cancel();
				return;
			}
			string text = query.Text.Trim();
			if (text.Length == 0)
				return;
			bool all = wholeMap.Checked;
			running = new CancellationTokenSource();
			var token = running.Token;
			search.Text = "Cancelar";
			status.Text = all ? "Lendo todos os arquivos de mapa…" : "Buscando…";
			list.Items.Clear();
			try
			{
				var camera = await OnMapEditorThreadAsync(editor => editor.CurrentPlayer?.Camera?.Position ?? Vector3.Zero);
				// The whole-map scan reads files on a worker; the loaded-area scan reads the streamer on the editor thread.
				var matches = all
					? await Task.Run(() => tools.FindPlacements(text, true, 1000, token), token)
					: await OnMapEditorThreadAsync(_ => tools.FindPlacements(text, false, 1000, token));
				if (dialog.IsDisposed)
					return;
				list.BeginUpdate();
				foreach (var match in matches.OrderBy(m => Vector3.Distance(m.Position, camera)))
				{
					list.Items.Add(new ListViewItem([
						match.Edited ? match.Name + " *" : match.Name,
						Vector3.Distance(match.Position, camera).ToString("0", CultureInfo.CurrentCulture) + " m",
						match.ModelId ?? "",
						match.Key,
					]) { Tag = match });
				}
				list.EndUpdate();
				status.Text = matches.Count == 0
					? (all ? "Nada encontrado." : "Nada na área carregada. Marque \"Mapa inteiro\".")
					: $"{matches.Count} placement(s){(matches.Count >= 1000 ? " (limite)" : "")}. * = editado no projeto.";
				if (list.Items.Count > 0)
					list.Items[0].Selected = true;
			}
			catch (OperationCanceledException) { if (!dialog.IsDisposed) status.Text = "Busca cancelada."; }
			catch (Exception ex) { if (!dialog.IsDisposed) { status.Text = ""; ShowMapProjectError(ex); } }
			finally
			{
				running.Dispose();
				running = null;
				if (!dialog.IsDisposed)
					search.Text = "Buscar";
			}
		};
		Theme.Apply(dialog);
		dialog.ShowDialog(this);
		await Task.CompletedTask;
	}

	// ------------------------------------------------------------------ Blender round-trip

	private async Task ExportBlenderSceneAsync(MapEditorState state, bool area)
	{
		var tools = MapTools(state);
		if (PromptBlenderExport(area) is not { } options)
			return;
		float radius = options.Radius;
		using var dialog = new SaveFileDialog
		{
			Title = Lang.T("Exportar cena para Blender"),
			Filter = Lang.T(BlenderSceneFilter),
			DefaultExt = "vanta-blender.json",
			AddExtension = true,
			SupportMultiDottedExtensions = true,
			OverwritePrompt = true,
			RestoreDirectory = true,
			FileName = (string.IsNullOrWhiteSpace(state.ProjectPath)
				? "mapa" : Path.GetFileName(state.ProjectPath).Replace(".vanta-map.json", "", StringComparison.OrdinalIgnoreCase))
				+ (area ? "-area" : "") + ".vanta-blender.json",
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
			return;
		string path = dialog.FileName;
		int count = await UseMapSessionAsync(state, (_, editor) =>
		{
			var center = editor.CurrentPlayer?.Camera?.Position ?? Vector3.Zero;
			return tools.ExportBlenderScene(path, center, radius);
		});
		if (!options.Models)
		{
			UpdateStatus($"{count} objeto(s) exportados para o Blender. {Path.GetFileName(path)}");
			return;
		}
		var models = await ExportBlenderModelsAsync(tools, path, options.TextureSize);
		if (models.Skipped > 0)
			UpdateStatus($"{count} objeto(s) e {models.Written} modelo(s) exportados para o Blender; {models.Skipped} modelo(s) ficaram de fora. {Path.GetFileName(path)}");
		else
			UpdateStatus($"{count} objeto(s) e {models.Written} modelo(s) exportados para o Blender. {Path.GetFileName(path)}");
	}

	/// <summary>Writes the models behind a progress window. Stopping it keeps the models already written.</summary>
	private async Task<MapSceneModelsResult> ExportBlenderModelsAsync(IMapEditorToolsSession tools, string path, int textureSize)
	{
		using var dialog = new Form
		{
			Text = "Exportando modelos",
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			ClientSize = new Size(380, 110),
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false,
			AutoScaleMode = AutoScaleMode.Font,
		};
		var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
		var text = new Label { Text = "Lendo os modelos do jogo…", AutoSize = true };
		var bar = new ProgressBar { Dock = DockStyle.Fill, Height = 18 };
		var cancel = new Button { Text = "Parar aqui", AutoSize = true, Anchor = AnchorStyles.Right };
		layout.Controls.Add(text, 0, 0);
		layout.Controls.Add(bar, 0, 1);
		layout.Controls.Add(cancel, 0, 2);
		dialog.Controls.Add(layout);
		dialog.CancelButton = cancel;
		Theme.Apply(dialog);
		using var stop = new CancellationTokenSource();
		bool finished = false;
		var progress = new Progress<(int Done, int Total, long Bytes)>(p =>
		{
			if (finished || dialog.IsDisposed)
				return;
			bar.Maximum = Math.Max(1, p.Total);
			bar.Value = Math.Clamp(Math.Max(bar.Value, p.Done), 0, bar.Maximum);
			text.Text = Lang.T($"Modelo {bar.Value} de {p.Total}, {p.Bytes / 1048576} MB");
		});
		void Stop() { cancel.Enabled = false; stop.Cancel(); }
		cancel.Click += (_, _) => Stop();
		// Closing asks the export to stop; the window goes away when it has.
		dialog.FormClosing += (_, e) => { if (!finished) { e.Cancel = true; Stop(); } };
		var work = Task.Run(() => tools.ExportBlenderModels(path, textureSize, progress, stop.Token));
		dialog.Shown += async (_, _) =>
		{
			try { await work; } catch { }
			finished = true;
			dialog.Close();
		};
		dialog.ShowDialog(this);
		return await work;
	}

	/// <summary>Saves the Blender add-on that opens these scenes, ready for Blender's "Install from Disk".</summary>
	private async Task SaveBlenderAddonAsync(MapEditorState state)
	{
		using var dialog = new SaveFileDialog
		{
			Title = Lang.T("Salvar complemento do Blender"),
			Filter = "Zip (*.zip)|*.zip",
			DefaultExt = "zip",
			RestoreDirectory = true,
			FileName = "vanta_gta6_blender.zip",
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
			return;
		await using (var file = File.Create(dialog.FileName))
			BlenderAddon.WriteZip(file);
		MessageBox.Show(this, Lang.T("Complemento salvo. No Blender: Edit > Preferences > Add-ons > Install from Disk, escolha o .zip e ative \"Importar GTA6 do Vanta\". Depois use File > Import > Cena do Vanta."),
			Lang.T("Salvar complemento do Blender"), MessageBoxButtons.OK, MessageBoxIcon.Information);
	}

	/// <summary>What to export; null when cancelled. Radius 0 = the edits of the project.</summary>
	private (float Radius, bool Models, int TextureSize)? PromptBlenderExport(bool area)
	{
		using var dialog = new Form
		{
			Text = area ? "Área para o Blender" : "Edições para o Blender",
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			ClientSize = new Size(380, area ? 170 : 140),
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false,
			AutoScaleMode = AutoScaleMode.Font,
		};
		var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 4 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		var radius = new NumericUpDown { Minimum = 5, Maximum = 500, Value = 50, Increment = 10, Dock = DockStyle.Fill };
		if (area)
		{
			layout.Controls.Add(new Label { Text = "Raio ao redor da câmera (m)", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
			layout.Controls.Add(radius, 1, 0);
		}
		var models = new CheckBox { Text = "Levar os modelos do jogo (ocupa mais espaço)", AutoSize = true, Checked = true };
		layout.Controls.Add(models, 0, 1);
		layout.SetColumnSpan(models, 2);
		int[] sizes = [512, 1024, int.MaxValue];
		var textures = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
		textures.Items.AddRange(["Até 512 px (leve)", "Até 1024 px", "Tamanho original"]);
		textures.SelectedIndex = 0;
		models.CheckedChanged += (_, _) => textures.Enabled = models.Checked;
		layout.Controls.Add(new Label { Text = "Texturas", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
		layout.Controls.Add(textures, 1, 2);
		var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
		var ok = new Button { Text = "Continuar…", DialogResult = DialogResult.OK, AutoSize = true };
		var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
		actions.Controls.AddRange([ok, cancel]);
		layout.Controls.Add(actions, 0, 3);
		layout.SetColumnSpan(actions, 2);
		dialog.Controls.Add(layout);
		dialog.AcceptButton = ok;
		dialog.CancelButton = cancel;
		Theme.Apply(dialog);
		return dialog.ShowDialog(this) == DialogResult.OK
			? (area ? (float)radius.Value : 0f, models.Checked, sizes[Math.Max(0, textures.SelectedIndex)]) : null;
	}

	private async Task ImportBlenderSceneAsync(MapEditorState state)
	{
		var tools = MapTools(state);
		using var open = new OpenFileDialog
		{
			Title = Lang.T("Importar alterações do Blender"),
			Filter = Lang.T(BlenderSceneFilter),
			RestoreDirectory = true,
		};
		if (open.ShowDialog(this) != DialogResult.OK)
			return;
		string path = open.FileName;
		// Reading base map files can take a moment; the preview does not touch the project.
		var preview = await Task.Run(() => tools.PreviewBlenderImport(path));
		if (!ShowBlenderImportPreview(preview))
			return;
		int applied = await UseMapSessionAsync(state, (_, editor) => tools.ApplyBlenderImport(editor, preview));
		UpdateStatus($"{applied} alteração(ões) do Blender aplicadas ao projeto. Salve para gravar (o anterior vira .bak).");
	}

	private bool ShowBlenderImportPreview(MapSceneImportPreview preview)
	{
		using var dialog = new Form
		{
			Text = "Alterações vindas do Blender",
			ClientSize = new Size(720, 460),
			AutoScaleMode = AutoScaleMode.Font,
			StartPosition = FormStartPosition.CenterParent,
			ShowIcon = false,
			ShowInTaskbar = false,
			MinimizeBox = false,
		};
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 5, ColumnCount = 1 };
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.Controls.Add(new Label
		{
			AutoSize = true,
			Text = $"{Path.GetFileName(preview.Path)}\r\nMovidos: {preview.Moved}   Adicionados: {preview.Added}   " +
				$"Excluídos: {preview.Deleted}   Sem mudança: {preview.Unchanged}",
		}, 0, 0);
		var changes = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, IntegralHeight = false };
		changes.Items.AddRange(preview.Lines.Cast<object>().ToArray());
		body.Controls.Add(changes, 0, 1);
		body.Controls.Add(new Label { AutoSize = true, Text = preview.Warnings.Count == 0 ? "Sem avisos." : $"Avisos ({preview.Warnings.Count}):" }, 0, 2);
		var warnings = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, IntegralHeight = false };
		warnings.Items.AddRange(preview.Warnings.Take(500).Cast<object>().ToArray());
		body.Controls.Add(warnings, 0, 3);
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
		var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
		var apply = new Button { Text = "Aplicar ao projeto", DialogResult = DialogResult.OK, AutoSize = true, Enabled = preview.HasChanges };
		buttons.Controls.AddRange([cancel, apply]);
		body.Controls.Add(buttons, 0, 4);
		dialog.Controls.Add(body);
		dialog.CancelButton = cancel;
		Theme.Apply(dialog);
		return dialog.ShowDialog(this) == DialogResult.OK && preview.HasChanges;
	}
}
