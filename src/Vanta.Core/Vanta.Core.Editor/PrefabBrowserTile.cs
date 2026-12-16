using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class PrefabBrowserTile : UIViewTile
{
	public EditorScene Editor;

	public PrefabManager PrefabManager;

	public string PrefabType;

	public Prefab Prefab;

	public Entity PrefabInst;

	public bool LoadRequested;

	public PrefabBrowserTile(EditorScene editor, PrefabManager pfm, string type, string id, int w, int h)
		: base(null, w, h, id)
	{
		Editor = editor;
		PrefabManager = pfm;
		PrefabType = type;
		View = new PrefabBrowserView(this, w, h);
		EnsureTexture();
	}

	public override void Clear()
	{
		base.Clear();
		Prefab = null;
		PrefabInst = null;
		LoadRequested = false;
	}

	public override void EnsureTexture()
	{
		if (PrefabInst != null)
		{
			base.EnsureTexture();
		}
	}

	public override void EnsurePiece()
	{
		if (string.IsNullOrEmpty(PrefabType) || string.IsNullOrEmpty(Name))
		{
			return;
		}
		if (PrefabInst != null)
		{
			EnsureEntity();
			EnsureTexture();
		}
		else
		{
			if (LoadRequested)
			{
				return;
			}
			LoadRequested = true;
			Editor?.StreamInvoke(() =>
			{
				if (LoadRequested)
				{
					Prefab prefab = PrefabManager?.GetPrefab(PrefabType, Name);
					Entity entity = prefab?.CreateInstance(preview: true, null);
					if (entity != null)
					{
						entity.DisablePhysics = true;
						if (prefab.ThumbnailRotation != 0f)
						{
							entity.SetOrientation(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, prefab.ThumbnailRotation));
						}
					}
					Prefab = prefab;
					PrefabInst = entity;
				}
			});
		}
	}
}
