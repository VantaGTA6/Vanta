using System.IO;
using System.Numerics;

namespace Vanta.Core.Engine;

public abstract class Game
{
	public FileManager FileManager;

	public PrefabManager PrefabManager;

	public abstract string Name { get; }

	public abstract string ShortName { get; }

	public virtual string GameFolder { get; set; }

	public virtual string GamePathPrefix => null;

	public virtual bool GameFolderOk => CheckGameFolder(GameFolder);

	public virtual bool RequiresGameFolder => false;

	public virtual bool Enabled { get; set; } = true;

	public virtual bool EnableMapView => false;

	public virtual FileTypeIcon Icon => FileTypeIcon.Hotdog;

	public virtual string HashAlgorithm => "None";

	public virtual bool CheckGameFolder(string folder)
	{
		if (!RequiresGameFolder)
		{
			return true;
		}
		return Directory.Exists(folder);
	}

	public virtual bool AutoDetectGameFolder(out string source)
	{
		source = null;
		return false;
	}

	public virtual FileManager CreateFileManager()
	{
		return null;
	}

	public virtual FileManager GetFileManager(bool initOnCreate = true)
	{
		if (FileManager == null)
		{
			FileManager = CreateFileManager();
			if (initOnCreate && FileManager != null)
			{
				long started = System.Diagnostics.Stopwatch.GetTimestamp();
				if (!FileManager.Init())
				{
					return null;
				}
				FileManager.Clear();
				FileManager.InitArchives();
				VantaBench.RecordPhase($"{Name}.archive_index", System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
			}
		}
		return FileManager;
	}

	public virtual PrefabManager CreatePrefabManager()
	{
		return null;
	}

	public virtual PrefabManager GetPrefabManager(bool initOnCreate = true)
	{
		if (PrefabManager == null)
		{
			PrefabManager = CreatePrefabManager();
			if (initOnCreate && PrefabManager != null && !PrefabManager.Init())
			{
				return null;
			}
		}
		return PrefabManager;
	}

	public virtual Scene GetScene(SceneManager sceneMan)
	{
		Level mapLevel = GetMapLevel();
		Scene scene = Scenes.CreateEarthScene(sceneMan, null, mapLevel, PlayerUICreateOptions.All);
		scene.Camera.FollowEntity.Position = mapLevel?.DefaultSpawnPoint ?? Vector3.Zero;
		scene.Game = this;
		return scene;
	}

	public virtual Level GetMapLevel()
	{
		return null;
	}

	public virtual Setting[] GetMapSettings()
	{
		return null;
	}

	public virtual ProjectTool[] GetProjectTools()
	{
		return null;
	}

	/// <summary>Data built once from the game files (shown and built by the setup window), or null.</summary>
	public virtual GameIndexer Indexer => null;

	public virtual string[] GetProjectFileLoadOrder()
	{
		return null;
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
