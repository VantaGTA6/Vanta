using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Entity : BaseObject
{
	public Level Level;

	public virtual bool IsMapPlacementEdit => false;

	public Entity LodParent;

	public HashSet<Entity> LodChildren;

	public Entity AttachedTo;

	public Vector3L Position64 = Vector3L.Zero;

	public Quaternion OrientationInv = Quaternion.Identity;

	public Matrix4x4 LocalTransform = Matrix4x4.Identity;

	public Matrix4x4 WorldTransform = Matrix4x4.Identity;

	public Matrix4x4 WorldTransformInv = Matrix4x4.Identity;

	public BoundingBox BoundingBox;

	public BoundingSphere BoundingSphere;

	public Light[] Lights;

	public BoundingBox LightsBox;

	public bool LightsEnabled = true;

	public bool LightsInherited;

	public Skeleton Skeleton;

	public EntityBatch Batch;

	public EntityBatchLod BatchLod;

	public int LodLevel;

	public float LodDistMax;

	public float LodDistMin;

	public int ParentIndex = -1;

	public bool ParentInParentLevel;

	public bool UseBoundingSphere;

	public bool StreamAutoCleanup = true;

	/// <summary>LOD dissolve state, see <see cref="LodFade"/>. NaN when not fading.</summary>
	public double FadeInStart = double.NaN;

	public double FadeOutStart = double.NaN;

	public bool FadeInPending;

	public float StreamingDistance;

	public float CurrentDistance;

	public int PieceLodOverride = -1;

	public int PieceLodForPhysics = -1;

	public float ColourTintValue;

	public ShaderOverride ShaderOverride;

	public bool RequireRenderThreadSync;

	public bool NeedsRenderable;

	public bool UpdateRenderable;

	public int PhysicsHandle = -1;

	public bool PhysicsStartAsleep;

	public PhysicsObjectType PhysicsType;

	public Vector3 Velocity;

	public Vector3 AngularVelocity;

	public bool DisableMouseSelect;

	/// <summary>The object this helper is shown in place of: a click on the helper selects that object.</summary>
	public Entity StandsInFor;

	/// <summary>Set on the simplified models a level draws from afar.</summary>
	public DistantModel Distant;

	public virtual bool EditorLocked { get; set; }

	public bool DisablePhysics;

	public Animator Animator;

	public Matrix3x4[] AnimateUVW;

	public JenkHash HelperType;

	public string EditorGroup;

	public Vector3 Scale { get; set; } = Vector3.One;

	public Vector3 Position { get; set; } = Vector3.Zero;

	public Quaternion Orientation { get; set; } = Quaternion.Identity;

	public Piece Piece { get; set; }

	public bool RenderInMainView { get; set; } = true;

	public bool RenderInShadowView { get; set; } = true;

	public bool RenderInEnvmapView { get; set; } = true;

	public Entity()
	{
	}

	public Entity(Piece p)
	{
		Name = p?.Name;
		SetPiece(p);
		UpdateBounds();
	}

	public Entity(Piece p, in Vector3 pos)
	{
		Name = p?.Name;
		SetPiece(p);
		Position = pos;
		UpdateBounds();
	}

	public Entity(Piece p, in Vector3 pos, in Quaternion ori)
	{
		Name = p?.Name;
		SetPiece(p);
		Position = pos;
		Orientation = ori;
		OrientationInv = Quaternion.Inverse(ori);
		UpdateBounds();
	}

	public Entity(Piece p, in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		Name = p?.Name;
		SetPiece(p);
		Position = pos;
		Orientation = ori;
		OrientationInv = Quaternion.Inverse(ori);
		Scale = sca;
		UpdateBounds();
	}

	public Entity(Piece p, in Transform transform)
	{
		Name = p?.Name;
		SetPiece(p);
		Position = transform.Position;
		Orientation = transform.Orientation;
		OrientationInv = Quaternion.Inverse(Orientation);
		Scale = transform.Scale;
		UpdateBounds();
	}

	public Entity(Mesh mesh, bool updateBounds = true)
	{
		Piece piece = new Piece(mesh);
		Name = piece.Name;
		SetPiece(piece);
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public Entity(Mesh mesh, in Vector3 pos)
		: this(mesh, updateBounds: false)
	{
		Position = pos;
		UpdateBounds();
	}

	public Entity(Mesh mesh, in Vector3 pos, in Quaternion ori)
		: this(mesh, updateBounds: false)
	{
		Position = pos;
		Orientation = ori;
		OrientationInv = Quaternion.Inverse(ori);
		UpdateBounds();
	}

	public Entity(Mesh mesh, in Vector3 pos, in Quaternion ori, in Vector3 sca)
		: this(mesh, updateBounds: false)
	{
		Position = pos;
		Orientation = ori;
		OrientationInv = Quaternion.Inverse(ori);
		Scale = sca;
		UpdateBounds();
	}

	public Entity(Light light, in Vector3 pos)
	{
		Name = light?.Name;
		Position = pos;
		Piece piece = (light.Piece = new Piece
		{
			Lights = new Light[1] { light }
		});
		light.Entity = this;
		piece.UpdateBounds();
		SetPiece(piece);
		UpdateBounds();
	}

	public Entity(EditablePart part, string name)
	{
		Name = name;
		if (part != null)
		{
			HelperType = part.SelectionMode;
			Piece piece = new Piece(name, part);
			SetPiece(piece);
			UpdateBounds();
		}
	}

	public Entity(EditablePart[] parts, string name, JenkHash helperType)
	{
		Name = name;
		HelperType = helperType;
		if (parts != null)
		{
			Piece piece = new Piece(name, parts);
			SetPiece(piece);
			UpdateBounds();
		}
	}

	public virtual void SetPiece(Piece p)
	{
		bool flag = p != Piece;
		Piece = p;
		if (!((p != null) & flag))
		{
			return;
		}
		if (p.Lods != null)
		{
			float num = 0f;
			for (int i = 0; i < p.Lods.Length; i++)
			{
				if (p.Lods[i] != null)
				{
					num = Math.Max(num, p.Lods[i].LodDist);
				}
			}
			LodDistMax = num;
		}
		if (LightsInherited)
		{
			Lights = null;
			LightsInherited = false;
		}
		EnsurePieceLightInstances();
		UpdateBounds();
	}

	public void SetScale(in Vector3 scale, bool updateBounds = true)
	{
		Scale = scale;
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetPosition(in Vector3 position, bool updateBounds = true)
	{
		Position = position;
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetOrientation(in Quaternion orientation, bool updateBounds = true)
	{
		Orientation = orientation;
		OrientationInv = Quaternion.Inverse(orientation);
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetTransform(in Vector3 position, in Quaternion orientation, in Vector3 scale, bool updateBounds = true)
	{
		Position = position;
		Orientation = orientation;
		OrientationInv = Quaternion.Inverse(orientation);
		Scale = scale;
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetTransform(in Vector3 position, in Quaternion orientation, bool updateBounds = true)
	{
		Position = position;
		Orientation = orientation;
		OrientationInv = Quaternion.Inverse(orientation);
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetTransform(in Vector3 position, in Vector3 scale, bool updateBounds = true)
	{
		Position = position;
		Scale = scale;
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetTransform(in Transform transform, bool updateBounds = true)
	{
		Position = transform.Position;
		Orientation = transform.Orientation;
		OrientationInv = (Orientation.IsIdentity ? Quaternion.Identity : Quaternion.Inverse(Orientation));
		Scale = transform.Scale;
		if (updateBounds)
		{
			UpdateBounds();
		}
	}

	public void SetTransform(int instanceID, in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		if (instanceID >= 0)
		{
			GetBatch()?.SetInstanceTransform(instanceID, Matrix4x4Ext.Transformation(sca, ori, pos));
		}
		else
		{
			SetTransform(in pos, in ori, in sca);
		}
	}

	public void GetTransform(int instanceID, out Vector3 pos, out Quaternion ori, out Vector3 sca)
	{
		if (instanceID >= 0)
		{
			EntityBatch batch = GetBatch();
			if (batch != null)
			{
				batch.GetInstanceTransform(instanceID).Decompose(out sca, out ori, out pos);
				return;
			}
		}
		pos = Position;
		ori = Orientation;
		sca = Scale;
	}

	public void AddLodChild(Entity e)
	{
		if (LodChildren == null)
		{
			LodChildren = new HashSet<Entity>();
		}
		LodChildren.Add(e);
	}

	public void RemoveLodChild(Entity e)
	{
		if (LodChildren != null)
		{
			LodChildren.Remove(e);
			if (LodChildren.Count == 0)
			{
				LodChildren = null;
			}
		}
	}

	public virtual void UpdateLocalTransform()
	{
		LocalTransform = Matrix4x4Ext.Transformation(Scale, Orientation, Position);
	}

	public virtual void UpdateWorldTransform()
	{
		UpdateLocalTransform();
		if (AttachedTo != null)
		{
			WorldTransform = LocalTransform * AttachedTo.WorldTransform;
		}
		else
		{
			WorldTransform = LocalTransform;
		}
		Matrix4x4.Invert(WorldTransform, out WorldTransformInv);
	}

	public virtual void UpdateBounds()
	{
		if (Piece != null)
		{
			UpdateBoundsFromLocal(Piece.BoundingSphere, Piece.BoundingBox, usepiece: false);
			return;
		}
		UpdateWorldTransform();
		BoundingSphere = new BoundingSphere(Position, 1f);
		BoundingBox = new BoundingBox(Position - Vector3.One, Position + Vector3.One);
	}

	public void UpdateBounds(ref BoundingSphere bs, ref BoundingBox bb)
	{
		UpdateBoundsFromLocal(bs, bb, usepiece: false);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateBoundsFromLocal(BoundingSphere bs, BoundingBox bb, bool usepiece = true, bool uselights = true, bool useSkeleton = true)
	{
		UpdateWorldTransform();
		if (usepiece && Piece != null)
		{
			bb.Minimum = Vector3.Min(bb.Minimum, Piece.BoundingBox.Minimum);
			bb.Maximum = Vector3.Max(bb.Maximum, Piece.BoundingBox.Maximum);
			bs.Radius = MathF.Max(bs.Radius, Piece.BoundingSphere.Radius);
		}
		if (uselights && Lights != null)
		{
			bb.Minimum = Vector3.Min(bb.Minimum, LightsBox.Minimum);
			bb.Maximum = Vector3.Max(bb.Maximum, LightsBox.Maximum);
		}
		if (useSkeleton && Skeleton != null)
		{
			BoundingBox animatedBounds = Skeleton.GetAnimatedBounds();
			bb.Minimum = Vector3.Min(bb.Minimum, animatedBounds.Minimum - Vector3.One);
			bb.Maximum = Vector3.Max(bb.Maximum, animatedBounds.Maximum + Vector3.One);
		}
		BoundingSphere = new BoundingSphere
		{
			Center = Orientation.Multiply(in bs.Center) * Scale + Position,
			Radius = bs.Radius * Math.Max(Scale.X, Math.Max(Scale.Y, Scale.Z))
		};
		if (Orientation == Quaternion.Identity)
		{
			BoundingBox = new BoundingBox
			{
				Minimum = Vector3.Min(bb.Minimum, bb.Maximum) * Scale + Position,
				Maximum = Vector3.Max(bb.Minimum, bb.Maximum) * Scale + Position
			};
		}
		else
		{
			BoundingBox = bb.Transform(in LocalTransform);
		}
	}

	public void UpdateNeedsRenderable()
	{
		NeedsRenderable = Skeleton != null || Lights != null || Batch != null || BatchLod != null || ShaderOverride != null || AnimateUVW != null;
	}

	public virtual void RenderThreadSync()
	{
	}

	public virtual void OnLevelChanged(Level oldLevel)
	{
	}

	public virtual void StreamingCleanup()
	{
		Piece = null;
	}

	public void SetLights(params Light[] lights)
	{
		if (lights == null || lights.Length == 0)
		{
			lights = null;
		}
		Lights = lights;
		UpdateLightsBox();
		UpdateNeedsRenderable();
	}

	public void UpdateLightsBox()
	{
		if (Lights == null)
		{
			return;
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		Light[] lights = Lights;
		foreach (Light light in lights)
		{
			if (light != null)
			{
				BoundingBox boundingBox = light.BoundingBox;
				Bone bone = Skeleton?.GetBone(light.Params.BoneIndex);
				if (bone != null)
				{
					boundingBox = boundingBox.Transform(in bone.AnimTransform);
				}
				vector = Vector3.Min(vector, boundingBox.Minimum);
				vector2 = Vector3.Max(vector2, boundingBox.Maximum);
			}
		}
		if (vector == new Vector3(float.MaxValue))
		{
			vector = Vector3.Zero;
		}
		if (vector2 == new Vector3(float.MinValue))
		{
			vector2 = Vector3.Zero;
		}
		LightsBox = new BoundingBox(vector, vector2);
	}

	public void EnableLights(bool enable)
	{
		if (Lights != null)
		{
			bool disabled = !enable;
			Light[] lights = Lights;
			for (int i = 0; i < lights.Length; i++)
			{
				lights[i].Params.Disabled = disabled;
			}
			LightsEnabled = enable;
		}
	}

	public void EnsurePieceLightInstances()
	{
		if (Lights == null && Piece?.Lights != null)
		{
			Light[] lights = Piece.Lights;
			Light[] array = new Light[lights.Length];
			for (int i = 0; i < lights.Length; i++)
			{
				array[i] = lights[i].Clone();
				array[i].Entity = this;
				array[i].PieceLight = lights[i];
			}
			Lights = array;
			LightsBox = Piece.LightsBox;
			LightsInherited = true;
			UpdateRenderable = true;
			UpdateNeedsRenderable();
		}
	}

	public Light FindPieceLightInstance(Light pieceLight)
	{
		if (Lights != null)
		{
			Light[] lights = Lights;
			foreach (Light light in lights)
			{
				if (light?.PieceLight == pieceLight)
				{
					return light;
				}
			}
		}
		return null;
	}

	public void CreateSkeletonInstance()
	{
		Bone[] array = (Piece?.Skeleton)?.Bones;
		if (array == null)
		{
			return;
		}
		Bone[] array2 = new Bone[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			Bone bone = array[i];
			if (bone != null)
			{
				Matrix3x4 matrix3x = new Matrix3x4(in bone.AnimTransform);
				_ = bone.Parent?.Index;
				Bone bone2 = new Bone();
				bone2.Index = i;
				bone2.Name = bone.Name;
				bone2.Parent = null;
				bone2.Position = matrix3x.Translation;
				bone2.Rotation = matrix3x.Orientation;
				bone2.BindTransformInv = bone.BindTransformInv;
				bone2.PieceBone = bone;
				array2[i] = bone2;
			}
		}
		Skeleton skeleton = new Skeleton();
		skeleton.Bones = array2;
		skeleton.BuildBonesDictionary();
		skeleton.ResetBoneTransforms();
		skeleton.AnimateRenderables = true;
		SetSkeleton(skeleton);
	}

	public Bone FindPieceBoneInstance(Bone pieceBone)
	{
		Bone[] array = Skeleton?.Bones;
		if (array != null)
		{
			Bone[] array2 = array;
			foreach (Bone bone in array2)
			{
				if (bone?.PieceBone == pieceBone)
				{
					return bone;
				}
			}
		}
		return null;
	}

	public void SetSkeleton(Skeleton s)
	{
		UpdateRenderable = Skeleton != null && Skeleton != s;
		Skeleton = s;
		UpdateNeedsRenderable();
	}

	public void SetBatch(EntityBatch b)
	{
		Batch = b;
		UpdateNeedsRenderable();
	}

	public void SetBatchLod(EntityBatchLod bl)
	{
		BatchLod = bl;
		UpdateNeedsRenderable();
	}

	public void SetShaderOverride(ShaderOverride sc)
	{
		ShaderOverride = sc;
		UpdateNeedsRenderable();
	}

	public void SetAnimateUVW(Matrix3x4[] uvwTransforms)
	{
		AnimateUVW = uvwTransforms;
		UpdateNeedsRenderable();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public EntityBatch GetBatch()
	{
		EntityBatch batch = Batch;
		if (batch == null)
		{
			EntityBatchLod batchLod = BatchLod;
			if (batchLod == null)
			{
				return null;
			}
			batch = batchLod.Batch;
		}
		return batch;
	}

	public bool RayIntersect(SceneRayIntersection ri)
	{
		if (!Enabled)
		{
			return false;
		}
		if (Piece == null && Lights == null)
		{
			return false;
		}
		BoundingBox box = BoundingBox;
		if (ri.Mode == SceneRayIntersectionMode.Light && Lights != null)
		{
			box = LightsBox.Transform(in WorldTransform);
		}
		if (!ri.Ray.Intersects(ref box, out float distance))
		{
			return false;
		}
		distance *= Level?.MetersPerUnit ?? 1f;
		if (distance > ri.CurrentHitDist)
		{
			return false;
		}
		if (distance > ri.MaxHitDist)
		{
			return false;
		}
		bool flag = false;
		EntityBatch batch = GetBatch();
		if (batch != null)
		{
			if (!ri.CanHitInstances)
			{
				return false;
			}
			flag = batch.RayIntersect(ri);
			if (flag)
			{
				ri.CurrentHitEntity = this;
			}
			return flag;
		}
		Ray ray = ri.Ray;
		Ray ray2 = (ri.Ray = new Ray
		{
			Position = WorldTransformInv.MultiplyW(in ri.Ray.Position),
			Direction = WorldTransformInv.MultiplyRot(in ri.Ray.Direction)
		});
		if (ri.Mode == SceneRayIntersectionMode.Mesh)
		{
			if (Piece != null)
			{
				flag = Piece.RayIntersect(ri, Skeleton);
				if (flag)
				{
					ri.CurrentHitEntity = this;
					ri.CurrentHitEntityInst = -1;
				}
			}
		}
		else if (ri.Mode == SceneRayIntersectionMode.Light && Lights != null)
		{
			Skeleton skeleton = Skeleton ?? Piece?.Skeleton;
			for (int i = 0; i < Lights.Length; i++)
			{
				Light light = Lights[i];
				if (light != null)
				{
					Bone bone = skeleton?.GetBone(light.Params.BoneIndex);
					if (bone != null)
					{
						ri.Ray.Position = bone.AnimTransformInv.MultiplyW(in ray2.Position);
						ri.Ray.Direction = bone.AnimTransformInv.MultiplyRot(in ray2.Direction);
					}
					if (light.RayIntersect(ri))
					{
						ri.CurrentHitEntity = this;
						ri.CurrentHitEntityInst = -1;
						ri.CurrentHitPiece = light.Piece;
						ri.CurrentHitLight = light;
						ri.CurrentHitBone = bone;
						ri.CurrentHitRay = ri.Ray;
						flag = true;
					}
					ri.Ray = ray2;
				}
			}
		}
		ri.Ray = ray;
		return flag;
	}

	public void CopyFrom(Entity e)
	{
		Position = e.Position;
		Position64 = e.Position64;
		Orientation = e.Orientation;
		Scale = e.Scale;
		LocalTransform = e.LocalTransform;
		WorldTransform = e.WorldTransform;
		WorldTransformInv = e.WorldTransformInv;
		BoundingBox = e.BoundingBox;
		BoundingSphere = e.BoundingSphere;
		Piece = e.Piece;
		Lights = e.Lights;
		LightsBox = e.LightsBox;
		Skeleton = e.Skeleton;
		Batch = e.Batch;
		BatchLod = e.BatchLod;
		LodLevel = e.LodLevel;
		LodDistMax = e.LodDistMax;
		LodDistMin = e.LodDistMin;
		StreamingDistance = e.StreamingDistance;
		CurrentDistance = e.CurrentDistance;
		PieceLodOverride = e.PieceLodOverride;
		DisableMouseSelect = e.DisableMouseSelect;
		EditorLocked = e.EditorLocked;
		NeedsRenderable = e.NeedsRenderable;
	}

	public void CopyTransformFrom(Entity e)
	{
		Position = e.Position;
		Position64 = e.Position64;
		Orientation = e.Orientation;
		Scale = e.Scale;
		LocalTransform = e.LocalTransform;
		WorldTransform = e.WorldTransform;
		WorldTransformInv = e.WorldTransformInv;
		BoundingBox = e.BoundingBox;
		BoundingSphere = e.BoundingSphere;
		StreamingDistance = e.StreamingDistance;
		CurrentDistance = e.CurrentDistance;
	}

	public Vector3 LocalToWorld(in Vector3 offset)
	{
		return Position + Orientation.Multiply(in offset);
	}

	public Quaternion GetOrientationIn(Level level)
	{
		Quaternion quaternion = Orientation;
		Level level2 = Level;
		while (level2 != null && level2.Level != null && level2 != level)
		{
			quaternion = level2.Orientation * quaternion;
			level2 = level2.Level;
		}
		return quaternion;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetLodLevel(bool forShadowView = false)
	{
		Piece piece = Piece;
		if (piece == null)
		{
			return -1;
		}
		PieceLod[] lods = piece.Lods;
		int num = 0;
		if (lods != null)
		{
			if (VantaDiagnostics.CascadeControlFixedLod(piece.Name) is int diagnosticLod &&
				diagnosticLod >= 0 && diagnosticLod < lods.Length && lods[diagnosticLod] != null)
			{
				return diagnosticLod;
			}
			if (PieceLodOverride >= 0)
			{
				if (lods[PieceLodOverride] == null)
				{
					return -1;
				}
				num = PieceLodOverride;
			}
			else
			{
				for (int i = 0; i < lods.Length; i++)
				{
					PieceLod pieceLod = lods[i];
					if (pieceLod != null)
					{
						num = i;
						if (CurrentDistance <= pieceLod.LodDist)
						{
							break;
						}
					}
				}
			}
			if (forShadowView)
			{
				if (piece.MinShadowLod >= 0 && num < piece.MinShadowLod)
				{
					num = piece.MinShadowLod;
				}
				else if (piece.MaxShadowLod >= 0 && num > piece.MaxShadowLod)
				{
					num = piece.MaxShadowLod;
				}
			}
		}
		return num;
	}

	public virtual string GetAssetName()
	{
		return Name;
	}

	public override BaseObject GetContainer()
	{
		return Level;
	}

	public override FilePack GetProjectFilePack()
	{
		FilePack filePack = FilePack;
		if (filePack == null)
		{
			Level level = Level;
			if (level == null)
			{
				return null;
			}
			filePack = level.FilePack;
		}
		return filePack;
	}

	public override void DeleteInstances(int[] ids)
	{
		GetBatch()?.DeleteInstances(ids);
	}

	public override int[] CreateInstances(BaseCreateArgs[] args)
	{
		return GetBatch()?.CreateInstances(args);
	}

	public override string ToString()
	{
		return Name ?? Piece?.Name ?? "(No name)";
	}
}
