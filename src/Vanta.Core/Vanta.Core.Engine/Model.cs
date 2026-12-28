using System.ComponentModel;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Model : BaseObject, MetaNode
{
	public bool RenderInMainView { get; set; } = true;

	public bool RenderInShadowView { get; set; } = true;

	public bool RenderInEnvmapView { get; set; } = true;

	public Mesh[] Meshes { get; set; }

	public ModelBatch Batch { get; set; }

	public SkeletonRig Rig { get; set; }

	public Model()
	{
	}

	public Model(params Mesh[] meshes)
	{
		Meshes = meshes;
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Enabled = reader.ReadBool("Enabled");
		RenderInMainView = reader.ReadBool("RenderInMainView");
		RenderInShadowView = reader.ReadBool("RenderInShadowView");
		RenderInEnvmapView = reader.ReadBool("RenderInEnvmapView");
		Meshes = reader.ReadNodeArray<Mesh>("Meshes");
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteBool("Enabled", Enabled);
		writer.WriteBool("RenderInMainView", RenderInMainView);
		writer.WriteBool("RenderInShadowView", RenderInShadowView);
		writer.WriteBool("RenderInEnvmapView", RenderInEnvmapView);
		writer.WriteNodeArray("Meshes", Meshes);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	/// <summary>The same model with other meshes; this one stays as it is.</summary>
	public Model WithMeshes(Mesh[] meshes)
	{
		var copy = (Model)MemberwiseClone();
		copy.Meshes = meshes;
		return copy;
	}

	public bool RenderInView(SceneViewType viewType)
	{
		if (!Enabled)
		{
			return false;
		}
		return viewType switch
		{
			SceneViewType.ShadowMap => RenderInShadowView, 
			SceneViewType.EnviroMap => RenderInEnvmapView, 
			_ => RenderInMainView, 
		};
	}

	public BoundingBox GetBoundingBox(Skeleton skel)
	{
		Mesh[] meshes = Meshes;
		if (meshes == null)
		{
			return default;
		}
		if (meshes.Length == 0)
		{
			return default;
		}
		BoundingBox result = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));
		Mesh[] array = meshes;
		foreach (Mesh mesh in array)
		{
			if (mesh == null)
			{
				continue;
			}
			if (mesh.BoundingBox == default(BoundingBox))
			{
				mesh.UpdateBounds();
			}
			BoundingBox boundingBox = mesh.BoundingBox;
			if (mesh.BoneIndex >= 0 && skel != null && mesh.Rig?.IsSkin != true)
			{
				Bone bone = skel.GetBone(mesh.BoneIndex);
				if (bone != null)
				{
					boundingBox = boundingBox.Transform(in bone.AnimTransform);
				}
			}
			result.Minimum = Vector3.Min(result.Minimum, boundingBox.Minimum);
			result.Maximum = Vector3.Max(result.Maximum, boundingBox.Maximum);
		}
		if (result.Minimum == new Vector3(float.MaxValue))
		{
			return default;
		}
		return result;
	}

	public void SetBoneIndex(int boneIndex)
	{
		if (Meshes == null)
		{
			return;
		}
		Mesh[] meshes = Meshes;
		foreach (Mesh mesh in meshes)
		{
			if (mesh != null)
			{
				mesh.BoneIndex = boneIndex;
			}
		}
	}

	public override string ToString()
	{
		string text = $"{Meshes?.Length ?? 0} meshes";
		if (Batch != null)
		{
			text = $"{text}, {Batch.InstanceCount} instances";
		}
		if (!string.IsNullOrEmpty(Name))
		{
			return Name + " : " + text;
		}
		return text;
	}
}
