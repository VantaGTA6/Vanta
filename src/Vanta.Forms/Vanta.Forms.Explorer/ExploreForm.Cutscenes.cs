using System.Collections.Generic;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

public partial class ExploreForm
{
	private CutsceneViewerForm cutsceneViewer;

	/// <summary>Open (or bring up) the Cutscene Viewer.</summary>
	public CutsceneViewerForm OpenCutsceneViewer()
	{
		if (cutsceneViewer == null || cutsceneViewer.IsDisposed)
		{
			cutsceneViewer = new CutsceneViewerForm(() => FileManagers ?? new List<FileManager>(), OpenModelPreview);
			ShowTool(cutsceneViewer);
		}
		ActivateTool(cutsceneViewer);
		return cutsceneViewer;
	}

	/// <summary>Open an archive model in a new preview window (as a double click in the file list does).</summary>
	public PreviewForm OpenModelPreview(FileManager manager, GameArchiveFileInfo entry)
	{
		byte[] data = entry.Archive.ExtractFile(entry);
		var pack = manager.LoadPiecePack(entry, data, loadDependencies: true);
		if (pack == null) return null;
		var preview = new PreviewForm(this, previewMode: false);
		preview.Show();
		preview.LoadPiecePack(pack, manager);
		return preview;
	}
}
