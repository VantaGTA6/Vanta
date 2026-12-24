using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Generic metadata viewer: any metadata the game plugin turns into XML (PSO/PSIN, RBF0, plain XML/meta) as a tree,
/// with the selected element's attributes and XML, search over names, attributes and values, and XML export of the
/// whole document or the selected element.
/// </summary>
public class MetadataViewerForm : Form
{
	const int MaxTextLength = 2_000_000;

	readonly Func<string, (string Xml, string Name)> _openFile;
	readonly TreeView _tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false };
	readonly ListView _attributes = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
	readonly TextBox _xml = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9.5f) };
	readonly TextBox _search = new TextBox { Width = 260 };
	readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
	readonly SplitContainer _outer = new SplitContainer { Dock = DockStyle.Fill, Panel1Collapsed = true, FixedPanel = FixedPanel.Panel1 };
	readonly TextBox _fileFilter = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Search metadata files (every word must match)" };
	readonly ListView _files = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, VirtualMode = true, HideSelection = false, MultiSelect = false };
	readonly Timer _filterDelay = new Timer { Interval = 250 };
	IReadOnlyList<GameArchiveFileInfo> _allFiles = Array.Empty<GameArchiveFileInfo>();
	List<GameArchiveFileInfo> _shownFiles = new List<GameArchiveFileInfo>();
	Func<GameArchiveFileInfo, string> _openEntry;
	GameArchiveFileInfo _current;
	XDocument _doc;
	string _name = "";

	/// <param name="openFile">Turns a loose file into (XML, display name), or throws with the reason; null hides Open.</param>
	public MetadataViewerForm(Func<string, (string Xml, string Name)> openFile = null)
	{
		_openFile = openFile;
		Text = "Metadata Viewer - Vanta Explorer";
		Size = new Size(1200, 760);
		StartPosition = FormStartPosition.CenterParent;
		var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
		if (openFile != null)
		{
			var open = new ToolStripButton("Open...");
			open.Click += (_, _) => OpenFile();
			tools.Items.Add(open);
			tools.Items.Add(new ToolStripSeparator());
		}
		tools.Items.Add(new ToolStripLabel("Search:"));
		tools.Items.Add(new ToolStripControlHost(_search) { AutoSize = false, Width = 240 });
		var next = new ToolStripButton("Find next");
		next.Click += (_, _) => FindNext();
		tools.Items.Add(next);
		tools.Items.Add(new ToolStripSeparator());
		var export = new ToolStripDropDownButton("Export XML");
		export.DropDownItems.Add("Whole document...", null, (_, _) => Export(_doc?.Root));
		export.DropDownItems.Add("Selected element...", null, (_, _) => Export(_tree.SelectedNode?.Tag as XElement));
		export.DropDownItems.Add("Copy selected element", null, (_, _) => { if (_tree.SelectedNode?.Tag is XElement e) Clipboard.SetText(e.ToString()); });
		tools.Items.Add(export);
		var expand = new ToolStripButton("Expand all");
		expand.Click += (_, _) => { _tree.BeginUpdate(); _tree.SelectedNode?.ExpandAll(); _tree.EndUpdate(); };
		tools.Items.Add(expand);

		_attributes.Columns.Add("Attribute", 200);
		_attributes.Columns.Add("Value", 420);
		var right = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
		right.Panel1.Controls.Add(_attributes);
		right.Panel2.Controls.Add(_xml);
		var split = new SplitContainer { Dock = DockStyle.Fill };
		split.Panel1.Controls.Add(_tree);
		split.Panel2.Controls.Add(right);
		var bar = new StatusStrip();
		bar.Items.Add(_status);
		_files.Columns.Add("File", 140);
		_files.Columns.Add("Size", 70, HorizontalAlignment.Right);
		_files.Columns.Add("Folder", 110);
		_files.RetrieveVirtualItem += (_, e) =>
		{
			var f = _shownFiles[e.ItemIndex];
			e.Item = new ListViewItem(new[] { f.Name, Vanta.Core.Utilities.TextUtil.GetBytesReadable(f.Size), Path.GetDirectoryName(f.Path) ?? "" });
		};
		_files.SelectedIndexChanged += async (_, _) => { if (_files.SelectedIndices.Count == 1) await OpenEntry(_shownFiles[_files.SelectedIndices[0]]); };
		_fileFilter.TextChanged += (_, _) => { _filterDelay.Stop(); _filterDelay.Start(); };
		_filterDelay.Tick += (_, _) => { _filterDelay.Stop(); FilterFiles(); };
		Disposed += (_, _) => _filterDelay.Dispose();
		_outer.Panel1.Controls.Add(_files);
		_outer.Panel1.Controls.Add(_fileFilter);
		_outer.Panel2.Controls.Add(split);
		Controls.Add(_outer);
		Controls.Add(tools);
		Controls.Add(bar);
		_outer.SplitterDistance = 345;
		split.SplitterDistance = 460;
		right.SplitterDistance = 180;

		_tree.BeforeExpand += (_, e) => Populate(e.Node);
		_tree.AfterSelect += (_, e) => ShowElement(e.Node?.Tag as XElement);
		_search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; FindNext(); } };
		Theme.Apply(this);
		// read-only text gets a low-contrast grey from the theme: use the tree's colours
		_xml.BackColor = _tree.BackColor;
		_xml.ForeColor = _tree.ForeColor;
	}

	/// <summary>True for the kinds of game file this viewer reads.</summary>
	public static bool IsMetadata(string name) =>
		Path.GetExtension(name ?? "").ToLowerInvariant() is ".pso" or ".rbf" or ".xml" or ".meta" or ".ymt" or ".psin";

	/// <summary>Lists the game's metadata files on the left; choosing one opens it.</summary>
	public void ShowFiles(IReadOnlyList<GameArchiveFileInfo> files, Func<GameArchiveFileInfo, string> open)
	{
		_allFiles = files;
		_openEntry = open;
		_outer.Panel1Collapsed = files.Count == 0;
		FilterFiles();
	}

	void FilterFiles()
	{
		var words = _fileFilter.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		_files.SelectedIndices.Clear();
		_shownFiles = _allFiles.Where(f => words.All(w => (f.Path ?? f.Name).Contains(w, StringComparison.OrdinalIgnoreCase))).ToList();
		_files.VirtualListSize = _shownFiles.Count;
		_files.Invalidate();
		_status.Text = $"{_shownFiles.Count:N0} metadata files" + (_doc == null && _shownFiles.Count > 0 ? ". Choose one on the left." : "");
	}

	async Task OpenEntry(GameArchiveFileInfo file)
	{
		_current = file;
		_status.Text = $"Reading {file.Name}...";
		try
		{
			string xml = await Task.Run(() => _openEntry(file));
			if (_current == file && !IsDisposed) LoadXml(xml, file.Name);
		}
		catch (Exception ex)
		{
			if (_current == file && !IsDisposed) { Clear(); _status.Text = $"{file.Name} could not be read: {ex.Message}"; }
		}
	}

	/// <summary>A file that cannot be read must not leave the previous one on screen under its name.</summary>
	void Clear()
	{
		_doc = null;
		_tree.Nodes.Clear();
		ShowElement(null);
	}

	void OpenFile()
	{
		using var dlg = new OpenFileDialog { Filter = "Metadata (*.pso;*.ymt;*.meta;*.xml;*.rbf;*.psin)|*.pso;*.ymt;*.meta;*.xml;*.rbf;*.psin|All files (*.*)|*.*" };
		if (dlg.ShowDialog(this) != DialogResult.OK)
			return;
		try
		{
			var (xml, name) = _openFile(dlg.FileName);
			LoadXml(xml, name);
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
	}

	/// <summary>Shows a document. Throws <see cref="XmlException"/> when the text is not XML.</summary>
	public void LoadXml(string xml, string name)
	{
		_doc = XDocument.Parse(xml ?? "", LoadOptions.None);
		_name = name ?? "";
		Text = $"{_name} - Metadata Viewer - Vanta Explorer";
		_tree.BeginUpdate();
		_tree.Nodes.Clear();
		if (_doc.Root != null)
		{
			var root = NewNode(_doc.Root);
			_tree.Nodes.Add(root);
			Populate(root);
			root.Expand();
			_tree.SelectedNode = root;
		}
		_tree.EndUpdate();
		int count = _doc.Root?.DescendantsAndSelf().Count() ?? 0;
		_status.Text = $"{_name}: {count:N0} elements";
	}

	static TreeNode NewNode(XElement e)
	{
		var node = new TreeNode(Label(e)) { Tag = e };
		if (e.HasElements)
			node.Nodes.Add(new TreeNode("...") { Tag = null });
		return node;
	}

	/// <summary>"name key=value ... = text": the element, its first attributes and its text when it has no children.</summary>
	static string Label(XElement e)
	{
		var sb = new StringBuilder(e.Name.LocalName);
		foreach (var a in e.Attributes().Take(4))
			sb.Append(' ').Append(a.Name.LocalName).Append("=\"").Append(Short(a.Value, 40)).Append('"');
		if (e.Attributes().Count() > 4)
			sb.Append(" ...");
		if (!e.HasElements && e.Value.Length > 0)
			sb.Append(" = ").Append(Short(e.Value.Trim().Replace("\r", " ").Replace("\n", " "), 80));
		else if (e.HasElements)
			sb.Append("  [").Append(e.Elements().Count()).Append(']');
		return sb.ToString();
	}

	static string Short(string s, int max) => s.Length <= max ? s : s[..max] + "...";

	static void Populate(TreeNode node)
	{
		if (node.Nodes.Count != 1 || node.Nodes[0].Tag != null || node.Tag is not XElement e)
			return;
		node.Nodes.Clear();
		node.Nodes.AddRange(e.Elements().Select(NewNode).ToArray());
	}

	void ShowElement(XElement e)
	{
		_attributes.BeginUpdate();
		_attributes.Items.Clear();
		if (e != null)
		{
			foreach (var a in e.Attributes())
				_attributes.Items.Add(new ListViewItem(new[] { a.Name.LocalName, a.Value }));
			if (!e.HasElements && e.Value.Length > 0)
				_attributes.Items.Add(new ListViewItem(new[] { "(text)", e.Value }));
		}
		_attributes.EndUpdate();
		string text = e?.ToString() ?? "";
		_xml.Text = text.Length > MaxTextLength ? text[..MaxTextLength] + "\r\n<!-- truncated in the view: export the element for all of it -->" : text;
	}

	/// <summary>Selects the next element (document order, after the selected one) whose name, attributes or text contain the search.</summary>
	void FindNext()
	{
		string q = _search.Text.Trim();
		if (q.Length == 0 || _doc?.Root == null)
			return;
		var all = _doc.Root.DescendantsAndSelf().ToList();
		int start = _tree.SelectedNode?.Tag is XElement current ? all.IndexOf(current) + 1 : 0;
		for (int k = 0; k < all.Count; k++)
		{
			var e = all[(start + k) % all.Count];
			if (Matches(e, q))
			{
				SelectElement(e);
				return;
			}
		}
		_status.Text = $"'{q}' not found.";
	}

	static bool Matches(XElement e, string q) =>
		e.Name.LocalName.Contains(q, StringComparison.OrdinalIgnoreCase)
		|| e.Attributes().Any(a => a.Name.LocalName.Contains(q, StringComparison.OrdinalIgnoreCase) || a.Value.Contains(q, StringComparison.OrdinalIgnoreCase))
		|| (!e.HasElements && e.Value.Contains(q, StringComparison.OrdinalIgnoreCase));

	void SelectElement(XElement target)
	{
		var path = target.AncestorsAndSelf().Reverse().ToList();
		TreeNodeCollection nodes = _tree.Nodes;
		TreeNode found = null;
		foreach (var e in path)
		{
			found = nodes.Cast<TreeNode>().FirstOrDefault(n => n.Tag == e);
			if (found == null)
				return;
			Populate(found);
			if (e != target)
				found.Expand();
			nodes = found.Nodes;
		}
		_tree.SelectedNode = found;
		found?.EnsureVisible();
	}

	void Export(XElement element)
	{
		if (element == null)
			return;
		using var dlg = new SaveFileDialog
		{
			Filter = "XML (*.xml)|*.xml",
			FileName = (element == _doc?.Root ? Path.GetFileNameWithoutExtension(_name) : element.Name.LocalName) + ".xml",
		};
		if (dlg.ShowDialog(this) != DialogResult.OK)
			return;
		try
		{
			var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", Encoding = new UTF8Encoding(false) };
			using (var w = XmlWriter.Create(dlg.FileName, settings))
				new XDocument(new XDeclaration("1.0", "UTF-8", null), new XElement(element)).Save(w);
			_status.Text = $"Saved {dlg.FileName}";
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
	}
}
