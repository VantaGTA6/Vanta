using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vanta.Core.Engine;

/// <summary>
/// The folders Vanta needs, shared by Vanta.exe and Vanta.Explorer.exe: the game folder (kept by each
/// <see cref="Game"/>) and, optionally, a folder of imported dumps (data built by another tool; Vanta builds its own
/// index from the game files, see <see cref="GameIndexer"/>, and reads imported dumps only for what it cannot build).
/// Values come from the setup window and are saved in Vanta.Settings.ini; the environment variables GTA6_GAME_DIR and
/// SIXNG_DUMPS still take precedence when they point to something that exists.
/// <para>
/// The integrations read those environment variables, so <see cref="ApplyToEnvironment"/> publishes the saved
/// values as process-level variables at startup. This class has no UI: the window is Vanta.Forms.SetupWizard.
/// </para>
/// </summary>
public static class SetupPaths
{
	public const string GameDirVariable = "GTA6_GAME_DIR";

	public const string DumpsVariable = "SIXNG_DUMPS";

	/// <summary>Same key as GTA6Game.DumpsFolderSetting, so existing settings files keep working.</summary>
	public static readonly Setting DumpsFolderSetting = Settings.Register("GTA6.SixngDumps", SettingType.String, string.Empty);

	/// <summary>True once the setup window was completed (or dismissed with a valid game folder).</summary>
	public static readonly Setting SetupDoneSetting = Settings.Register("Vanta.SetupDone", SettingType.Bool, false);

	public enum Status
	{
		/// <summary>Nothing set. Fine for the optional entries.</summary>
		Missing,
		Ok,
		Invalid,
	}

	public static string DumpsFolder => Clean(DumpsFolderSetting.GetString());

	public static bool SetupDone => SetupDoneSetting.GetBool();

	/// <summary>Trims spaces, quotes and trailing separators from a typed or pasted path.</summary>
	public static string Clean(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return string.Empty;
		}
		string p = path.Trim().Trim('"').Trim();
		if (p.Length > 3)
		{
			p = p.TrimEnd('\\', '/');
		}
		return p;
	}

	/// <summary>
	/// An imported dumps folder holds at least one of: names.json, toc_*.json, shader_effects.json, an index folder or a map folder.
	/// </summary>
	public static Status CheckDumpsFolder(string folder, out string detail)
	{
		folder = Clean(folder);
		if (folder.Length == 0)
		{
			detail = "Not set (optional).";
			return Status.Missing;
		}
		if (!Directory.Exists(folder))
		{
			detail = "Folder not found.";
			return Status.Invalid;
		}
		var found = new List<string>();
		if (File.Exists(Path.Combine(folder, "names.json"))) found.Add("names.json");
		int tocs = SafeCount(folder, "toc_*.json");
		if (tocs > 0) found.Add(tocs == 1 ? "1 TOC file" : tocs + " TOC files");
		if (File.Exists(Path.Combine(folder, "shader_effects.json"))) found.Add("shader_effects.json");
		if (Directory.Exists(Path.Combine(folder, "index"))) found.Add("index");
		if (Directory.Exists(Path.Combine(folder, "map"))) found.Add("map");
		if (found.Count == 0)
		{
			detail = "No dump files here (expected names.json, toc_*.json, shader_effects.json, an index or a map folder).";
			return Status.Invalid;
		}
		detail = "Found " + string.Join(", ", found) + ".";
		return Status.Ok;
	}

	/// <summary>The imported dumps folder when one is configured: SIXNG_DUMPS, else the saved setting. Never guessed.</summary>
	public static string DetectDumpsFolder()
	{
		string env = Clean(Environment.GetEnvironmentVariable(DumpsVariable));
		if (CheckDumpsFolder(env, out _) == Status.Ok) return env;
		if (CheckDumpsFolder(DumpsFolder, out _) == Status.Ok) return DumpsFolder;
		return null;
	}

	/// <summary>
	/// Publishes the saved paths as process environment variables for the integrations. A variable that is
	/// already set to an existing path is left alone (it wins); a missing or stale one is replaced by the
	/// saved value when that value is valid. Returns the names of the variables set.
	/// </summary>
	public static IReadOnlyList<string> ApplyToEnvironment(string gameFolder)
	{
		var applied = new List<string>();
		Publish(GameDirVariable, Clean(gameFolder), Directory.Exists, applied);
		Publish(DumpsVariable, DumpsFolder, d => CheckDumpsFolder(d, out _) == Status.Ok, applied);
		return applied;
	}

	/// <summary>The environment variable value when it is set and points to something that exists, else null.</summary>
	public static string EnvironmentOverride(string variable)
	{
		string v = Clean(Environment.GetEnvironmentVariable(variable));
		return v.Length > 0 && (Directory.Exists(v) || File.Exists(v)) ? v : null;
	}

	private static void Publish(string variable, string value, Func<string, bool> valid, List<string> applied)
	{
		if (EnvironmentOverride(variable) != null) return;
		if (string.IsNullOrEmpty(value) || !valid(value)) return;
		Environment.SetEnvironmentVariable(variable, value);
		applied.Add(variable);
	}

	private static int SafeCount(string folder, string pattern)
	{
		try
		{
			return Directory.EnumerateFiles(folder, pattern, SearchOption.TopDirectoryOnly).Count();
		}
		catch (Exception)
		{
			return 0;
		}
	}
}
