using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Piece : BaseObject, MetaNode
{
	public bool ImmediateLoad;

	public bool UpdateThisFrame;

	public float MetersPerUnit { get; set; } = 1f;

	public int MinShadowLod { get; set; } = -1;

	public int MaxShadowLod { get; set; } = -1;

	public Model[] AllModels { get; set; }

	public PieceLod[] Lods { get; set; }

	public BoundingBox BoundingBox { get; set; }

	public BoundingSphere BoundingSphere { get; set; }

	public Skeleton Skeleton { get; set; }

	public Light[] Lights { get; set; }

	public BoundingBox LightsBox { get; set; }

	public TexturePack TexturePack { get; set; }

	public Collider Collider { get; set; }

	public Navmesh Navmesh { get; set; }

	public EditablePart[] Parts { get; set; }

	public Piece()
	{
	}

	public Piece(Mesh mesh, float lodDist = 10000f)
	{
		Model model = new Model
		{
			Meshes = new Mesh[1] { mesh },
			Name = mesh.Name
		};
		PieceLod pieceLod = new PieceLod
		{
			Models = new Model[1] { model },
			LodDist = lodDist
		};
		Lods = new PieceLod[1] { pieceLod };
		Name = mesh.Name;
		UpdateAllModels();
		UpdateBounds();
		if (mesh is Shape shape)
		{
			Collider = shape.Collider;
		}
	}

	public Piece(string name, float lodDist, params Mesh[] meshes)
	{
		Model model = new Model
		{
			Meshes = meshes,
			Name = name
		};
		PieceLod pieceLod = new PieceLod
		{
			Models = new Model[1] { model },
			LodDist = lodDist
		};
		Lods = new PieceLod[1] { pieceLod };
		Name = name;
		UpdateAllModels();
		UpdateBounds();
	}

	public Piece(string name, params Model[] models)
	{
		PieceLod pieceLod = new PieceLod
		{
			Models = models,
			LodDist = 10000f
		};
		Lods = new PieceLod[1] { pieceLod };
		Name = name;
		UpdateAllModels();
		UpdateBounds();
	}

	public Piece(string name, params EditablePart[] parts)
	{
		Parts = parts;
		Name = name;
		UpdateBounds();
	}

	/// <summary>The same piece with some meshes replaced; everything else is shared with this one, which stays as it is.</summary>
	public Piece WithMeshes(System.Func<Mesh, Mesh> replace)
	{
		var copy = (Piece)MemberwiseClone();
		var models = new Dictionary<Model, Model>();
		Model Copy(Model m)
		{
			if (m == null) return null;
			if (!models.TryGetValue(m, out var c))
				models[m] = c = m.WithMeshes(m.Meshes == null ? null : System.Array.ConvertAll(m.Meshes, x => x == null ? null : replace(x)));
			return c;
		}
		if (Lods != null)
			copy.Lods = System.Array.ConvertAll(Lods, l => l == null ? null : new PieceLod { LodDist = l.LodDist, Models = l.Models == null ? null : System.Array.ConvertAll(l.Models, Copy) });
		if (AllModels != null) copy.AllModels = System.Array.ConvertAll(AllModels, Copy);
		return copy;
	}

	public void UpdateAllModels()
	{
		int num = 0;
		if (Lods != null)
		{
			for (int i = 0; i < Lods.Length; i++)
			{
				PieceLod pieceLod = Lods[i];
				if (pieceLod != null && pieceLod.Models != null)
				{
					num += pieceLod.Models.Length;
				}
			}
			if (num > 0)
			{
				Model[] array = new Model[num];
				num = 0;
				int num2 = -1;
				int maxShadowLod = -1;
				for (int j = 0; j < Lods.Length; j++)
				{
					PieceLod pieceLod2 = Lods[j];
					if (pieceLod2 == null || pieceLod2.Models == null)
					{
						continue;
					}
					for (int k = 0; k < pieceLod2.Models.Length; k++)
					{
						Model model = (array[num] = pieceLod2.Models[k]);
						num++;
						if (model != null && model.RenderInShadowView)
						{
							maxShadowLod = j;
							if (num2 == -1)
							{
								num2 = j;
							}
						}
					}
				}
				MinShadowLod = num2;
				MaxShadowLod = maxShadowLod;
				AllModels = array;
				return;
			}
		}
		MinShadowLod = -1;
		MaxShadowLod = -1;
		AllModels = null;
	}

	public void UpdateBounds()
	{
		if (AllModels != null)
		{
			BoundingBox = GetAllModelsBounds(Skeleton);
			BoundingSphere = new BoundingSphere(BoundingBox.Center, BoundingBox.Size.Length() * 0.5f);
		}
		else if (Collider != null)
		{
			BoundingBox = Collider.BoundingBox;
			BoundingSphere = new BoundingSphere(BoundingBox.Center, BoundingBox.Size.Length() * 0.5f);
		}
		else if (Navmesh != null)
		{
			BoundingBox = Navmesh.BoundingBox;
			BoundingSphere = new BoundingSphere(BoundingBox.Center, BoundingBox.Size.Length() * 0.5f);
		}
		else if (Parts != null)
		{
			Vector3 vector = new Vector3(float.MaxValue);
			Vector3 vector2 = new Vector3(float.MinValue);
			EditablePart[] parts = Parts;
			foreach (EditablePart editablePart in parts)
			{
				if (editablePart != null)
				{
					BoundingBox boundingBox = editablePart.BoundingBox;
					_ = boundingBox.Center;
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
			BoundingBox = new BoundingBox(vector, vector2);
			BoundingSphere = new BoundingSphere(BoundingBox.Center, BoundingBox.Size.Length() * 0.5f);
		}
		if (Lights == null)
		{
			return;
		}
		Vector3 vector3 = new Vector3(float.MaxValue);
		Vector3 vector4 = new Vector3(float.MinValue);
		Light[] lights = Lights;
		foreach (Light light in lights)
		{
			if (light != null)
			{
				BoundingBox boundingBox2 = light.BoundingBox;
				Bone bone = Skeleton?.GetBone(light.Params.BoneIndex);
				if (bone != null)
				{
					boundingBox2 = boundingBox2.Transform(in bone.AnimTransform);
				}
				vector3 = Vector3.Min(vector3, boundingBox2.Minimum);
				vector4 = Vector3.Max(vector4, boundingBox2.Maximum);
			}
		}
		if (vector3 == new Vector3(float.MaxValue))
		{
			vector3 = Vector3.Zero;
		}
		if (vector4 == new Vector3(float.MinValue))
		{
			vector4 = Vector3.Zero;
		}
		LightsBox = new BoundingBox(vector3, vector4);
		if (BoundingBox.Minimum == BoundingBox.Maximum)
		{
			BoundingBox = LightsBox;
		}
	}

	public BoundingBox GetAllModelsBounds(Skeleton skel)
	{
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		Model[] allModels = AllModels;
		foreach (Model model in allModels)
		{
			if (model?.Batch != null)
			{
				BoundingBox bounds = model.Batch.GetBounds();
				_ = bounds.Center;
				vector = Vector3.Min(vector, bounds.Minimum);
				vector2 = Vector3.Max(vector2, bounds.Maximum);
			}
			else
			{
				if (model?.Meshes == null)
				{
					continue;
				}
				Mesh[] meshes = model.Meshes;
				foreach (Mesh mesh in meshes)
				{
					if (mesh != null)
					{
						Vector3 v = mesh.BoundingSphere.Center;
						BoundingBox boundingBox = mesh.BoundingBox;
						Bone bone = skel?.GetBone(mesh.BoneIndex, model.Rig);
						if (bone != null)
						{
							v = bone.AnimTransform.MultiplyW(in v);
							boundingBox = boundingBox.Transform(in bone.AnimTransform);
						}
						vector = Vector3.Min(vector, boundingBox.Minimum);
						vector2 = Vector3.Max(vector2, boundingBox.Maximum);
					}
				}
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
		return new BoundingBox(vector, vector2);
	}

	public bool RayIntersect(SceneRayIntersection ri, Skeleton eskel)
	{
		if (!Enabled)
		{
			return false;
		}
		bool result = false;
		Ray ray = ri.Ray;
		if (ri.Mode == SceneRayIntersectionMode.Mesh)
		{
			if (Lods == null)
			{
				return false;
			}
			if (Lods.Length < 1)
			{
				return false;
			}
			PieceLod pieceLod = Lods[0];
			if (pieceLod == null)
			{
				for (int i = 1; i < Lods.Length; i++)
				{
					pieceLod = Lods[i];
					if (pieceLod != null)
					{
						break;
					}
				}
			}
			if (pieceLod == null)
			{
				return false;
			}
			if (pieceLod.Models == null)
			{
				return false;
			}
			for (int j = 0; j < pieceLod.Models.Length; j++)
			{
				Model model = pieceLod.Models[j];
				if (model == null || !model.Enabled || !model.RenderInMainView)
				{
					continue;
				}
				if (model.Batch != null)
				{
					if (ri.CanHitInstances && model.Batch.RayIntersect(ri))
					{
						ri.CurrentHitPiece = this;
						ri.CurrentHitModel = model;
						result = true;
					}
				}
				else
				{
					if (model.Meshes == null)
					{
						continue;
					}
					for (int k = 0; k < model.Meshes.Length; k++)
					{
						Mesh mesh = model.Meshes[k];
						if (mesh != null && mesh.Enabled)
						{
							Bone bone = (eskel ?? Skeleton)?.GetBone(mesh.BoneIndex, model.Rig);
							if (bone != null)
							{
								ri.Ray.Position = bone.AnimTransformInv.MultiplyW(in ray.Position);
								ri.Ray.Direction = bone.AnimTransformInv.MultiplyRot(in ray.Direction);
							}
							if (mesh.RayIntersect(ri))
							{
								ri.CurrentHitPiece = this;
								ri.CurrentHitModel = model;
								ri.CurrentHitModelInst = -1;
								ri.CurrentHitBone = bone;
								result = true;
							}
							ri.Ray = ray;
						}
					}
				}
			}
		}
		else if (ri.Mode == SceneRayIntersectionMode.Light && Lights != null)
		{
			for (int l = 0; l < Lights.Length; l++)
			{
				Light light = Lights[l];
				if (light != null)
				{
					Bone bone2 = (eskel ?? Skeleton)?.GetBone(light.Params.BoneIndex);
					if (bone2 != null)
					{
						ri.Ray.Position = bone2.AnimTransformInv.MultiplyW(in ray.Position);
						ri.Ray.Direction = bone2.AnimTransformInv.MultiplyRot(in ray.Direction);
					}
					if (light.RayIntersect(ri))
					{
						ri.CurrentHitPiece = this;
						ri.CurrentHitLight = light;
						ri.CurrentHitBone = bone2;
						result = true;
					}
					ri.Ray = ray;
				}
			}
		}
		return result;
	}

	public virtual void GetEditableParts(List<EditablePart> parts, JenkHash mode)
	{
		switch (mode)
		{
		case 1053388389u:
			if (Collider != null)
			{
				parts.Add(Collider);
			}
			return;
		case 1482160697u:
			if (Navmesh != null)
			{
				parts.Add(Navmesh);
			}
			return;
		}
		if (Parts == null)
		{
			return;
		}
		for (int i = 0; i < Parts.Length; i++)
		{
			EditablePart editablePart = Parts[i];
			if (editablePart != null && (uint)editablePart.SelectionMode == (uint)mode)
			{
				parts.Add(editablePart);
			}
		}
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Enabled = reader.ReadBool("Enabled");
		ImmediateLoad = reader.ReadBool("ImmediateLoad");
		MetersPerUnit = reader.ReadSingle("MetersPerUnit");
		BoundingBox = reader.ReadStruct<BoundingBox>("BoundingBox");
		BoundingSphere = reader.ReadStruct<BoundingSphere>("BoundingSphere");
		Skeleton = reader.ReadNode<Skeleton>("Skeleton");
		Collider = reader.ReadNode<Collider>("Collider");
		Lights = reader.ReadNodeArray<Light>("Lights");
		Lods = reader.ReadNodeArray<PieceLod>("Lods");
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteBool("Enabled", Enabled);
		writer.WriteBool("ImmediateLoad", ImmediateLoad);
		writer.WriteSingle("MetersPerUnit", MetersPerUnit);
		writer.WriteStruct<BoundingBox>("BoundingBox", BoundingBox);
		writer.WriteStruct<BoundingSphere>("BoundingSphere", BoundingSphere);
		writer.WriteNode("Skeleton", Skeleton);
		writer.WriteNode("Collider", Collider);
		writer.WriteNodeArray("Lights", Lights);
		writer.WriteNodeArray("Lods", Lods);
	}

	public static Piece CreateCompound(string name, Shape[] shapes, Matrix3x4[] xforms, bool useskel = false)
	{
		Skeleton skeleton = (useskel ? Skeleton.Create(xforms) : null);
		List<Collider> list = new List<Collider>();
		for (int i = 0; i < shapes.Length; i++)
		{
			Shape shape = shapes[i];
			if (useskel)
			{
				shape.BoneIndex = i + 1;
			}
			else
			{
				shape.MeshTransformMode = 1u;
				shape.MeshTransform = xforms[i];
				shape.BuildBVH();
				shape.UpdateBounds();
			}
			if (shape.Collider != null)
			{
				if (useskel)
				{
					shape.Collider.BoneIndex = i + 1;
				}
				else
				{
					shape.Collider.PartTransform = xforms[i];
				}
				list.Add(shape.Collider);
			}
		}
		Collider collider = Collider.CreateCompound(list.ToArray());
		Model model = new Model();
		model.Meshes = shapes;
		model.Name = name;
		Model model2 = model;
		Piece piece = new Piece();
		PieceLod pieceLod = new PieceLod();
		pieceLod.Models = new Model[1] { model2 };
		pieceLod.LodDist = 10000f;
		PieceLod pieceLod2 = pieceLod;
		piece.Name = name;
		piece.Lods = new PieceLod[1] { pieceLod2 };
		piece.Skeleton = skeleton;
		piece.Collider = collider;
		piece.UpdateAllModels();
		piece.UpdateBounds();
		return piece;
	}

	public Mesh GetFirstMesh()
	{
		if (AllModels == null)
		{
			return null;
		}
		if (AllModels.Length == 0)
		{
			return null;
		}
		Model model = AllModels[0];
		if (model == null)
		{
			return null;
		}
		if (model.Meshes == null)
		{
			return null;
		}
		if (model.Meshes.Length == 0)
		{
			return null;
		}
		return model.Meshes[0];
	}

	public void GetAllMeshes(List<Mesh> output)
	{
		if (AllModels == null || AllModels.Length == 0)
		{
			return;
		}
		Model[] allModels = AllModels;
		foreach (Model model in allModels)
		{
			if (model?.Meshes != null)
			{
				output.AddRange(model.Meshes);
			}
		}
	}

	public void SetFilePack(FilePack filePack, bool updateMeshes = true)
	{
		FilePack = filePack;
		if (!updateMeshes || AllModels == null)
		{
			return;
		}
		Model[] allModels = AllModels;
		foreach (Model model in allModels)
		{
			if (model == null || model.Meshes == null)
			{
				continue;
			}
			Mesh[] meshes = model.Meshes;
			foreach (Mesh mesh in meshes)
			{
				if (mesh != null)
				{
					mesh.FilePack = filePack;
				}
			}
		}
	}

	public void ApplyTextures(IEnumerable<TexturePack> texturePacks)
	{
		if (texturePacks == null)
		{
			return;
		}
		Model[] allModels = AllModels;
		if (allModels == null)
		{
			return;
		}
		foreach (Model model in allModels)
		{
			if (model == null || model.Meshes == null)
			{
				continue;
			}
			for (int j = 0; j < model.Meshes.Length; j++)
			{
				Mesh mesh = model.Meshes[j];
				if (mesh == null || mesh.Textures == null)
				{
					continue;
				}
				for (int k = 0; k < mesh.Textures.Length; k++)
				{
					Texture texture = mesh.Textures[k];
					if (texture == null)
					{
						continue;
					}
					string key = texture.Name?.ToLowerInvariant() ?? "";
					bool flag = false;
					foreach (TexturePack texturePack in texturePacks)
					{
						if (texturePack.Textures != null && texturePack.Textures.TryGetValue(key, out var value))
						{
							flag = true;
							mesh.Textures[k] = value;
							break;
						}
					}
				}
			}
		}
	}

	public override string ToString()
	{
		string text = ((Name != null) ? (Name + " : ") : "");
		string text2 = ((AllModels != null) ? $"{AllModels.Length} models, {Lods?.Length ?? 0} lods" : null);
		string text3 = ((Collider != null) ? ("Collider: " + Collider.ToString()) : null);
		if (text2 != null)
		{
			text += text2;
			if (text3 != null)
			{
				text = text + ", " + text3;
			}
		}
		else if (text3 != null)
		{
			text += text3;
		}
		return text;
	}
}
