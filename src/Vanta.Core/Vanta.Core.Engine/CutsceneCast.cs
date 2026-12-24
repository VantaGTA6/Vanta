using System;
using System.Collections.Generic;
using System.Linq;

namespace Vanta.Core.Engine;

/// <summary>Finds the ped that plays a cutscene part. Clips name people by a short cast name (lucia, andres, petranavarro).</summary>
public static class CutsceneCast
{
	private const string Woman = "player_story000_00", Man = "player_story000_01";
	private static readonly string[] Prefixes = { "cs_", "hc_cs_", "hc_" };

	/// <summary>
	/// The ped of <paramref name="cast"/> among <paramref name="peds"/>. When no single ped has that name, one of the
	/// protagonists stands in and <c>StandIn</c> is true. Null when not even that is available.
	/// </summary>
	public static (string Model, bool StandIn)? Find(string cast, bool woman, IReadOnlyCollection<string> peds)
	{
		string Has(string model) => peds.FirstOrDefault(p => p.Equals(model, StringComparison.OrdinalIgnoreCase));
		cast = (cast ?? "").Trim();
		string last = cast.Split('_').Last();
		string hit = last.Equals("lucia", StringComparison.OrdinalIgnoreCase) ? Has(Woman)
			: last.Equals("jason", StringComparison.OrdinalIgnoreCase) ? Has(Man) : null;
		hit ??= Has(cast) ?? Named(cast, peds);
		if (hit != null) return (hit, false);
		hit = Has(woman ? Woman : Man);
		return hit == null ? null : (hit, true);
	}

	private static string Named(string cast, IReadOnlyCollection<string> peds)
	{
		string key = Compact(cast);
		if (key.Length == 0) return null;
		foreach (string prefix in Prefixes)
			if (peds.FirstOrDefault(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Compact(p[prefix.Length..]) == key) is { } whole)
				return whole;
		// A first or last name is enough only when a single ped has it.
		var partial = peds.Where(p => Prefixes.FirstOrDefault(x => p.StartsWith(x, StringComparison.OrdinalIgnoreCase)) is { } prefix
			&& p[prefix.Length..].Split('_') is var words && (Compact(words[0]) == key || Compact(words[^1]) == key)).Take(2).ToList();
		return partial.Count == 1 ? partial[0] : null;
	}

	private static string Compact(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();
}
