using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;

namespace Vanta.Forms.Utilities;

/// <summary>A short list of paths kept in one text setting, separated by a character no path can have.</summary>
public sealed class PathList
{
	private readonly Setting setting;

	private readonly int limit;

	public PathList(Setting setting, int limit)
	{
		this.setting = setting;
		this.limit = limit;
	}

	public IReadOnlyList<string> Items => Parse(setting.GetString());

	public bool Contains(string path) => Items.Contains(path, StringComparer.OrdinalIgnoreCase);

	/// <summary>Puts the path first; the oldest ones fall off the end.</summary>
	public void Add(string path) => Save(AddTo(Items, path, limit));

	public void Remove(string path) => Save(Items.Where(p => !p.Equals(path, StringComparison.OrdinalIgnoreCase)));

	public void Clear() => Save(Array.Empty<string>());

	private void Save(IEnumerable<string> paths) => setting.Set(string.Join('|', paths));

	public static IReadOnlyList<string> Parse(string text) =>
		(text ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

	public static IReadOnlyList<string> AddTo(IEnumerable<string> paths, string path, int limit) =>
		string.IsNullOrWhiteSpace(path) || path.Contains('|') ? paths.ToArray()
			: paths.Where(p => !p.Equals(path, StringComparison.OrdinalIgnoreCase)).Prepend(path).Take(limit).ToArray();
}
