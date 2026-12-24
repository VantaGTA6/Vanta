using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

/// <summary>Optional map editor tools: ghost placement, placement search, scene text and the Blender round-trip.</summary>
public interface IMapEditorToolsSession
{
	/// <summary>Starts ghost placement of a model (editor thread). Returns false when the model cannot be shown.</summary>
	bool BeginGhostPlacement(EditorScene editor, string modelId);

	/// <summary>
	/// Lists placements whose archetype name, model ID or archetype hash matches the query.
	/// Safe to call off the editor thread; wholeMap reads every world map file and can take a while.
	/// </summary>
	IReadOnlyList<MapPlacementMatch> FindPlacements(string query, bool wholeMap, int limit, CancellationToken cancellation);

	/// <summary>Takes the camera to a placement and selects it as soon as the map shows it (editor thread).</summary>
	bool FocusPlacement(EditorScene editor, MapPlacementMatch match);

	/// <summary>The current editable selection as shareable scene text, or null when nothing editable is selected.</summary>
	string CopySelectionAsText(EditorScene editor);

	/// <summary>Creates the objects of a scene text. atCamera moves the group in front of the camera.</summary>
	MapScenePasteResult PasteSceneText(EditorScene editor, string text, bool atCamera);

	/// <summary>
	/// Writes a Blender scene file. radius &lt;= 0 exports the project's edits; otherwise every editable placement
	/// within radius metres of center (base map and project).
	/// </summary>
	int ExportBlenderScene(string path, Vector3 center, float radius);

	/// <summary>Reads a scene file edited in Blender and compares it with the project, without changing anything.</summary>
	MapSceneImportPreview PreviewBlenderImport(string path);

	/// <summary>Applies a preview produced by <see cref="PreviewBlenderImport"/> to the project (editor thread).</summary>
	int ApplyBlenderImport(EditorScene editor, MapSceneImportPreview preview);
}

public sealed record MapPlacementMatch(string Key, string Name, string ModelId, Vector3 Position, bool Edited);

public sealed record MapScenePasteResult(int Created, int SkippedLines);

public sealed record MapSceneImportPreview(string Path, int Moved, int Added, int Deleted, int Unchanged,
	IReadOnlyList<string> Lines, IReadOnlyList<string> Warnings, object Token)
{
	public bool HasChanges => Moved + Added + Deleted > 0;
}
