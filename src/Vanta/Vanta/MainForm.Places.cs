using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta;

/// <summary>"Ir para…" (interiors, scenes, coordinates and the user's own places) and "Alterações do projeto…".</summary>
public partial class MainForm
{
	private static readonly Setting MapSavedPlacesSetting = Settings.Register("Editor.MapPlaces", SettingType.String, "");

	private Form mapPlacesForm, mapChangesForm;

	private void InitializeMapPlacesMenu()
	{
		AddMapCommand("Ir para… (lugares e coordenadas)", state => { ShowMapPlaces(state); return Task.CompletedTask; }).ShortcutKeyDisplayString = "Ctrl+G";
		AddMapCommand("Alterações do projeto…", state => { ShowMapChanges(state); return Task.CompletedTask; });
		var editor = Editor;
		void Asked()
		{
			if (!IsDisposed && !Disposing && IsHandleCreated)
				BeginInvoke(() => _ = RunMapCommandAsync(state => { ShowMapPlaces(state); return Task.CompletedTask; }));
		}
		editor.MapPlacesRequested += Asked;
		Disposed += (_, _) => editor.MapPlacesRequested -= Asked;
	}

	private static IMapPlacesSession MapPlacesOf(MapEditorState state) =>
		state.Session as IMapPlacesSession ?? throw new InvalidOperationException("O mapa ativo não oferece estas ferramentas de edição.");

	/// <summary>A tool window that stays open beside the map: a list, a row of buttons and a line of status.</summary>
	private Form MapListWindow(string title, Control top, ListView list, Label status, params Button[] buttons)
	{
		var form = new Form
		{
			Text = title, ClientSize = new Size(760, 460), MinimumSize = new Size(560, 300), AutoScaleMode = AutoScaleMode.Font,
			StartPosition = FormStartPosition.CenterParent, ShowIcon = false, ShowInTaskbar = false, MinimizeBox = false, KeyPreview = true,
		};
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 4, ColumnCount = 1 };
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
		row.Controls.AddRange(buttons);
		body.Controls.Add(top, 0, 0);
		body.Controls.Add(list, 0, 1);
		body.Controls.Add(status, 0, 2);
		body.Controls.Add(row, 0, 3);
		form.Controls.Add(body);
		form.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) form.Close(); };
		return form;
	}

	private static string DistanceText(float metres) => metres < 1000f
		? metres.ToString("0", CultureInfo.CurrentCulture) + " m" : (metres / 1000f).ToString("0.0", CultureInfo.CurrentCulture) + " km";

	// ------------------------------------------------------------------ places

	private void ShowMapPlaces(MapEditorState state)
	{
		if (mapPlacesForm is { IsDisposed: false })
		{
			mapPlacesForm.Activate();
			return;
		}
		var session = MapPlacesOf(state);
		string[] kinds = ["Tudo", "Salvos", "Interiores", "Cenas"];
		var search = new TextBox { Dock = DockStyle.Fill, MaxLength = 256, PlaceholderText = "Nome, sala ou coordenadas (x, y, z)", AccessibleName = "Lugar a buscar" };
		var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130, AccessibleName = "Tipo de lugar" };
		kind.Items.AddRange(kinds);
		kind.SelectedIndex = 0;
		var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
		top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.Controls.Add(search, 0, 0);
		top.Controls.Add(kind, 1, 0);
		var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, VirtualMode = true };
		list.Columns.Add("Nome", 250);
		list.Columns.Add("Tipo", 90);
		list.Columns.Add("Distância", 80, HorizontalAlignment.Right);
		list.Columns.Add("Salas", 280);
		var go = new Button { Text = "Ir até", AutoSize = true, Enabled = false };
		var keep = new Button { Text = "Salvar lugar atual…", AutoSize = true };
		var remove = new Button { Text = "Remover", AutoSize = true, Enabled = false };
		var copy = new Button { Text = "Copiar minha posição", AutoSize = true };
		var status = new Label { AutoSize = true, Text = "Lendo os interiores do mapa…", Margin = new Padding(3, 6, 3, 3) };
		var form = mapPlacesForm = MapListWindow("Ir para…", top, list, status, go, keep, remove, copy);

		IReadOnlyList<MapPlace> known = Array.Empty<MapPlace>();
		var shown = new List<MapPlace>();
		var camera = Vector3.Zero;
		bool reading = true;
		MapPlace Selected() => list.SelectedIndices.Count == 1 && list.SelectedIndices[0] < shown.Count ? shown[list.SelectedIndices[0]] : null;
		string KindText(MapPlaceKind k) => Lang.T(k switch { MapPlaceKind.Saved => "Salvo", MapPlaceKind.Point => "Coordenada", MapPlaceKind.Interior => "Interior", _ => "Cena" });
		list.RetrieveVirtualItem += (_, e) =>
		{
			var p = shown[e.ItemIndex];
			e.Item = new ListViewItem([p.Name, KindText(p.Kind), DistanceText(Vector3.Distance(p.Position, camera)), p.Details]);
		};

		void Fill()
		{
			var words = search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			bool Has(MapPlace p) => words.All(w => p.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || p.Details.Contains(w, StringComparison.OrdinalIgnoreCase));
			var saved = MapPlaces.ReadSaved(MapSavedPlacesSetting.GetString()).Select(s => new MapPlace(s.Name, MapPlaceKind.Saved, "", s.View.Position, s.View));
			var next = new List<MapPlace>();
			if (MapPlaces.TryParsePoint(search.Text, out var point))
				next.Add(new MapPlace(MapPlaces.PointText(point), MapPlaceKind.Point, "", point));
			else
			{
				if (kind.SelectedIndex is 0 or 1)
					next.AddRange(saved.Where(Has));
				next.AddRange(known.Where(p => kind.SelectedIndex switch { 0 => true, 2 => p.Kind == MapPlaceKind.Interior, 3 => p.Kind == MapPlaceKind.Scene, _ => false } && Has(p))
					.OrderBy(p => Vector3.DistanceSquared(p.Position, camera)));
			}
			list.SelectedIndices.Clear();
			list.VirtualListSize = 0;
			shown = next;
			list.VirtualListSize = shown.Count;
			if (shown.Count > 0)
				list.SelectedIndices.Add(0);
			list.Invalidate();
			if (!reading)
				status.Text = shown.Count == 0 ? "Nada encontrado." : $"{shown.Count} lugar(es), do mais perto ao mais longe.";
			Buttons();
		}
		void Buttons()
		{
			go.Enabled = Selected() != null;
			remove.Enabled = Selected()?.Kind == MapPlaceKind.Saved;
		}
		async Task GoAsync()
		{
			if (Selected() is not { } place)
				return;
			try
			{
				var words = search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				var inside = await Task.Run(() => session.ViewInside(place, words));
				await OnMapEditorThreadAsync(editor =>
				{
					bool went = place.Handle is CameraView view ? editor.SetView(view)
						: place.Kind == MapPlaceKind.Point ? editor.GetView() is { } now && editor.SetView(now with { Position = place.Position })
						: inside is { } spot ? editor.SetView(spot.Position, spot.Direction) : editor.FrameView(place.Position, 3f) != null;
					if (!went)
						throw new InvalidOperationException("A câmera do mapa não está disponível.");
					return true;
				});
				UpdateStatus($"Câmera em {place.Name}.");
			}
			catch (Exception ex) { ShowMapProjectError(ex); }
		}
		async Task<CameraView?> ViewAsync()
		{
			try { return await OnMapEditorThreadAsync(editor => editor.GetView()); }
			catch (Exception ex) { ShowMapProjectError(ex); return null; }
		}
		search.TextChanged += (_, _) => Fill();
		kind.SelectedIndexChanged += (_, _) => Fill();
		list.SelectedIndexChanged += (_, _) => Buttons();
		list.DoubleClick += async (_, _) => await GoAsync();
		go.Click += async (_, _) => await GoAsync();
		form.AcceptButton = go;
		keep.Click += async (_, _) =>
		{
			if (await ViewAsync() is not { } view || form.IsDisposed)
				return;
			var saved = MapPlaces.ReadSaved(MapSavedPlacesSetting.GetString());
			if (AskPlaceName(form, Lang.T("Lugar") + " " + (saved.Count + 1)) is not { } name)
				return;
			saved.RemoveAll(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
			saved.Add((name, view));
			MapSavedPlacesSetting.Set(MapPlaces.WriteSaved(saved));
			Settings.Save();
			camera = view.Position;
			search.Text = "";
			Fill();
			status.Text = "Lugar salvo.";
		};
		remove.Click += (_, _) =>
		{
			if (Selected() is not { Kind: MapPlaceKind.Saved } place)
				return;
			MapSavedPlacesSetting.Set(MapPlaces.WriteSaved(MapPlaces.ReadSaved(MapSavedPlacesSetting.GetString()).Where(s => s.Name != place.Name)));
			Settings.Save();
			Fill();
		};
		copy.Click += async (_, _) =>
		{
			if (await ViewAsync() is not { } view)
				return;
			Clipboard.SetText(MapPlaces.PointText(view.Position));
			status.Text = $"Copiado: {MapPlaces.PointText(view.Position)}";
		};
		var cancel = new CancellationTokenSource();
		form.FormClosed += (_, _) => cancel.Cancel();
		form.Shown += async (_, _) =>
		{
			search.Focus();
			camera = (await ViewAsync())?.Position ?? camera;
			Fill();
			try { known = await Task.Run(() => session.ListPlaces(cancel.Token)); }
			catch (OperationCanceledException) { return; }
			catch (Exception ex) { ShowMapProjectError(ex); }
			if (form.IsDisposed)
				return;
			reading = false;
			Fill();
		};
		// distances follow the camera when one comes back to the window
		form.Activated += async (_, _) =>
		{
			if (reading || await ViewAsync() is not { } view || form.IsDisposed || Vector3.Distance(view.Position, camera) < 20f)
				return;
			camera = view.Position;
			Fill();
		};
		Theme.Apply(form);
		form.Show(this);
	}

	private static string AskPlaceName(Form owner, string suggestion)
	{
		using var dialog = new Form
		{
			Text = "Salvar lugar", ClientSize = new Size(360, 100), AutoScaleMode = AutoScaleMode.Font, FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent, ShowIcon = false, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
		};
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1 };
		var name = new TextBox { Text = suggestion, Dock = DockStyle.Top, MaxLength = 80, AccessibleName = "Nome" };
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
		var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
		var ok = new Button { Text = "Salvar", DialogResult = DialogResult.OK, AutoSize = true };
		buttons.Controls.AddRange([cancel, ok]);
		body.Controls.Add(name);
		body.Controls.Add(buttons);
		dialog.Controls.Add(body);
		dialog.AcceptButton = ok;
		dialog.CancelButton = cancel;
		name.TextChanged += (_, _) => ok.Enabled = name.Text.Trim().Length > 0;
		Theme.Apply(dialog);
		return dialog.ShowDialog(owner) == DialogResult.OK && name.Text.Trim() is { Length: > 0 } chosen ? chosen : null;
	}

	// ------------------------------------------------------------------ changes

	private void ShowMapChanges(MapEditorState state)
	{
		if (mapChangesForm is { IsDisposed: false })
		{
			mapChangesForm.Activate();
			return;
		}
		var session = MapPlacesOf(state);
		var tools = MapTools(state);
		var search = new TextBox { Dock = DockStyle.Fill, MaxLength = 256, PlaceholderText = "Buscar nas alterações", AccessibleName = "Buscar nas alterações" };
		var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, VirtualMode = true };
		list.Columns.Add("Nome", 260);
		list.Columns.Add("Alteração", 250);
		list.Columns.Add("Distância", 80, HorizontalAlignment.Right);
		list.Columns.Add("Modelo", 130);
		var go = new Button { Text = "Ir até", AutoSize = true, Enabled = false };
		var revert = new Button { Text = "Desfazer estas alterações", AutoSize = true, Enabled = false };
		var status = new Label { AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
		var form = mapChangesForm = MapListWindow("Alterações do projeto", search, list, status, go, revert);

		IReadOnlyList<MapChange> all = Array.Empty<MapChange>();
		var shown = new List<MapChange>();
		var camera = Vector3.Zero;
		string What(MapChange c) => c.Kind switch
		{
			MapChangeKind.Added => Lang.T("Adicionado"),
			MapChangeKind.Deleted => Lang.T("Excluído"),
			_ => string.Join(", ", new[]
			{
				c.Moved > 0.0005f ? Lang.T("movido") + " " + c.Moved.ToString("0.##", CultureInfo.CurrentCulture) + " m" : null,
				c.Turned ? Lang.T("girado") : null, c.Scaled ? Lang.T("escala") : null,
			}.Where(t => t != null)) is { Length: > 0 } t ? t : Lang.T("alterado"),
		};
		list.RetrieveVirtualItem += (_, e) =>
		{
			var c = shown[e.ItemIndex];
			e.Item = new ListViewItem([c.Name, What(c), DistanceText(Vector3.Distance(c.Position, camera)), c.ModelId ?? ""]);
		};
		List<MapChange> Selected() => list.SelectedIndices.Cast<int>().Where(i => i < shown.Count).Select(i => shown[i]).ToList();
		void Buttons()
		{
			int count = list.SelectedIndices.Count;
			go.Enabled = count == 1;
			revert.Enabled = count > 0;
		}
		void Fill()
		{
			var kept = Selected().Select(c => c.Key).ToHashSet();
			var words = search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			list.SelectedIndices.Clear();
			list.VirtualListSize = 0;
			shown = all.Where(c => words.All(w => c.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || c.ModelId?.Contains(w, StringComparison.OrdinalIgnoreCase) == true)).ToList();
			list.VirtualListSize = shown.Count;
			for (int i = 0; i < shown.Count; i++)
				if (kept.Contains(shown[i].Key))
					list.SelectedIndices.Add(i);
			list.Invalidate();
			status.Text = all.Count == 0 ? "O projeto não tem alterações." : $"{all.Count} objeto(s) alterados no projeto.";
			Buttons();
		}
		bool asking = false;
		async Task RefreshAsync()
		{
			if (asking || form.IsDisposed)
				return;
			asking = true;
			try
			{
				var (changes, at) = await OnMapEditorThreadAsync(editor => (session.ListChanges(), editor.GetView()?.Position ?? camera));
				if (form.IsDisposed || changes.SequenceEqual(all) && Vector3.Distance(at, camera) < 20f && status.Text.Length > 0)
					return;
				(all, camera) = (changes, at);
				Fill();
			}
			catch (TimeoutException) { }
			catch (Exception ex) { ShowMapProjectError(ex); }
			finally { asking = false; }
		}
		async Task GoAsync()
		{
			if (Selected() is not [var change])
				return;
			try
			{
				await OnMapEditorThreadAsync(editor => change.Kind == MapChangeKind.Deleted ? editor.FrameView(change.Position, 3f) != null
					: tools.FocusPlacement(editor, new MapPlacementMatch(change.Key, change.Name, change.ModelId, change.Position, true)));
				UpdateStatus($"Câmera em {change.Name}.");
			}
			catch (Exception ex) { ShowMapProjectError(ex); }
		}
		search.TextChanged += (_, _) => Fill();
		list.SelectedIndexChanged += (_, _) => Buttons();
		list.VirtualItemsSelectionRangeChanged += (_, _) => Buttons();
		list.DoubleClick += async (_, _) => await GoAsync();
		go.Click += async (_, _) => await GoAsync();
		form.AcceptButton = go;
		revert.Click += async (_, _) =>
		{
			var keys = Selected().Select(c => c.Key).ToList();
			try
			{
				int count = await OnMapEditorThreadAsync(editor => session.RevertChanges(editor, keys));
				UpdateStatus($"{count} objeto(s) voltaram ao mapa original. Ctrl+Z traz as alterações de volta.");
			}
			catch (Exception ex) { ShowMapProjectError(ex); }
			await RefreshAsync();
		};
		// what is done on the map shows in the open list
		var timer = new System.Windows.Forms.Timer { Interval = 700 };
		timer.Tick += async (_, _) => await RefreshAsync();
		form.FormClosed += (_, _) => timer.Dispose();
		form.Shown += async (_, _) => { await RefreshAsync(); if (!form.IsDisposed) timer.Start(); };
		Theme.Apply(form);
		form.Show(this);
	}
}
