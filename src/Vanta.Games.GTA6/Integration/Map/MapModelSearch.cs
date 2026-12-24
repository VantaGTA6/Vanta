using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Search in the names of the map's models: every word has to be there, in any order.</summary>
internal static class MapModelSearch
{
    private static readonly char[] Separators = [' ', '\t', ',', ';'];

    /// <param name="models">Sorted by name.</param>
    /// <param name="total">How many models match, shown or not.</param>
    public static List<MapEditAsset> Find(IReadOnlyList<MapEditAsset> models, string query, int limit, out int total)
    {
        var words = (query ?? "").Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var ranks = new List<MapEditAsset>[Ranks];
        total = 0;
        foreach (var model in models)
        {
            if (!Array.TrueForAll(words, word => model.Name.Contains(word, StringComparison.OrdinalIgnoreCase)
                || model.ModelId.Contains(word, StringComparison.OrdinalIgnoreCase)))
                continue;
            total++;
            var rank = ranks[Rank(model.Name, words)] ??= new();
            if (rank.Count < limit)
                rank.Add(model);
        }
        return ranks.Where(rank => rank != null).SelectMany(rank => rank).Take(Math.Max(0, limit)).ToList();
    }

    private const int Ranks = 4;

    /// <summary>Names that begin with the search first, or props when there is none; models made to be seen from afar last.</summary>
    private static int Rank(string name, string[] words)
    {
        bool begins = name.StartsWith(words.Length > 0 ? words[0] : "prop_", StringComparison.OrdinalIgnoreCase);
        return (IsDistant(name) ? 2 : 0) + (begins ? 0 : 1);
    }

    internal static bool IsDistant(string name) => name.Contains("lod", StringComparison.OrdinalIgnoreCase)
        && name.Split('_').Any(part => part.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').EndsWith("lod", StringComparison.OrdinalIgnoreCase));
}
