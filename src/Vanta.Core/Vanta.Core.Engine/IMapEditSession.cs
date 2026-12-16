using System.Collections.Generic;
using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

public interface IMapEditSession
{
	string ProjectPath { get; }
	bool HasUnsavedChanges { get; }
	void NewProject();
	void OpenProject(string path);
	void SaveProject(string path);
	IReadOnlyList<MapEditAsset> FindAssets(string query);
	bool Add(EditorScene editor, string modelName);
	bool HasCopiedPlacements { get; }
	bool CopySelection(EditorScene editor);
	bool PasteSelection(EditorScene editor);
	bool Duplicate(EditorScene editor);
	bool Delete(EditorScene editor);
}

public sealed record MapEditAsset(string Name, string ModelId);

/// <summary>Optional project association of explicitly authored terrain preview documents.</summary>
public interface IMapAuthoredTerrainSession
{
    void AddAuthoredTerrainPreview(string path, AuthoredTerrainDocument document);
    int ClearAuthoredTerrainPreviews();
}
