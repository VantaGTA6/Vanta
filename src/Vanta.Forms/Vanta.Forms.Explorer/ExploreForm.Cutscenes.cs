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
			cutsceneViewer = new CutsceneViewerForm(() => FileManagers ?? new List<FileManager>());
			ShowTool(cutsceneViewer);
		}
		ActivateTool(cutsceneViewer);
		return cutsceneViewer;
	}
}
