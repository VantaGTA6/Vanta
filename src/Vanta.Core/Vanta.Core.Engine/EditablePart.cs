using System;
using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class EditablePart : BaseObject, MetaNode
{
	public Matrix3x4 PartTransform = Matrix3x4.Identity;

	public ModelBatchInstance[] PartInstances;

	public int BoneIndex = -1;

	public ColourF PartColour = ColourF.White;

	public BoundingBox BoundingBox;

	public JenkHash SelectionMode;

	public string PartTypeName;

	public BaseObject PartOwner { get; set; }

	public EditablePart[] PartChildren { get; set; }

	public EditablePartShape PartShape { get; set; }

	public Vector3 PartSize { get; set; }

	public Mesh PartMesh { get; set; }

	public Vector3 Scale
	{
		get
		{
			return PartTransform.Scale;
		}
		set
		{
			PartTransform.Scale = value;
		}
	}

	public Vector3 Position
	{
		get
		{
			return PartTransform.Translation;
		}
		set
		{
			PartTransform.Translation = value;
		}
	}

	public Quaternion Orientation
	{
		get
		{
			return PartTransform.Orientation;
		}
		set
		{
			PartTransform.Orientation = value;
		}
	}

	public EditablePart()
	{
	}

	public EditablePart(string name, JenkHash selectionMode, params EditablePart[] children)
	{
		Name = name;
		SelectionMode = selectionMode;
		PartChildren = children;
		UpdateBounds();
	}

	public void GetTransform(int instanceID, out Vector3 pos, out Quaternion ori, out Vector3 sca)
	{
		if (instanceID >= 0 && PartInstances != null && instanceID < PartInstances.Length)
		{
			PartInstances[instanceID].GetTransform(out pos, out ori, out sca);
		}
		else
		{
			PartTransform.To4x4().Decompose(out sca, out ori, out pos);
		}
	}

	public void SetTransform(int instanceID, in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		if (instanceID >= 0 && PartInstances != null && instanceID < PartInstances.Length)
		{
			PartInstances[instanceID].SetTransform(in pos, in ori, in sca);
		}
		else
		{
			PartTransform = Matrix3x4.CreateTransform(in pos, in ori, in sca);
		}
	}

	public void GetGizmoTransform(int instanceID, out Vector3 pos, out Quaternion ori, out Vector3 sca)
	{
		if (instanceID >= 0 && PartInstances != null && instanceID < PartInstances.Length)
		{
			PartInstances[instanceID].GetGizmoTransform(out pos, out ori, out sca);
			return;
		}
		PartTransform.To4x4().Decompose(out sca, out ori, out pos);
		switch (PartShape)
		{
		case EditablePartShape.Box:
			sca = PartSize;
			break;
		case EditablePartShape.Sphere:
			sca = new Vector3(PartSize.X);
			break;
		case EditablePartShape.Capsule:
			sca = new Vector3(PartSize.X, PartSize.Y, PartSize.X);
			break;
		case EditablePartShape.Cylinder:
			sca = new Vector3(PartSize.X, PartSize.Y, PartSize.X);
			break;
		case EditablePartShape.ConeLight:
			sca = new Vector3(PartSize.X, PartSize.X, PartSize.Y);
			break;
		case EditablePartShape.Cone:
			sca = new Vector3(PartSize.X, PartSize.X, PartSize.Y);
			break;
		}
	}

	public void SetGizmoTransform(int instanceID, in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		if (instanceID >= 0 && PartInstances != null && instanceID < PartInstances.Length)
		{
			PartInstances[instanceID].SetGizmoTransform(in pos, in ori, in sca);
			return;
		}
		Vector3 s = sca;
		switch (PartShape)
		{
		case EditablePartShape.Box:
			s = Vector3.One;
			PartSize = sca;
			break;
		case EditablePartShape.Sphere:
			s = Vector3.One;
			PartSize = new Vector3(sca.X);
			break;
		case EditablePartShape.Capsule:
			s = Vector3.One;
			PartSize = new Vector3(sca.X, sca.Y, sca.X);
			break;
		case EditablePartShape.Cylinder:
			s = Vector3.One;
			PartSize = new Vector3(sca.X, sca.Y, sca.X);
			break;
		case EditablePartShape.ConeLight:
			s = Vector3.One;
			PartSize = new Vector3(sca.X, sca.Z, sca.X);
			break;
		case EditablePartShape.Cone:
			s = Vector3.One;
			PartSize = new Vector3(sca.X, sca.Z, sca.X);
			break;
		}
		PartTransform = Matrix3x4.CreateTransform(in pos, in ori, in s);
	}

	public object GetInstance(int i)
	{
		if (PartInstances == null)
		{
			return null;
		}
		if (i < 0)
		{
			return null;
		}
		if (i >= PartInstances.Length)
		{
			return null;
		}
		return PartInstances[i];
	}

	public void UpdateBounds()
	{
		BoundingBox boundingBox = default;
		bool flag = false;
		if (PartInstances != null)
		{
			boundingBox = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));
			BoundingBox defaultbox = default;
			for (int i = 0; i < PartInstances.Length; i++)
			{
				ModelBatchInstance modelBatchInstance = PartInstances[i];
				BoundingBox bounds = modelBatchInstance.GetBounds(defaultbox);
				boundingBox.Minimum = Vector3.Min(boundingBox.Minimum, bounds.Minimum);
				boundingBox.Maximum = Vector3.Max(boundingBox.Maximum, bounds.Maximum);
			}
			if (PartInstances.Length == 0)
			{
				boundingBox = default;
			}
		}
		else
		{
			Vector3 partSize = PartSize;
			switch (PartShape)
			{
			case EditablePartShape.Box:
				boundingBox = new BoundingBox(partSize * -0.5f, partSize * 0.5f);
				flag = true;
				break;
			case EditablePartShape.Sphere:
				boundingBox = new BoundingBox(new Vector3(0f - partSize.X), new Vector3(partSize.X));
				flag = true;
				break;
			case EditablePartShape.Capsule:
				partSize = new Vector3(partSize.X, partSize.X + partSize.Y * 0.5f, partSize.X);
				boundingBox = new BoundingBox(-partSize, partSize);
				flag = true;
				break;
			case EditablePartShape.Cylinder:
				partSize = new Vector3(partSize.X, partSize.Y * 0.5f, partSize.X);
				boundingBox = new BoundingBox(-partSize, partSize);
				flag = true;
				break;
			case EditablePartShape.ConeLight:
				partSize = new Vector3(partSize.X, partSize.X, (partSize.Y + partSize.X) * 0.5f);
				boundingBox = new BoundingBox(-partSize, partSize);
				flag = true;
				break;
			case EditablePartShape.Cone:
				partSize = new Vector3(partSize.X, partSize.X, partSize.Y * 0.5f);
				boundingBox = new BoundingBox(-partSize, partSize);
				flag = true;
				break;
			case EditablePartShape.Mesh:
				if (PartMesh != null)
				{
					boundingBox = PartMesh.BoundingBox;
					flag = true;
				}
				break;
			}
			if (PartChildren != null && PartChildren.Length != 0)
			{
				if (!flag)
				{
					boundingBox.Minimum = new Vector3(float.MaxValue);
					boundingBox.Maximum = new Vector3(float.MinValue);
				}
				EditablePart[] partChildren = PartChildren;
				foreach (EditablePart editablePart in partChildren)
				{
					if (editablePart != null)
					{
						boundingBox.Minimum = Vector3.Min(boundingBox.Minimum, editablePart.BoundingBox.Minimum);
						boundingBox.Maximum = Vector3.Max(boundingBox.Maximum, editablePart.BoundingBox.Maximum);
					}
				}
				if (boundingBox.Minimum.X == float.MaxValue)
				{
					boundingBox = default;
				}
			}
		}
		BoundingBox = boundingBox.Transform(PartTransform.To4x4());
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		BoneIndex = reader.ReadInt32("BoneIndex", -1);
		BoundingBox = reader.ReadStruct<BoundingBox>("BoundingBox");
		PartColour = reader.ReadColourF("PartColour", in ColourF.White);
		PartShape = reader.ReadEnum("PartShape", EditablePartShape.None);
		PartSize = reader.ReadVector3("PartSize", default(Vector3));
		PartTransform = reader.ReadMatrix3x4("PartTransform", in Matrix3x4.Identity);
		PartInstances = reader.ReadStructArray<ModelBatchInstance>("PartInstances");
		PartMesh = reader.ReadNode<Mesh>("PartMesh");
		PartChildren = reader.ReadNodeArray<EditablePart>("PartChildren");
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		if (!string.IsNullOrEmpty(Name))
		{
			writer.WriteString("Name", Name);
		}
		if (BoneIndex != -1)
		{
			writer.WriteInt32("BoneIndex", BoneIndex);
		}
		if (BoundingBox != default(BoundingBox))
		{
			writer.WriteStruct("BoundingBox", in BoundingBox);
		}
		if (PartColour != ColourF.White)
		{
			writer.WriteColourF("PartColour", in PartColour);
		}
		if (PartShape != EditablePartShape.None)
		{
			writer.WriteEnum<EditablePartShape>("PartShape", PartShape);
		}
		if (PartSize != Vector3.Zero)
		{
			writer.WriteVector3("PartSize", PartSize);
		}
		if (!PartTransform.IsIdentity())
		{
			writer.WriteMatrix3x4("PartTransform", in PartTransform);
		}
		if (PartInstances != null)
		{
			writer.WriteStructArray("PartInstances", PartInstances);
		}
		if (PartMesh != null)
		{
			writer.WriteNode("PartMesh", PartMesh);
		}
		if (PartChildren != null)
		{
			writer.WriteNodeArray("PartChildren", PartChildren);
		}
	}

	public override BaseObject GetContainer()
	{
		return PartOwner;
	}

	public override BaseObject[] GetChildObjects()
	{
		return PartChildren;
	}

	public override void InsertObject(BaseObject obj)
	{
		if (!(obj is EditablePart editablePart))
		{
			return;
		}
		if (PartChildren == null)
		{
			PartChildren = new EditablePart[1] { editablePart };
			return;
		}
		for (int i = 0; i < PartChildren.Length; i++)
		{
			if (PartChildren[i] == editablePart)
			{
				return;
			}
		}
		EditablePart[] array = new EditablePart[PartChildren.Length + 1];
		int num = ((editablePart.Index < 0) ? PartChildren.Length : Math.Min(editablePart.Index, PartChildren.Length));
		for (int j = 0; j < num; j++)
		{
			array[j] = PartChildren[j];
		}
		array[num] = editablePart;
		for (int k = num; k < PartChildren.Length; k++)
		{
			array[k + 1] = PartChildren[k];
		}
		for (int l = 0; l < array.Length; l++)
		{
			if (array[l] != null)
			{
				array[l].Index = l;
			}
		}
		PartChildren = array;
	}

	public override void DeleteObject(BaseObject obj)
	{
		if (!(obj is EditablePart editablePart) || PartChildren == null)
		{
			return;
		}
		int num = 0;
		for (int i = 0; i < PartChildren.Length; i++)
		{
			if (PartChildren[i] == editablePart)
			{
				num++;
			}
		}
		if (num == 0)
		{
			return;
		}
		EditablePart[] array = new EditablePart[PartChildren.Length - num];
		int num2 = 0;
		for (int j = 0; j < PartChildren.Length; j++)
		{
			if (PartChildren[j] != editablePart)
			{
				array[num2] = PartChildren[j];
				num2++;
			}
		}
		for (int k = 0; k < array.Length; k++)
		{
			if (array[k] != null)
			{
				array[k].Index = k;
			}
		}
		PartChildren = array;
	}

	public override void DeleteInstances(int[] ids)
	{
	}

	public override int[] CreateInstances(BaseCreateArgs[] args)
	{
		return null;
	}
}
