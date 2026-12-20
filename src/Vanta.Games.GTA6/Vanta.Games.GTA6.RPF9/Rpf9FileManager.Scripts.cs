using System;
using System.Collections.Generic;
using System.IO;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Script;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Compiled scripts (<c>.zscript</c>, resource type 89) for the Explorer's Script Viewer.</summary>
public partial class Rpf9FileManager
{
	public override ScriptDocument LoadScript(GameArchiveFileInfo file, byte[] data = null)
	{
		byte[] bytes = Gta6ScriptReport.Unwrap(data);
		if (bytes == null && file is Rpf9FileEntry entry)
		{
			bytes = Gta6ScriptReport.Unwrap(ReadRawEntry(file)) ?? ReadScriptResource(entry);
			if (bytes == null && entry.IsEncrypted && IsScriptName(file.Name))
				throw new InvalidDataException($"{file.Name} is stored encrypted in its archive. Vanta does not decrypt archives: " +
					"open a copy extracted by another tool (Tools > Scripts... > Open files).");
		}
		if (bytes == null && file != null && file.Archive == null && !string.IsNullOrEmpty(file.Path) && File.Exists(file.Path) && data == null)
			bytes = Gta6ScriptReport.Unwrap(File.ReadAllBytes(file.Path));
		if (bytes == null)
			return null;
		var script = Gta6Script.Load(bytes);
		var names = new Gta6ScriptNames(SiblingNames(file));
		return Gta6ScriptReport.Build(script, file?.Name ?? "script", names, SiblingImports(file));
	}

	public override string ScriptTablesFolder => ScriptTables.Folder;

	public override int AddScriptNativesSource(string path) => Gta6ScriptNatives.AddSource(path);

	static bool IsScriptName(string name) => name != null && name.EndsWith(".zscript", StringComparison.OrdinalIgnoreCase);

	/// <summary>An archive resource of a script, read from its zlib streams (at the entry offset or 0x10 after it).</summary>
	static byte[] ReadScriptResource(Rpf9FileEntry entry)
	{
		if (entry.Archive is not Rpf9File archive)
			return null;
		foreach (long off in new[] { (long)entry.Offset, (long)entry.Offset + 0x10 })
		{
			try
			{
				var b = ClipDictionaryLoader.ReadResourceBytes(archive.GetPhysicalFilePath(), archive.StartPos + off, false, entry.Size > 0 ? entry.Size : 0);
				if (b != null && Gta6Script.HasSignature(b))
					return b;
			}
			catch (Exception ex) when (ex is IOException or InvalidDataException)
			{
			}
		}
		return null;
	}

	/// <summary>For a loose file: the names of the other files in its folder (a module is named by its file name).</summary>
	static IEnumerable<string> SiblingNames(GameArchiveFileInfo file)
	{
		string dir = LooseFolder(file);
		if (dir == null)
			yield break;
		foreach (var path in SafeFiles(dir))
			yield return Path.GetFileName(path);
	}

	/// <summary>For a loose file: imported modules found next to it, by the joaat of their file name without extension.</summary>
	static Func<uint, Gta6Script> SiblingImports(GameArchiveFileInfo file)
	{
		string dir = LooseFolder(file);
		if (dir == null)
			return null;
		Dictionary<uint, string> byHash = null;
		return hash =>
		{
			if (byHash == null)
			{
				byHash = new Dictionary<uint, string>();
				foreach (var path in SafeFiles(dir))
					byHash.TryAdd(NameHash.Joaat(Path.GetFileNameWithoutExtension(path)), path);
			}
			if (!byHash.TryGetValue(hash, out var p))
				return null;
			try
			{
				var b = Gta6ScriptReport.Unwrap(File.ReadAllBytes(p));
				return b == null ? null : Gta6Script.Load(b);
			}
			catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				return null;
			}
		};
	}

	static string LooseFolder(GameArchiveFileInfo file) =>
		file != null && file.Archive == null && !string.IsNullOrEmpty(file.Path) && File.Exists(file.Path) ? Path.GetDirectoryName(file.Path) : null;

	static IEnumerable<string> SafeFiles(string dir)
	{
		try
		{
			return Directory.GetFiles(dir);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return Array.Empty<string>();
		}
	}
}
