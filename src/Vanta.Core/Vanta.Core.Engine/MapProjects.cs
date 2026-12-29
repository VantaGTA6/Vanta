using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vanta.Core.Engine;

/// <summary>Optional: copies of the work, for when the app ends before it is saved.</summary>
public interface IMapRecoverySession
{
	/// <summary>False while the base map is being read: a project cannot be opened yet.</summary>
	bool CanOpenProject { get; }

	/// <summary>Another object after each edit.</summary>
	object EditStamp { get; }

	/// <summary>Takes the project as it is now (editor thread). What it returns writes it to a path, on any thread, and does not count as saving.</summary>
	Action<string> TakeCopy();

	/// <summary>Opens a copy as the unsaved work of a project; <paramref name="projectPath"/> is null when it was never saved.</summary>
	void OpenCopy(string path, string projectPath);
}

/// <summary>A project opened or saved before, and where the camera was left in it.</summary>
public sealed record MapRecentProject(string Path, CameraView? View);

/// <summary>The list of recent projects, newest first.</summary>
public static class MapRecentProjects
{
	public const int Most = 8;

	private sealed record Kept(string Path, float[] At);

	public static List<MapRecentProject> Read(string text)
	{
		try
		{
			return (JsonSerializer.Deserialize<List<Kept>>(string.IsNullOrWhiteSpace(text) ? "[]" : text) ?? [])
				.Where(k => !string.IsNullOrWhiteSpace(k?.Path)).Take(Most)
				.Select(k => new MapRecentProject(k.Path, MapPlaces.ViewOf(k.At))).ToList();
		}
		catch (JsonException) { return []; }
	}

	public static string Write(IEnumerable<MapRecentProject> projects) =>
		JsonSerializer.Serialize(projects.Take(Most).Select(p => new Kept(p.Path, p.View is { } view ? MapPlaces.NumbersOf(view) : null)));

	/// <summary>Puts a project first. Without a view, the one it had stays.</summary>
	public static List<MapRecentProject> With(IReadOnlyList<MapRecentProject> projects, string path, CameraView? view)
	{
		var before = projects.FirstOrDefault(p => Same(p.Path, path));
		return projects.Where(p => !Same(p.Path, path)).Prepend(new MapRecentProject(path, view ?? before?.View)).Take(Most).ToList();
	}

	public static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Work left by an app that ended without saving. <paramref name="Project"/>: the file it belongs to, or null.</summary>
public sealed record MapRecoveryCopy(string Path, string Project, CameraView? View, DateTime Written);

/// <summary>
/// The copy of the unsaved work of this app. While the app runs it holds a lock file, so that another one open at the same
/// time does not take its copy for lost work; Windows removes the lock when the app ends, whatever the reason.
/// </summary>
public sealed class MapRecovery : IDisposable
{
	private const string CopyExtension = ".vanta-map.json", InfoExtension = ".info.json", LockExtension = ".lock";

	private sealed record Info(string Project, float[] At);

	private readonly string folder, name;
	private FileStream held;

	public MapRecovery(string folder)
	{
		this.folder = folder;
		name = Guid.NewGuid().ToString("N");
	}

	public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "Recovery");

	public string CopyPath => Path.Combine(folder, name + CopyExtension);

	public void Write(Action<string> copy, string project, CameraView? view)
	{
		Directory.CreateDirectory(folder);
		held ??= new FileStream(Path.Combine(folder, name + LockExtension), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
		File.WriteAllText(Path.Combine(folder, name + InfoExtension), JsonSerializer.Serialize(new Info(project, view is { } at ? MapPlaces.NumbersOf(at) : null)));
		copy(CopyPath);
	}

	/// <summary>The work was saved, or given up on purpose.</summary>
	public void Clear() => Discard(CopyPath);

	public void Dispose()
	{
		held?.Dispose();
		held = null;
	}

	/// <summary>Copies whose app is gone, newest first.</summary>
	public static List<MapRecoveryCopy> Find(string folder)
	{
		if (!Directory.Exists(folder))
			return [];
		var found = new List<MapRecoveryCopy>();
		foreach (string path in Directory.EnumerateFiles(folder, "*" + CopyExtension))
		{
			string start = path[..^CopyExtension.Length];
			if (IsHeld(start + LockExtension))
				continue;
			Info info = null;
			try { info = JsonSerializer.Deserialize<Info>(File.ReadAllText(start + InfoExtension)); }
			catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
			found.Add(new MapRecoveryCopy(path, string.IsNullOrWhiteSpace(info?.Project) ? null : info.Project, MapPlaces.ViewOf(info?.At), File.GetLastWriteTime(path)));
		}
		return found.OrderByDescending(c => c.Written).ToList();
	}

	public static void Discard(string copyPath)
	{
		string start = copyPath[..^CopyExtension.Length];
		foreach (string path in new[] { copyPath, copyPath + ".bak", start + InfoExtension })
		{
			try { File.Delete(path); }
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
		}
	}

	private static bool IsHeld(string path)
	{
		if (!File.Exists(path))
			return false;
		try
		{
			using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
			return false;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
	}
}
