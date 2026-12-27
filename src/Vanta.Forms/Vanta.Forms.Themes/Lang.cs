using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Forms.Themes;

/// <summary>
/// The language of the interface. The code has its texts in English; <see cref="Apply"/> (called for every window by
/// <see cref="Theme.Apply"/>) shows them through the table of the chosen language and follows the texts set later, such as
/// status messages. A text the table does not have stays as it is. The map tools have their texts in Portuguese, so English
/// has a table too.
/// </summary>
public static class Lang
{
	public const string English = "en", Portuguese = "pt", FollowWindows = "windows";

	public static readonly Setting LanguageSetting = Settings.Register("UI.Language", SettingType.String, FollowWindows,
		"Interface language: en, pt or windows (follow Windows).", requireRestart: false, debugOnly: false, options: new[] { English, Portuguese, FollowWindows });

	static string current;
	static readonly Dictionary<string, Table> Tables = new();
	/// <summary>The text as the code gave it, for the items shown in another language.</summary>
	static readonly ConditionalWeakTable<object, Original> Originals = new();
	static readonly ConditionalWeakTable<object, object> Followed = new();
	sealed class Original { public string Text, Shown; }

	/// <summary>The language shown: <see cref="English"/> or <see cref="Portuguese"/>.</summary>
	public static string Current => current ??= Resolve(LanguageSetting.GetString(), CultureInfo.InstalledUICulture);

	public static string Resolve(string setting, CultureInfo windows) => (setting ?? "").Trim().ToLowerInvariant() switch
	{
		English => English,
		Portuguese => Portuguese,
		_ => windows.TwoLetterISOLanguageName == Portuguese ? Portuguese : English,
	};

	/// <summary>Stores the language and shows the open windows in it.</summary>
	public static void Select(string setting)
	{
		LanguageSetting.Set(setting);
		Use(Resolve(setting, CultureInfo.InstalledUICulture));
	}

	/// <summary>A menu with the choices; the current one is ticked each time it opens.</summary>
	public static ToolStripMenuItem Menu()
	{
		var menu = new ToolStripMenuItem("Language") { Name = "LanguageMenu" };
		foreach (var (text, value) in new[] { ("Follow Windows", FollowWindows), ("English", English), ("Português", Portuguese) })
			menu.DropDownItems.Add(new ToolStripMenuItem(text, null, (_, _) => Select(value)) { Tag = value });
		menu.DropDownOpening += (_, _) => { foreach (ToolStripMenuItem i in menu.DropDownItems) i.Checked = (string)i.Tag == LanguageSetting.GetString(); };
		return menu;
	}

	/// <summary>Shows the open windows in a language without storing the choice.</summary>
	public static void Use(string language)
	{
		current = language;
		UIText.LanguageVersion++;
		foreach (var form in Application.OpenForms.Cast<Form>().ToList()) Apply(form);
	}

	/// <summary>A text in the language shown.</summary>
	public static string T(string text) => Translate(text, Current);

	/// <summary>The English text of an item, for the code that goes by what an item says.</summary>
	public static string Source(ToolStripItem item) => item != null && Originals.TryGetValue(item, out var o) && item.Text == o.Shown ? o.Text : item?.Text;
	/// <summary>The chosen item of a list as the code filled it, not as shown.</summary>
	public static string Source(ComboBox combo) => combo.DropDownStyle == ComboBoxStyle.DropDownList && combo.SelectedItem is string s ? s : combo.Text;

	/// <summary>A fixed text in the language shown, for the panels drawn in the scene: they pass numbers and names of objects
	/// as well, so only what the table has word for word changes.</summary>
	public static string Exact(string text) => Exact(text, Current);

	public static string Exact(string text, string language)
	{
		lock (Tables)
		{
			if (!Tables.TryGetValue(language, out var t)) Tables[language] = t = Table.Load(language);
			return t.FindExact(text);
		}
	}

	public static string Translate(string text, string language)
	{
		if (string.IsNullOrEmpty(text)) return text;
		lock (Tables)
		{
			if (!Tables.TryGetValue(language, out var t)) Tables[language] = t = Table.Load(language);
			return t.Find(text);
		}
	}

	/// <summary>A line of a technical report: "[Provisional] top: name - reason; note; note". Each part is translated on its own,
	/// also inside another one; names and numbers stay.</summary>
	public static string Report(string line) => Report(line, Current);

	public static string Report(string line, string language)
	{
		if (string.IsNullOrEmpty(line)) return line;
		lock (Tables)
		{
			if (!Tables.TryGetValue(language, out var t)) Tables[language] = t = Table.Load(language);
			return t.FindDeep(line);
		}
	}

	/// <summary>The place a part is worn in, by the game's word ("head", "outer"); a word without a translation stays.</summary>
	public static string Slot(string slot) => Slot(slot, Current);
	public static string Slot(string slot, string language) => Exact("slot " + slot, language) is var t && t != "slot " + slot ? t : slot;

	// ---- windows ------------------------------------------------------------------------------------

	public static void Apply(Control control)
	{
		Show(control);
		foreach (Control child in control.Controls) Apply(child);
	}

	static void Show(Control c)
	{
		switch (c)
		{
		case ToolStrip strip:
			Show(strip.Items);
			break;
		case ListView list:
			foreach (ColumnHeader h in list.Columns) Set(h, h.Text, t => h.Text = t);
			break;
		case DataGridView grid:
			foreach (DataGridViewColumn h in grid.Columns) Set(h, h.HeaderText, t => h.HeaderText = t);
			grid.Invalidate();
			break;
		case ComboBox combo when combo.DropDownStyle == ComboBoxStyle.DropDownList && combo.DrawMode == DrawMode.Normal && combo.DataSource == null:
			// the items stay as they are: only what is drawn changes
			if (Followed.TryAdd(combo, combo)) { combo.FormattingEnabled = true; combo.Format += (_, e) => { if (e.ListItem is string s) e.Value = T(s); }; }
			else if (combo.Items.Count > 0) { int i = combo.SelectedIndex; combo.FormattingEnabled = false; combo.FormattingEnabled = true; if (combo.SelectedIndex != i) combo.SelectedIndex = i; }
			break;
		case TextBox box:
			Set(box, box.PlaceholderText, t => box.PlaceholderText = t);
			if (MessageBoxes.TryGetValue(box, out _)) ShowMessages(box);
			break;
		case ListBox list when list.FormattingEnabled && list.DataSource == null:
			// draws again the items whose text is another one now
			for (int i = 0; i < list.Items.Count; i++) list.Items[i] = list.Items[i];
			break;
		case Form or Label or ButtonBase or GroupBox or TabPage:
			Set(c, c.Text, t => c.Text = t);
			if (Followed.TryAdd(c, c)) c.TextChanged += (_, _) => Set(c, c.Text, t => c.Text = t);
			break;
		}
		if (c.ContextMenuStrip is { } menu) Show(menu.Items);
	}

	static readonly ConditionalWeakTable<TextBox, Func<string, string>> MessageBoxes = new();

	/// <summary>Shows what the code writes in a read-only box in the language too, each line on its own;
	/// <paramref name="report"/> when the lines are those of <see cref="Report(string)"/>.</summary>
	public static void FollowMessages(TextBox box, bool report = false)
	{
		if (!MessageBoxes.TryAdd(box, report ? Report : T)) return;
		box.TextChanged += (_, _) => ShowMessages(box);
		ShowMessages(box);
	}

	/// <summary>Shows the texts of a read-only column through <paramref name="translate"/>; the cells keep what the code wrote.</summary>
	public static void FollowCells(DataGridView grid, string column, Func<string, string> translate) =>
		grid.CellFormatting += (_, e) =>
		{
			if (e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name == column && e.Value is string s) { e.Value = translate(s); e.FormattingApplied = true; }
		};

	static void ShowMessages(TextBox box)
	{
		string text = box.Text;
		if (!MessageBoxes.TryGetValue(box, out var translate)) return;
		var o = Originals.GetOrCreateValue(Tip(box)); // the box itself stands for its placeholder
		if (text != o.Shown) // written by the code: a new text, or lines added to the last one
			o.Text = !string.IsNullOrEmpty(o.Shown) && text.StartsWith(o.Shown, StringComparison.Ordinal) ? o.Text + text[o.Shown.Length..] : text;
		string to = string.Join("\r\n", (o.Text ?? "").Split("\r\n").Select(translate));
		o.Shown = to;
		if (to != text) box.Text = to;
	}

	static void Show(ToolStripItemCollection items)
	{
		foreach (ToolStripItem item in items)
		{
			if (item is ToolStripControlHost host)
			{
				if (host.Control is TextBox box) Set(box, box.PlaceholderText, t => box.PlaceholderText = t);
			}
			else
			{
				Set(item, item.Text, t => item.Text = t);
				if (Followed.TryAdd(item, item)) item.TextChanged += (_, _) => Set(item, item.Text, t => item.Text = t);
			}
			if (!string.IsNullOrEmpty(item.ToolTipText)) Set(Tip(item), item.ToolTipText, t => item.ToolTipText = t);
			if (item is ToolStripDropDownItem drop)
			{
				if (drop.HasDropDownItems) Show(drop.DropDownItems);
				// menus filled when they open
				if (!Followed.TryGetValue(drop.DropDown, out _)) { Followed.Add(drop.DropDown, drop); drop.DropDownOpened += (_, _) => Show(drop.DropDownItems); }
			}
		}
	}

	static readonly ConditionalWeakTable<object, object> Tips = new();
	static object Tip(object item) => Tips.GetValue(item, _ => new object());

	static void Set(object item, string text, Action<string> show)
	{
		if (string.IsNullOrEmpty(text)) return;
		var o = Originals.GetOrCreateValue(item);
		if (text != o.Shown) o.Text = text; // set by the code, not by us
		string to = T(o.Text);
		o.Shown = to;
		if (to != text) show(to);
	}

	// ---- tables -------------------------------------------------------------------------------------

	internal sealed class Table
	{
		readonly Dictionary<string, string> _exact = new(StringComparer.Ordinal), _starts = new(StringComparer.Ordinal), _found = new(StringComparer.Ordinal), _deep = new(StringComparer.Ordinal);
		readonly List<(Regex Text, string To)> _patterns = new();

		public static Table Load(string language)
		{
			using var s = typeof(Lang).Assembly.GetManifestResourceStream($"Languages.{language}.txt") ?? throw new FileNotFoundException("no language " + language);
			using var r = new StreamReader(s, Encoding.UTF8);
			return Parse(r.ReadToEnd());
		}

		public static Table Parse(string lines)
		{
			var t = new Table();
			var patterns = new List<(string From, string To)>();
			foreach (var line in lines.Split('\n'))
			{
				var l = line.TrimEnd('\r');
				int at = l.IndexOf(" => ", StringComparison.Ordinal);
				if (l.StartsWith('#') || at <= 0) continue;
				string from = l[..at].Replace("\\r", "\r").Replace("\\n", "\n"), to = l[(at + 4)..].Replace("\\r", "\r").Replace("\\n", "\n");
				if (from.Contains("{0}")) { patterns.Add((from, to)); continue; }
				t._exact.TryAdd(from, to);
				if (from.EndsWith(':')) t._starts.TryAdd(from, to);
			}
			// the most specific pattern first
			foreach (var (from, to) in patterns.OrderByDescending(p => Regex.Replace(p.From, @"\{\d\}", "").Length))
				t._patterns.Add((new Regex("^" + Regex.Replace(Regex.Escape(from), @"\\\{(\d)}", "(?<v$1>.*?)") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), to));
			return t;
		}

		/// <summary>Also "12 results" and "Entity : name", where only the fixed part changes.</summary>
		public string FindExact(string text)
		{
			if (string.IsNullOrEmpty(text)) return text;
			if (_exact.TryGetValue(text, out var to)) return to;
			int at = text.IndexOf(" : ", StringComparison.Ordinal);
			if (at > 0 && _exact.TryGetValue(text[..at], out to)) return to + text[at..];
			at = char.IsAsciiDigit(text[0]) ? text.IndexOf(' ') : -1;
			return at > 0 && _exact.TryGetValue(text[(at + 1)..], out to) ? text[..(at + 1)] + to : text;
		}

		public string Find(string text)
		{
			if (_exact.TryGetValue(text, out var to)) return to;
			if (text.Length > 600) return text;
			if (text.Contains('&') && _exact.TryGetValue(text.Replace("&", ""), out to)) return to; // keyboard letters belong to the English word
			if (_found.TryGetValue(text, out to)) return to;
			if (_found.Count > 4000) _found.Clear();
			return _found[text] = Match(text) ?? text;
		}

		static readonly Regex PartLine = new(@"^\[(\w+)\] ([^:]+): (.+?) - (.*)$", RegexOptions.CultureInvariant);

		/// <summary><see cref="Lang.Report(string)"/>.</summary>
		public string FindDeep(string text)
		{
			if (string.IsNullOrWhiteSpace(text)) return text;
			if (_exact.TryGetValue(text, out var to)) return to;
			if (_deep.TryGetValue(text, out to)) return to;
			if (_deep.Count > 4000) _deep.Clear();
			return _deep[text] = Deep(text);
		}

		string Deep(string text)
		{
			if (PartLine.Match(text) is { Success: true } p)
				return $"[{FindDeep(p.Groups[1].Value)}] {(_exact.TryGetValue("slot " + p.Groups[2].Value, out var slot) ? slot : p.Groups[2].Value)}: {p.Groups[3].Value} - {FindDeep(p.Groups[4].Value)}";
			if (text.Contains("; "))
			{
				// a whole line of the table with a semicolon of its own comes before its pieces
				foreach (var (pattern, whole) in _patterns)
					if (pattern.ToString().Contains(@";\ ") && pattern.Match(text) is { Success: true } m)
						return Regex.Replace(whole, @"\{(\d)\}", x => FindDeep(m.Groups["v" + x.Groups[1].Value].Value));
			}
			if (text.Contains("; ")) return string.Join("; ", text.Split("; ").Select(FindDeep));
			// a part cut out of brackets keeps their ends
			int end = text.Length, open = text.Count(c => c == '(') - text.Count(c => c == ')');
			while (open < 0 && text[end - 1] == ')') { end--; open++; }
			if (end < text.Length) return end == 0 ? text : FindDeep(text[..end]) + text[end..];
			// a fixed start first: "warning: " may stand before any line
			int at = text.IndexOf(": ", StringComparison.Ordinal);
			if (at > 0 && _starts.TryGetValue(text[..(at + 1)], out var start)) return start + " " + FindDeep(text[(at + 2)..]);
			foreach (var (pattern, to) in _patterns)
				if (pattern.Match(text) is { Success: true } m)
					return Regex.Replace(to, @"\{(\d)\}", x => FindDeep(m.Groups["v" + x.Groups[1].Value].Value));
			return text;
		}

		string Match(string text)
		{
			string core = text.Trim();
			if (core.Length > 0 && core.Length != text.Length && _exact.TryGetValue(core, out var whole)) return text.Replace(core, whole);
			foreach (var (pattern, to) in _patterns)
				if (pattern.Match(text) is { Success: true } m)
					return Regex.Replace(to, @"\{(\d)\}", x => m.Groups["v" + x.Groups[1].Value].Value);
			for (int at = text.IndexOf(": ", StringComparison.Ordinal); at > 0; at = -1)
				if (_starts.TryGetValue(text[..(at + 1)], out var start)) return start + text[(at + 1)..];
			return null;
		}
	}
}
