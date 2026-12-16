using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UIViewTileScene : Scene
{
	public Level Level;

	public UIViewTileScene(string name)
		: base(null, name)
	{
		Vector3 dir = Vector3.Normalize(new Vector3(0.2f, 0.1f, -0.3f));
		DefaultDirectionalLight = Light.CreateDirectional(dir, Vector3.One * 3f, Vector3.Zero, 1f);
		DefaultAmbientLight = Light.CreateAmbient(envmap: false, new Vector3(0.25f), new Vector3(0.25f), Vector3.Zero, Vector3.Zero, 1f);
		Level = new Level(name + "Level");
	}
}
