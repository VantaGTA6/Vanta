using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;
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
		Controls.Add(split);
		Controls.Add(tools);
		Controls.Add(bar);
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
