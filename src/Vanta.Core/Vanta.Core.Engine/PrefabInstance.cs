namespace Vanta.Core.Engine;

public interface PrefabInstance
{
	Prefab GetPrefab();

	void GetSlotOptions(PrefabSlot slot, out object[] options, out object defaultOption);

	void SetSlotOption(PrefabSlot slot, object option);

	string GetPresetString();
}
