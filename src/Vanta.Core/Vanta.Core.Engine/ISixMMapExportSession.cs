using System.Numerics;

namespace Vanta.Core.Engine;

public interface ISixMMapExportSession
{
	int ExportSixMScene(string path, string worldId, string packageVersion, Vector3? spawnPosition);
}
