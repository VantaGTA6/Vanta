using System.Reflection;

namespace Vanta.Forms;

/// <summary>The version of the running app. Explorer and World Editor are released apart, so each window says its own.</summary>
public static class AppVersion
{
	/// <summary>What a build has when nobody gave it a version (see the project files of the two apps).</summary>
	public const string Unreleased = "0.0.0-dev";

	/// <summary>The title of the main window: the name of the app, and the version when it is a release.</summary>
	public static string Title(string app)
	{
		return Title(app, Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
	}

	public static string Title(string app, string version)
	{
		version = version?.Split('+')[0].Trim();
		return string.IsNullOrEmpty(version) || version == Unreleased ? app : app + " " + version;
	}
}
