using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Compiled game scripts: header, string literals, natives used, disassembly and decompiled pseudo-code, with search and
/// text export. Opens scripts from the Explorer selection or loose files (one or many, or a whole folder).
/// </summary>
public class ScriptViewerForm : Form
{
	readonly Func<string, ScriptDocument> _openFile;
	readonly FileManager _fileManager;
	readonly List<ScriptDocument> _scripts = new List<ScriptDocument>();
	readonly Dictionary<ScriptDocument, ScriptDecompilation> _decompiled = new Dictionary<ScriptDocument, ScriptDecompilation>();
	readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
	readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
	readonly ListView _header = NewList(("Section", 110), ("Field", 260), ("Value", 620));
	readonly ListView _strings = NewList(("Offset", 90), ("Refs", 50), ("Text", 800));
	readonly ListView _natives = NewList(("Kind", 70), ("Id", 110), ("Name", 330), ("Calls", 60), ("Signature", 480));
	readonly ListView _asm = NewList(("Offset", 80), ("Opcode", 120), ("Operands", 800));
	readonly TextBox _code = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, HideSelection = false, Font = new Font("Consolas", 9.5f) };
	readonly ComboBox _functions = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
	readonly Label _decompileInfo = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
	readonly TextBox _search = new TextBox { Width = 260 };
	readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
	readonly Timer _debounce = new Timer { Interval = 250 };
	readonly TabPage _codePage = new TabPage("Decompiled");
	List<ScriptInfoRow> _headerShown = new List<ScriptInfoRow>();
	List<ScriptStringRow> _stringsShown = new List<ScriptStringRow>();
	List<ScriptNativeRow> _nativesShown = new List<ScriptNativeRow>();
	List<ScriptAsmRow> _asmShown = new List<ScriptAsmRow>();

	/// <param name="openFile">Reads a loose file as a script (null when it is not one); null hides the open buttons.</param>
	/// <param name="fileManager">The game plugin, for the natives catalog button; may be null.</param>
	public ScriptViewerForm(Func<string, ScriptDocument> openFile = null, FileManager fileManager = null)
	{
		_openFile = openFile;
		_fileManager = fileManager;
		Text = "Scripts - Vanta Explorer";
		Size = new Size(1280, 760);
		StartPosition = FormStartPosition.CenterParent;

		var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
		if (openFile != null)
		{
			var openFiles = new ToolStripButton("Open files...");
			var openFolder = new ToolStripButton("Open folder...");
			openFiles.Click += (_, _) => OpenFiles();
			openFolder.Click += (_, _) => OpenFolder();
			tools.Items.AddRange(new ToolStripItem[] { openFiles, openFolder, new ToolStripSeparator() });
		}
		tools.Items.Add(new ToolStripLabel("Search:"));
		tools.Items.Add(new ToolStripControlHost(_search));
		var next = new ToolStripButton("Find next");
		next.Click += (_, _) => FindNext();
		tools.Items.Add(next);
		tools.Items.Add(new ToolStripSeparator());
		var export = new ToolStripDropDownButton("Export");
		export.DropDownItems.Add("Report of this script (header, strings, natives, disassembly)...", null, (_, _) => ExportCurrent(false));
		export.DropDownItems.Add("Decompiled pseudo-code of this script...", null, (_, _) => ExportCurrent(true));
		export.DropDownItems.Add("Every loaded script to a folder (report + pseudo-code)...", null, (_, _) => ExportAll());
		export.DropDownItems.Add("Copy selected rows", null, (_, _) => CopySelected());
		tools.Items.Add(export);
		if (fileManager?.ScriptTablesFolder != null)
		{
			var catalog = new ToolStripButton("Natives catalog...");
			catalog.ToolTipText = "Add a natives catalog of yours (JSON with hash/name/rva, or TSV) to name the engine functions scripts call";
			catalog.Click += (_, _) => AddNativesCatalog();
			tools.Items.Add(catalog);
		}

		_tabs.TabPages.Add(Page("Header", _header));
		_tabs.TabPages.Add(Page("Strings", _strings));
		_tabs.TabPages.Add(Page("Natives", _natives));
		_tabs.TabPages.Add(Page("Disassembly", _asm));
		_codePage.Controls.Add(_code);
		_codePage.Controls.Add(_functions);
		_codePage.Controls.Add(_decompileInfo);
		_tabs.TabPages.Add(_codePage);

		_header.RetrieveVirtualItem += (_, e) => { var r = _headerShown[e.ItemIndex]; e.Item = Item(r.Section, r.Key, r.Value); };
		_strings.RetrieveVirtualItem += (_, e) => { var r = _stringsShown[e.ItemIndex]; e.Item = Item("0x" + r.Offset.ToString("X"), r.References.ToString(), OneLine(r.Text)); };
		_natives.RetrieveVirtualItem += (_, e) => { var r = _nativesShown[e.ItemIndex]; e.Item = Item(r.Kind, r.Id, r.Name, r.Calls.ToString("N0"), r.Signature); };
		_asm.RetrieveVirtualItem += (_, e) => { var r = _asmShown[e.ItemIndex]; e.Item = Item(r.Offset is int o ? o.ToString("X8") : "", r.Opcode, r.Operands); };
		_asm.DoubleClick += (_, _) => FollowJump();
		_functions.SelectedIndexChanged += (_, _) => GoToFunction();

		var split = new SplitContainer { Dock = DockStyle.Fill };
		split.Panel1.Controls.Add(_list);
		split.Panel2.Controls.Add(_tabs);
		var bar = new StatusStrip();
		bar.Items.Add(_status);
		Controls.Add(split);
		Controls.Add(tools);
		Controls.Add(bar);
		split.SplitterDistance = 230;

		_list.SelectedIndexChanged += (_, _) => ShowCurrent();
		_tabs.SelectedIndexChanged += (_, _) => { if (_tabs.SelectedTab == _codePage) EnsureDecompiled(); };
		_search.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
		_search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; FindNext(); } };
		_debounce.Tick += (_, _) => { _debounce.Stop(); Refilter(); };
		Theme.Apply(this);
		// the theme leaves read-only text pale on a pale page: match the code view's colours
		_decompileInfo.ForeColor = _code.ForeColor;
		_decompileInfo.BackColor = _code.BackColor;
		_status.Text = openFile != null
			? "Open compiled scripts (.zscript, decrypted) or select one in the Explorer. Game archives store their scripts encrypted: Vanta does not decrypt them."
			: "";
	}

	static ListView NewList(params (string Name, int Width)[] columns)
	{
		var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, VirtualMode = true, HideSelection = false };
		foreach (var (name, width) in columns)
			list.Columns.Add(name, width);
		return list;
	}

	static TabPage Page(string title, Control content)
	{
		var page = new TabPage(title);
		page.Controls.Add(content);
		return page;
	}

	static ListViewItem Item(params string[] cells)
	{
		var item = new ListViewItem(cells[0] ?? "");
		for (int i = 1; i < cells.Length; i++)
			item.SubItems.Add(cells[i] ?? "");
		return item;
	}

	static string OneLine(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");

	ScriptDocument Current => _list.SelectedIndex >= 0 && _list.SelectedIndex < _scripts.Count ? _scripts[_list.SelectedIndex] : null;

	/// <summary>Adds a script and shows it.</summary>
	public void AddScript(ScriptDocument script)
	{
		if (script == null)
			return;
		_scripts.Add(script);
		_list.Items.Add(script.Name);
		_list.SelectedIndex = _list.Items.Count - 1;
	}

	void OpenFiles()
	{
		using var dlg = new OpenFileDialog { Multiselect = true, Filter = "Compiled scripts (*.zscript)|*.zscript|All files (*.*)|*.*" };
		if (dlg.ShowDialog(this) == DialogResult.OK)
			LoadPathsAsync(dlg.FileNames);
	}

	void OpenFolder()
	{
		using var dlg = new FolderBrowserDialog { Description = "Folder with compiled scripts (every file that is one is opened)" };
		if (dlg.ShowDialog(this) != DialogResult.OK)
			return;
		string[] files;
		try
		{
			files = Directory.GetFiles(dlg.SelectedPath, "*", SearchOption.AllDirectories);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
			return;
		}
		LoadPathsAsync(files);
	}

	/// <summary>Reads files on a worker thread; files that are not scripts are skipped and counted.</summary>
	public void LoadPathsAsync(IReadOnlyList<string> paths)
	{
		if (_openFile == null || paths.Count == 0)
			return;
		_status.Text = $"Reading {paths.Count:N0} files...";
		Task.Run(() =>
		{
			var found = new List<ScriptDocument>();
			var failed = new List<string>();
			int skipped = 0;
			foreach (var path in paths)
			{
				try
				{
					var doc = _openFile(path);
					if (doc != null)
						found.Add(doc);
					else
						skipped++;
				}
				catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
				{
					failed.Add(Path.GetFileName(path) + ": " + ex.Message);
				}
			}
			return (found, skipped, failed);
		}).ContinueWith(t =>
		{
			if (IsDisposed)
				return;
			if (t.IsFaulted)
			{
				_status.Text = "Failed: " + t.Exception?.GetBaseException().Message;
				return;
			}
			var (found, skipped, failed) = t.Result;
			foreach (var doc in found)
				AddScript(doc);
			_status.Text = $"{found.Count:N0} scripts opened" + (skipped > 0 ? $", {skipped:N0} files are not scripts" : "") + (failed.Count > 0 ? $", {failed.Count:N0} failed" : "");
			if (failed.Count > 0)
				MessageBoxEx.Show(this, string.Join(Environment.NewLine, failed.Take(20)));
		}, TaskScheduler.FromCurrentSynchronizationContext());
	}

	void ShowCurrent()
	{
		var doc = Current;
		_functions.Items.Clear();
		_code.Text = "";
		_decompileInfo.Text = "";
		if (doc == null)
			return;
		Text = $"{doc.Name} - Scripts - Vanta Explorer";
		Refilter();
		if (_tabs.SelectedTab == _codePage)
			EnsureDecompiled();
	}

	void Refilter()
	{
		var doc = Current;
		string q = _search.Text.Trim();
		bool Has(string s) => q.Length == 0 || (s?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
		_headerShown = doc == null ? new List<ScriptInfoRow>() : doc.Header.Where(r => Has(r.Section) || Has(r.Key) || Has(r.Value)).ToList();
		_stringsShown = doc == null ? new List<ScriptStringRow>() : doc.Strings.Where(r => Has(r.Text) || Has("0x" + r.Offset.ToString("X"))).ToList();
		_nativesShown = doc == null ? new List<ScriptNativeRow>() : doc.Natives.Where(r => Has(r.Name) || Has(r.Id) || Has(r.Signature)).ToList();
		// the disassembly stays whole (jumps need it); search moves through it with Find next
		_asmShown = doc == null ? new List<ScriptAsmRow>() : doc.Disassembly as List<ScriptAsmRow> ?? doc.Disassembly.ToList();
		SetSize(_header, _headerShown.Count);
		SetSize(_strings, _stringsShown.Count);
		SetSize(_natives, _nativesShown.Count);
		SetSize(_asm, _asmShown.Count);
		if (doc != null)
		{
			int engine = doc.Natives.Count(n => n.Kind == "engine");
			string named = $"{doc.Natives.Count(n => n.Kind == "engine" && n.Name.Length > 0):N0} of {engine:N0} engine functions named";
			_status.Text = $"{doc.Name}: {doc.InstructionCount:N0} instructions, {doc.Strings.Count:N0} strings, {named}" +
				(doc.DisassemblyNote.Length > 0 ? " - " + doc.DisassemblyNote : "") +
				(q.Length > 0 ? $" - filter: {_headerShown.Count + _stringsShown.Count + _nativesShown.Count:N0} rows match" : "");
		}
	}

	static void SetSize(ListView list, int count)
	{
		list.SelectedIndices.Clear();
		list.VirtualListSize = count;
		list.Invalidate();
	}

	void EnsureDecompiled()
	{
		var doc = Current;
		if (doc == null)
			return;
		ScriptDecompilation done;
		lock (_decompiled)
			_decompiled.TryGetValue(doc, out done);
		if (done != null)
		{
			ShowDecompiled(done);
			return;
		}
		if (doc.Decompile == null)
		{
			_decompileInfo.Text = "This game plugin has no decompiler.";
			return;
		}
		_decompileInfo.Text = "Decompiling...";
		Task.Run(() => doc.Decompile()).ContinueWith(t =>
		{
			if (IsDisposed)
				return;
			if (t.IsFaulted)
			{
				_decompileInfo.Text = "Decompiling failed: " + t.Exception?.GetBaseException().Message;
				return;
			}
			lock (_decompiled)
				_decompiled[doc] = t.Result;
			if (Current == doc)
				ShowDecompiled(t.Result);
		}, TaskScheduler.FromCurrentSynchronizationContext());
	}

	void ShowDecompiled(ScriptDecompilation result)
	{
		_decompileInfo.Text = result.Summary;
		_code.Text = result.Text;
		_functions.BeginUpdate();
		_functions.Items.Clear();
		foreach (var f in result.Functions)
			_functions.Items.Add($"{f.Name}  (code+0x{f.Offset:X})");
		_functions.EndUpdate();
	}

	void GoToFunction()
	{
		var doc = Current;
		if (doc == null || !_decompiled.TryGetValue(doc, out var result) || _functions.SelectedIndex < 0)
			return;
		int line = result.Functions[_functions.SelectedIndex].Line;
		if (line >= 0 && line < _code.Lines.Length)
		{
			_code.SelectionStart = _code.GetFirstCharIndexFromLine(line);
			_code.SelectionLength = 0;
			_code.ScrollToCaret();
		}
	}

	void FollowJump()
	{
		if (_asm.SelectedIndices.Count != 1)
			return;
		var row = _asmShown[_asm.SelectedIndices[0]];
		if (row.Target is not int target)
			return;
		int index = _asmShown.FindIndex(r => r.Offset == target);
		if (index >= 0)
			Select(_asm, index);
		else
			_status.Text = $"code+0x{target:X} is past the instructions shown.";
	}

	static void Select(ListView list, int index)
	{
		list.SelectedIndices.Clear();
		list.SelectedIndices.Add(index);
		list.EnsureVisible(index);
		list.Focus();
	}

	/// <summary>Moves to the next match of the search text in the disassembly or the decompiled text (the other tabs filter).</summary>
	void FindNext()
	{
		string q = _search.Text.Trim();
		if (q.Length == 0)
			return;
		if (_tabs.SelectedTab == _codePage)
		{
			int from = _code.SelectionStart + Math.Max(1, _code.SelectionLength);
			int at = _code.Text.IndexOf(q, Math.Min(from, _code.TextLength), StringComparison.OrdinalIgnoreCase);
			if (at < 0)
				at = _code.Text.IndexOf(q, StringComparison.OrdinalIgnoreCase);
			if (at < 0)
			{
				_status.Text = $"'{q}' not found in the decompiled text.";
				return;
			}
			_code.Focus();
			_code.Select(at, q.Length);
			_code.ScrollToCaret();
			return;
		}
		if (_tabs.SelectedTab?.Controls.Count > 0 && _tabs.SelectedTab.Controls[0] == _asm)
		{
			int start = _asm.SelectedIndices.Count > 0 ? _asm.SelectedIndices[0] + 1 : 0;
			for (int k = 0; k < _asmShown.Count; k++)
			{
				int i = (start + k) % _asmShown.Count;
				var r = _asmShown[i];
				if (r.Opcode.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Operands.Contains(q, StringComparison.OrdinalIgnoreCase)
					|| (r.Offset is int o && o.ToString("X8").Contains(q, StringComparison.OrdinalIgnoreCase)))
				{
					Select(_asm, i);
					return;
				}
			}
			_status.Text = $"'{q}' not found in the disassembly.";
		}
	}

	void ExportCurrent(bool pseudoCode)
	{
		var doc = Current;
		if (doc == null)
			return;
		using var dlg = new SaveFileDialog
		{
			Filter = "Text (*.txt)|*.txt|All files (*.*)|*.*",
			FileName = Path.GetFileNameWithoutExtension(doc.Name) + (pseudoCode ? ".decompiled.txt" : ".report.txt"),
		};
		if (dlg.ShowDialog(this) != DialogResult.OK)
			return;
		string path = dlg.FileName;
		_status.Text = "Exporting...";
		Task.Run(() => File.WriteAllText(path, pseudoCode ? DecompiledText(doc) : doc.ToText(), new UTF8Encoding(false)))
			.ContinueWith(t => _status.Text = t.IsFaulted ? "Export failed: " + t.Exception?.GetBaseException().Message : $"Saved {path}",
				TaskScheduler.FromCurrentSynchronizationContext());
	}

	string DecompiledText(ScriptDocument doc)
	{
		ScriptDecompilation result;
		lock (_decompiled)
			_decompiled.TryGetValue(doc, out result);
		result ??= doc.Decompile?.Invoke();
		return result == null ? "// no decompiler for this script" : "// " + result.Summary + "\r\n" + result.Text;
	}

	void ExportAll()
	{
		if (_scripts.Count == 0)
			return;
		using var dlg = new FolderBrowserDialog { Description = "Folder for the reports and pseudo-code of every loaded script" };
		if (dlg.ShowDialog(this) != DialogResult.OK)
			return;
		string dir = dlg.SelectedPath;
		var docs = _scripts.ToList();
		_status.Text = $"Exporting {docs.Count:N0} scripts...";
		Task.Run(() =>
		{
			int failed = 0;
			foreach (var doc in docs)
			{
				string stem = Path.Combine(dir, SafeName(Path.GetFileNameWithoutExtension(doc.Name)));
				try
				{
					File.WriteAllText(stem + ".report.txt", doc.ToText(), new UTF8Encoding(false));
					File.WriteAllText(stem + ".decompiled.txt", DecompiledText(doc), new UTF8Encoding(false));
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
				{
					failed++;
				}
			}
			return failed;
		}).ContinueWith(t => _status.Text = t.IsFaulted ? "Export failed: " + t.Exception?.GetBaseException().Message
			: $"Exported {docs.Count - t.Result:N0} scripts to {dir}" + (t.Result > 0 ? $" ({t.Result} failed)" : ""),
			TaskScheduler.FromCurrentSynchronizationContext());
	}

	static string SafeName(string name)
	{
		foreach (char c in Path.GetInvalidFileNameChars())
			name = name.Replace(c, '_');
		return name.Length == 0 ? "script" : name;
	}

	void CopySelected()
	{
		var sb = new StringBuilder();
		var page = _tabs.SelectedTab;
		if (page == _codePage)
		{
			if (_code.SelectionLength > 0)
				Clipboard.SetText(_code.SelectedText);
			return;
		}
		var list = page?.Controls.Count > 0 ? page.Controls[0] as ListView : null;
		if (list == null)
			return;
		foreach (int i in list.SelectedIndices)
		{
			var item = list.Items[i];
			sb.AppendLine(string.Join("\t", item.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s => s.Text)));
		}
		if (sb.Length > 0)
			Clipboard.SetText(sb.ToString());
	}

	void AddNativesCatalog()
	{
		using var dlg = new OpenFileDialog
		{
			Filter = "Natives catalog (*.json;*.tsv)|*.json;*.tsv|All files (*.*)|*.*",
			Title = "Natives catalog (JSON entries with hash, name and rva; or TSV: rva hash name return parameters)",
		};
		if (dlg.ShowDialog(this) != DialogResult.OK)
			return;
		try
		{
			int count = _fileManager.AddScriptNativesSource(dlg.FileName);
			MessageBoxEx.Show(this, $"{count:N0} natives with an address read from {Path.GetFileName(dlg.FileName)}. " +
				"The catalog is remembered (only its path, in " + _fileManager.ScriptTablesFolder + "). Reopen the scripts to see the names.");
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
	}
}
