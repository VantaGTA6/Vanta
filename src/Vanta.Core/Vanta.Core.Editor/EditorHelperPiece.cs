using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class EditorHelperPiece : Piece
{
	public bool InvalidateSelectionGeometry;

	public Dictionary<EditablePart, Model> PartsLookup;

	public Piece EditorPiece { get; set; }

	public EditorHelperPiece(Model[] models)
		: base("EditorHelper", models)
	{
	}

	public void UpdatePartTransform(EditablePart part, int instID, bool scaleUpdate)
	{
		GetPartHelperMesh(part, out var model, out var mesh);
		if (mesh == null || mesh.Tag != part)
		{
			return;
		}
		if (instID >= 0)
		{
			ModelBatch batch = model.Batch;
			ModelBatchInstance[] partInstances = part.PartInstances;
			if (batch == null || batch.InstanceCount != partInstances.Length)
			{
				return;
			}
			model.Batch.Update(partInstances);
		}
		else
		{
			mesh.UpdateTransform(in part.PartTransform);
			if (scaleUpdate)
			{
				Mesh mesh2 = CreateOrGetPartMesh(part);
				mesh.VertexCount = mesh2.VertexCount;
				mesh.VertexData = mesh2.VertexData;
				mesh.Indices = mesh2.Indices;
				mesh.UpdateBounds();
				mesh.BuildBVH();
				mesh.UpdateType = MeshUpdateType.Full;
				mesh.UpdateThisFrame = true;
			}
		}
		if (scaleUpdate)
		{
			InvalidateSelectionGeometry = true;
		}
		UpdateBounds();
	}

	public void UpdatePartDelete(EditablePart part, int instID, bool deleted)
	{
		GetPartHelperMesh(part, out var model, out var mesh);
		if (mesh == null || mesh.Tag != part || instID >= 0 || Lods == null || Lods.Length == 0)
		{
			return;
		}
		PieceLod pieceLod = Lods[0];
		if (pieceLod == null)
		{
			return;
		}
		Model[] models = Lods[0].Models;
		if (models == null)
		{
			return;
		}
		List<Model> list = new List<Model>();
		if (deleted)
		{
			Model[] array = models;
			foreach (Model model2 in array)
			{
				if (model2 != model)
				{
					list.Add(model2);
				}
			}
		}
		else
		{
			list.AddRange(models);
			list.Add(model);
		}
		pieceLod.Models = list.ToArray();
		UpdateAllModels();
		UpdateThisFrame = true;
	}

	public void GetPartHelperMesh(EditablePart part, out Model model, out Mesh mesh)
	{
		mesh = null;
		model = null;
		if (part != null)
		{
			PartsLookup?.TryGetValue(part, out model);
			if (model != null && model.Meshes != null && model.Meshes.Length != 0)
			{
				mesh = model.Meshes[0];
			}
		}
	}

	public void GetBoneHelperMesh(Bone bone, out Model model, out Mesh mesh)
	{
		mesh = null;
		model = null;
		if (bone == null)
		{
			return;
		}
		Model[] allModels = AllModels;
		if (allModels == null)
		{
			return;
		}
		Model[] array = allModels;
		foreach (Model model2 in array)
		{
			Mesh[] array2 = model2?.Meshes;
			if (array2 == null)
			{
				continue;
			}
			Mesh[] array3 = array2;
			foreach (Mesh mesh2 in array3)
			{
				if (mesh2?.Tag == bone)
				{
					mesh = mesh2;
					model = model2;
					return;
				}
			}
		}
	}

	public static EditorHelperPiece CreateHelperPiece(Piece orig, JenkHash mode)
	{
		return (uint)mode switch
		{
			236172790u => CreateLightsPiece(orig), 
			3888315107u => CreateSkeletonPiece(orig), 
			_ => CreateEditablePartsPiece(orig, mode), 
		};
	}

	private static EditorHelperPiece CreateEditablePartsPiece(Piece orig, JenkHash mode)
	{
		List<EditablePart> list = new List<EditablePart>();
		orig.GetEditableParts(list, mode);
		if (list.Count == 0)
		{
			return null;
		}
		for (int i = 0; i < list.Count; i++)
		{
			EditablePart editablePart = list[i];
			if (editablePart.PartChildren != null)
			{
				EditablePart[] partChildren = editablePart.PartChildren;
				foreach (EditablePart editablePart2 in partChildren)
				{
					if (editablePart2 != null)
					{
						list.Add(editablePart2);
					}
				}
			}
			if (!(editablePart is Collider { CompoundParts: not null, CompoundParts: var compoundParts }))
			{
				continue;
			}
			foreach (Collider collider2 in compoundParts)
			{
				if (collider2 != null)
				{
					list.Add(collider2);
				}
			}
		}
		List<Model> list2 = new List<Model>();
		Dictionary<EditablePart, Model> dictionary = new Dictionary<EditablePart, Model>();
		foreach (EditablePart item in list)
		{
			Mesh mesh = CreateOrGetPartMesh(item);
			if (mesh != null)
			{
				mesh.Tag = item;
				mesh.BoneIndex = item.BoneIndex;
				if (!item.PartTransform.IsIdentity())
				{
					mesh.MeshTransformMode = 1u;
					mesh.MeshTransform = item.PartTransform;
					mesh.UpdateBounds();
					mesh.BuildBVH();
				}
				Model model = new Model(mesh)
				{
					Name = mesh.Name
				};
				if (item.PartInstances != null)
				{
					model.Batch = new ModelBatch(model, item.PartInstances);
				}
				list2.Add(model);
				dictionary[item] = model;
			}
		}
		if (list2.Count == 0)
		{
			return null;
		}
		return new EditorHelperPiece(list2.ToArray())
		{
			PartsLookup = dictionary,
			EditorPiece = orig,
			Name = orig.Name,
			Skeleton = orig.Skeleton,
			Collider = orig.Collider
		};
	}

	private static EditorHelperPiece CreateSkeletonPiece(Piece orig)
	{
		Skeleton skel = orig.Skeleton;
		Bone[] array = skel?.Bones;
		if (array == null)
		{
			return null;
		}
		bool flag = false;
		Bone[] array2 = array;
		foreach (Bone bone in array2)
		{
			if (bone != null && bone.DisplaySize == Vector4.Zero)
			{
				flag = true;
				break;
			}
		}
		if (flag)
		{
			float num = 0.05f;
			float num2 = orig.BoundingSphere.Radius * 0.004f;
			float val = orig.BoundingSphere.Radius * 0.02f;
			array2 = array;
			foreach (Bone bone2 in array2)
			{
				if (bone2 == null || bone2.DisplaySize != Vector4.Zero)
				{
					continue;
				}
				Vector4 zero = Vector4.Zero;
				Vector4 v = Vector4.Zero;
				Bone[] array3 = array;
				foreach (Bone bone3 in array3)
				{
					if (bone3 != null && bone3.Parent == bone2)
					{
						zero += new Vector4(bone3.Position, 1f);
						float num3 = bone3.Position.Length();
						if (num3 > v.W)
						{
							v = new Vector4(bone3.Position, num3);
						}
					}
				}
				if (zero.W > 1f)
				{
					zero *= 1f / zero.W;
				}
				Vector3 value = (zero.XYZ() + v.XYZ()) * 0.5f;
				Vector3 vector = Vector3.Abs(value);
				Vector3 vector2 = Vector3.UnitZ;
				float num4 = value.Z;
				if (vector.X >= vector.Y && vector.X > vector.Z)
				{
					vector2 = Vector3.UnitX;
					num4 = value.X;
				}
				if (vector.Y >= vector.X && vector.Y > vector.Z)
				{
					vector2 = Vector3.UnitY;
					num4 = value.Y;
				}
				float num5 = MathF.Abs(num4);
				float num6 = bone2.Position.Length();
				float w = Math.Max(Math.Min((num5 + num6) * num, val), num2);
				bone2.DisplaySize = new Vector4(vector2 * num4, w);
			}
			array2 = array;
			foreach (Bone bone4 in array2)
			{
				if (bone4 != null)
				{
					Vector4 displaySize = bone4.DisplaySize;
					if (displaySize.W < num2 && bone4.Parent != null)
					{
						displaySize.W = bone4.Parent.DisplaySize.W;
					}
					bone4.DisplaySize = displaySize;
				}
			}
		}
		List<Model> models = new List<Model>();
		List<Mesh> meshes = new List<Mesh>();
		bool userig = array.Length > 256;
		List<int> rigis = (userig ? new List<int>() : null);
		for (int k = 0; k < array.Length; k++)
		{
			Bone bone5 = array[k];
			if (bone5 == null)
			{
				continue;
			}
			Vector4 displaySize2 = bone5.DisplaySize;
			Vector3 v2 = Vector3.Abs(displaySize2.XYZ());
			Vector3 safeNormal = v2.GetSafeNormal(default(Vector3));
			float num7;
			if (v2.X > v2.Y && v2.X > v2.Z)
			{
				num7 = displaySize2.X;
			}
			else
			{
				num7 = ((v2.Y > v2.Z) ? displaySize2.Y : displaySize2.Z);
			}
			float w2 = displaySize2.W;
			Vector3 vector3 = (Vector3.One - safeNormal) * w2;
			float num8 = MathF.Max(MathF.Abs(num7) - w2, w2 * 0.1f);
			Vector3 vector4 = vector3 + safeNormal * num8;
			Vector3 vector5 = vector3 + safeNormal * MathF.Min(w2, num8);
			bool flag2 = num7 > 0f;
			Vector3 sizep = (flag2 ? vector4 : vector5);
			Vector3 sizen = (flag2 ? vector5 : vector4);
			Matrix3x4 value2 = Matrix3x4.CreateTranslation(safeNormal * (flag2 ? w2 : (0f - w2)));
			Shape shape = Shape.CreateOctahedron(sizep, sizen, 4290822336u, value2);
			shape.BoneIndex = (userig ? rigis.Count : k);
			shape.RigMode = (userig ? MeshRigMode.ModelRig : MeshRigMode.Default);
			shape.Tag = bone5;
			meshes.Add(shape);
			if (userig)
			{
				rigis.Add(k);
				if (rigis.Count == 256)
				{
					createModel();
				}
			}
		}
		if (meshes.Count > 0)
		{
			createModel();
		}
		EditorHelperPiece editorHelperPiece = new EditorHelperPiece(models.ToArray());
		editorHelperPiece.EditorPiece = orig;
		editorHelperPiece.Name = orig.Name;
		editorHelperPiece.Skeleton = skel;
		editorHelperPiece.UpdateBounds();
		return editorHelperPiece;
		void createModel()
		{
			Model model = new Model(meshes.ToArray());
			if (userig)
			{
				model.Rig = new SkeletonRig(skel, isSkin: false, rigis.ToArray());
				rigis.Clear();
			}
			meshes.Clear();
			models.Add(model);
		}
	}

	private static EditorHelperPiece CreateLightsPiece(Piece orig)
	{
		_ = orig.Lights;
		return null;
	}

	public static Mesh CreateOrGetPartMesh(EditablePart part, int instID = -1, uint colour = 0u)
	{
		Vector3 size = part.PartSize;
		bool recenter = true;
		if (instID >= 0)
		{
			ref ModelBatchInstance reference = ref part.PartInstances[instID];
			size = new Vector3(reference.ParamX, reference.ParamY, reference.ParamZ);
			recenter = false;
		}
		Mesh mesh;
		if ((mesh = Shape.CreatePart(part.PartShape, size, (colour == 0) ? ((uint)part.PartColour.ToRgba()) : colour, recenter)) == null && part.PartMesh != null)
		{
			mesh = part.PartMesh;
		}
		else if (mesh != null && part.PartColour.Alpha != 1f)
		{
			mesh.ShaderInputs = mesh.Shader.CreateShaderInputs();
			mesh.ShaderInputs.SetFloat(1297270271u, 0.2f);
			mesh.ShaderState = ShaderState.SolidNoDepth;
			mesh.ShaderBucket = ShaderBucket.Alpha1;
		}
		return mesh;
	}
}
