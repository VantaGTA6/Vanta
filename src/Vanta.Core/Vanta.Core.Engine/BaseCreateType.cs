namespace Vanta.Core.Engine;

public struct BaseCreateType(string name, string mode, bool isInstanced, bool needsAsset, bool needsTransform)
{
	public string Name = name;

	public string Mode = mode;

	public bool IsInstanced = isInstanced;

	public bool NeedsAsset = needsAsset;

	public bool NeedsTransform = needsTransform;

	public static BaseCreateType Entity = new BaseCreateType("Entity", "Entity", isInstanced: false, needsAsset: true, needsTransform: true);
}
