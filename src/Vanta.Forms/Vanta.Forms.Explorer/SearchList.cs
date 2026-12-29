using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Vanta.Forms.Explorer;

/// <summary>A search box over a list, docked at the left of a viewer; <see cref="Picked"/> gives the tag of the row chosen.</summary>
public class SearchList : Panel
{
	readonly TextBox _search = new() { Dock = DockStyle.Top };
	readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, VirtualMode = true };
	IReadOnlyList<(string[] Cells, object Tag)> _all = Array.Empty<(string[], object)>();
	List<(string[] Cells, object Tag)> _shown = new();
	object _last;

	public event Action<object> Picked;

	public SearchList(string placeholder, params (string Title, int Width)[] columns)
	{
		Dock = DockStyle.Left;
		Width = columns.Sum(c => c.Width) + 24;
		_search.PlaceholderText = placeholder;
		foreach (var (title, width) in columns) _list.Columns.Add(title, width);
		_list.RetrieveVirtualItem += (_, e) => e.Item = new ListViewItem(_shown[e.ItemIndex].Cells);
		_list.SelectedIndexChanged += (_, _) =>
		{
			if (_list.SelectedIndices.Count == 0) return;
			object tag = _shown[_list.SelectedIndices[0]].Tag;
			if (ReferenceEquals(tag, _last)) return;
			_last = tag;
			Picked?.Invoke(tag);
		};
		_search.TextChanged += (_, _) => Fill();
		Controls.Add(_list);
		Controls.Add(_search);
	}

	public void SetItems(IReadOnlyList<(string[] Cells, object Tag)> items)
	{
		_all = items;
		Fill();
	}

	/// <summary>Cells of the rows given earlier have new text: the selection and the place in the list stay.</summary>
	public void CellsChanged()
	{
		if (_search.Text.Trim().Length > 0) Fill();
		else _list.Invalidate();
	}

	void Fill()
	{
		var words = _search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		_list.SelectedIndices.Clear();
		_list.VirtualListSize = 0;
		_shown = _all.Where(i => words.All(w => i.Cells.Any(c => c.Contains(w, StringComparison.OrdinalIgnoreCase)))).ToList();
		_list.VirtualListSize = _shown.Count;
		_list.Invalidate();
	}
}
