using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class MaterialBrowserTile : UIViewTile
{
	public Material Material;

	public Entity MaterialInst;

	public bool LoadRequested;

	public MaterialBrowserTile(Material m, int w, int h)
		: base(null, w, h, m.Name)
	{
		Material = m;
		View = new MaterialBrowserView(this, w, h);
		EnsureTexture();
	}

	public override void Clear()
	{
		base.Clear();
		MaterialInst = null;
		LoadRequested = false;
	}

	public override void EnsureTexture()
	{
		if (Material != null)
		{
			base.EnsureTexture();
		}
	}

	public override void EnsurePiece()
	{
		if (Material != null)
		{
			if (MaterialInst != null)
			{
				EnsureEntity();
				EnsureTexture();
			}
			else if (!LoadRequested)
			{
				LoadRequested = true;
				Material.EnsureTextures();
			}
		}
	}
}
