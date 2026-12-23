using System;
using System.IO;
using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Setup;

/// <summary>Checks of the first-run setup paths (no game files needed: everything is made in a temp folder).</summary>
public sealed class SetupPathsTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "vanta-setup-" + Guid.NewGuid().ToString("N"));

	public SetupPathsTests() => Directory.CreateDirectory(_dir);

	public void Dispose()
	{
		try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
	}

	[Theory]
	[InlineData(null, "")]
	[InlineData("  \"C:\\Games\\GTA VI\\\"  ", "C:\\Games\\GTA VI")]
	[InlineData("C:\\", "C:\\")]
	[InlineData("D:/dumps/", "D:/dumps")]
	public void Clean_TrimsQuotesSpacesAndTrailingSeparators(string input, string expected) =>
		Assert.Equal(expected, SetupPaths.Clean(input));

	[Fact]
	public void DumpsFolder_EmptyIsMissing_UnknownIsInvalid()
	{
		Assert.Equal(SetupPaths.Status.Missing, SetupPaths.CheckDumpsFolder("", out _));
		Assert.Equal(SetupPaths.Status.Invalid, SetupPaths.CheckDumpsFolder(Path.Combine(_dir, "nope"), out _));
		Assert.Equal(SetupPaths.Status.Invalid, SetupPaths.CheckDumpsFolder(_dir, out string detail));
		Assert.Contains("names.json", detail);
	}

	[Theory]
	[InlineData("names.json")]
	[InlineData("toc_common.json")]
	[InlineData("shader_effects.json")]
	public void DumpsFolder_AnyDumpMarkerIsOk(string marker)
	{
		File.WriteAllText(Path.Combine(_dir, marker), "{}");
		Assert.Equal(SetupPaths.Status.Ok, SetupPaths.CheckDumpsFolder(_dir, out _));
	}

	[Fact]
	public void DumpsFolder_MapFolderIsOk()
	{
		Directory.CreateDirectory(Path.Combine(_dir, "map"));
		Assert.Equal(SetupPaths.Status.Ok, SetupPaths.CheckDumpsFolder(_dir, out string detail));
		Assert.Contains("map", detail);
	}

	[Fact]
	public void DetectDumpsFolder_NeverGuessesFromTheAppLocation()
	{
		string dumps = Directory.CreateDirectory(Path.Combine(_dir, "export", "sixng_dumps")).FullName;
		File.WriteAllText(Path.Combine(dumps, "names.json"), "{}");
		WithVariables(() =>
		{
			string saved = SetupPaths.DumpsFolderSetting.GetString();
			try
			{
				SetupPaths.DumpsFolderSetting.Set(string.Empty);
				Assert.Null(SetupPaths.DetectDumpsFolder());
				SetupPaths.DumpsFolderSetting.Set(dumps);
				Assert.Equal(dumps, SetupPaths.DetectDumpsFolder());
			}
			finally
			{
				SetupPaths.DumpsFolderSetting.Set(saved);
			}
		});
	}

	[Fact]
	public void ApplyToEnvironment_PublishesSavedPaths_ButKeepsExistingVariables()
	{
		string dumps = Directory.CreateDirectory(Path.Combine(_dir, "dumps")).FullName;
		File.WriteAllText(Path.Combine(dumps, "names.json"), "{}");
		string game = Directory.CreateDirectory(Path.Combine(_dir, "game")).FullName;
		string other = Directory.CreateDirectory(Path.Combine(_dir, "other-dumps")).FullName;

		WithVariables(() =>
		{
			string savedDumps = SetupPaths.DumpsFolderSetting.GetString();
			try
			{
				SetupPaths.DumpsFolderSetting.Set(dumps);
				Environment.SetEnvironmentVariable(SetupPaths.DumpsVariable, other); // set and existing: wins

				var applied = SetupPaths.ApplyToEnvironment(game);

				Assert.Equal(other, Environment.GetEnvironmentVariable(SetupPaths.DumpsVariable));
				Assert.Equal(game, Environment.GetEnvironmentVariable(SetupPaths.GameDirVariable));
				Assert.DoesNotContain(SetupPaths.DumpsVariable, applied);
				Assert.Contains(SetupPaths.GameDirVariable, applied);
			}
			finally
			{
				SetupPaths.DumpsFolderSetting.Set(savedDumps);
			}
		});
	}

	/// <summary>Runs with GTA6_GAME_DIR and SIXNG_DUMPS cleared, then restores them.</summary>
	private static void WithVariables(Action action)
	{
		string[] names = { SetupPaths.GameDirVariable, SetupPaths.DumpsVariable };
		var saved = new string[names.Length];
		for (int i = 0; i < names.Length; i++)
		{
			saved[i] = Environment.GetEnvironmentVariable(names[i]);
			Environment.SetEnvironmentVariable(names[i], null);
		}
		try
		{
			action();
		}
		finally
		{
			for (int i = 0; i < names.Length; i++)
			{
				Environment.SetEnvironmentVariable(names[i], saved[i]);
			}
		}
	}
}
