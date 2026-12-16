using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class NiPiece : Piece
{
	public List<NiMesh> MainMeshes = new List<NiMesh>();

	public List<NiMesh> MarkerMeshes = new List<NiMesh>();

	public List<Bone> NodeBones = new List<Bone>();

	public NiModel MainModel;

	public NiModel MarkerModel;

	public NiObject NiObject { get; set; }

	public NiPiece(NiObject obj)
	{
		NiObject = obj;
		MetersPerUnit = 0.01428f;
		if (obj is NiNode n)
		{
			RecurseNode(n);
		}
		else if (obj is NiAVObject o)
		{
			TryCreateMesh(o);
		}
		if (NodeBones.Count > 0)
		{
			Matrix4x4 absTransform = NodeBones[0].AbsTransform;
			bool flag = false;
			if (!absTransform.IsIdentity)
			{
				flag = true;
			}
			if (NodeBones.Count > 1)
			{
				flag = true;
			}
			if (flag)
			{
				Skeleton skeleton = new Skeleton();
				skeleton.Bones = NodeBones.ToArray();
				skeleton.UpdateBoneTransforms(updateAnimTransforms: false);
				Skeleton = skeleton;
			}
		}
		List<NiModel> list = new List<NiModel>();
		if (MainMeshes.Count > 0)
		{
			NiModel niModel = new NiModel();
			Mesh[] meshes = MainMeshes.ToArray();
			niModel.Meshes = meshes;
			MainModel = niModel;
			list.Add(MainModel);
		}
		if (MarkerMeshes.Count > 0)
		{
			NiModel niModel2 = new NiModel();
			Mesh[] meshes = MarkerMeshes.ToArray();
			niModel2.Meshes = meshes;
			MarkerModel = niModel2;
			list.Add(MarkerModel);
		}
		if (list.Count > 0)
		{
			PieceLod pieceLod = new PieceLod();
			Model[] models = list.ToArray();
			pieceLod.Models = models;
			pieceLod.LodDist = 10000f;
			PieceLod pieceLod2 = pieceLod;
			Lods = new PieceLod[1] { pieceLod2 };
			BoundingBox = new BoundingBox(new Vector3(-1000f), new Vector3(1000f));
			BoundingSphere = new BoundingSphere(Vector3.Zero, 1000f);
			UpdateAllModels();
			UpdateBounds();
		}
	}

	private void RecurseNode(NiNode n, Bone parentBone = null)
	{
		if (!(n is BSFadeNode) && !(n is BSTreeNode) && !(n is BSLeafAnimNode) && !(n is BSMasterParticleSystem) && !(n is NiBillboardNode) && !(n is NiSwitchNode) && !(n is BSValueNode) && !(n is BSOrderedNode) && !(n is BSMultiBoundNode) && !(n is BSBlastNode) && !(n is BSDamageStage))
		{
			_ = n.GetType() != typeof(NiNode);
		}
		Bone bone = parentBone;
		Matrix4x4 localMatrix = n.LocalMatrix;
		if (!localMatrix.IsIdentity || parentBone == null || parentBone != null)
		{
			Matrix4x4 matrix4x = parentBone?.AbsTransform ?? Matrix4x4.Identity;
			Quaternion rotation = Quaternion.CreateFromRotationMatrix((Matrix4x4)n.rotation);
			bone = new Bone();
			bone.Parent = parentBone;
			bone.LocalTransform = localMatrix;
			bone.AbsTransform = localMatrix * matrix4x;
			bone.AnimTransform = bone.AbsTransform;
			bone.AnimTransformInv = Matrix4x4Ext.Invert(in bone.AnimTransform);
			bone.Position = n.translation;
			bone.Rotation = rotation;
			bone.Scale = new Vector3(n.scale);
			bone.Index = NodeBones.Count;
			NodeBones.Add(bone);
		}
		if (n.children == null)
		{
			return;
		}
		NiPtr<NiAVObject>[] children = n.children;
		foreach (NiPtr<NiAVObject> niPtr in children)
		{
			if (niPtr != null)
			{
				NiAVObject item = niPtr.Item;
				TryCreateMesh(item, bone);
				if (item is NiNode n2)
				{
					RecurseNode(n2, bone);
				}
			}
		}
	}

	private NiMesh TryCreateMesh(NiAVObject o, Bone parentBone = null)
	{
		Bone bone = parentBone;
		Matrix4x4 localMatrix = o.LocalMatrix;
		bool flag = !localMatrix.IsIdentity;
		NiHeader niHeader = NiObject?.File?.Header;
		if (niHeader != null && niHeader.Version == NiFileVersion.V20_3_0_9 && niHeader.UserVersion == 0 && niHeader.UserVersion2 == 0)
		{
			o.translation = Vector3.Zero;
		}
		if (flag)
		{
			Matrix4x4 matrix4x = parentBone?.AbsTransform ?? Matrix4x4.Identity;
			Quaternion rotation = Quaternion.CreateFromRotationMatrix((Matrix4x4)o.rotation);
			bone = new Bone();
			bone.Parent = parentBone;
			bone.LocalTransform = localMatrix;
			bone.AbsTransform = localMatrix * matrix4x;
			bone.AnimTransform = bone.AbsTransform;
			bone.AnimTransformInv = Matrix4x4Ext.Invert(in bone.AnimTransform);
			bone.Position = o.translation;
			bone.Rotation = rotation;
			bone.Scale = new Vector3(o.scale);
			bone.Index = NodeBones.Count;
			NodeBones.Add(bone);
		}
		NiMesh niMesh = null;
		if (o is NiTriShape triShape)
		{
			niMesh = new NiMesh(triShape);
		}
		else if (o is NiTriStrips triStrips)
		{
			niMesh = new NiMesh(triStrips);
		}
		else if (o is BSLODTriShape triShape2)
		{
			niMesh = new NiMesh(triShape2);
		}
		else if (o is BSDynamicTriShape triShape3)
		{
			niMesh = new NiMesh(triShape3);
		}
		else if (o is BSTriShape triShape4)
		{
			niMesh = new NiMesh(triShape4);
		}
		if (niMesh != null && (niMesh.VertexData == null || niMesh.Indices == null))
		{
			niMesh = null;
		}
		if (niMesh != null)
		{
			if (niMesh.IsEditorMarker)
			{
				MarkerMeshes.Add(niMesh);
			}
			else
			{
				MainMeshes.Add(niMesh);
			}
			niMesh.BoneIndex = bone?.Index ?? 0;
		}
		return niMesh;
	}
}
