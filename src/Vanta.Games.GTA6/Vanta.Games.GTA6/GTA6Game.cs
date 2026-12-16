using System.IO;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

public class GTA6Game : Game, ILocalPedWardrobeProvider, ILocalParticlePreviewProvider, ILocalPropPreviewProvider
{
	public static Setting GameFolderSetting = Settings.Register("GTA6.GameFolder", SettingType.String, string.Empty);

	public static Setting DumpsFolderSetting = Settings.Register("GTA6.SixngDumps", SettingType.String, string.Empty);

	public static Setting TocTreeSetting = Settings.Register("GTA6.TocTree", SettingType.Bool, false);

	/// <summary>Pasta dos dumps do SixNG: a variavel SIXNG_DUMPS vence a Setting.</summary>
	public static string DumpsFolder
	{
		get
		{
			string env = System.Environment.GetEnvironmentVariable("SIXNG_DUMPS");
			if (Directory.Exists(env)) return env;
			string configured = DumpsFolderSetting.GetString();
			if (Directory.Exists(configured)) return configured;
			for (var dir = new DirectoryInfo(System.AppContext.BaseDirectory); dir != null; dir = dir.Parent)
			{
				string dumps = Path.Combine(dir.FullName, "export", "sixng_dumps");
				if (Directory.Exists(dumps)) return dumps;
			}
			return configured;
		}
	}

	public static Setting GameEnabledSetting = Settings.Register("GTA6.Enabled", SettingType.Bool, true);

	public override string Name => "Grand Theft Auto VI";

	public override string ShortName => "GTA6";

	/// <summary>
	/// True when running against an Xbox Series / console build (enables Scarlett GPU texture detiling
	/// and RPF9 zlib carving fallback). Automatically false when a PC executable (GTA6.exe / PlayGTA6.exe) is present.
	/// </summary>
	public bool IsConsoleBuild
	{
		get
		{
			string folder = GameFolder;
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
				return true;
			if (File.Exists(Path.Combine(folder, "GTA6.exe")) || File.Exists(Path.Combine(folder, "PlayGTA6.exe")))
				return false;
			return File.Exists(Path.Combine(folder, "game_scarlett_master.exe")) || true;
		}
	}

	public override string GameFolder
	{
		get => GameFolderSetting.GetString();
		set => GameFolderSetting.Set(value);
	}

	public override string GamePathPrefix => "GTA6\\";

	public override bool RequiresGameFolder => true;

	public override bool Enabled
	{
		get => GameEnabledSetting.GetBool();
		set => GameEnabledSetting.Set(value);
	}

	public override bool EnableMapView => true;

	public override FileTypeIcon Icon => FileTypeIcon.Library;

	public override string HashAlgorithm => "Jenkins";

	public override bool CheckGameFolder(string folder)
	{
		if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
		{
			return false;
		}
		return File.Exists(Path.Combine(folder, "GTA6.exe"))
			|| File.Exists(Path.Combine(folder, "PlayGTA6.exe"))
			|| File.Exists(Path.Combine(folder, "game_scarlett_master.exe"))
			|| File.Exists(Path.Combine(folder, "common.rpf"));
	}

	public override bool AutoDetectGameFolder(out string source)
	{
		string envPath = System.Environment.GetEnvironmentVariable("GTA6_GAME_DIR");
		if (!string.IsNullOrEmpty(envPath) && CheckGameFolder(envPath))
		{
			source = envPath;
			return true;
		}
		source = null;
		return false;
	}

	public override FileManager CreateFileManager()
	{
		var manager = new Rpf9FileManager(this);
		Vanta.Games.GTA6.Integration.Integrations.RegisterAll(manager, DumpsFolder, GameFolder, TocTreeSetting.GetBool());
		return manager;
	}

	public (PiecePack Pack, FileManager Manager) ReadLocalPed(string path) =>
		(LocalPedPreview.Read(path), new Rpf9FileManager(this));

	public (PiecePack Pack, FileManager Manager, LocalPedClothingVariant[] Variants) ReadLocalPedWardrobe(string path)
	{
		var (pack, variants) = LocalPedPreview.ReadWardrobe(path);
		return (pack, new Rpf9FileManager(this), variants);
	}

	public (PiecePack Pack, FileManager Manager, System.Func<Entity, Animator> Factory) ReadLocalParticle(string path)
	{
		var (pack, factory) = Vanta.Games.GTA6.Integration.Physics.LocalParticlePreview.Read(path);
		return (pack, new Rpf9FileManager(this), factory);
	}

	public (PiecePack Pack, FileManager Manager) ReadLocalProp(string path) =>
		(LocalPropPreview.Read(path), new Rpf9FileManager(this));

	public override Level GetMapLevel()
	{
		return new GTA6Map(this);
	}

	public override Setting[] GetMapSettings()
	{
		return new Setting[]
		{
			GTA6Map.EnabledSetting,
			GTA6Map.StartPositionSetting,
			GTA6Map.RadiusCellsSetting,
			GTA6Map.MaxDrawDistanceSetting,
			GTA6Map.LoadTexturesSetting,
			GTA6Map.MaxLoadsPerUpdateSetting
		};
	}
}
