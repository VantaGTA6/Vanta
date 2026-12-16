namespace Vanta.Core.Engine;

public class PrefabSlot
{
	public string Name;

	public PrefabSlotType Type;

	public PrefabSlot DependentOnSlot;

	public string Group;

	public bool ShowFieldName = true;

	public PrefabSlot(string name, PrefabSlotType type, string group = null, bool showFieldName = true)
	{
		Name = name;
		Type = type;
		Group = group;
		ShowFieldName = showFieldName;
	}

	public override string ToString()
	{
		return Name + " (" + Group + ")";
	}
}
