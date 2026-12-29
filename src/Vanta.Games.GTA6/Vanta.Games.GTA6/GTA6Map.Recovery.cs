using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

public partial class GTA6Map : IMapRecoverySession
{
	/// <summary>Stands for "what is on the disk is something else": no edit can bring the project back to it.</summary>
	private static readonly ImmutableDictionary<string, MapEditPlacement> NeverSaved =
		ImmutableDictionary.Create<string, MapEditPlacement>(StringComparer.OrdinalIgnoreCase).Add("", null);

	public bool CanOpenProject => _dump != null;

	public object EditStamp => Volatile.Read(ref _editState).Placements;

	public Action<string> TakeCopy()
	{
		var placements = Volatile.Read(ref _editState).Placements;
		var terrain = AuthoredTerrain.Paths;
		return path => MapEditProject.Save(path, placements.Values.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase), terrain);
	}

	public void OpenCopy(string path, string projectPath)
	{
		ReadProject(path, projectPath);
		_savedPlacements = NeverSaved;
	}
}
