using System;
using System.Numerics;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

public partial class GTA6Map : ISixMMapExportSession
{
	public int ExportSixMScene(string path, string worldId, string packageVersion, Vector3? spawnPosition, bool leaveOutUnsupported = false)
	{
		if (_dump == null)
			throw new InvalidOperationException("O mapa base ainda está carregando.");

		_assetCatalog ??= _dump.ReadArchetypeLods();
		var project = Volatile.Read(ref _editState);
		return SixMWorldScene.Save(path, worldId, packageVersion, BoundingBox, project.Placements.Values,
			_assetCatalog.Values, spawnPosition, leaveOutUnsupported);
	}

	public (int BaseChanges, int Scaled) CountSixMUnsupported() =>
		SixMWorldScene.CountUnsupported(Volatile.Read(ref _editState).Placements.Values);
}
