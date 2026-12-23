using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vanta.Core.Utilities;

/// <summary>What a query can ask about one file. Numbers are null when the file has none, so "width:" never matches a sound.</summary>
public interface ISearchableFile
{
	string Name { get; }

	string Path { get; }

	/// <summary>model, image, audio, animation, video, script, text, metadata, collision, archive, folder or file.</summary>
	string Kind { get; }

	/// <summary>File extension and, for a texture, its pixel format; separated by spaces.</summary>
	string Format { get; }

	string Hash { get; }

	long? Size { get; }

	int? Width { get; }

	int? Height { get; }

	int? Mips { get; }
}

/// <summary>
/// The Explorer's search text: words and "quoted phrases" that must all match, with * and ? as wildcards, a leading - to exclude,
/// and the filters type: format: name: path: hash: size: width: height: mips: (numbers take >= &lt;= > &lt; = and sizes take kb, mb, gb).
/// </summary>
public sealed class FileSearchQuery
{
	private sealed class Term
	{
		public readonly string Field;

		public readonly string Value;

		public readonly bool Exclude;

		public readonly bool Unfinished;

		private readonly Regex wildcard;

		private readonly string op;

		private readonly double number = double.NaN;

		public Term(string field, string value, bool exclude)
		{
			Field = field;
			Value = value;
			Exclude = exclude;
			if (NumberFields.Contains(field))
			{
				(op, number) = ParseNumber(value);
				Unfinished = double.IsNaN(number);
			}
			else if (value.Contains('*') || value.Contains('?'))
			{
				wildcard = new Regex(Regex.Escape(value).Replace("\\*", ".*").Replace("\\?", "."),
					RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
			}
		}

		public bool Contains(string source) => source != null && (wildcard?.IsMatch(source) ?? source.Contains(Value, StringComparison.OrdinalIgnoreCase));

		public bool Compare(long? actual) => actual is { } n && op switch
		{
			">=" => n >= number,
			"<=" => n <= number,
			">" => n > number,
			"<" => n < number,
			_ => n == number,
		};
	}

	private static readonly HashSet<string> NumberFields = new() { "size", "width", "height", "mips" };

	private static readonly Dictionary<string, string> Fields = new(StringComparer.OrdinalIgnoreCase)
	{
		["type"] = "type", ["kind"] = "type", ["format"] = "format", ["ext"] = "format", ["name"] = "name",
		["path"] = "path", ["source"] = "path", ["archive"] = "path", ["hash"] = "hash", ["size"] = "size",
		["width"] = "width", ["w"] = "width", ["height"] = "height", ["h"] = "height", ["mips"] = "mips",
	};

	private readonly Term[] terms;

	private FileSearchQuery(Term[] terms) => this.terms = terms;

	/// <summary>True when nothing was asked, for example an empty box or a filter still being typed ("size:>").</summary>
	public bool IsEmpty => terms.Length == 0;

	public static FileSearchQuery Parse(string text)
	{
		var terms = new List<Term>();
		foreach (Match match in Regex.Matches(text ?? "", "(?:[^\\s\"]|\"[^\"]*\"?)+"))
		{
			string token = match.Value;
			bool exclude = token.Length > 1 && token[0] == '-';
			if (exclude) token = token[1..];
			int colon = token.IndexOf(':');
			string field = "";
			// Anything before a colon that is not a filter is part of the word itself.
			if (colon > 0 && Fields.TryGetValue(token[..colon], out string known))
			{
				field = known;
				token = token[(colon + 1)..];
			}
			string value = token.Replace("\"", "");
			if (field == "format") value = value.TrimStart('.');
			if (field == "hash" && value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) value = value[2..];
			if (value.Length == 0) continue;
			var term = new Term(field, value, exclude);
			if (!term.Unfinished) terms.Add(term);
		}
		return new FileSearchQuery(terms.ToArray());
	}

	public bool Matches(ISearchableFile file)
	{
		foreach (Term term in terms)
		{
			bool match = term.Field switch
			{
				"type" => TypeMatches(file.Kind, term.Value),
				"format" => term.Contains(file.Format),
				"path" => term.Contains(file.Path),
				"hash" => term.Contains(file.Hash),
				"size" => term.Compare(file.Size),
				"width" => term.Compare(file.Width),
				"height" => term.Compare(file.Height),
				"mips" => term.Compare(file.Mips),
				_ => term.Contains(file.Name),
			};
			if (match == term.Exclude) return false;
		}
		return true;
	}

	public static bool TypeMatches(string kind, string value) => value.ToLowerInvariant() switch
	{
		"all" or "any" => true,
		"image" or "images" or "texture" or "textures" => kind == "image",
		"model" or "models" => kind == "model",
		"audio" or "sound" or "sounds" => kind == "audio",
		"animation" or "animations" or "clip" or "clips" => kind == "animation",
		"video" or "videos" or "movie" or "movies" => kind == "video",
		"script" or "scripts" => kind == "script",
		"text" or "texts" => kind == "text",
		"metadata" or "meta" or "xml" => kind == "metadata",
		"collision" or "collisions" => kind == "collision",
		"archive" or "archives" => kind == "archive",
		"folder" or "folders" => kind == "folder",
		"file" or "files" => kind is not ("folder" or "archive"),
		_ => false,
	};

	private static (string Op, double Value) ParseNumber(string text)
	{
		string op = new[] { ">=", "<=", ">", "<", "=" }.FirstOrDefault(text.StartsWith) ?? "";
		string value = text[op.Length..].ToLowerInvariant();
		double scale = 1;
		foreach (string suffix in new[] { "gb", "mb", "kb", "g", "m", "k", "b" })
		{
			if (!value.EndsWith(suffix, StringComparison.Ordinal)) continue;
			scale = suffix[0] switch { 'g' => 1L << 30, 'm' => 1 << 20, 'k' => 1 << 10, _ => 1 };
			value = value[..^suffix.Length];
			break;
		}
		// Both 1.5mb and 1,5mb: the list itself shows sizes the way Windows writes them.
		return double.TryParse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double parsed)
			? (op, parsed * scale) : (op, double.NaN);
	}
}
