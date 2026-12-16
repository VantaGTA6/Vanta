namespace Vanta.Core.Engine;

public abstract class Prefab
{
	public string Name;

	public string Type;

	public PrefabSlot[] Slots;

	public bool CanSpawn;

	public float ThumbnailRotation;

	public abstract Entity CreateInstance(bool preview, string preset);
}
