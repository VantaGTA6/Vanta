using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>The spoken lines of the missions: who says what and where, found by any word, mission or character.</summary>
public sealed class SpeechPanel : Panel
{
	const string AllMissions = "All missions", AllSpeakers = "All characters";
	readonly TextBox _search = new() { Width = 260, PlaceholderText = "Search what is said, or a code" };
	readonly ComboBox _mission = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
	readonly ComboBox _speaker = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
	readonly CheckBox _sound = new() { Text = "Only with sound", Checked = true, AutoSize = true, Margin = new Padding(8, 6, 3, 0) };
	readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, VirtualMode = true, ShowItemToolTips = true };
	readonly Label _text = new() { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(6, 6, 6, 4), UseMnemonic = false, AutoEllipsis = true, Font = new Font(DefaultFont.FontFamily, 10.5f) };
	readonly Timer _wait = new() { Interval = 200 };
	IReadOnlyList<SpeechLine> _all = Array.Empty<SpeechLine>();
	List<SpeechLine> _shown = new();
	bool _filling;

	/// <summary>Another line, or none, is chosen.</summary>
	public event Action SelectionChanged;
	/// <summary>A line is to be played (double click, Enter).</summary>
	public event Action Activated;
	/// <summary>Other lines are in the list.</summary>
	public event Action Filtered;

	public IReadOnlyList<SpeechLine> Shown => _shown;
	public int Total => _all.Count;
	public List<SpeechLine> Selected => _list.SelectedIndices.Cast<int>().Where(i => i < _shown.Count).Select(i => _shown[i]).ToList();

	public SpeechPanel()
	{
		Dock = DockStyle.Fill;
		foreach (var (title, width) in new[] { ("Character", 150), ("Line", 620), ("Mission", 130), ("Code", 260) }) _list.Columns.Add(title, width);
		var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
		bar.Controls.AddRange(new Control[] { _search, _mission, _speaker, _sound });
		Controls.Add(_list);
		Controls.Add(_text);
		Controls.Add(bar);
		_list.RetrieveVirtualItem += (_, e) => e.Item = Row(_shown[e.ItemIndex]);
		_list.SelectedIndexChanged += (_, _) => Chosen();
		_list.VirtualItemsSelectionRangeChanged += (_, _) => Chosen();
		_list.DoubleClick += (_, _) => Activated?.Invoke();
		// what is said takes the room the other columns leave
		_list.ClientSizeChanged += (_, _) =>
		{
			// room is kept for the scroll bar, which comes and goes with the search
			int rest = _list.Width - SystemInformation.VerticalScrollBarWidth - 4 - _list.Columns.Cast<ColumnHeader>().Where(c => c.Index != 1).Sum(c => c.Width);
			if (rest > 200 && rest != _list.Columns[1].Width) _list.Columns[1].Width = rest;
		};
		_list.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Enter) Activated?.Invoke();
			else if (e.Control && e.KeyCode == Keys.C) Copy(Say);
			else if (e.Control && e.KeyCode == Keys.A) { _list.BeginUpdate(); for (int i = 0; i < Math.Min(_shown.Count, 2000); i++) _list.SelectedIndices.Add(i); _list.EndUpdate(); }
			else return;
			e.Handled = e.SuppressKeyPress = true;
		};
		var menu = new ContextMenuStrip();
		menu.Items.Add("Play", null, (_, _) => Activated?.Invoke());
		menu.Items.Add("Copy the text", null, (_, _) => Copy(Say));
		menu.Items.Add("Copy the code", null, (_, _) => Copy(l => l.Label));
		menu.Opening += (_, e) => e.Cancel = _list.SelectedIndices.Count == 0;
		_list.ContextMenuStrip = menu;
		_search.TextChanged += (_, _) => { _wait.Stop(); _wait.Start(); };
		_wait.Tick += (_, _) => Fill();
		_mission.SelectedIndexChanged += (_, _) => Fill();
		_speaker.SelectedIndexChanged += (_, _) => Fill();
		_sound.CheckedChanged += (_, _) => Fill();
		Lang.LanguageSetting.SettingChanged += LanguageChanged;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) { Lang.LanguageSetting.SettingChanged -= LanguageChanged; _wait.Dispose(); }
		base.Dispose(disposing);
	}

	void LanguageChanged(object sender, Setting setting)
	{
		// the language is in use only after the setting is stored
		if (IsHandleCreated) BeginInvoke(() => { if (!IsDisposed) Fill(); });
	}

	void Copy(Func<SpeechLine, string> what)
	{
		string text = string.Join("\r\n", Selected.Select(what).Where(t => !string.IsNullOrEmpty(t)));
		if (text.Length > 0) Clipboard.SetText(text);
	}

	static bool Portuguese => Lang.Current == Lang.Portuguese;
	static string Say(SpeechLine line) => SpeechText.Text(line, Portuguese);

	ListViewItem Row(SpeechLine line)
	{
		string text = Say(line).Replace('\n', ' ');
		var row = new ListViewItem(new[] { SpeechText.Speaker(line), text, line.Mission, line.Label }) { ToolTipText = text };
		if (!line.HasSound) row.ForeColor = SystemColors.GrayText;
		return row;
	}

	public void SetLines(IReadOnlyList<SpeechLine> lines)
	{
		_all = lines;
		_filling = true;
		Choices(_mission, AllMissions, lines.Select(l => l.Mission));
		Choices(_speaker, AllSpeakers, lines.Select(SpeechText.Speaker));
		_filling = false;
		Fill();

		static void Choices(ComboBox box, string all, IEnumerable<string> names)
		{
			box.BeginUpdate();
			box.Items.Clear();
			box.Items.Add(all);
			box.Items.AddRange(names.Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Cast<object>().ToArray());
			box.SelectedIndex = 0;
			box.EndUpdate();
		}
	}

	void Fill()
	{
		_wait.Stop();
		if (_filling) return;
		string mission = _mission.SelectedIndex > 0 ? (string)_mission.SelectedItem : null, speaker = _speaker.SelectedIndex > 0 ? (string)_speaker.SelectedItem : null;
		var before = Selected.FirstOrDefault();
		_list.SelectedIndices.Clear();
		_list.VirtualListSize = 0;
		_shown = SpeechText.Find(_all, _search.Text, mission, speaker, _sound.Checked, Portuguese);
		_list.VirtualListSize = _shown.Count;
		int at = before == null ? -1 : _shown.IndexOf(before);
		if (at >= 0) { _list.SelectedIndices.Add(at); _list.EnsureVisible(at); }
		_list.Invalidate();
		Chosen();
		Filtered?.Invoke();
	}

	void Chosen()
	{
		var lines = Selected;
		_text.Text = lines.Count != 1 ? "" : SpeechText.Speaker(lines[0]) is { Length: > 0 } who ? $"{who}: {Say(lines[0])}" : Say(lines[0]);
		SelectionChanged?.Invoke();
	}
}

/// <summary>How the spoken lines are shown and found.</summary>
public static class SpeechText
{
	/// <summary>A name of the game files as one reads it: <c>brian_heder</c> is Brian Heder.</summary>
	public static string Name(string handle) => string.IsNullOrEmpty(handle) ? ""
		: string.Join(" ", handle.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));

	/// <summary>Who says the line. Minor characters are named after their mission (<c>ie_lgtow_manny</c> in IE_LGTOW): that part goes.</summary>
	public static string Speaker(SpeechLine line)
	{
		if (string.IsNullOrEmpty(line.Speaker)) return "";
		var parts = line.Speaker.Split('_', StringSplitOptions.RemoveEmptyEntries);
		var mission = (line.Mission ?? "").Split('_');
		int own = 0;
		while (own < parts.Length - 1 && mission.Contains(parts[own], StringComparer.OrdinalIgnoreCase)) own++;
		return Name(string.Join('_', parts[own..]));
	}

	public static string Text(SpeechLine line, bool portuguese) => (portuguese ? line.Portuguese ?? line.English : line.English ?? line.Portuguese) ?? "";

	/// <summary>The lines with every word of <paramref name="search"/> in the text, the character, the mission or the code.</summary>
	public static List<SpeechLine> Find(IEnumerable<SpeechLine> lines, string search, string mission, string speaker, bool withSound, bool portuguese)
	{
		var words = (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return lines.Where(l => (!withSound || l.HasSound) && (mission == null || l.Mission == mission) && (speaker == null || Speaker(l) == speaker)
			&& words.All(w => Text(l, portuguese).Contains(w, StringComparison.OrdinalIgnoreCase) || l.Label.Contains(w, StringComparison.OrdinalIgnoreCase)
				|| l.Mission?.Contains(w, StringComparison.OrdinalIgnoreCase) == true || Speaker(l).Contains(w, StringComparison.OrdinalIgnoreCase))).ToList();
	}
}
