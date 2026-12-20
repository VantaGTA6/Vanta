using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>One localized string: label hash, label name when known, text.</summary>
public sealed record StringTableRow(uint Hash, string Label, string Text);

/// <summary>A table of localized strings read by a game plugin (see <see cref="FileManager.LoadStringTables"/>).</summary>
public sealed class StringTable
{
	public string Name { get; init; } = "";

	public List<StringTableRow> Rows { get; init; } = new List<StringTableRow>();
}

/// <summary>CSV and JSON export of string tables (UTF-8).</summary>
public static class StringTableExport
{
	/// <summary>CSV with a header row: table,hash,label,text. Fields are quoted when they hold a comma, quote or line break.</summary>
	public static string ToCsv(IEnumerable<StringTable> tables)
	{
		var sb = new System.Text.StringBuilder("table,hash,label,text\r\n");
		foreach (var t in tables)
			foreach (var r in t.Rows)
				sb.Append(Csv(t.Name)).Append(',').Append(r.Hash.ToString("x8")).Append(',').Append(Csv(r.Label ?? "")).Append(',').Append(Csv(r.Text ?? "")).Append("\r\n");
		return sb.ToString();
	}

	static string Csv(string s) =>
		s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

	/// <summary>JSON: {"tables":[{"name":..,"strings":[{"hash":"8 hex","label":..or null,"text":..}]}]}.</summary>
	public static string ToJson(IEnumerable<StringTable> tables)
	{
		using var ms = new System.IO.MemoryStream();
		using (var w = new System.Text.Json.Utf8JsonWriter(ms, new System.Text.Json.JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
		{
			w.WriteStartObject();
			w.WriteStartArray("tables");
			foreach (var t in tables)
			{
				w.WriteStartObject();
				w.WriteString("name", t.Name);
				w.WriteStartArray("strings");
				foreach (var r in t.Rows)
				{
					w.WriteStartObject();
					w.WriteString("hash", r.Hash.ToString("x8"));
					if (r.Label != null) w.WriteString("label", r.Label);
					else w.WriteNull("label");
					w.WriteString("text", r.Text);
					w.WriteEndObject();
				}
				w.WriteEndArray();
				w.WriteEndObject();
			}
			w.WriteEndArray();
			w.WriteEndObject();
		}
		return System.Text.Encoding.UTF8.GetString(ms.ToArray());
	}
}
