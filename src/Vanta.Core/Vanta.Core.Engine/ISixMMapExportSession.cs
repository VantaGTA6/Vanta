using System.Numerics;

namespace Vanta.Core.Engine;

public interface ISixMMapExportSession
{
	int ExportSixMScene(string path, string worldId, string packageVersion, Vector3? spawnPosition, bool leaveOutUnsupported = false);

	/// <summary>What the format cannot hold: changes to the base map, and new objects with a scale.</summary>
	(int BaseChanges, int Scaled) CountSixMUnsupported();
}
