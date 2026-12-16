namespace Vanta.Core.Engine;

public struct NodeAppOpDef
{
	public string Name;

	public string Category;

	public string Description;

	public NodeAppOpType Type;

	public NodeAppParamDef Output;

	public NodeAppParamDef[] Inputs;

	public NodeAppOpNumericType NumericType;

	public bool UseParamNames;

	public NodeAppOpInput[] CreateOpInputs()
	{
		NodeAppParamDef[] inputs = Inputs;
		NodeAppOpInput[] array = ((inputs != null && inputs.Length != 0) ? new NodeAppOpInput[Inputs.Length] : null);
		if (array != null)
		{
			for (int i = 0; i < Inputs.Length; i++)
			{
				ref NodeAppOpInput reference = ref array[i];
				BaseFieldType type = (reference.Type = Inputs[i].Type);
				reference.Const.Type = type;
			}
		}
		return array;
	}

	public string GetInputName(int i)
	{
		if (Inputs == null)
		{
			return null;
		}
		if (Inputs.Length <= i)
		{
			return null;
		}
		return Inputs[i].Name;
	}

	public BaseFieldType GetInputType(int i)
	{
		if (Inputs == null)
		{
			return BaseFieldType.None;
		}
		if (Inputs.Length <= i)
		{
			return BaseFieldType.None;
		}
		return Inputs[i].Type;
	}

	public int CompatibleInput(BaseFieldType type)
	{
		if (Inputs == null)
		{
			return -1;
		}
		bool flag = CompatibleNumeric(type);
		for (int i = 0; i < Inputs.Length; i++)
		{
			BaseFieldType type2 = Inputs[i].Type;
			if (type2 == type)
			{
				return i;
			}
			if ((type2 == BaseFieldType.None) & flag)
			{
				return i;
			}
		}
		return -1;
	}

	public bool CompatibleOutput(BaseFieldType type)
	{
		if (Output.Type == type)
		{
			return true;
		}
		if (Output.Type == BaseFieldType.None && CompatibleNumeric(type))
		{
			return true;
		}
		return false;
	}

	public bool CompatibleNumeric(BaseFieldType type)
	{
		switch (NumericType)
		{
		default:
			return false;
		case NodeAppOpNumericType.Any:
			if (type <= BaseFieldType.Integer)
			{
				return true;
			}
			return false;
		case NodeAppOpNumericType.Vec1Plus:
			if (type - 1 <= BaseFieldType.Vector3)
			{
				return true;
			}
			return false;
		case NodeAppOpNumericType.Vec2Plus:
			if (type - 2 <= BaseFieldType.Vector2)
			{
				return true;
			}
			return false;
		case NodeAppOpNumericType.Vec3Plus:
			if (type - 3 <= BaseFieldType.Float)
			{
				return true;
			}
			return false;
		case NodeAppOpNumericType.Vec4Plus:
			if (type == BaseFieldType.Vector4)
			{
				return true;
			}
			return false;
		}
	}

	public override string ToString()
	{
		return Name;
	}
}
