using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vanta.Core.Engine;

/// <summary>
/// The external folders and tools Vanta needs, shared by Vanta.exe and Vanta.Explorer.exe: the game folder
/// (kept by each <see cref="Game"/>), the SixNG dumps folder and sixng.exe. Values come from the first-run
/// setup window and are saved in Vanta.Settings.ini; the environment variables GTA6_GAME_DIR, SIXNG_DUMPS
/// and SIXNG_EXE still take precedence when they point to something that exists.
/// <para>
/// The integrations read those environment variables, so <see cref="ApplyToEnvironment"/> publishes the saved
/// values as process-level variables at startup. This class has no UI: the window is Vanta.Forms.SetupWizard.
/// </para>
/// </summary>
public static class SetupPaths
{
	public const string GameDirVariable = "GTA6_GAME_DIR";

	public const string DumpsVariable = "SIXNG_DUMPS";

	public const string SixngExeVariable = "SIXNG_EXE";

	public const string SixngDirVariable = "SIXNG_DIR";

	/// <summary>Same key as GTA6Game.DumpsFolderSetting, so existing settings files keep working.</summary>
	public static readonly Setting DumpsFolderSetting = Settings.Register("GTA6.SixngDumps", SettingType.String, string.Empty);

	public static readonly Setting SixngExeSetting = Settings.Register("GTA6.SixngExe", SettingType.String, string.Empty);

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

	public static string SixngExe => Clean(SixngExeSetting.GetString());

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
	/// A SixNG dumps folder holds at least one of: names.json, toc_*.json, shader_effects.json or a map folder.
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
		if (Directory.Exists(Path.Combine(folder, "map"))) found.Add("map");
		if (found.Count == 0)
		{
			detail = "No SixNG dump files here (expected names.json, toc_*.json, shader_effects.json or a map folder).";
			return Status.Invalid;
		}
		detail = "Found " + string.Join(", ", found) + ".";
		return Status.Ok;
	}

	/// <summary>sixng.exe must exist and be named sixng.exe. Reports whether a SixNG index (work\index) sits next to it.</summary>
	public static Status CheckSixngExe(string path, out string detail)
	{
		path = Clean(path);
		if (path.Length == 0)
		{
			detail = "Not set (optional).";
			return Status.Missing;
		}
		if (Directory.Exists(path))
		{
			detail = "This is a folder: pick the sixng.exe file itself (usually target\\release\\sixng.exe).";
			return Status.Invalid;
		}
		if (!File.Exists(path))
		{
			detail = "File not found.";
			return Status.Invalid;
		}
		if (!string.Equals(Path.GetFileName(path), "sixng.exe", StringComparison.OrdinalIgnoreCase))
		{
			detail = "This is not sixng.exe.";
			return Status.Invalid;
		}
		detail = FindIndexNear(path) != null
			? "Found, with a SixNG index (work\\index)."
			: "Found. No work\\index next to it yet: run `sixng index` once to enable the archive tree by name.";
		return Status.Ok;
	}

	/// <summary>First parent folder of sixng.exe that holds work\index, like SixngIndexTree.FindIndexDir.</summary>
	public static string FindIndexNear(string sixngExe)
	{
		string dir = Path.GetDirectoryName(Clean(sixngExe));
		for (var d = string.IsNullOrEmpty(dir) ? null : new DirectoryInfo(dir); d != null; d = d.Parent)
		{
			string p = Path.Combine(d.FullName, "work", "index");
			if (Directory.Exists(p)) return p;
		}
		return null;
	}

	/// <summary>Best guess for the dumps folder: SIXNG_DUMPS, the saved setting, else an export\sixng_dumps above the app.</summary>
	public static string DetectDumpsFolder(string startDir = null)
	{
		string env = Clean(Environment.GetEnvironmentVariable(DumpsVariable));
		if (CheckDumpsFolder(env, out _) == Status.Ok) return env;
		if (CheckDumpsFolder(DumpsFolder, out _) == Status.Ok) return DumpsFolder;
		for (var dir = new DirectoryInfo(startDir ?? AppContext.BaseDirectory); dir != null; dir = dir.Parent)
		{
			string dumps = Path.Combine(dir.FullName, "export", "sixng_dumps");
			if (CheckDumpsFolder(dumps, out _) == Status.Ok) return dumps;
		}
		return null;
	}

	/// <summary>Best guess for sixng.exe: SIXNG_EXE, the saved setting, SIXNG_DIR\target\release, else tools\SixNG next to the dumps.</summary>
	public static string DetectSixngExe(string dumpsFolder = null)
	{
		var candidates = new List<string>
		{
			Clean(Environment.GetEnvironmentVariable(SixngExeVariable)),
			SixngExe,
		};
		string sixngDir = Clean(Environment.GetEnvironmentVariable(SixngDirVariable));
		if (sixngDir.Length > 0) candidates.Add(Path.Combine(sixngDir, "target", "release", "sixng.exe"));
		dumpsFolder = Clean(dumpsFolder);
		if (dumpsFolder.Length > 0)
		{
			try
			{
				candidates.Add(Path.GetFullPath(Path.Combine(dumpsFolder, "..", "..", "tools", "SixNG", "target", "release", "sixng.exe")));
			}
			catch (Exception) { }
		}
		return candidates.FirstOrDefault(c => CheckSixngExe(c, out _) == Status.Ok);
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
		Publish(SixngExeVariable, SixngExe, e => CheckSixngExe(e, out _) == Status.Ok, applied);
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
