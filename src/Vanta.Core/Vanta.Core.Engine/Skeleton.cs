using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Skeleton : BaseObject, MetaNode
{
	public bool AnimateRenderables;

	public bool UpdateThisFrame;

	public Matrix3x4[] BoneTransforms;

	public Matrix3x4[] SkinTransforms;

	public Bone[] Bones { get; set; }

	public Dictionary<string, Bone> BonesDictionary { get; set; }

	public void BuildBonesDictionary()
	{
		if (Bones == null)
		{
			BonesDictionary = null;
			return;
		}
		Dictionary<string, Bone> dictionary = new Dictionary<string, Bone>(Bones.Length);
		Bone[] bones = Bones;
		foreach (Bone bone in bones)
		{
			dictionary[bone.Name] = bone;
		}
		BonesDictionary = dictionary;
	}

	public void ResetBoneTransforms()
	{
		if (Bones != null)
		{
			for (int i = 0; i < Bones.Length; i++)
			{
				Bones[i].ResetAnimTransform();
			}
			UpdateBoneTransforms();
		}
	}

	public void UpdateBoneTransforms(bool updateAnimTransforms = true)
	{
		if (Bones == null)
		{
			return;
		}
		if (BoneTransforms == null || BoneTransforms.Length != Bones.Length)
		{
			BoneTransforms = new Matrix3x4[Bones.Length];
			SkinTransforms = new Matrix3x4[Bones.Length];
		}
		if (updateAnimTransforms)
		{
			for (int i = 0; i < Bones.Length; i++)
			{
				Bone obj = Bones[i];
				obj.UpdateAnimTransform();
				obj.UpdateSkinTransform();
			}
		}
		for (int j = 0; j < Bones.Length; j++)
		{
			Bone obj2 = Bones[j];
			Matrix4x4 animTransform = obj2.AnimTransform;
			Matrix4x4 skinTransform = obj2.SkinTransform;
			BoneTransforms[j] = new Matrix3x4(animTransform.Column1(), animTransform.Column2(), animTransform.Column3());
			SkinTransforms[j] = new Matrix3x4(skinTransform.Column1(), skinTransform.Column2(), skinTransform.Column3());
		}
	}

	public void UpdateSkinTransform(int boneIndex, bool updateAnimTransform = true)
	{
		if (Bones != null && SkinTransforms != null && boneIndex >= 0 && boneIndex < Bones.Length && boneIndex < SkinTransforms.Length)
		{
			Bone bone = Bones[boneIndex];
			if (updateAnimTransform)
			{
				bone.UpdateAnimTransform();
			}
			bone.UpdateSkinTransform();
			Matrix4x4 skinTransform = bone.SkinTransform;
			SkinTransforms[boneIndex] = new Matrix3x4(skinTransform.Column1(), skinTransform.Column2(), skinTransform.Column3());
			if (updateAnimTransform && boneIndex < BoneTransforms.Length)
			{
				Matrix4x4 animTransform = bone.AnimTransform;
				BoneTransforms[boneIndex] = new Matrix3x4(animTransform.Column1(), animTransform.Column2(), animTransform.Column3());
			}
		}
	}

	public Bone GetBone(int index, SkeletonRig rig = null)
	{
		if (Bones == null)
		{
			return null;
		}
		if (index < 0)
		{
			return null;
		}
		if (rig != null && rig.BoneIndexes != null && index < rig.BoneIndexes.Length)
		{
			index = rig.BoneIndexes[index];
		}
		if (index >= Bones.Length)
		{
			return null;
		}
		return Bones[index];
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Bones = reader.ReadNodeArray<Bone>("Bones");
		ResetBoneTransforms();
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteNodeArray("Bones", Bones);
	}

	public static Skeleton Create(Matrix3x4[] xforms)
	{
		Skeleton skeleton = new Skeleton();
		int num = (xforms?.Length ?? 0) + 1;
		Bone[] array = new Bone[num];
		Bone parent = (array[0] = new Bone
		{
			Name = "root"
		});
		for (int i = 1; i < num; i++)
		{
			ref Matrix3x4 reference = ref xforms[i - 1];
			Bone bone = new Bone();
			bone.Name = "part" + i;
			bone.Parent = parent;
			bone.Position = reference.Translation;
			bone.Rotation = reference.Orientation;
			array[i] = bone;
		}
		skeleton.Bones = array;
		skeleton.BuildBonesDictionary();
		skeleton.ResetBoneTransforms();
		return skeleton;
	}

	public BoundingBox GetAnimatedBounds()
	{
		if (Bones == null)
		{
			return default;
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		for (int i = 0; i < Bones.Length; i++)
		{
			Bone bone = Bones[i];
			if (bone != null)
			{
				Vector3 translation = bone.AnimTransform.Translation;
				vector = Vector3.Min(vector, translation);
				vector2 = Vector3.Max(vector2, translation);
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
}
