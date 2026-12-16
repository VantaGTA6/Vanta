using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class BuildWorld : Level
{
	public override void Update(float elapsed)
	{
		base.Update(elapsed);
		_ = Level;
	}

	public override void ContentThreadProc()
	{
		base.ContentThreadProc();
	}
}
