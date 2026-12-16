namespace Vanta.Core.Engine;

public abstract class PrefabManager
{
	public Game Game;

	public abstract bool Init();

	public abstract string[] GetTypeList();

	public abstract string[] GetPrefabList(string type);

	public abstract Prefab GetPrefab(string type, string id);
}
