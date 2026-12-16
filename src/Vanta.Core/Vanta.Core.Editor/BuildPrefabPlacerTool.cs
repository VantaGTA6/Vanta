using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.Physics;

namespace Vanta.Core.Editor;

public class BuildPrefabPlacerTool : BuildRayTool
{
	public Prefab Prefab;

	public PrefabCustomiseToolUI PrefabOptionsUI;

	public (string, string)[] PlaceHints = new (string, string)[3]
	{
		("ToolRotateLeft,ToolRotateRight", "Rotate"),
		("Fire", "Spawn"),
		("Fire2", "Cancel")
	};

	public bool CanSpawn
	{
		get
		{
			if (!HitSomething)
			{
				return Player?.UI?.MenuVisible != true;
			}
			return true;
		}
	}

	public BuildPrefabPlacerTool(BuildSystem bs)
		: base(bs, "BuildPrefabPlacer", "Place Prefab", "Select a prefab and place it into the Build World")
	{
		CanAim = false;
		EnableAxisAlign = true;
		ShowPreviewWhenNoHit = true;
		AutoEnableSnapping = true;
		EnableRotating = true;
		InputHints = PlaceHints;
		PrefabOptionsUI = new PrefabCustomiseToolUI(bs.Editor, this);
		OptionsUI = PrefabOptionsUI;
		ForceOptionsUI = true;
	}

	public void SetPrefab(Prefab prefab)
	{
		if (Prefab == prefab)
		{
			return;
		}
		ShowPreview(show: false);
		double animtime = (Preview?.Animator?.CurrentTime).GetValueOrDefault();
		Vector3 pos = ((!LockPreviewInPlace) ? HitPosition : (Preview?.Position ?? HitPosition));
		Quaternion ori = ((!LockPreviewInPlace) ? HitOrientation : (Preview?.Orientation ?? HitOrientation));
		Preview = null;
		Prefab = prefab;
		if (prefab == null)
		{
			return;
		}
		Task.Run(() =>
		{
			Entity inst = prefab.CreateInstance(preview: false, null);
			inst.SetTransform(in pos, in ori);
			BuildSystem.Editor.Invoke(() =>
			{
				if (Prefab == prefab)
				{
					if (inst == null)
					{
						Preview = null;
					}
					else
					{
						inst.DisablePhysics = true;
						inst.PhysicsType = PhysicsObjectType.Static;
						if (inst.Animator != null)
						{
							inst.Animator.CurrentTime = animtime;
						}
						Preview = inst;
						RayNoHitDist = inst.BoundingSphere.Radius * 1.5f;
						SnapOffset = ((inst.Piece != null) ? (inst.Piece.BoundingBox.Minimum * -1f) : Vector3.Zero);
					}
				}
			});
		});
	}

	public override void Reset()
	{
		Prefab = null;
		PrefabOptionsUI?.SetPrefabInstance(null);
		base.Reset();
	}

	public override void Use(int type)
	{
		if (CanSpawn)
		{
			if (type == 0)
			{
				Spawn();
				Player?.ActivateItem(this);
			}
			if (type == 1)
			{
				Player?.ActivateItem(this);
			}
		}
	}

	public override void EditorUpdate(float elapsed)
	{
		if (Preview != null)
		{
			Preview.DisableMouseSelect = true;
		}
		base.EditorUpdate(elapsed);
		if (Preview != null)
		{
			Preview.DisableMouseSelect = false;
		}
		UpdateInputHints(CanSpawn ? PlaceHints : null);
		PrefabOptionsUI?.SetPrefabInstance(Preview);
	}

	protected override Quaternion GetRayHitOrientation(in Vector3 hitnorm, in Vector3 raydir, bool hit)
	{
		if (!hit)
		{
			return Quaternion.Identity;
		}
		return base.GetRayHitOrientation(in hitnorm, in raydir, hit);
	}

	public void Spawn()
	{
		if (Preview == null)
		{
			return;
		}
		string preset = (Preview as PrefabInstance)?.GetPresetString();
		Prefab prefab = Prefab;
		if (prefab == null)
		{
			return;
		}
		Vector3 pos = ((!LockPreviewInPlace) ? HitPosition : (Preview?.Position ?? HitPosition));
		Quaternion ori = ((!LockPreviewInPlace) ? HitOrientation : (Preview?.Orientation ?? HitOrientation));
		Task.Run(() =>
		{
			Entity inst = prefab.CreateInstance(preview: false, preset);
			if (inst != null)
			{
				inst.SetTransform(in pos, in ori);
				BuildSystem.Editor.Invoke(() =>
				{
					BuildSystem.Level?.Add(inst, temp: true);
				});
			}
		});
	}
}
