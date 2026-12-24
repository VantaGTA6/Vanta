using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct EditorSelectionItem
{
	public Level Level;

	public Transform CustomTransform;

	public EditorSelectionType Type { get; internal set; }

	public BaseObject Object { get; set; }

	public Entity Entity { get; set; }

	public Piece Piece { get; set; }

	public Model Model { get; set; }

	public Light Light { get; set; }

	public Bone Bone { get; set; }

	public Mesh Mesh { get; set; }

	public EditablePart Part { get; set; }

	public int InstanceID { get; set; }

	public int ModelInstID { get; set; }

	public int MeshFaceID { get; set; }

	public int MeshEdgeID { get; set; }

	public int MeshVertexID { get; set; }

	public int MeshPolygonID { get; set; }

	public Entity ActualEntity
	{
		get
		{
			if (Entity is EditorHelper editorHelper)
			{
				return editorHelper.EditorEntity;
			}
			return Entity;
		}
	}

	public Piece ActualPiece
	{
		get
		{
			if (Piece is EditorHelperPiece editorHelperPiece)
			{
				return editorHelperPiece.EditorPiece;
			}
			return Piece;
		}
	}

	public Transform UndoTransform
	{
		get
		{
			bool local = Type != EditorSelectionType.Entity;
			GetTransform(out var pos, out var ori, out var sca, local);
			return new Transform(in pos, in ori, in sca);
		}
		set
		{
			bool local = Type != EditorSelectionType.Entity;
			SetTransform(value.Position, value.Orientation, value.Scale, local);
			UpdatePhysics();
		}
	}

	public Transform Transform
	{
		get
		{
			GetTransform(out var pos, out var ori, out var sca);
			return new Transform(in pos, in ori, in sca);
		}
		set
		{
			SetTransform(value.Position, value.Orientation, value.Scale);
		}
	}

	public Vector3 Position
	{
		get
		{
			GetTransform(out var pos, out var _, out var _);
			return pos;
		}
		set
		{
			GetTransform(out var _, out var ori, out var sca);
			SetTransform(value, ori, sca);
		}
	}

	public Quaternion Orientation
	{
		get
		{
			GetTransform(out var _, out var ori, out var _);
			return ori;
		}
		set
		{
			GetTransform(out var pos, out var _, out var sca);
			SetTransform(pos, value, sca);
		}
	}

	public Vector3 Scale
	{
		get
		{
			GetTransform(out var _, out var _, out var sca);
			return sca;
		}
		set
		{
			GetTransform(out var pos, out var ori, out var _);
			SetTransform(pos, ori, value);
		}
	}

	public Vector3 Velocity
	{
		get
		{
			if (Type == EditorSelectionType.Entity && Entity != null && InstanceID < 0)
			{
				return Entity.Velocity;
			}
			return Vector3.Zero;
		}
		set
		{
			if (Type == EditorSelectionType.Entity && Entity != null && InstanceID < 0)
			{
				Entity.Velocity = value;
			}
		}
	}

	public static EditorSelectionItem Create(Level level, BaseObject obj, int instanceID = -1)
	{
		if (obj is Entity ent)
		{
			return new EditorSelectionItem(level, ent, instanceID);
		}
		return default;
	}

	public static EditorSelectionItem Create(in SceneRayIntersection ri, JenkHash selectionModeHash, MeshSelectionMode meshSelectionMode)
	{
		if (ri.CurrentHitEntity == null)
		{
			return default;
		}
		if (selectionModeHash == 950613734u && ri.CurrentHitEntity.StandsInFor is { } shown)
		{
			return new EditorSelectionItem(shown.Level ?? ri.CurrentHitProjection?.Level, shown);
		}
		EditorSelectionType editorSelectionType = EditorSelectionType.Part;
		switch (selectionModeHash)
		{
		case 950613734u:
			editorSelectionType = EditorSelectionType.Entity;
			break;
		case 236172790u:
			editorSelectionType = EditorSelectionType.Light;
			break;
		case 3888315107u:
			editorSelectionType = EditorSelectionType.Bone;
			break;
		}
		if (editorSelectionType != EditorSelectionType.Light && editorSelectionType != EditorSelectionType.Bone)
		{
			bool flag = (ri.CurrentHitMesh?.Tag as EditablePart)?.PartMesh != null;
			if ((editorSelectionType == EditorSelectionType.Part) & flag)
			{
				editorSelectionType = EditorSelectionType.MeshFace;
			}
			if ((editorSelectionType != EditorSelectionType.Part) | flag)
			{
				if ((meshSelectionMode & MeshSelectionMode.Face) != 0)
				{
					editorSelectionType = EditorSelectionType.MeshFace;
				}
				if ((meshSelectionMode & MeshSelectionMode.Edge) != 0 && ri.CurrentHitMeshEdgeID >= 0)
				{
					editorSelectionType = EditorSelectionType.MeshEdge;
				}
				if ((meshSelectionMode & MeshSelectionMode.Vertex) != 0 && ri.CurrentHitMeshVertexID >= 0)
				{
					editorSelectionType = EditorSelectionType.MeshVertex;
				}
			}
		}
		if (meshSelectionMode == MeshSelectionMode.Face && ri.CurrentHitMeshFaceID < 0)
		{
			return default;
		}
		if (meshSelectionMode == MeshSelectionMode.Edge && ri.CurrentHitMeshEdgeID < 0)
		{
			return default;
		}
		if (meshSelectionMode == MeshSelectionMode.Vertex && ri.CurrentHitMeshVertexID < 0)
		{
			return default;
		}
		return new EditorSelectionItem(in ri, editorSelectionType);
	}

	public EditorSelectionItem(in SceneRayIntersection ri, EditorSelectionType type)
	{
		InstanceID = -1;
		ModelInstID = -1;
		MeshFaceID = -1;
		MeshEdgeID = -1;
		MeshVertexID = -1;
		MeshPolygonID = -1;
		CustomTransform = Transform.Identity;
		Type = type;
		Level = ri.CurrentHitProjection?.Level;
		Entity = ri.CurrentHitEntity;
		Piece = ri.CurrentHitPiece;
		Model = ri.CurrentHitModel;
		Light = ri.CurrentHitLight;
		Mesh = ri.CurrentHitMesh;
		Bone = ri.CurrentHitBone;
		Part = Mesh?.Tag as EditablePart;
		InstanceID = ri.CurrentHitEntityInst;
		ModelInstID = ri.CurrentHitModelInst;
		MeshFaceID = ri.CurrentHitMeshFaceID;
		MeshEdgeID = ri.CurrentHitMeshEdgeID;
		MeshVertexID = ri.CurrentHitMeshVertexID;
		MeshPolygonID = ri.CurrentHitMeshPolygonID;
		switch (Type)
		{
		default:
			Object = Entity;
			break;
		case EditorSelectionType.Light:
			Object = Light;
			break;
		case EditorSelectionType.Bone:
			Object = Bone;
			break;
		case EditorSelectionType.Part:
			Object = Part;
			break;
		case EditorSelectionType.MeshFace:
		case EditorSelectionType.MeshEdge:
		case EditorSelectionType.MeshVertex:
		case EditorSelectionType.Mesh:
			Object = Mesh;
			break;
		case EditorSelectionType.Model:
			Object = Model;
			break;
		case EditorSelectionType.Piece:
			Object = Piece;
			break;
		}
	}

	public EditorSelectionItem(Level level, Entity ent, int instID = -1)
	{
		Model = null;
		Light = null;
		Bone = null;
		Mesh = null;
		Part = null;
		InstanceID = -1;
		ModelInstID = -1;
		MeshFaceID = -1;
		MeshEdgeID = -1;
		MeshVertexID = -1;
		MeshPolygonID = -1;
		CustomTransform = Transform.Identity;
		Type = EditorSelectionType.Entity;
		Level = level;
		Object = ent;
		Entity = ent;
		Piece = ent?.Piece;
		InstanceID = instID;
	}

	public EditorSelectionItem(Level level, Entity ent, int instID, Bone bone, Bone piecebone = null)
		: this(level, ent, instID)
	{
		Type = EditorSelectionType.Bone;
		Object = bone;
		Bone = bone;
		if (Piece is EditorHelperPiece editorHelperPiece)
		{
			editorHelperPiece.GetBoneHelperMesh(piecebone ?? bone, out var model, out var mesh);
			Model = model;
			Mesh = mesh;
		}
	}

	public EditorSelectionItem(Level level, Entity ent, int instID, Piece piece, Light light, Bone bone)
		: this(level, ent, instID)
	{
		Type = EditorSelectionType.Light;
		Object = light;
		Piece = piece;
		Light = light;
		Bone = bone;
	}

	public EditorSelectionItem(Level level, Entity ent, int instID, EditablePart part, Bone bone)
		: this(level, ent, instID)
	{
		Type = EditorSelectionType.Part;
		Object = part;
		Part = part;
		Bone = bone;
		if (Piece is EditorHelperPiece editorHelperPiece)
		{
			editorHelperPiece.GetPartHelperMesh(part, out var model, out var mesh);
			Model = model;
			Mesh = mesh;
		}
	}

	public EditorSelectionItem(Level level, Entity ent, int instID, Piece piece, Model model = null, Mesh mesh = null)
		: this(level, ent, instID)
	{
		Type = ((mesh != null) ? EditorSelectionType.Mesh : ((model != null) ? EditorSelectionType.Model : EditorSelectionType.Piece));
		Object = (BaseObject)(mesh ?? ((object)model) ?? ((object)piece));
		Piece = piece;
		Model = model;
		Mesh = mesh;
		if (mesh != null && mesh.BoneIndex >= 0)
		{
			Bone = (ent?.Skeleton ?? piece?.Skeleton)?.GetBone(mesh.BoneIndex);
		}
	}

	public void GetTransform(out Vector3 pos, out Quaternion ori, out Vector3 sca, bool local = false)
	{
		pos = CustomTransform.Position;
		ori = CustomTransform.Orientation;
		sca = CustomTransform.Scale;
		switch (Type)
		{
		case EditorSelectionType.Entity:
			if (Entity != null)
			{
				Entity.GetTransform(InstanceID, out pos, out ori, out sca);
				return;
			}
			break;
		case EditorSelectionType.Light:
			if (Light != null)
			{
				Light.GetTransform(out pos, out ori, out sca);
			}
			break;
		case EditorSelectionType.Part:
			if (Part != null)
			{
				Part.GetGizmoTransform(ModelInstID, out pos, out ori, out sca);
			}
			break;
		case EditorSelectionType.MeshFace:
			if (Mesh != null)
			{
				if (MeshPolygonID >= 0)
				{
					Mesh.GetPolygonCenter(MeshPolygonID, out pos);
				}
				else
				{
					Mesh.GetTriangleCenter(MeshFaceID, out pos);
				}
			}
			break;
		case EditorSelectionType.MeshEdge:
			if (Mesh != null)
			{
				Mesh.GetEdge(MeshEdgeID, out var p, out var p2);
				pos = (p + p2) / 2f;
			}
			break;
		case EditorSelectionType.MeshVertex:
			if (Mesh != null)
			{
				pos = Mesh.GetVertexPosition(MeshVertexID);
			}
			break;
		case EditorSelectionType.Mesh:
			if (Mesh != null)
			{
				if (Mesh.BoundingBox == default(BoundingBox))
				{
					Mesh.UpdateBounds();
				}
				pos = Mesh.BoundingBox.Center;
			}
			break;
		case EditorSelectionType.Model:
			if (Model != null)
			{
				pos = Model.GetBoundingBox(Entity?.Skeleton ?? Piece?.Skeleton).Center;
			}
			break;
		}
		if (Bone != null && (!local || Type == EditorSelectionType.Bone))
		{
			new Transform(in Bone.AnimTransform).TransformOut(pos, ori, sca, out pos, out ori, out sca);
		}
		if (Entity != null && !local)
		{
			Entity.GetTransform(InstanceID, out var pos2, out var ori2, out var sca2);
			new Transform(in pos2, in ori2, in sca2).TransformOut(pos, ori, sca, out pos, out ori, out sca);
		}
	}

	public void SetTransform(Vector3 pos, Quaternion ori, Vector3 sca, bool local = false)
	{
		if (Type != EditorSelectionType.Entity)
		{
			if (Entity != null && !local)
			{
				Entity.GetTransform(InstanceID, out var pos2, out var ori2, out var sca2);
				new Transform(in pos2, in ori2, in sca2).TransformInv(pos, ori, sca, out pos, out ori, out sca);
			}
			if (Bone != null && !local && Type != EditorSelectionType.Bone)
			{
				new Transform(in Bone.AnimTransform).TransformInv(pos, ori, sca, out pos, out ori, out sca);
			}
		}
		switch (Type)
		{
		case EditorSelectionType.Entity:
			if (Entity is { EditorLocked: false })
			{
				Entity.SetTransform(InstanceID, in pos, in ori, in sca);
				Entity.ApplyTransforms();
			}
			break;
		case EditorSelectionType.Light:
			_ = Light;
			return;
		case EditorSelectionType.Bone:
			if (Bone != null)
			{
				Bone.AnimTransform = Matrix4x4Ext.Transformation(sca, ori, pos);
				Bone.AnimTransformInv = Matrix4x4Ext.Invert(in Bone.AnimTransform);
				Bone.UpdateSkinTransform();
				Skeleton skeleton = Entity?.Skeleton ?? Piece?.Skeleton;
				if (skeleton != null)
				{
					skeleton.UpdateBoneTransforms(updateAnimTransforms: false);
					skeleton.UpdateThisFrame = true;
					_ = Piece is EditorHelperPiece;
				}
			}
			return;
		case EditorSelectionType.Part:
			if (Part != null)
			{
				Part.GetGizmoTransform(ModelInstID, out var _, out var _, out var sca3);
				Part.SetGizmoTransform(ModelInstID, in pos, in ori, in sca);
				Part.ApplyTransforms();
				(Piece as EditorHelperPiece)?.UpdatePartTransform(Part, ModelInstID, sca != sca3);
				Entity?.UpdateBounds();
			}
			return;
		case EditorSelectionType.MeshFace:
		case EditorSelectionType.MeshEdge:
		case EditorSelectionType.MeshVertex:
			_ = Part;
			break;
		}
		CustomTransform.Position = pos;
		CustomTransform.Orientation = ori;
		CustomTransform.Scale = sca;
	}

	public BoundingBox GetBoundingBox()
	{
		BoundingBox result = default;
		switch (Type)
		{
		case EditorSelectionType.Entity:
			if (Entity != null)
			{
				return Entity.BoundingBox;
			}
			break;
		case EditorSelectionType.Light:
			if (Light != null)
			{
				result = Light.BoundingBox;
			}
			break;
		case EditorSelectionType.Bone:
			if (Mesh != null)
			{
				result = Mesh.BoundingBox;
			}
			break;
		case EditorSelectionType.Part:
			if (Part != null)
			{
				if (Part.BoundingBox == default(BoundingBox))
				{
					Part.UpdateBounds();
				}
				result = Part.BoundingBox;
			}
			break;
		case EditorSelectionType.MeshFace:
		case EditorSelectionType.MeshEdge:
		case EditorSelectionType.MeshVertex:
		case EditorSelectionType.Mesh:
			if (Mesh != null)
			{
				if (Mesh.BoundingBox == default(BoundingBox))
				{
					Mesh.UpdateBounds();
				}
				result = Mesh.BoundingBox;
			}
			break;
		case EditorSelectionType.Model:
			if (Model != null)
			{
				result = Model.GetBoundingBox(Entity?.Skeleton ?? Piece?.Skeleton);
			}
			break;
		case EditorSelectionType.Piece:
			if (Piece != null)
			{
				if (Piece.BoundingBox == default(BoundingBox))
				{
					Piece.UpdateBounds();
				}
				result = Piece.BoundingBox;
			}
			break;
		}
		if (Bone != null)
		{
			result = result.Transform(in Bone.AnimTransform);
		}
		if (Entity != null)
		{
			result = result.Transform(in Entity.WorldTransform);
		}
		return result;
	}

	public Transform GetMeshEditorTransform()
	{
		Transform result = Transform.Identity;
		Entity?.GetTransform(InstanceID, out result.Position, out result.Orientation, out result.Scale);
		if (Bone != null)
		{
			result = result.TransformOut(new Transform(in Bone.AnimTransform));
		}
		if (Part != null && ModelInstID >= 0 && Part.PartInstances != null && ModelInstID < Part.PartInstances.Length)
		{
			ModelBatchInstance modelBatchInstance = Part.PartInstances[ModelInstID];
			result = result.TransformOut(new Transform(modelBatchInstance.GetTransform()));
		}
		return result;
	}

	public object GetInstanceData()
	{
		if (Type == EditorSelectionType.Part)
		{
			return Part?.GetInstance(ModelInstID);
		}
		return Entity?.GetBatch()?.GetInstance(InstanceID);
	}

	public object GetDisplayObject()
	{
		return this;
	}

	public void PausePhysics(bool pause)
	{
		if (Level != null && Level.PhysicsSim != null && Entity != null && Entity.Piece != null && Entity.Piece.Collider != null && Type == EditorSelectionType.Entity)
		{
			if (pause)
			{
				Level.PhysicsSim.SendCommand(PhysicsCommandType.PauseEntity, Entity);
				return;
			}
			Level.PhysicsSim.SendCommand(PhysicsCommandType.UpdateEntity, Entity);
			Level.PhysicsSim.SendCommand(PhysicsCommandType.ResumeEntity, Entity);
		}
	}

	public void UpdatePhysics()
	{
		if (Level != null && Level.PhysicsSim != null && Entity != null && Entity.Piece != null && Entity.Piece.Collider != null && (Type == EditorSelectionType.Entity || Part is Collider))
		{
			Level.PhysicsSim.SendCommand(PhysicsCommandType.UpdateEntity, Entity);
		}
	}

	public void ResetPhysics()
	{
		if (Level != null && Level.PhysicsSim != null && Entity != null && Entity.Piece != null && Entity.Piece.Collider != null && Type == EditorSelectionType.Entity)
		{
			Level.PhysicsSim.SendCommand(PhysicsCommandType.ResetEntity, Entity);
		}
	}

	public string PreventDeleteReason()
	{
		switch (Type)
		{
		case EditorSelectionType.Entity:
			if (Entity == null)
			{
				return null;
			}
			if (Entity.EditorLocked)
			{
				return "This object is a read-only part of the base map.";
			}
			if (Entity.ParentIndex >= 0)
			{
				return "Entity is LOD linked. TODO!";
			}
			if (Entity.LodLevel != 0)
			{
				return "Entity is LOD linked. TODO!";
			}
			if (Entity.Level == null)
			{
				return "Entity not yet deletable. TODO!";
			}
			break;
		case EditorSelectionType.Light:
		case EditorSelectionType.Bone:
		case EditorSelectionType.Mesh:
		case EditorSelectionType.Model:
		case EditorSelectionType.Piece:
			return $"Cannot delete {Type}. TODO!";
		}
		return null;
	}

	public void GatherForDelete(out BaseObject obj, out int id, out EditorHelperPiece helper)
	{
		obj = null;
		id = ((Type == EditorSelectionType.Part) ? ModelInstID : InstanceID);
		helper = Piece as EditorHelperPiece;
		switch (Type)
		{
		case EditorSelectionType.Object:
		case EditorSelectionType.Entity:
		case EditorSelectionType.Part:
			obj = Object;
			break;
		case EditorSelectionType.Light:
		case EditorSelectionType.Bone:
		case EditorSelectionType.MeshFace:
		case EditorSelectionType.MeshEdge:
		case EditorSelectionType.MeshVertex:
		case EditorSelectionType.Mesh:
		case EditorSelectionType.Model:
		case EditorSelectionType.Piece:
			break;
		}
	}

	public override bool Equals(object obj)
	{
		if (obj is EditorSelectionItem item)
		{
			return IsSameAs(in item);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return Type switch
		{
			EditorSelectionType.Entity => (Type, Entity, InstanceID).GetHashCode(), 
			EditorSelectionType.Light => (Type, Entity, InstanceID, Light).GetHashCode(), 
			EditorSelectionType.Bone => (Type, Entity, InstanceID, Bone).GetHashCode(), 
			EditorSelectionType.Part => (Type, Entity, InstanceID, Part, ModelInstID).GetHashCode(), 
			EditorSelectionType.MeshFace => (Type, Mesh, (MeshPolygonID < 0) ? MeshFaceID : MeshPolygonID).GetHashCode(), 
			EditorSelectionType.MeshEdge => (Type, Mesh, MeshEdgeID).GetHashCode(), 
			EditorSelectionType.MeshVertex => (Type, Mesh, MeshVertexID).GetHashCode(), 
			EditorSelectionType.Mesh => (Type, Mesh).GetHashCode(), 
			EditorSelectionType.Model => (Type, Model).GetHashCode(), 
			EditorSelectionType.Piece => (Type, Piece).GetHashCode(), 
			_ => (Type, Object).GetHashCode(), 
		};
	}

	public bool IsSameAs(in EditorSelectionItem item)
	{
		if (Type != item.Type)
		{
			return false;
		}
		switch (Type)
		{
		default:
			return Object == item.Object;
		case EditorSelectionType.Entity:
			if (Entity == item.Entity)
			{
				return InstanceID == item.InstanceID;
			}
			return false;
		case EditorSelectionType.Light:
			if (Entity == item.Entity && InstanceID == item.InstanceID)
			{
				return Light == item.Light;
			}
			return false;
		case EditorSelectionType.Bone:
			if (Entity == item.Entity && InstanceID == item.InstanceID)
			{
				return Bone == item.Bone;
			}
			return false;
		case EditorSelectionType.Part:
			if (Entity == item.Entity && InstanceID == item.InstanceID && Part == item.Part)
			{
				return ModelInstID == item.ModelInstID;
			}
			return false;
		case EditorSelectionType.MeshFace:
			if (Mesh == item.Mesh)
			{
				if (MeshPolygonID >= 0)
				{
					return MeshPolygonID == item.MeshPolygonID;
				}
				return MeshFaceID == item.MeshFaceID;
			}
			return false;
		case EditorSelectionType.MeshEdge:
			if (Mesh == item.Mesh)
			{
				return MeshEdgeID == item.MeshEdgeID;
			}
			return false;
		case EditorSelectionType.MeshVertex:
			if (Mesh == item.Mesh)
			{
				return MeshVertexID == item.MeshVertexID;
			}
			return false;
		case EditorSelectionType.Mesh:
			return Mesh == item.Mesh;
		case EditorSelectionType.Model:
			return Model == item.Model;
		case EditorSelectionType.Piece:
			return Piece == item.Piece;
		}
	}

	public bool IsEmpty()
	{
		switch (Type)
		{
		default:
			return Object == null;
		case EditorSelectionType.Entity:
			return Entity == null;
		case EditorSelectionType.Light:
			return Light == null;
		case EditorSelectionType.Bone:
			return Bone == null;
		case EditorSelectionType.Part:
			return Part == null;
		case EditorSelectionType.MeshFace:
			if (Mesh != null)
			{
				return MeshFaceID < 0;
			}
			return true;
		case EditorSelectionType.MeshEdge:
			if (Mesh != null)
			{
				return MeshEdgeID < 0;
			}
			return true;
		case EditorSelectionType.MeshVertex:
			if (Mesh != null)
			{
				return MeshVertexID < 0;
			}
			return true;
		case EditorSelectionType.Mesh:
			return Mesh == null;
		case EditorSelectionType.Model:
			return Model == null;
		case EditorSelectionType.Piece:
			return Piece == null;
		}
	}

	public string GetEntityName(int truncateLength = -1)
	{
		string text = "";
		if (Entity != null)
		{
			text = TextUtil.Truncate(Entity.Name ?? Entity.ToString(), truncateLength);
			if (InstanceID >= 0)
			{
				text = $"{text} : {InstanceID}";
			}
		}
		return text;
	}

	public string GetSelectionName(int truncateLength = -1)
	{
		if (Type == EditorSelectionType.Entity)
		{
			return GetEntityName(truncateLength);
		}
		string text = TextUtil.Truncate(Object?.Name ?? "(No name)", truncateLength);
		switch (Type)
		{
		case EditorSelectionType.MeshFace:
			if (MeshPolygonID >= 0)
			{
				return $"{MeshFaceID} : Polygon {MeshPolygonID} : {text}";
			}
			return $"{MeshFaceID} : {text}";
		case EditorSelectionType.MeshEdge:
			return $"{MeshEdgeID} : {text}";
		case EditorSelectionType.MeshVertex:
			return $"{MeshVertexID} : {text}";
		default:
			return text;
		}
	}

	public string GetSelectionTitle(int truncateLength = -1)
	{
		if (IsEmpty())
		{
			return "Nothing selected";
		}
		string selectionName = GetSelectionName(truncateLength);
		switch (Type)
		{
		default:
			return $"{Type} : {selectionName}";
		case EditorSelectionType.Entity:
			if (Entity is PrefabInstance)
			{
				return "Prefab : " + selectionName;
			}
			return "Entity : " + selectionName;
		case EditorSelectionType.Part:
		{
			if (!(Object is EditablePart editablePart))
			{
				return $"{Type} : {selectionName}";
			}
			string text = ((editablePart.Index >= 0) ? $" {editablePart.Index}" : "");
			string text2 = (string.IsNullOrEmpty(editablePart.Name) ? "" : (" : " + selectionName));
			return (string.IsNullOrEmpty(editablePart.PartTypeName) ? editablePart.PartShape.ToString() : editablePart.PartTypeName) + text + text2;
		}
		}
	}

	public override string ToString()
	{
		string entityName = GetEntityName(80);
		return Type switch
		{
			EditorSelectionType.Entity => entityName, 
			EditorSelectionType.Light => $"{entityName} : {Light?.Params.Type}", 
			EditorSelectionType.Bone => entityName + " : " + ((Bone?.Name != Entity?.Name) ? TextUtil.Truncate(Bone?.Name, 40) : ""), 
			EditorSelectionType.Part => $"{entityName} : {Part?.Name ?? (Part?.PartShape ?? EditablePartShape.None).ToString()} {((ModelInstID >= 0) ? ModelInstID.ToString() : "")}", 
			EditorSelectionType.MeshFace => $"{entityName} : {((Mesh?.Name != Entity?.Name) ? TextUtil.Truncate(Mesh?.Name, 40) : "")} : {((MeshPolygonID < 0) ? "Face" : "Polygon")} {((MeshPolygonID < 0) ? MeshFaceID : MeshPolygonID)}", 
			EditorSelectionType.MeshEdge => $"{entityName} : {((Mesh?.Name != Entity?.Name) ? TextUtil.Truncate(Mesh?.Name, 40) : "")} : Edge {MeshEdgeID}", 
			EditorSelectionType.MeshVertex => $"{entityName} : {((Mesh?.Name != Entity?.Name) ? TextUtil.Truncate(Mesh?.Name, 40) : "")} : Vertex {MeshVertexID}", 
			EditorSelectionType.Mesh => entityName + " : " + ((Mesh?.Name != Entity?.Name) ? TextUtil.Truncate(Mesh?.Name ?? "Mesh", 40) : "Mesh"), 
			EditorSelectionType.Model => entityName + " : " + ((Model?.Name != Entity?.Name) ? TextUtil.Truncate(Model?.Name ?? "Model", 40) : "Model"), 
			EditorSelectionType.Piece => entityName + " : " + ((Piece?.Name != Entity?.Name) ? TextUtil.Truncate(Piece?.Name ?? "Piece", 40) : "Piece"), 
			_ => Object?.ToString() ?? "(No name)", 
		};
	}
}
