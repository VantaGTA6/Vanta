#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace Vanta.Games.GTA6.Integration.Script;

/// <summary>
/// Where the user's own script name tables live (natives, built-in methods, module names): a local folder next to the
/// learned-name cache, never in the repository. <c>VANTA_GTA6_SCRIPT_TABLES</c> overrides it.
/// </summary>
public static class ScriptTables
{
    public static string Folder =>
        Environment.GetEnvironmentVariable("VANTA_GTA6_SCRIPT_TABLES") is { Length: > 0 } p ? p
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "GTA6", "Names");

    /// <summary>The lines of an optional file; none when it is missing or can't be read.</summary>
    public static IEnumerable<string> ReadLines(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }
}
