using Vanta.Forms.Themes;
using System.Linq;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

public partial class ExploreForm
{
	private ParticleViewerForm particleViewer;

	/// <summary>Open (or bring up) the particle viewer for the first game file manager that can list particle dictionaries.</summary>
	public ParticleViewerForm OpenParticles()
	{
		if (particleViewer == null || particleViewer.IsDisposed)
		{
			var manager = FileManagers?.FirstOrDefault(m => m is IParticleProvider);
			if (manager == null)
			{
				MessageBox.Show(this, Lang.T("No loaded game can list particle effects. Set the game folder first."), Lang.T("Particles"), MessageBoxButtons.OK, MessageBoxIcon.Information);
				return null;
			}
			particleViewer = new ParticleViewerForm((IParticleProvider)manager);
			ShowTool(particleViewer);
		}
		ActivateTool(particleViewer);
		return particleViewer;
	}
}
