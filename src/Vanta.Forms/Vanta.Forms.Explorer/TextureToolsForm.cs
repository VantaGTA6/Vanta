using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Texture tools. "Dictionaries": browse every texture archive (or the textures a model uses), search all archives by
/// name or hash, view any mip, slice and channel, and export a selection or a whole dictionary to PNG and/or DDS.
/// "GLB textures": open an exported .glb, see its images and the materials using them, replace one with a PNG/DDS/JPEG,
/// optionally embed every image, and save a new .glb. Nothing is written back to the game archives.
/// </summary>
public sealed class TextureToolsForm : Form
{
	readonly ITextureLibrary _lib;
	IReadOnlyList<TextureSourceItem> _sources = Array.Empty<TextureSourceItem>();
	IReadOnlyList<TextureListItem> _items = Array.Empty<TextureListItem>();
	Texture _tex;
	TextureListItem _texItem;
	int _texSlice;
	bool _busy, _filling;
	CancellationTokenSource _cancel;
	GlbImages _glb;

	readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
	readonly ComboBox _source = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
	readonly TextBox _search = new() { Width = 220, PlaceholderText = "Search every archive: name or hash" };
	readonly Button _searchBtn = new() { Text = "Search", AutoSize = true };
	readonly TextBox _filter = new() { Dock = DockStyle.Top, PlaceholderText = "Filter this list" };
	readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = true };
	readonly ComboBox _mip = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
	readonly NumericUpDown _slice = new() { Minimum = 0, Maximum = 0, Width = 55 };
	readonly CheckBox _r = new() { Text = "R", Checked = true, AutoSize = true };
	readonly CheckBox _g = new() { Text = "G", Checked = true, AutoSize = true };
	readonly CheckBox _b = new() { Text = "B", Checked = true, AutoSize = true };
	readonly CheckBox _a = new() { Text = "A", Checked = false, AutoSize = true };
	readonly CheckBox _fit = new() { Text = "Fit", Checked = true, AutoSize = true };
	readonly PictureBox _picture = new() { SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, BackColor = Color.FromArgb(40, 40, 40) };
	readonly Panel _pictureHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
	readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 36, AutoSize = false };
	readonly CheckBox _png = new() { Text = "PNG", Checked = true, AutoSize = true };
	readonly CheckBox _dds = new() { Text = "DDS", Checked = true, AutoSize = true };
	readonly CheckBox _slices = new() { Text = "Every slice", AutoSize = true };
	readonly Button _exportSel = new() { Text = "Export selected...", AutoSize = true };
	readonly Button _exportAll = new() { Text = "Export list...", AutoSize = true };
	readonly Button _replace = new() { Text = "Replace with picture...", AutoSize = true };
	readonly Button _undo = new() { Text = "Back to original", AutoSize = true };
	readonly Button _mine = new() { Text = "Replacements folder", AutoSize = true };
	readonly Button _stop = new() { Text = "Stop", AutoSize = true, Enabled = false };

	readonly Button _glbOpen = new() { Text = "Open GLB...", AutoSize = true };
	readonly Button _glbReplace = new() { Text = "Replace image...", AutoSize = true };
	readonly Button _glbExport = new() { Text = "Export images...", AutoSize = true };
	readonly CheckBox _glbEmbed = new() { Text = "Embed every image", AutoSize = true };
	readonly Button _glbSave = new() { Text = "Save GLB as...", AutoSize = true };
	readonly ListView _glbList = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
	readonly PictureBox _glbPicture = new() { SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, BackColor = Color.FromArgb(40, 40, 40) };
	readonly Label _glbPath = new() { AutoSize = true, Margin = new Padding(9, 7, 3, 0) };

	readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };

	public TextureToolsForm(ITextureLibrary library, GameArchiveFileInfo openWith = null)
	{
		_lib = library;
		Text = "Texture Tools - Vanta";
		Width = 1350; Height = 850;
		StartPosition = FormStartPosition.CenterParent;
		_openWith = openWith;

		// Dictionaries tab
		var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new Padding(2) };
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.Controls.Add(new Label { Text = "Dictionary", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, 0, 0);
		top.Controls.Add(_source, 1, 0);
		top.Controls.Add(_search, 2, 0);
		top.Controls.Add(_searchBtn, 3, 0);

		_list.Columns.Add("Name", 230);
		_list.Columns.Add("Size", 85);
		_list.Columns.Add("Format", 85);
		_list.Columns.Add("Mips", 40, HorizontalAlignment.Right);
		_list.Columns.Add("Slices", 45, HorizontalAlignment.Right);
		_list.Columns.Add("Hash", 125);
		_list.Columns.Add("Dictionary", 220);
		_list.Columns.Add("Replaced", 65);
		var left = new Panel { Dock = DockStyle.Fill };
		left.Controls.Add(_list);
		left.Controls.Add(_filter);

		var viewBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
		Label L(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(9, 7, 3, 0) };
		viewBar.Controls.AddRange(new Control[] { L("Mip"), _mip, L("Slice"), _slice, L("Channels"), _r, _g, _b, _a, _fit });
		_pictureHost.Controls.Add(_picture);
		var right = new Panel { Dock = DockStyle.Fill };
		right.Controls.Add(_pictureHost);
		right.Controls.Add(_info);
		right.Controls.Add(viewBar);

		var exportBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(2) };
		exportBar.Controls.AddRange(new Control[] { L("Export as"), _png, _dds, _slices, _exportSel, _exportAll, _stop, _replace, _undo, _mine });
		new ToolTip().SetToolTip(_replace, Lang.T("Show your own picture in place of this texture. It is converted to the same size, format and mips and saved as a DDS in the replacements folder; the game files are not changed. You can also drop a picture on the preview."));

		var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 640 };
		split.Panel1.Controls.Add(left);
		split.Panel2.Controls.Add(right);
		var dictPage = new TabPage("Dictionaries");
		dictPage.Controls.Add(split);
		dictPage.Controls.Add(exportBar);
		dictPage.Controls.Add(top);

		// GLB tab
		_glbList.Columns.Add("Image", 260);
		_glbList.Columns.Add("Size", 85);
		_glbList.Columns.Add("Kept as", 120);
		_glbList.Columns.Add("Used by", 380);
		var glbBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
		glbBar.Controls.AddRange(new Control[] { _glbOpen, _glbReplace, _glbExport, _glbEmbed, _glbSave, _glbPath });
		var glbSplit = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 760 };
		glbSplit.Panel1.Controls.Add(_glbList);
		glbSplit.Panel2.Controls.Add(_glbPicture);
		var glbNote = new Label
		{
			Dock = DockStyle.Bottom, Height = 34, AutoSize = false,
			Text = "Replace textures of a model exported to GLB (Export GLB in the model, vehicle, weapon or ped viewers). " +
				"DDS files are converted to PNG. The game's archives are never modified.",
		};
		var glbPage = new TabPage("GLB textures");
		glbPage.Controls.Add(glbSplit);
		glbPage.Controls.Add(glbNote);
		glbPage.Controls.Add(glbBar);

		_tabs.TabPages.Add(dictPage);
		_tabs.TabPages.Add(glbPage);
		Controls.Add(_tabs);
		Controls.Add(_status);

		var tip = new ToolTip();
		tip.SetToolTip(_source, Lang.T("Each loaded archive that holds textures (.ttpf files, texture containers). Type to jump to one."));
		tip.SetToolTip(_slices, Lang.T("For texture arrays and cube maps: one file per slice (name_s<N>)."));
		tip.SetToolTip(_png, Lang.T("PNG of mip 0, RGBA8. Two-channel BC5 normal maps get their blue channel rebuilt."));
		tip.SetToolTip(_dds, Lang.T("DDS with every mip, as decoded from the archive (BCPack and tiled layouts already undone)."));
		tip.SetToolTip(_glbEmbed, Lang.T("Put every image inside the .glb so it does not need its _tex folder."));

		_source.SelectedIndexChanged += async (_, _) => { if (_source.SelectedItem is TextureSourceItem s) await OpenSource(s); };
		_searchBtn.Click += async (_, _) => await SearchAll();
		_search.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SearchAll(); } };
		_filter.TextChanged += (_, _) => FillList();
		_list.SelectedIndexChanged += async (_, _) => await ShowSelected();
		_mip.SelectedIndexChanged += (_, _) => Render();
		_slice.ValueChanged += async (_, _) => { if (!_filling) await ShowSelected(); };
		foreach (var c in new[] { _r, _g, _b, _a }) c.CheckedChanged += (_, _) => Render();
		_fit.CheckedChanged += (_, _) => Fit();
		_exportSel.Click += async (_, _) => await Export(_list.SelectedItems.Cast<ListViewItem>().Select(i => (TextureListItem)i.Tag).ToList());
		_exportAll.Click += async (_, _) => await Export(_list.Items.Cast<ListViewItem>().Select(i => (TextureListItem)i.Tag).ToList());
		_stop.Click += (_, _) => _cancel?.Cancel();
		_replace.Click += async (_, _) => await ReplaceSelected(null);
		_undo.Click += async (_, _) => await UndoSelected();
		_mine.Click += (_, _) =>
		{
			if (_lib?.ReplacementFolder is not string folder) return;
			if (!System.IO.Directory.Exists(folder)) { _status.Text = $"No texture was replaced yet. Replacements go to {folder}"; return; }
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
		};
		_pictureHost.AllowDrop = true;
		_pictureHost.DragEnter += (_, e) => e.Effect = _replace.Enabled && e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } ? DragDropEffects.Copy : DragDropEffects.None;
		_pictureHost.DragDrop += async (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } f) await ReplaceSelected(f[0]); };

		_glbOpen.Click += (_, _) => OpenGlb();
		_glbReplace.Click += (_, _) => ReplaceGlbImage();
		_glbExport.Click += (_, _) => ExportGlbImages();
		_glbSave.Click += (_, _) => SaveGlb();
		_glbList.SelectedIndexChanged += (_, _) => ShowGlbImage();
		_glbList.DoubleClick += (_, _) => ReplaceGlbImage();

		Theme.Apply(this);
		UpdateButtons();
	}

	readonly GameArchiveFileInfo _openWith;

	/// <summary>Open the GLB tab with this file loaded.</summary>
	public void ShowGlb(string path)
	{
		_tabs.SelectedIndex = 1;
		LoadGlb(path);
	}

	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		if (_lib == null) { _status.Text = "No game is loaded: only the GLB tab works."; _tabs.SelectedIndex = 1; return; }
		TextureSourceItem initial = null;
		await Run("Listing texture archives...", () =>
		{
			var why = _lib.TexturesUnavailableReason;
			if (why != null) return () => _status.Text = "Textures unavailable: " + why;
			var sources = _lib.TextureSources();
			TextureSourceItem own = null;
			if (_openWith != null) try { own = _lib.TextureSourceOf(_openWith); } catch { }
			return () =>
			{
				_sources = sources;
				_source.Items.Clear();
				if (own != null && own.Kind == "model") _source.Items.Add(own);
				foreach (var s in sources) _source.Items.Add(s);
				_status.Text = $"{sources.Count} texture archives, {sources.Sum(s => s.Count)} textures";
				initial = own == null ? null : _source.Items.Cast<TextureSourceItem>().FirstOrDefault(s => s.Kind == own.Kind && s.Name == own.Name) ?? own;
			};
		});
		// open on something to look at instead of an empty list
		if (initial != null) _source.SelectedItem = initial;
		else if (_source.Items.Count > 0 && _source.SelectedIndex < 0 && _items.Count == 0) _source.SelectedIndex = 0;
	}

	async Task OpenSource(TextureSourceItem source)
	{
		await Run($"Reading {source.Name}...", () =>
		{
			var items = _lib.Textures(source);
			return () => { _items = items; FillList(); _status.Text = $"{source.Name}: {items.Count} textures"; };
		});
		if (_list.Items.Count > 0 && _list.SelectedItems.Count == 0) _list.Items[0].Selected = true;
	}

	async Task SearchAll()
	{
		string text = _search.Text.Trim();
		if (text.Length < 2) { _status.Text = "Type at least two characters to search."; return; }
		await Run($"Searching every archive for \"{text}\"...", () =>
		{
			var items = _lib.SearchTextures(text, 5000);
			return () => { _items = items; _filter.Text = ""; FillList(); _status.Text = $"\"{text}\": {items.Count} textures" + (items.Count >= 5000 ? " (first 5000)" : ""); };
		});
	}

	void FillList()
	{
		var words = (_filter.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
		_list.BeginUpdate();
		_list.Items.Clear();
		var rows = new List<ListViewItem>();
		foreach (var t in _items)
		{
			string hash = $"{t.Hash:x16}";
			if (!words.All(w => t.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || hash.Contains(w, StringComparison.OrdinalIgnoreCase)
				|| t.Format.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
			rows.Add(new ListViewItem(new[] { t.Name, $"{t.Width} x {t.Height}", t.Format, t.Mips.ToString(), t.Slices.ToString(), hash, t.Source, _lib.IsReplaced(t) ? "yes" : "" }) { Tag = t });
		}
		_list.Items.AddRange(rows.ToArray());
		_list.EndUpdate();
		UpdateButtons();
	}

	async Task ShowSelected()
	{
		if (_busy || _list.SelectedItems.Count != 1 || _list.SelectedItems[0].Tag is not TextureListItem item) return;
		bool newItem = !ReferenceEquals(item, _texItem);
		if (newItem)
		{
			_filling = true;
			_slice.Value = 0;
			_slice.Maximum = Math.Max(0, item.Slices - 1);
			_filling = false;
		}
		int slice = (int)_slice.Value;
		await Run($"Decoding {item.Name}...", () =>
		{
			var tex = _lib.LoadTexture(item, slice);
			return () =>
			{
				_tex = tex; _texItem = item; _texSlice = slice;
				_status.Text = $"{item.Source}: {_list.Items.Count} textures listed";
				int keep = newItem ? 0 : Math.Max(0, _mip.SelectedIndex);
				_mip.Items.Clear();
				if (tex != null)
					for (int m = 0; m < Math.Max(1, (int)tex.MipLevels); m++) _mip.Items.Add($"{m}: {TexturePng.MipWidth(tex, m)} x {TexturePng.MipHeight(tex, m)}");
				if (_mip.Items.Count > 0) _mip.SelectedIndex = Math.Min(keep, _mip.Items.Count - 1);
				else Render();
			};
		});
	}

	async Task ReplaceSelected(string file)
	{
		if (_busy || _list.SelectedItems.Count != 1 || _list.SelectedItems[0] is not { Tag: TextureListItem item } row) return;
		if (_lib.WhyNotReplaceable(item) is string why) { _status.Text = $"{item.Name} cannot be replaced: {why}."; return; }
		if (file == null)
		{
			using var dlg = new OpenFileDialog { Filter = "Pictures (*.png;*.dds;*.jpg;*.jpeg;*.bmp;*.tif)|*.png;*.dds;*.jpg;*.jpeg;*.bmp;*.tif|All files|*.*", Title = $"Picture for {item.Name} ({item.Width} x {item.Height})" };
			if (dlg.ShowDialog(this) != DialogResult.OK) return;
			file = dlg.FileName;
		}
		string saved = null;
		await Run($"Converting to {item.Width} x {item.Height} {item.Format}...", () => { saved = _lib.ReplaceTexture(item, File.ReadAllBytes(file)); return null; });
		if (saved != null) await Changed(row, "yes", $"Saved {saved}. Models opened from now on show it.");
	}

	async Task UndoSelected()
	{
		if (_busy || _list.SelectedItems.Count != 1 || _list.SelectedItems[0] is not { Tag: TextureListItem item } row) return;
		bool done = false;
		await Run("Removing the replacement...", () => { done = _lib.UndoReplacement(item); return null; });
		if (done) await Changed(row, "", $"{item.Name}: the original is shown again.");
	}

	async Task Changed(ListViewItem row, string mark, string message)
	{
		row.SubItems[^1].Text = mark;
		_texItem = null;
		await ShowSelected();
		_status.Text = message;
	}

	void Render()
	{
		var old = _picture.Image;
		_picture.Image = null;
		old?.Dispose();
		if (_tex == null || _texItem == null)
		{
			_info.Text = _texItem == null ? "" : $"{_texItem.Name}: could not decode ({_texItem.Format}).";
			return;
		}
		int mip = Math.Max(0, _mip.SelectedIndex);
		try
		{
			int w = TexturePng.MipWidth(_tex, mip), h = TexturePng.MipHeight(_tex, mip);
			byte[] bgra = DDSIO.GetPixels(_tex, mip, 0);
			bool r = _r.Checked, g = _g.Checked, b = _b.Checked, a = _a.Checked;
			int on = (r ? 1 : 0) + (g ? 1 : 0) + (b ? 1 : 0) + (a ? 1 : 0);
			for (int i = 0; i < w * h; i++)
			{
				int o = i * 4;
				if (on == 1)
				{
					// One channel: show it as grey.
					byte v = r ? bgra[o + 2] : g ? bgra[o + 1] : b ? bgra[o] : bgra[o + 3];
					bgra[o] = bgra[o + 1] = bgra[o + 2] = v; bgra[o + 3] = 255;
					continue;
				}
				if (!r) bgra[o + 2] = 0;
				if (!g) bgra[o + 1] = 0;
				if (!b) bgra[o] = 0;
				if (!a) bgra[o + 3] = 255;
			}
			var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
			var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			for (int y = 0; y < h; y++) Marshal.Copy(bgra, y * w * 4, data.Scan0 + y * data.Stride, w * 4);
			bmp.UnlockBits(data);
			_picture.Image = bmp;
			Fit();
			_info.Text = $"{_texItem.Name}   {_texItem.Width} x {_texItem.Height}   {_texItem.Format} (decoded as {_tex.Format})   " +
				$"mips {_tex.MipLevels}   slice {_texSlice + 1}/{_texItem.Slices}   hash 0x{_texItem.Hash:x16}\n{_texItem.Source}";
		}
		catch (Exception ex)
		{
			_info.Text = $"{_texItem.Name}: {ex.Message}";
		}
	}

	void Fit()
	{
		if (_fit.Checked || _picture.Image == null)
		{
			_picture.Dock = DockStyle.Fill;
			_picture.SizeMode = PictureBoxSizeMode.Zoom;
		}
		else
		{
			_picture.Dock = DockStyle.None;
			_picture.SizeMode = PictureBoxSizeMode.AutoSize;
			_picture.Location = Point.Empty;
		}
	}

	async Task Export(List<TextureListItem> items)
	{
		if (_busy || items.Count == 0) return;
		if (!_png.Checked && !_dds.Checked) { _status.Text = "Choose PNG, DDS or both."; return; }
		using var dlg = new FolderBrowserDialog { Description = $"Folder for {items.Count} textures", UseDescriptionForTitle = true };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		string folder = dlg.SelectedPath;
		bool png = _png.Checked, dds = _dds.Checked, allSlices = _slices.Checked;
		_cancel = new CancellationTokenSource();
		var token = _cancel.Token;
		_stop.Enabled = true;
		int done = 0, failed = 0, files = 0;
		var errors = new List<string>();
		var progress = new Progress<int>(n => _status.Text = $"Exporting {n}/{items.Count} textures to {folder}... ({files} files, {failed} failed)");
		await Run("Exporting...", () =>
		{
			var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (var item in items)
			{
				if (token.IsCancellationRequested) break;
				string stem = item.FileStem;
				if (!used.Add(stem)) { stem = $"{stem}_{item.Hash:x16}"; used.Add(stem); }
				int slices = allSlices ? Math.Max(1, item.Slices) : 1;
				for (int s = 0; s < slices; s++)
				{
					string name = slices > 1 ? $"{stem}_s{s}" : stem;
					try
					{
						var ddsBytes = _lib.ExportDds(item, s) ?? throw new InvalidDataException("not extracted");
						if (dds) { File.WriteAllBytes(Path.Combine(folder, name + ".dds"), ddsBytes); Interlocked.Increment(ref files); }
						if (png)
						{
							var tex = DDSIO.GetTexture(ddsBytes) ?? throw new InvalidDataException("not decoded");
							File.WriteAllBytes(Path.Combine(folder, name + ".png"), TexturePng.FromTexture(tex));
							Interlocked.Increment(ref files);
						}
					}
					catch (Exception ex)
					{
						failed++;
						if (errors.Count < 200) errors.Add($"{name}: {ex.Message}");
					}
				}
				((IProgress<int>)progress).Report(++done);
			}
			if (errors.Count > 0) File.WriteAllLines(Path.Combine(folder, "export_errors.txt"), errors);
			return () => _status.Text = $"{(token.IsCancellationRequested ? "Stopped" : "Done")}: {done}/{items.Count} textures, {files} files, {failed} failed"
				+ (failed > 0 ? " (see export_errors.txt)" : "") + $" - {folder}";
		});
		_stop.Enabled = false;
	}

	// GLB tab

	void OpenGlb()
	{
		using var dlg = new OpenFileDialog { Filter = "glTF binary (*.glb)|*.glb|All files|*.*", Title = "Open an exported GLB" };
		if (dlg.ShowDialog(this) == DialogResult.OK) LoadGlb(dlg.FileName);
	}

	void LoadGlb(string path)
	{
		try
		{
			_glb = GlbImages.Load(path);
			_glbPath.Text = path;
			FillGlb();
			int missing = _glb.Images.Count(i => i.Bytes == null);
			_status.Text = $"{Path.GetFileName(path)}: {_glb.Images.Count} images" + (missing > 0 ? $", {missing} external files missing" : "");
		}
		catch (Exception ex)
		{
			_glb = null;
			FillGlb();
			_status.Text = "Could not open the GLB: " + ex.Message;
		}
		UpdateButtons();
	}

	void FillGlb()
	{
		int sel = _glbList.SelectedIndices.Count > 0 ? _glbList.SelectedIndices[0] : -1;
		_glbList.BeginUpdate();
		_glbList.Items.Clear();
		foreach (var img in _glb?.Images ?? new List<GlbImage>())
		{
			var (w, h) = img.Bytes != null ? TexturePng.PngSize(img.Bytes) : (0, 0);
			string size = img.Bytes == null ? "missing" : w > 0 ? $"{w} x {h}" : $"{img.Bytes.Length / 1024} KB";
			string kept = (img.Embedded ? "embedded" : "file") + (img.Replaced ? ", replaced" : "");
			_glbList.Items.Add(new ListViewItem(new[] { img.Label, size, kept, string.Join("; ", img.UsedBy) }) { Tag = img });
		}
		_glbList.EndUpdate();
		if (sel >= 0 && sel < _glbList.Items.Count) _glbList.Items[sel].Selected = true;
	}

	void ShowGlbImage()
	{
		var old = _glbPicture.Image;
		_glbPicture.Image = null;
		old?.Dispose();
		if (_glbList.SelectedItems.Count == 0 || _glbList.SelectedItems[0].Tag is not GlbImage img || img.Bytes == null) { UpdateButtons(); return; }
		try
		{
			using var ms = new MemoryStream(img.Bytes);
			using var src = Image.FromStream(ms);
			_glbPicture.Image = new Bitmap(src);
		}
		catch (Exception ex)
		{
			_status.Text = $"{img.Label}: cannot show ({ex.Message})";
		}
		UpdateButtons();
	}

	void ReplaceGlbImage()
	{
		if (_glb == null || _glbList.SelectedItems.Count == 0 || _glbList.SelectedItems[0].Tag is not GlbImage img) return;
		using var dlg = new OpenFileDialog { Filter = "Images (*.png;*.dds;*.jpg;*.jpeg)|*.png;*.dds;*.jpg;*.jpeg|All files|*.*", Title = $"Replace {img.Label}" };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			_glb.Replace(img.Index, File.ReadAllBytes(dlg.FileName));
			FillGlb();
			ShowGlbImage();
			_status.Text = $"{img.Label} replaced with {Path.GetFileName(dlg.FileName)}. Save the GLB to keep it.";
		}
		catch (Exception ex)
		{
			_status.Text = "Replace failed: " + ex.Message;
		}
	}

	void ExportGlbImages()
	{
		if (_glb == null) return;
		using var dlg = new FolderBrowserDialog { Description = "Folder for the GLB's images", UseDescriptionForTitle = true };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			var files = _glb.ExportImages(dlg.SelectedPath);
			_status.Text = $"{files.Count} images written to {dlg.SelectedPath}";
		}
		catch (Exception ex)
		{
			_status.Text = "Export failed: " + ex.Message;
		}
	}

	void SaveGlb()
	{
		if (_glb == null) return;
		using var dlg = new SaveFileDialog
		{
			Filter = "glTF binary (*.glb)|*.glb",
			FileName = Path.GetFileNameWithoutExtension(_glb.SourcePath) + "_edited.glb",
			InitialDirectory = Path.GetDirectoryName(_glb.SourcePath),
		};
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			var written = _glb.Save(dlg.FileName, _glbEmbed.Checked);
			_status.Text = $"Saved {dlg.FileName}" + (written.Count > 0 ? $" and {written.Count} image files next to it" : "");
			LoadGlb(dlg.FileName);
		}
		catch (Exception ex)
		{
			_status.Text = "Save failed: " + ex.Message;
		}
	}

	async Task Run(string what, Func<Action> work)
	{
		if (_busy) return;
		_busy = true; UpdateButtons();
		_status.Text = what;
		UseWaitCursor = true;
		try
		{
			var done = await Task.Run(work);
			done?.Invoke();
		}
		catch (Exception ex)
		{
			_status.Text = "Failed: " + ex.Message;
		}
		finally
		{
			UseWaitCursor = false;
			_busy = false; UpdateButtons();
		}
	}

	void UpdateButtons()
	{
		bool lib = _lib != null && !_busy;
		_exportSel.Enabled = lib && _list.SelectedItems.Count > 0;
		_exportAll.Enabled = lib && _list.Items.Count > 0;
		var one = lib && _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as TextureListItem : null;
		_replace.Enabled = one != null && _lib.WhyNotReplaceable(one) == null;
		_undo.Enabled = one != null && _lib.IsReplaced(one);
		_mine.Visible = _replace.Visible = _undo.Visible = _lib?.ReplacementFolder != null;
		_searchBtn.Enabled = lib;
		_source.Enabled = lib;
		bool glbSel = _glb != null && _glbList.SelectedItems.Count > 0;
		_glbReplace.Enabled = glbSel;
		_glbExport.Enabled = _glb != null;
		_glbSave.Enabled = _glb != null;
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		_cancel?.Cancel();
		_picture.Image?.Dispose();
		_glbPicture.Image?.Dispose();
		base.OnFormClosed(e);
	}
}
